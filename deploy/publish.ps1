# Makes the release package in artifacts\: the API with the built web app, the database tool and the scripts.
# Development settings and keys are never copied.
param([string]$Version = (Get-Date -Format 'yyyy.MM.dd-HHmm'))
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root "artifacts\VMS-$Version"
function Step([string]$Name, [scriptblock]$Run) {
    Write-Host "== $Name"
    & $Run
    if ($LASTEXITCODE -ne 0) { throw "$Name failed" }
}
if (Test-Path $out) { throw "$out exists already. Choose another version." }
Set-Location (Join-Path $root 'web')
Step 'Build the web app' { npm run build }
Set-Location $root
Step 'Publish the API' { dotnet publish src/Vms.Api -c Release -o "$out\app" --nologo }
Step 'Publish the database tool' { dotnet publish tools/Vms.Database -c Release -o "$out\tools" --nologo }
Copy-Item -Recurse (Join-Path $root 'web\dist\web\browser') "$out\app\wwwroot"
Remove-Item "$out\app\appsettings.Development.json" -ErrorAction SilentlyContinue
Get-ChildItem $out -Recurse -Include '*.pdb' | Remove-Item
Copy-Item (Join-Path $PSScriptRoot 'install.ps1'), (Join-Path $PSScriptRoot 'backup.ps1'), (Join-Path $PSScriptRoot 'restore.ps1') $out
Copy-Item (Join-Path $root 'docs\05-release\deployment-guide.md'), (Join-Path $root 'docs\05-release\operations-runbook.md') $out
Set-Content -Path "$out\VERSION.txt" -Value $Version -Encoding utf8
Compress-Archive -Path "$out\*" -DestinationPath "$out.zip"
Write-Host "Release package: $out.zip"
