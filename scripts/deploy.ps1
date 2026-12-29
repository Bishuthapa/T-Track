<#
.SYNOPSIS
  Deploys one T-Track tier (staging or prod) on the home PC. docs/operations/DEPLOYMENT.md, BRANCHING.md.

.DESCRIPTION
  1. Exports the tier's branch (staging -> TTrack-Staging, main -> TTrack) from origin into a clean folder.
  2. Builds the frontend into the API's wwwroot and publishes the API (Release).
  3. Stops the service, backs up the tier's database, swaps in the new build, applies the idempotent
     migration script, (first time) creates the Windows service + its SQL login, starts it, checks /health.
  4. If any of step 3 fails: puts the previous build and the backup back and starts the old version again.

  Runs as a Windows service under its own virtual account (NT SERVICE\<name>), which gets only
  db_datareader/db_datawriter on its own database. Migrations run as you (the admin), not as the service.

  Run from an elevated PowerShell. Use -DryRun first to see every step without changing anything.

.EXAMPLE
  .\scripts\deploy.ps1 -Tier staging -DryRun
  .\scripts\deploy.ps1 -Tier staging
  .\scripts\deploy.ps1 -Tier prod
#>
[CmdletBinding()]
param(
  [Parameter(Mandatory = $true)][ValidateSet('staging', 'prod')][string]$Tier,
  [string]$Root = 'C:\TTrack',
  [string]$SqlServer = '.\SQLEXPRESS',
  [string]$Remote = 'origin',
  [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'common.ps1')
$repo = Split-Path -Parent $PSScriptRoot

$tiers = @{
  staging = @{ Branch = 'staging'; Service = 'TTrack-Staging'; Database = 'TTrack_Staging'; Port = 8081; Cookie = 'ttrack_refresh_staging' }
  prod    = @{ Branch = 'main';    Service = 'TTrack';         Database = 'TTrack';         Port = 8080; Cookie = 'ttrack_refresh' }
}
$t = $tiers[$Tier]
$tierDir = Join-Path $Root $Tier
$srcDir = Join-Path $tierDir 'src'
$newDir = Join-Path $tierDir 'publish-new'
$appDir = Join-Path $tierDir 'app'
$prevDir = Join-Path $tierDir 'app-prev'
$failedDir = Join-Path $tierDir 'app-failed'
$okFile = Join-Path $appDir 'deployed-ok.txt' # written once a build has proved healthy
$dataFile = 'data-backup.txt' # inside app-prev: the backup with the data that belongs to that version
$backupDir = Join-Path $Root 'backups'
$toolsDir = Join-Path $Root 'scripts'
$account = "NT SERVICE\$($t.Service)"
$healthUrl = "http://localhost:$($t.Port)/health"

function Step([string]$text) { Write-Host "`n==> $text" -ForegroundColor Cyan }

# Runs a side-effectful action, or just prints it with -DryRun.
function Do-Step([string]$what, [scriptblock]$action) {
  if ($DryRun) { Write-Host "    [dry-run] $what" -ForegroundColor Yellow; return }
  Write-Host "    $what"
  Invoke-Native $what $action
}

function Wait-Healthy {
  for ($i = 0; $i -lt 30; $i++) {
    Start-Sleep -Seconds 2
    try { if ((Invoke-WebRequest -UseBasicParsing $healthUrl -TimeoutSec 5).Content -eq 'Healthy') { return $true } } catch { }
  }
  return $false
}

# Disabled while we work on it: otherwise Windows restarts a crashed version by itself, or starts a half-finished one
# after a reboot.
function Stop-Tier {
  if (-not (Get-Service -Name $t.Service -ErrorAction SilentlyContinue)) { return }
  Set-Service $t.Service -StartupType Disabled
  Stop-ServiceFully $t.Service
}

function Start-Tier {
  Set-Service $t.Service -StartupType Automatic
  Start-Service $t.Service
}

# ---- 0. Preflight -------------------------------------------------------------------------------------------
Step "Preflight (${Tier}: branch '$($t.Branch)', service '$($t.Service)', database '$($t.Database)', port $($t.Port))"
if (-not $DryRun -and -not (Test-Admin)) { throw 'Run this from an elevated (Administrator) PowerShell.' }
foreach ($tool in 'git', 'dotnet', 'node', 'npm', 'sqlcmd') {
  if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) { throw "Missing tool: $tool (see docs/operations/HOME-SETUP.md)" }
}
& dotnet ef --version *> $null
if ($LASTEXITCODE -ne 0) { throw 'Missing dotnet-ef. Install: dotnet tool install --global dotnet-ef' }
Write-Host '    tools OK'

Step "Folders only administrators can open ($Root)"
Do-Step "rights on $Root; SQL Server may write to $backupDir" {
  Protect-Folder $Root
  Protect-Folder $backupDir @("$(Get-SqlServiceAccount $SqlServer):(OI)(CI)M")
}

# ---- 1. Source ----------------------------------------------------------------------------------------------
Step "Export $Remote/$($t.Branch) into $srcDir"
Do-Step "git fetch $Remote $($t.Branch)" { & git -C $repo fetch --quiet $Remote $t.Branch }
$commit = (& git -C $repo rev-parse --short "$Remote/$($t.Branch)").Trim()
Write-Host "    commit $commit"
Do-Step "clean export of $commit" {
  if (Test-Path $srcDir) { Remove-Item $srcDir -Recurse -Force }
  New-Item -ItemType Directory -Force $srcDir | Out-Null
  $zip = Join-Path $tierDir 'src.zip'
  Invoke-Native 'git archive' { & git -C $repo archive --format=zip -o $zip "$Remote/$($t.Branch)" }
  Expand-Archive -Path $zip -DestinationPath $srcDir -Force
  Remove-Item $zip
}

# ---- 2. Build -----------------------------------------------------------------------------------------------
Step 'Build frontend into the API wwwroot, publish the API'
$fe = Join-Path $srcDir 'TTrack.Frontend'
$api = Join-Path $srcDir 'TTrack.API'
Do-Step 'npm ci' { Push-Location $fe; try { & npm ci --no-audit --no-fund } finally { Pop-Location } }
Do-Step 'npm run build:api' { Push-Location $fe; try { & npm run build:api } finally { Pop-Location } }
Do-Step "dotnet publish -> $newDir" {
  if (Test-Path $newDir) { Remove-Item $newDir -Recurse -Force }
  & dotnet publish $api -c Release -o $newDir --nologo
}
$migrationSql = Join-Path $tierDir 'migrate.sql'
Do-Step "idempotent migration script -> $migrationSql" {
  & dotnet ef migrations script --idempotent -p $api -s $api -o $migrationSql --configuration Release
}

# ---- 3. Stop, back up, swap, migrate, start -------------------------------------------------------------------
# From here on the family can't use this tier, and any failure puts back exactly what they had.
$service = Get-Service -Name $t.Service -ErrorAction SilentlyContinue
$backupFile = $null; $rotated = $false; $migrating = $false; $started = $false
try {
  Step "Stop $($t.Service), then back up $($t.Database) on $SqlServer"
  # Stopped first: anything saved after the backup would be missing if we had to go back to it.
  Do-Step "stop $($t.Service)" { Stop-Tier }
  Do-Step 'create database if missing' { Invoke-Sql $SqlServer "IF DB_ID('$($t.Database)') IS NULL CREATE DATABASE [$($t.Database)];" }
  # Same mode EF gives the dev and test databases: readers don't wait for writers. A plain CREATE DATABASE leaves it off,
  # and the account locks (RowLocks.cs) could then deadlock with someone just looking at a balance.
  Do-Step 'readers do not block writers (READ_COMMITTED_SNAPSHOT)' {
    Invoke-Sql $SqlServer "IF (SELECT is_read_committed_snapshot_on FROM sys.databases WHERE name = '$($t.Database)') = 0 ALTER DATABASE [$($t.Database)] SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE;"
  }
  Do-Step "backup into $backupDir" {
    $script:backupFile = & (Join-Path $PSScriptRoot 'backup.ps1') -Database $t.Database -BackupDir $backupDir -SqlServer $SqlServer -Label "before-$commit"
    Write-Host "    $script:backupFile"
  }

  Step 'Swap build, apply migrations'
  Do-Step 'app -> app-prev, publish-new -> app' {
    if (Test-Path $okFile) {
      if (Test-Path $prevDir) { Remove-Item $prevDir -Recurse -Force }
      Set-Content -Path (Join-Path $appDir $dataFile) -Value $script:backupFile
      Move-Item $appDir $prevDir
      $script:rotated = $true
    }
    elseif (Test-Path $appDir) { Remove-Item $appDir -Recurse -Force } # never worked: must not replace the good app-prev
    Move-Item $newDir $appDir
    New-Item -ItemType Directory -Force (Join-Path $appDir 'logs') | Out-Null
  }
  $migrating = $true
  Do-Step 'apply migrate.sql (as you, not the service)' {
    # -I: QUOTED_IDENTIFIER ON. sqlcmd turns it off by default, and creating filtered indexes then fails (Msg 1934).
    & sqlcmd -S $SqlServer -E -C -b -I -d $t.Database -i $migrationSql
  }

  Step "Windows service $($t.Service) as $account"
  if (-not $service) {
    Do-Step 'create service' {
      New-Service -Name $t.Service -BinaryPathName "`"$(Join-Path $appDir 'TTrack.API.exe')`"" -DisplayName "T-Track ($Tier)" -StartupType Disabled | Out-Null
    }
  }
  # Every time: a new service starts out as LocalSystem, which may do anything on this PC. If a first deploy stopped
  # right here, the next one must still correct it.
  Do-Step "run as $account, restart after a crash" {
    Invoke-Native 'service account' { & sc.exe config $t.Service obj= $account | Out-Null }
    Invoke-Native 'service restarts' { & sc.exe failure $t.Service reset= 86400 actions= restart/5000/restart/30000// | Out-Null }
  }
  Do-Step "SQL login + db_datareader/db_datawriter for $account" {
    Grant-DatabaseAccess $SqlServer $t.Database $account
  }
  Do-Step 'folder rights: read app, write logs' {
    Invoke-Native 'read app' { & icacls $appDir /grant "${account}:(OI)(CI)RX" /T /Q | Out-Null }
    Invoke-Native 'write logs' { & icacls (Join-Path $appDir 'logs') /grant "${account}:(OI)(CI)M" /T /Q | Out-Null }
  }

  # Environment for the service (registry, never in git). The signing key is created once and kept across deploys.
  $regPath = "HKLM:\SYSTEM\CurrentControlSet\Services\$($t.Service)"
  Do-Step 'service environment (URL, connection string, signing key), readable by administrators only' {
    Protect-RegistryKey $regPath # before the signing key goes in
    $existing = @((Get-ItemProperty -Path $regPath -Name Environment -ErrorAction SilentlyContinue).Environment)
    $key = ($existing | Where-Object { $_ -like 'Jwt__SigningKey=*' } | Select-Object -First 1)
    if (-not $key) {
      $bytes = New-Object byte[] 48
      [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
      $key = 'Jwt__SigningKey=' + [Convert]::ToBase64String($bytes)
    }
    $envVars = @(
      'ASPNETCORE_ENVIRONMENT=Production',
      "ASPNETCORE_URLS=http://localhost:$($t.Port)",
      "ConnectionStrings__Default=Server=$SqlServer;Database=$($t.Database);Trusted_Connection=True;TrustServerCertificate=True",
      "ServiceName=$($t.Service)",
      "Auth__RefreshCookieName=$($t.Cookie)",
      $key
    )
    Set-ItemProperty -Path $regPath -Name Environment -Type MultiString -Value $envVars
  }

  Step 'Start and check /health'
  $started = $true
  Do-Step "start $($t.Service)" { Start-Tier }
  if (-not $DryRun -and -not (Wait-Healthy)) { throw '/health did not turn Healthy.' }
  Do-Step 'mark this build as working' { Set-Content -Path $okFile -Value "$commit $(Get-Date -Format s)" }
}
catch {
  $reason = $_
  Write-Host "`nDeploy failed: $reason" -ForegroundColor Red
  if ($DryRun) { throw }
  try {
    Stop-Tier
    if ($rotated) {
      Step 'Put the previous version back'
      if (Test-Path $failedDir) { Remove-Item $failedDir -Recurse -Force }
      if (Test-Path $appDir) { Move-Item $appDir $failedDir }
      Move-Item $prevDir $appDir
      if ($migrating) {
        if ($started) { # it ran for a moment, so keep whatever was saved then
          try { & (Join-Path $PSScriptRoot 'backup.ps1') -Database $t.Database -BackupDir $backupDir -SqlServer $SqlServer -Label "failed-$commit" | Out-Null }
          catch { Write-Host "Going on without that extra backup: $_" -ForegroundColor Yellow } # must not keep the family offline
        }
        & (Join-Path $PSScriptRoot 'restore.ps1') -Database $t.Database -File $backupFile -SqlServer $SqlServer -Confirm:$false
      }
    }
    if ($service -and (Test-Path $okFile)) {
      Start-Tier
      if (-not (Wait-Healthy)) { throw 'the previous version does not start either' }
      Write-Host "The previous version is running again. Logs of the failed one: $failedDir\logs" -ForegroundColor Yellow
    }
    elseif (Test-Path $prevDir) {
      # An earlier deploy was cut off after the swap. Not undone by itself: people may have used that version since.
      $data = Get-Content (Join-Path $prevDir $dataFile) -ErrorAction SilentlyContinue
      Write-Host "$($t.Service) is off. An earlier deploy was cut off, so this one had no working version to put back." -ForegroundColor Red
      Write-Host "The last version that worked: $prevDir. Its data: $data" -ForegroundColor Red
      Write-Host "To go back to it: DEPLOYMENT.md, 'Going back by hand'." -ForegroundColor Red
    }
    else { Write-Host "Nothing was running before, so nothing was put back. Logs: $appDir\logs" -ForegroundColor Yellow }
  }
  catch {
    Write-Host "Putting the previous version back failed too: $_" -ForegroundColor Red
    Write-Host "By hand: DEPLOYMENT.md, 'Going back by hand'. Backup: $backupFile" -ForegroundColor Red
  }
  throw $reason
}

# Kept beside the backups, so the nightly task and a restore don't depend on this repo folder.
Do-Step "copy backup and restore scripts -> $toolsDir" {
  New-Item -ItemType Directory -Force $toolsDir | Out-Null
  Copy-Item (Join-Path $PSScriptRoot '*.ps1') $toolsDir -Force
}

Step "Done: $Tier is running $commit"
Write-Host "    local:     $healthUrl"
Write-Host "    tailnet:   tailscale serve --bg --https=$(if ($Tier -eq 'prod') { 443 } else { 8443 }) http://localhost:$($t.Port)"
Write-Host "    backup:    $backupFile"
