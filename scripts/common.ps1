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
  # A fresh list, so rights someone was given on the folder before don't stay.
  $acl = New-Object Security.AccessControl.DirectorySecurity
  $acl.SetAccessRuleProtection($true, $false)
  foreach ($sid in 'S-1-5-32-544', 'S-1-5-18') {
    $who = New-Object Security.Principal.SecurityIdentifier $sid
    $acl.AddAccessRule((New-Object Security.AccessControl.FileSystemAccessRule $who, 'FullControl', 'ContainerInherit, ObjectInherit', 'None', 'Allow'))
  }
  # Not Set-Acl: it also tries to write the owner and audit settings, which needs more rights than this.
  $folder = Get-Item -LiteralPath $path -Force
  if ($PSVersionTable.PSVersion.Major -ge 6) { [IO.FileSystemAclExtensions]::SetAccessControl($folder, $acl) } else { $folder.SetAccessControl($acl) }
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

# Stops a service and waits until its program is gone. Windows reports "Stopped" a moment before that, and until then the
# program still holds its files and its database connections.
function Stop-ServiceFully([string]$name) {
  $service = Get-Service -Name $name -ErrorAction SilentlyContinue
  if (-not $service) { return }
  if ($service.Status -ne 'Stopped') {
    if ($service.Status -eq 'StartPending') { try { $service.WaitForStatus('Running', '00:00:30') } catch { } } # can't be stopped yet
    Stop-Service $name
    (Get-Service $name).WaitForStatus('Stopped', '00:00:30')
  }
  $exe = (Get-CimInstance Win32_Service -Filter "Name='$name'").PathName.Trim('"')
  for ($i = 0; $i -lt 60; $i++) {
    if (-not (Get-Process -Name ([IO.Path]::GetFileNameWithoutExtension($exe)) -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe })) { return }
    Start-Sleep -Milliseconds 500
  }
  throw "$name is stopped, but its program is still running: $exe"
}

# Lets a service read and write its own database, and nothing else. A restored backup only knows the accounts of the
# database it was made from, so this is needed after a restore too.
function Grant-DatabaseAccess([string]$server, [string]$database, [string]$account) {
  Invoke-Sql $server "IF SUSER_ID(N'$account') IS NULL CREATE LOGIN [$account] FROM WINDOWS;"
  Invoke-Sql $server "IF USER_ID(N'$account') IS NULL CREATE USER [$account] FOR LOGIN [$account]; ALTER ROLE db_datareader ADD MEMBER [$account]; ALTER ROLE db_datawriter ADD MEMBER [$account];" $database
}

# The Windows account SQL Server runs as; it is the one that writes and reads backup files.
function Get-SqlServiceAccount([string]$server) {
  $name = if ($server -match '\\(.+)$') { "MSSQL`$$($Matches[1])" } else { 'MSSQLSERVER' }
  $service = Get-CimInstance Win32_Service -Filter "Name='$name'"
  if (-not $service) { throw "SQL Server service '$name' not found (see docs/operations/HOME-SETUP.md)." }
  $service.StartName
}
