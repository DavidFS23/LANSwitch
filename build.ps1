param(
    [switch]$FrameworkDependent,
    [switch]$RegenerateIcons
)

$ErrorActionPreference = 'Stop'

$root = $PSScriptRoot
$propsPath = Join-Path $root 'Directory.Build.props'
[xml]$props = Get-Content $propsPath
$version = $props.Project.PropertyGroup.Version
if ([string]::IsNullOrWhiteSpace($version)) {
    throw "No se pudo leer la versión desde Directory.Build.props."
}

Write-Host "==> Building LANSwitch v$version" -ForegroundColor Cyan

if ($RegenerateIcons -or -not (Test-Path (Join-Path $root 'src\LANSwitch\Assets\app.ico')) -or -not (Test-Path (Join-Path $root 'installer\assets\wizard-banner-100.png'))) {
    Write-Host "==> Generating multi-resolution icons" -ForegroundColor Cyan
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'scripts\generate-icons.ps1')
    if ($LASTEXITCODE -ne 0) { throw "Error al generar los iconos." }
}

$publishDir = Join-Path $root 'publish\win-x64'
$distDir = Join-Path $root 'dist'
if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
New-Item -ItemType Directory -Path $distDir -Force | Out-Null

# Self-contained by default so no external .NET runtime download is ever required.
$selfContained = -not $FrameworkDependent
$scArg = if ($selfContained) { 'true' } else { 'false' }
$csproj = Join-Path $root 'src\LANSwitch\LANSwitch.csproj'

Write-Host "==> Publishing (SelfContained=$scArg)" -ForegroundColor Cyan
dotnet publish $csproj `
    -c Release `
    -r win-x64 `
    --self-contained $scArg `
    -p:PublishSingleFile=false `
    -p:DebugSymbols=false `
    -o $publishDir
if ($LASTEXITCODE -ne 0) { throw "Error en dotnet publish." }

# Locate Inno Setup 6 compiler
$isccCandidates = @(
    (Get-Command iscc.exe -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source -ErrorAction SilentlyContinue),
    (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
    'C:\Program Files (x86)\Inno Setup 6\ISCC.exe',
    'C:\Program Files\Inno Setup 6\ISCC.exe'
) | Where-Object { $_ -and (Test-Path $_) }

$iscc = $isccCandidates | Select-Object -First 1
if (-not $iscc) {
    throw "No se encontró Inno Setup 6 (ISCC.exe)."
}

Write-Host "==> Compiling installer with Inno Setup: $iscc" -ForegroundColor Cyan
$issPath = Join-Path $root 'installer\LANSwitch.iss'
$issSelfContained = if ($selfContained) { '1' } else { '0' }
& $iscc "/DAppVersion=$version" "/DPublishDir=$publishDir" "/DOutputDir=$distDir" "/DIsSelfContained=$issSelfContained" $issPath
if ($LASTEXITCODE -ne 0) { throw "Error al compilar el instalador con Inno Setup." }

# Clean staging folder so only dist/ holds the generated installer
Remove-Item (Join-Path $root 'publish') -Recurse -Force -ErrorAction SilentlyContinue

$setupExe = Join-Path $distDir "LANSwitch-Setup-$version.exe"
$info = Get-Item $setupExe
Write-Host ("==> Done! Installer: {0} ({1:N2} MB)" -f $info.FullName, ($info.Length / 1MB)) -ForegroundColor Green
