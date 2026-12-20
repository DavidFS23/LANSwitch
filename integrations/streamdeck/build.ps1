param(
    [switch]$RegenerateIcons,
    [switch]$SkipInstall
)

$ErrorActionPreference = 'Stop'

$pluginRoot = $PSScriptRoot
$repoRoot = Resolve-Path (Join-Path $pluginRoot '..\..')
$distDir = Join-Path $repoRoot 'dist'
$manifestPath = Join-Path $pluginRoot 'io.github.davidfs23.lanswitch.sdPlugin\manifest.json'
$pkgPath = Join-Path $pluginRoot 'package.json'

$pkg = Get-Content $pkgPath -Raw | ConvertFrom-Json
$manifest = Get-Content $manifestPath -Raw | ConvertFrom-Json

# Keep manifest version aligned with package.json (independent from Directory.Build.props).
# Stream Deck manifests require 4-part versions: {major}.{minor}.{patch}.{build}.
$pluginVersion = $pkg.version
if ([string]::IsNullOrWhiteSpace($pluginVersion)) {
    throw "Could not read version from integrations/streamdeck/package.json."
}
$manifestVersion = if ($pluginVersion -match '^\d+\.\d+\.\d+$') { "$pluginVersion.0" } else { $pluginVersion }

$npm = Get-Command npm.cmd -ErrorAction SilentlyContinue
if (-not $npm) {
    throw "npm.cmd not found. Install Node.js 20+ (24+ recommended) to build the Stream Deck plugin."
}

Push-Location $pluginRoot
try {
    Write-Host "==> Building LANSwitch Stream Deck Plugin v$pluginVersion" -ForegroundColor Cyan

    if (-not $SkipInstall -and -not (Test-Path (Join-Path $pluginRoot 'node_modules'))) {
        Write-Host "==> Installing npm dependencies" -ForegroundColor Cyan
        & $npm.Source ci
        if ($LASTEXITCODE -ne 0) {
            & $npm.Source install
            if ($LASTEXITCODE -ne 0) { throw "npm install failed." }
        }
    }

    $pluginIconPath = Join-Path $pluginRoot 'io.github.davidfs23.lanswitch.sdPlugin\imgs\plugin.png'
    if ($RegenerateIcons -or -not (Test-Path $pluginIconPath)) {
        Write-Host "==> Generating Stream Deck Y-switch icons" -ForegroundColor Cyan
        & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $pluginRoot 'scripts\generate-icons.ps1')
        if ($LASTEXITCODE -ne 0) { throw "Icon generation failed." }
    }

    if ($manifest.Version -ne $manifestVersion) {
        Write-Host "==> Warning: manifest.json Version ($($manifest.Version)) differs from expected ($manifestVersion). Passing --version to pack." -ForegroundColor Yellow
    }

    Write-Host "==> Type-checking TypeScript" -ForegroundColor Cyan
    & $npm.Source run typecheck
    if ($LASTEXITCODE -ne 0) { throw "TypeScript type-check failed." }

    Write-Host "==> Bundling plugin with Rollup" -ForegroundColor Cyan
    & $npm.Source run build
    if ($LASTEXITCODE -ne 0) { throw "Rollup build failed." }

    Write-Host "==> Validating .sdPlugin package" -ForegroundColor Cyan
    & $npm.Source run validate
    if ($LASTEXITCODE -ne 0) { throw "Stream Deck validation failed." }

    New-Item -ItemType Directory -Path $distDir -Force | Out-Null

    Write-Host "==> Packing .streamDeckPlugin into dist/" -ForegroundColor Cyan
    $cliBin = Join-Path $pluginRoot 'node_modules\.bin\streamdeck.cmd'
    & $cliBin pack 'io.github.davidfs23.lanswitch.sdPlugin' --output $distDir --version $manifestVersion --force
    if ($LASTEXITCODE -ne 0) { throw "Stream Deck packaging failed." }

    $packed = Get-Item (Join-Path $distDir 'io.github.davidfs23.lanswitch.streamDeckPlugin')
    $versionedName = "LANSwitch-StreamDeck-$pluginVersion.streamDeckPlugin"
    $versionedPath = Join-Path $distDir $versionedName
    Move-Item -Path $packed.FullName -Destination $versionedPath -Force

    $info = Get-Item $versionedPath
    Write-Host ("==> Done! Package: {0} ({1:N2} KB)" -f $info.FullName, ($info.Length / 1KB)) -ForegroundColor Green
}
finally {
    Pop-Location
}
