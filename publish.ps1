# Runs the tests, then builds dist\QuickScan.exe. The result needs no .NET on the PC that runs it.
param([string]$Version = '1.0.0')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

dotnet test tests/QuickScan.Tests -c Release
if ($LASTEXITCODE -ne 0) { throw 'Tests failed, so nothing was packaged.' }

dotnet publish src/QuickScan.App -c Release -r win-x64 --self-contained true -o dist `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:Version=$Version -p:EnableCompressionInSingleFile=true -p:DebugType=none
if ($LASTEXITCODE -ne 0) { throw 'Packaging failed.' }

Get-Item dist/QuickScan.exe | Select-Object FullName, @{ n = 'MB'; e = { [math]::Round($_.Length / 1MB) } }
