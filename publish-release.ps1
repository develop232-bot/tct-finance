param(
    [string]$Version = "1.0.0"
)

$ErrorActionPreference = "Stop"
$projDir = $PSScriptRoot
$publishDir = Join-Path $projDir "publish"
$releaseDir = "C:\Users\DELL\source\repos\Releases\TctFinance"

if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $releaseDir | Out-Null

dotnet publish "$projDir\TctFinance.csproj" -c Release -r win-x64 --no-self-contained -o $publishDir -p:Version=$Version
vpk pack --packId TctFinance --packVersion $Version --packDir $publishDir --mainExe TctFinance.exe --icon "$projDir\app.ico" --packTitle "TCT Finance" --outputDir $releaseDir

Write-Host "Velopack release v$Version packed at: $releaseDir"
