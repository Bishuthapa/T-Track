<#
.SYNOPSIS
  Puts a backup file into a T-Track database, replacing what is in it.

.DESCRIPTION
  Checks the file first, stops the tier's Windows service, restores, gives the service access, and starts it again. Asks before it
  replaces a database. Works across names too: production's backup into TTrack_Staging, or into a scratch database
  for the monthly test.

.EXAMPLE
  .\restore.ps1 -Database TTrack -File C:\TTrack\backups\TTrack-nightly-20270101-020000.bak
#>
[CmdletBinding(SupportsShouldProcess = $true, ConfirmImpact = 'High')]
param(
  [Parameter(Mandatory = $true)][ValidatePattern('^\w+$')][string]$Database,
  [Parameter(Mandatory = $true)][string]$File,
  [string]$SqlServer = '.\SQLEXPRESS'
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'common.ps1')

$disk = ConvertTo-SqlText $File
Invoke-Sql $SqlServer "RESTORE VERIFYONLY FROM DISK = $disk WITH CHECKSUM;" | Out-Null

# The files inside the backup carry the original database's paths; send them to this database's own files.
$files = @(Invoke-Sql $SqlServer "RESTORE FILELISTONLY FROM DISK = $disk;" | ForEach-Object { , ($_ -split '\|') })
$data = @($files | Where-Object { $_[2] -eq 'D' })
$log = @($files | Where-Object { $_[2] -eq 'L' })
if ($data.Count -ne 1 -or $log.Count -ne 1) { throw "Expected one data and one log file in $File." }
$folders = @(Invoke-Sql $SqlServer "SELECT CAST(SERVERPROPERTY('InstanceDefaultDataPath') AS nvarchar(400)), CAST(SERVERPROPERTY('InstanceDefaultLogPath') AS nvarchar(400));")[0] -split '\|'
$moveData = "MOVE $(ConvertTo-SqlText $data[0][0]) TO $(ConvertTo-SqlText (Join-Path $folders[0] "$Database.mdf"))"
$moveLog = "MOVE $(ConvertTo-SqlText $log[0][0]) TO $(ConvertTo-SqlText (Join-Path $folders[1] "${Database}_log.ldf"))"

if (-not $PSCmdlet.ShouldProcess("database $Database on $SqlServer", "Replace everything in it with $File")) { return }

$service = Get-Service -Name $Database.Replace('_', '-') -ErrorAction SilentlyContinue
$wasRunning = $service -and $service.Status -eq 'Running'
if ($wasRunning) {
  Stop-ServiceFully $service.Name
}
try {
  Invoke-Sql $SqlServer @"
IF DB_ID('$Database') IS NOT NULL ALTER DATABASE [$Database] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
RESTORE DATABASE [$Database] FROM DISK = $disk WITH REPLACE, CHECKSUM, $moveData, $moveLog;
IF DB_ID('$Database') IS NOT NULL ALTER DATABASE [$Database] SET MULTI_USER;
"@ | Out-Null
  if ($service) { Grant-DatabaseAccess $SqlServer $Database "NT SERVICE\$($service.Name)" }
}
finally {
  if ($wasRunning) { Start-Service $service.Name }
}
Write-Host "    $Database restored from $File"
