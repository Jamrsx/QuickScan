# Runs the tests, then builds the installer dist\QuickScan-win-Setup.exe and the files the app updates itself with.
# -Delta also fetches the previous release, so installed copies only download what changed.
param([Parameter(Mandatory)][string]$Version, [switch]$Delta)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$env:DOTNET_ROLL_FORWARD = 'Major'

dotnet test tests/QuickScan.Tests -c Release
if ($LASTEXITCODE -ne 0) { throw 'Tests failed, so nothing was packaged.' }

# Leftovers would end up in the installer, or stop the same version from being built twice.
if (Test-Path build/app) { Remove-Item build/app -Recurse }
if (Test-Path dist) { Get-ChildItem dist -File | Where-Object Name -Match '^(QuickScan.*\.(exe|nupkg)|RELEASES|(releases|assets)\.win\.json)$' | Remove-Item }

dotnet publish src/QuickScan.App -c Release -r win-x64 --self-contained true -o build/app -p:Version=$Version -p:DebugType=none
if ($LASTEXITCODE -ne 0) { throw 'Building the app failed.' }

dotnet tool restore
if ($LASTEXITCODE -ne 0) { throw 'The installer tool could not be restored.' }
if ($Delta) {
    dotnet vpk download github --repoUrl https://github.com/Jamrsx/QuickScan --outputDir dist
    if ($LASTEXITCODE -ne 0) { Write-Warning 'No previous release was found. Installed copies will download the whole update.' }
}
dotnet vpk pack --packId QuickScan --packTitle QuickScan --packAuthors Jamrsx --packVersion $Version --packDir build/app `
    --mainExe QuickScan.exe --icon src/QuickScan.App/Assets/app.ico --runtime win-x64 --noPortable --outputDir dist
if ($LASTEXITCODE -ne 0) { throw 'Building the installer failed.' }

Get-ChildItem dist | Select-Object Name, @{ n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } }
