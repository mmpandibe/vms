# Installs or updates VMS from the unpacked release package. Run it in an administrator PowerShell window
# from the folder of the package. It creates the master key only when there is none, and never replaces it.
param(
    [string]$Target = "$env:ProgramFiles\VMS",
    [string]$DataFolder = "$env:ProgramData\VMS",
    [string]$Server = '.\SQLEXPRESS',
    [string]$DataDatabase = 'VMS',
    [string]$KeysDatabase = 'VMS_Keys',
    [string]$Url = 'https://localhost:8443',
    [string]$HostName = 'localhost',
    # The subject of a certificate in LocalMachine\My for HTTPS, such as vms.example.org.
    [string]$CertificateSubject = '',
    # SQL Server writes the backups itself, so its service account needs the backup folder.
    [string]$SqlServiceAccount = 'NT Service\MSSQL$SQLEXPRESS',
    [switch]$NoTask
)
$ErrorActionPreference = 'Stop'
if (-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Run this in an administrator PowerShell window.'
}
# The database tool works only on these names, so it never touches another database on the server.
if ($DataDatabase -ne 'VMS' -or $KeysDatabase -ne 'VMS_Keys') { throw 'The databases are named VMS and VMS_Keys.' }
$package = $PSScriptRoot
$sql = "Server=$Server;Integrated Security=true;Encrypt=true;TrustServerCertificate=true;"
$data = $sql + "Database=$DataDatabase"
$keys = $sql + "Database=$KeysDatabase"
$keyFolder = Join-Path $DataFolder 'keys'

# Folders: only administrators and SYSTEM may read the keys.
foreach ($folder in @($DataFolder, $keyFolder, (Join-Path $DataFolder 'files'), (Join-Path $DataFolder 'mail'), (Join-Path $DataFolder 'logs'))) {
    New-Item -ItemType Directory -Force $folder | Out-Null
}
icacls $keyFolder /inheritance:r /grant:r 'SYSTEM:(OI)(CI)F' 'Administrators:(OI)(CI)F' | Out-Null
$backups = Join-Path $DataFolder 'backups'
New-Item -ItemType Directory -Force $backups, (Join-Path $DataFolder 'deletions') | Out-Null
icacls $backups /grant "${SqlServiceAccount}:(OI)(CI)M" | Out-Null

# Stop a running copy before the files are replaced.
$task = 'VMS'
if (Get-ScheduledTask -TaskName $task -ErrorAction SilentlyContinue) { Stop-ScheduledTask -TaskName $task }
Get-Process Vms.Api -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$Target*" } | Stop-Process -Force

New-Item -ItemType Directory -Force $Target | Out-Null
Copy-Item -Recurse -Force "$package\app\*" $Target
Copy-Item -Recurse -Force "$package\tools" (Join-Path $Target 'tools')

& (Join-Path $Target 'tools\Vms.Database.exe') install $data $keys $keyFolder
if ($LASTEXITCODE -ne 0) { throw 'The database tool failed.' }

# Settings of this machine. Connection strings use Windows sign-in, so no password is stored.
$settings = [ordered]@{
    AllowedHosts      = $HostName
    ConnectionStrings = @{ Vms = $data; VmsKeys = $keys }
    MasterKey         = @{ Store = 'windows-machine'; Folder = $keyFolder }
    Documents         = @{ Folder = (Join-Path $DataFolder 'files') }
    Mail              = @{ Folder = (Join-Path $DataFolder 'mail') }
    Identity          = @{ WebAddress = $Url }
}
if ($CertificateSubject) {
    $settings.Kestrel = @{ Endpoints = @{ Https = @{ Url = $Url; Certificate = @{ Subject = $CertificateSubject; Store = 'My'; Location = 'LocalMachine'; AllowInvalid = $false } } } }
} else {
    Write-Warning 'No certificate was named. HTTPS then needs a developer certificate, which only suits a test on this computer.'
}
$settings | ConvertTo-Json -Depth 8 | Set-Content -Path (Join-Path $Target 'appsettings.Production.json') -Encoding utf8

if (-not $NoTask) {
    # Starts with Windows as SYSTEM and starts again after a failure. SYSTEM may sign in to SQL Server: grant it access to the two databases.
    $action = New-ScheduledTaskAction -Execute (Join-Path $Target 'Vms.Api.exe') -WorkingDirectory $Target
    $trigger = New-ScheduledTaskTrigger -AtStartup
    $taskSettings = New-ScheduledTaskSettingsSet -RestartCount 999 -RestartInterval (New-TimeSpan -Minutes 1) -ExecutionTimeLimit ([TimeSpan]::Zero) -StartWhenAvailable
    $principal = New-ScheduledTaskPrincipal -UserId 'SYSTEM' -RunLevel Highest
    Register-ScheduledTask -TaskName $task -Action $action -Trigger $trigger -Settings $taskSettings -Principal $principal -Force | Out-Null
    [Environment]::SetEnvironmentVariable('ASPNETCORE_URLS', $Url, 'Machine')
    [Environment]::SetEnvironmentVariable('ASPNETCORE_ENVIRONMENT', 'Production', 'Machine')
    Start-ScheduledTask -TaskName $task
    Write-Host "VMS runs at $Url. The first accounts: $Target\tools\Vms.Database.exe first-account admin"
}
Write-Host 'Back up the key folder now, see the operations runbook.'
