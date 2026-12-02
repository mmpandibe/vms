# Restores both databases from backups and applies the deletion list again before VMS opens.
# Run it in an administrator PowerShell window. VMS must be stopped. The master key folder must be the same as before.
param(
    [Parameter(Mandatory)] [string]$DataBackup,
    [Parameter(Mandatory)] [string]$KeysBackup,
    [string]$Server = '.\SQLEXPRESS',
    [string]$DataDatabase = 'VMS',
    [string]$KeysDatabase = 'VMS_Keys',
    [string]$DeletionList = "$env:ProgramData\VMS\deletions\deletions.csv",
    [string]$Tool = "$env:ProgramFiles\VMS\tools\Vms.Database.exe"
)
$ErrorActionPreference = 'Stop'
foreach ($name in @($DataDatabase, $KeysDatabase)) {
    if ($name -notmatch '^[A-Za-z][A-Za-z0-9_]{1,60}$') { throw "The database name '$name' is not allowed." }
}
if (Get-Process Vms.Api -ErrorAction SilentlyContinue) { throw 'Stop VMS first: Stop-ScheduledTask -TaskName VMS' }
if (-not (Test-Path $DeletionList)) { throw "The deletion list $DeletionList is missing. Without it, deleted people could come back." }
function Restore([string]$Database, [string]$File) {
    sqlcmd -S $Server -E -C -b -Q "RESTORE DATABASE [$Database] FROM DISK = N'$File' WITH REPLACE, CHECKSUM"
    if ($LASTEXITCODE -ne 0) { throw "Restore of $Database failed." }
}
Restore $DataDatabase $DataBackup
Restore $KeysDatabase $KeysBackup
$keys = "Server=$Server;Integrated Security=true;Encrypt=true;TrustServerCertificate=true;Database=$KeysDatabase"
& $Tool reapply-deletions $keys $DeletionList
if ($LASTEXITCODE -ne 0) { throw 'The deletion list could not be applied. Do not start VMS.' }
Write-Host 'Restored, and earlier deletions applied again. Start VMS: Start-ScheduledTask -TaskName VMS'
