# Daily backup: both databases, and the deletion list outside them. Keeps the data 90 days and the keys 30 days,
# so that deleted people stay unreadable in old backups once the key backups have expired.
# Plan it daily in Task Scheduler as SYSTEM: powershell -File "C:\Program Files\VMS\backup.ps1"
param(
    [string]$Server = '.\SQLEXPRESS',
    [string]$DataDatabase = 'VMS',
    [string]$KeysDatabase = 'VMS_Keys',
    [string]$Folder = "$env:ProgramData\VMS\backups",
    [string]$DeletionFolder = "$env:ProgramData\VMS\deletions",
    [string]$Tool = "$env:ProgramFiles\VMS\tools\Vms.Database.exe",
    [int]$DataDays = 90,
    [int]$KeysDays = 30
)
$ErrorActionPreference = 'Stop'
foreach ($name in @($DataDatabase, $KeysDatabase)) {
    if ($name -notmatch '^[A-Za-z][A-Za-z0-9_]{1,60}$') { throw "The database name '$name' is not allowed." }
}
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
foreach ($sub in @('data', 'keys')) { New-Item -ItemType Directory -Force (Join-Path $Folder $sub) | Out-Null }
New-Item -ItemType Directory -Force $DeletionFolder | Out-Null

function Backup([string]$Database, [string]$File) {
    $query = "BACKUP DATABASE [$Database] TO DISK = N'$File' WITH INIT, CHECKSUM"
    sqlcmd -S $Server -E -C -b -Q $query
    if ($LASTEXITCODE -ne 0) { throw "Backup of $Database failed." }
    sqlcmd -S $Server -E -C -b -Q "RESTORE VERIFYONLY FROM DISK = N'$File' WITH CHECKSUM"
    if ($LASTEXITCODE -ne 0) { throw "The backup of $Database could not be verified." }
}
Backup $DataDatabase (Join-Path $Folder "data\$DataDatabase-$stamp.bak")
Backup $KeysDatabase (Join-Path $Folder "keys\$KeysDatabase-$stamp.bak")

# The deletion list lives outside the backups (see retention-and-deletion.md, section 4).
$keys = "Server=$Server;Integrated Security=true;Encrypt=true;TrustServerCertificate=true;Database=$KeysDatabase"
& $Tool export-deletions $keys (Join-Path $DeletionFolder 'deletions.csv')
if ($LASTEXITCODE -ne 0) { throw 'The deletion list could not be written.' }

Get-ChildItem (Join-Path $Folder 'data') -Filter '*.bak' | Where-Object { $_.LastWriteTime -lt (Get-Date).AddDays(-$DataDays) } | Remove-Item
Get-ChildItem (Join-Path $Folder 'keys') -Filter '*.bak' | Where-Object { $_.LastWriteTime -lt (Get-Date).AddDays(-$KeysDays) } | Remove-Item
Write-Host "Backup $stamp done."
