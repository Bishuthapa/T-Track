<#
.SYNOPSIS
  Deploys one T-Track tier (staging or prod) on the home PC. docs/operations/DEPLOYMENT.md, BRANCHING.md.

.DESCRIPTION
  1. Exports the tier's branch (staging -> TTrack-Staging, main -> TTrack) from origin into a clean folder.
  2. Builds the frontend into the API's wwwroot and publishes the API (Release).
  3. Backs up the tier's database, stops the service, swaps in the new build, applies the idempotent
     migration script, (first time) creates the Windows service + its SQL login, starts it, checks /health.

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
$repo = Split-Path -Parent $PSScriptRoot

$tiers = @{
  staging = @{ Branch = 'staging'; Service = 'TTrack-Staging'; Database = 'TTrack_Staging'; Port = 8081 }
  prod    = @{ Branch = 'main';    Service = 'TTrack';         Database = 'TTrack';         Port = 8080 }
}
$t = $tiers[$Tier]
$tierDir = Join-Path $Root $Tier
$srcDir = Join-Path $tierDir 'src'
$newDir = Join-Path $tierDir 'publish-new'
$appDir = Join-Path $tierDir 'app'
$prevDir = Join-Path $tierDir 'app-prev'
$backupDir = Join-Path $Root 'backups'
$account = "NT SERVICE\$($t.Service)"
$healthUrl = "http://localhost:$($t.Port)/health"

function Step([string]$text) { Write-Host "`n==> $text" -ForegroundColor Cyan }

# Runs a side-effectful action, or just prints it with -DryRun.
function Do-Step([string]$what, [scriptblock]$action) {
  if ($DryRun) { Write-Host "    [dry-run] $what" -ForegroundColor Yellow; return }
  Write-Host "    $what"
  & $action
  if ($LASTEXITCODE -and $LASTEXITCODE -ne 0) { throw "Failed ($LASTEXITCODE): $what" }
}

function Invoke-Sql([string]$query, [string]$database = 'master') {
  & sqlcmd -S $SqlServer -E -C -b -d $database -Q $query
  if ($LASTEXITCODE -ne 0) { throw "sqlcmd failed: $query" }
}

# ---- 0. Preflight -------------------------------------------------------------------------------------------
Step "Preflight (${Tier}: branch '$($t.Branch)', service '$($t.Service)', database '$($t.Database)', port $($t.Port))"
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin -and -not $DryRun) { throw 'Run this from an elevated (Administrator) PowerShell.' }
foreach ($tool in 'git', 'dotnet', 'node', 'npm', 'sqlcmd') {
  if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) { throw "Missing tool: $tool (see docs/operations/HOME-SETUP.md)" }
}
& dotnet ef --version *> $null
if ($LASTEXITCODE -ne 0) { throw 'Missing dotnet-ef. Install: dotnet tool install --global dotnet-ef' }
Write-Host '    tools OK'

# ---- 1. Source ----------------------------------------------------------------------------------------------
Step "Export $Remote/$($t.Branch) into $srcDir"
Do-Step "git fetch $Remote $($t.Branch)" { & git -C $repo fetch $Remote $t.Branch }
$commit = (& git -C $repo rev-parse --short "$Remote/$($t.Branch)").Trim()
Write-Host "    commit $commit"
Do-Step "clean export of $commit" {
  if (Test-Path $srcDir) { Remove-Item $srcDir -Recurse -Force }
  New-Item -ItemType Directory -Force $srcDir | Out-Null
  $zip = Join-Path $tierDir 'src.zip'
  & git -C $repo archive --format=zip -o $zip "$Remote/$($t.Branch)"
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

# ---- 3. Database: create if missing, back up ----------------------------------------------------------------
Step "Database $($t.Database) on $SqlServer"
Do-Step "create database if missing" { Invoke-Sql "IF DB_ID('$($t.Database)') IS NULL CREATE DATABASE [$($t.Database)];" }
# Same mode EF gives the dev and test databases: readers don't wait for writers. A plain CREATE DATABASE leaves it off,
# and the account locks (RowLocks.cs) could then deadlock with someone just looking at a balance.
Do-Step 'readers do not block writers (READ_COMMITTED_SNAPSHOT)' {
  Invoke-Sql "IF (SELECT is_read_committed_snapshot_on FROM sys.databases WHERE name = '$($t.Database)') = 0 ALTER DATABASE [$($t.Database)] SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE;"
}
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$backupFile = Join-Path $backupDir "$($t.Database)-$stamp-before-$commit.bak"
Do-Step "backup -> $backupFile" {
  New-Item -ItemType Directory -Force $backupDir | Out-Null
  Invoke-Sql "BACKUP DATABASE [$($t.Database)] TO DISK = N'$backupFile' WITH INIT, COMPRESSION;"
}

# ---- 4. Swap build, migrate ---------------------------------------------------------------------------------
Step 'Stop service, swap build, apply migrations'
$service = Get-Service -Name $t.Service -ErrorAction SilentlyContinue
if ($service -and $service.Status -ne 'Stopped') {
  Do-Step "stop $($t.Service)" { Stop-Service $t.Service; (Get-Service $t.Service).WaitForStatus('Stopped', '00:00:30') }
}
Do-Step "app -> app-prev, publish-new -> app" {
  if (Test-Path $prevDir) { Remove-Item $prevDir -Recurse -Force }
  if (Test-Path $appDir) { Move-Item $appDir $prevDir }
  Move-Item $newDir $appDir
  New-Item -ItemType Directory -Force (Join-Path $appDir 'logs') | Out-Null
}
Do-Step 'apply migrate.sql (as you, not the service)' {
  # -I: QUOTED_IDENTIFIER ON. sqlcmd turns it off by default, and creating filtered indexes then fails (Msg 1934).
  & sqlcmd -S $SqlServer -E -C -b -I -d $t.Database -i $migrationSql
}

# ---- 5. Service (first run creates it) ----------------------------------------------------------------------
Step "Windows service $($t.Service) as $account"
if (-not $service) {
  Do-Step "create service" {
    New-Service -Name $t.Service -BinaryPathName "`"$(Join-Path $appDir 'TTrack.API.exe')`"" -DisplayName "T-Track ($Tier)" -StartupType Automatic | Out-Null
    & sc.exe config $t.Service obj= $account | Out-Null
    & sc.exe failure $t.Service reset= 86400 actions= restart/5000/restart/30000// | Out-Null
  }
}
Do-Step "SQL login + db_datareader/db_datawriter for $account" {
  Invoke-Sql "IF SUSER_ID(N'$account') IS NULL CREATE LOGIN [$account] FROM WINDOWS;"
  Invoke-Sql "IF USER_ID(N'$account') IS NULL CREATE USER [$account] FOR LOGIN [$account]; ALTER ROLE db_datareader ADD MEMBER [$account]; ALTER ROLE db_datawriter ADD MEMBER [$account];" $t.Database
}
Do-Step "folder rights: read app, write logs" {
  & icacls $appDir /grant "${account}:(OI)(CI)RX" /T /Q | Out-Null
  & icacls (Join-Path $appDir 'logs') /grant "${account}:(OI)(CI)M" /T /Q | Out-Null
}

# Environment for the service (registry, never in git). The signing key is created once and kept across deploys.
$regPath = "HKLM:\SYSTEM\CurrentControlSet\Services\$($t.Service)"
Do-Step 'service environment (URL, connection string, signing key)' {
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
    $key
  )
  Set-ItemProperty -Path $regPath -Name Environment -Type MultiString -Value $envVars
}

# ---- 6. Start + health ----------------------------------------------------------------------------------------
Step 'Start and check /health'
Do-Step "start $($t.Service)" { Start-Service $t.Service }
if (-not $DryRun) {
  $healthy = $false
  for ($i = 0; $i -lt 30 -and -not $healthy; $i++) {
    Start-Sleep -Seconds 2
    try { $healthy = (Invoke-WebRequest -UseBasicParsing $healthUrl -TimeoutSec 5).Content -eq 'Healthy' } catch { }
  }
  if (-not $healthy) {
    Write-Host "`n/health did not turn Healthy. Logs: $(Join-Path $appDir 'logs')" -ForegroundColor Red
    Write-Host "Roll back: Stop-Service $($t.Service); swap '$prevDir' back to '$appDir'; restore '$backupFile'." -ForegroundColor Red
    exit 1
  }
}

Step "Done: $Tier is running $commit"
Write-Host "    local:     $healthUrl"
Write-Host "    tailnet:   tailscale serve --bg --https=$(if ($Tier -eq 'prod') { 443 } else { 8443 }) http://localhost:$($t.Port)"
Write-Host "    backup:    $backupFile"
