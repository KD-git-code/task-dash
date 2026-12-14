param(
    [string]$Version = "1.0.0",
    [switch]$SelfContained = $true,
    [switch]$SkipInstaller = $false
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$publishDir = Join-Path $root "publish\win-x64"
$uiProj = Join-Path $root "TaskDash.UI\TaskDash.UI.csproj"
$issPath = Join-Path $PSScriptRoot "TaskDash.iss"

Write-Host "Publishing TaskDash v$Version (win-x64, SelfContained=$SelfContained)..." -ForegroundColor Cyan
if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }

$scFlag = if ($SelfContained) { "true" } else { "false" }
dotnet publish $uiProj -c Release -r win-x64 --self-contained $scFlag `
    -p:Version=$Version `
    -p:PublishReadyToRun=true `
    -o $publishDir

if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed." }
Write-Host "Published to $publishDir" -ForegroundColor Green

if ($SkipInstaller) { return }

$iscc = Get-Command "ISCC.exe" -ErrorAction SilentlyContinue
if (-not $iscc) {
    $candidates = @(
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "${env:ProgramFiles}\Inno Setup 6\ISCC.exe",
        "${env:LOCALAPPDATA}\Programs\Inno Setup 6\ISCC.exe"
    )
    $isccPath = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
} else {
    $isccPath = $iscc.Source
}

if (-not $isccPath) {
    Write-Warning "Inno Setup 6 (ISCC.exe) not found. Install Inno Setup 6 to compile $issPath into dist\TaskDash-Setup-$Version.exe."
    return
}

Write-Host "Building installer with $isccPath..." -ForegroundColor Cyan
& $isccPath "/DMyAppVersion=$Version" $issPath
if ($LASTEXITCODE -ne 0) { throw "Inno Setup build failed." }
Write-Host "Installer created in $(Join-Path $root 'dist')" -ForegroundColor Green
