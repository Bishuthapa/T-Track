# Shared by deploy.ps1, backup.ps1 and restore.ps1. Dot-source it; it does nothing by itself.

function Test-Admin {
  ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

# Runs a program and stops the script when it fails. PowerShell itself ignores a program's exit code.
function Invoke-Native([string]$what, [scriptblock]$action) {
  $global:LASTEXITCODE = 0
  & $action
  if ($LASTEXITCODE -ne 0) { throw "Failed ($LASTEXITCODE): $what" }
}

# Runs SQL and returns its output lines, columns separated by "|".
function Invoke-Sql([string]$server, [string]$query, [string]$database = 'master') {
  $lines = & sqlcmd -S $server -E -C -b -I -h -1 -W -s '|' -d $database -Q "SET NOCOUNT ON; $query"
  if ($LASTEXITCODE -ne 0) { throw "SQL failed: $query`n$($lines -join "`n")" }
  $lines | Where-Object { $_ }
}

function ConvertTo-SqlText([string]$text) { "N'" + $text.Replace("'", "''") + "'" }

# Only Administrators and Windows itself, plus the accounts given. A folder made in C:\ is otherwise readable and
# changeable by every user of the PC.
function Protect-Folder([string]$path, [string[]]$grants = @()) {
  New-Item -ItemType Directory -Force $path | Out-Null
  Invoke-Native "folder rights on $path" {
    & icacls $path /inheritance:r /grant:r '*S-1-5-32-544:(OI)(CI)F' '*S-1-5-18:(OI)(CI)F' /Q | Out-Null
  }
  foreach ($grant in $grants) {
    Invoke-Native "folder rights on ${path}: $grant" { & icacls $path /grant:r $grant /Q | Out-Null }
  }
}

# Same for a registry key. A service's key is readable by every user, and ours holds the sign-in key.
function Protect-RegistryKey([string]$path) {
  $acl = Get-Acl -Path $path
  $acl.SetAccessRuleProtection($true, $false)
  foreach ($rule in @($acl.Access)) { [void]$acl.RemoveAccessRule($rule) }
  foreach ($sid in 'S-1-5-32-544', 'S-1-5-18') {
    $who = New-Object Security.Principal.SecurityIdentifier $sid
    $acl.AddAccessRule((New-Object Security.AccessControl.RegistryAccessRule $who, 'FullControl', 'ContainerInherit', 'None', 'Allow'))
  }
  Set-Acl -Path $path -AclObject $acl
}

# The Windows account SQL Server runs as; it is the one that writes and reads backup files.
function Get-SqlServiceAccount([string]$server) {
  $name = if ($server -match '\\(.+)$') { "MSSQL`$$($Matches[1])" } else { 'MSSQLSERVER' }
  $service = Get-CimInstance Win32_Service -Filter "Name='$name'"
  if (-not $service) { throw "SQL Server service '$name' not found (see docs/operations/HOME-SETUP.md)." }
  $service.StartName
}
