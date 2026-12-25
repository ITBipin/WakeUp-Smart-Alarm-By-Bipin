param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [switch]$SelfContained = $true
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root "src\WakeUp.App\WakeUp.App.csproj"
$outDir = Join-Path $root "publish\$Runtime"

Write-Host "Publishing WakeUp – Smart Alarm By Bipin ($Configuration, $Runtime, SelfContained=$SelfContained)..." -ForegroundColor Cyan

if (Test-Path $outDir) {
    Remove-Item -Recurse -Force $outDir
}

$scFlag = if ($SelfContained) { "true" } else { "false" }

dotnet publish $project `
    -c $Configuration `
    -r $Runtime `
    --self-contained $scFlag `
    -p:PublishReadyToRun=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -o $outDir

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE"
}

Write-Host "Published to: $outDir" -ForegroundColor Green

$isccPaths = @(
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 6\ISCC.exe"
)
$iscc = $isccPaths | Where-Object { Test-Path $_ } | Select-Object -First 1

if ($iscc) {
    Write-Host "Compiling installer with Inno Setup..." -ForegroundColor Cyan
    & $iscc (Join-Path $root "installer\WakeUpInstaller.iss")
    Write-Host "Installer created in installer\output\" -ForegroundColor Green
} else {
    Write-Host "Inno Setup 6 not found. Install it from https://jrsoftware.org/isdl.php and run:" -ForegroundColor Yellow
    Write-Host "  ISCC.exe installer\WakeUpInstaller.iss" -ForegroundColor Yellow
}
