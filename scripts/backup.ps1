<#
.SYNOPSIS
  Backs up one T-Track database, checks the file, and removes old copies. Fails loudly, so Task Scheduler shows it.

.DESCRIPTION
  Writes <Database>-<Label>-<time>.bak, verifies it, then keeps the newest -Keep files with that label.
  Old copies are removed only after the new one is verified. Restore with restore.ps1.

.EXAMPLE
  .\backup.ps1 -Database TTrack
#>
[CmdletBinding()]
param(
  [Parameter(Mandatory = $true)][ValidatePattern('^\w+$')][string]$Database,
  [string]$BackupDir = 'C:\TTrack\backups',
  [string]$SqlServer = '.\SQLEXPRESS',
  [ValidatePattern('^[\w-]+$')][string]$Label = 'nightly',
  [ValidateRange(1, 365)][int]$Keep = 14
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'common.ps1')

$file = Join-Path $BackupDir "$Database-$Label-$(Get-Date -Format 'yyyyMMdd-HHmmss').bak"
$disk = ConvertTo-SqlText $file
# No COMPRESSION: SQL Server Express refuses it.
Invoke-Sql $SqlServer "BACKUP DATABASE [$Database] TO DISK = $disk WITH INIT, CHECKSUM;" | Out-Null
Invoke-Sql $SqlServer "RESTORE VERIFYONLY FROM DISK = $disk WITH CHECKSUM;" | Out-Null

Get-ChildItem -Path $BackupDir -Filter "$Database-$Label-*.bak" |
  Sort-Object Name -Descending | Select-Object -Skip $Keep | Remove-Item -Force

$file
