# Builds and tests everything locally. Stops at the first failure.
$ErrorActionPreference = 'Stop'
# npm ci replaces the web packages, which breaks a running 'npm start'.
if (Get-NetTCPConnection -State Listen -LocalPort 4200 -ErrorAction SilentlyContinue) {
    throw 'Stop the Angular app on port 4200 first (Ctrl+C in its window), then run this again.'
}
Set-Location $PSScriptRoot
function Step([string]$Name, [scriptblock]$Run) {
    Write-Host "== $Name"
    & $Run
    if ($LASTEXITCODE -ne 0) { throw "$Name failed" }
}
Step 'Restore .NET' { dotnet restore Vms.slnx --locked-mode }
Step 'Build .NET' { dotnet build Vms.slnx --no-restore -c Release }
Step 'Test .NET' { dotnet test --solution Vms.slnx --no-build -c Release }
Set-Location "$PSScriptRoot/web"
Step 'Install web packages' { npm ci }
Step 'Contrast check' { npm run check:contrast }
Step 'Build web' { npm run build }
Step 'Test web' { npm test -- --watch=false }
Set-Location "$PSScriptRoot/tests/e2e"
Step 'Install end-to-end packages' { npm ci }
Step 'End-to-end and accessibility' { npm test }
Write-Host 'All checks passed'
