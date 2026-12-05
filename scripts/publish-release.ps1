# ==============================================================================
# LocalDesk — Automated Release Packager
# Builds web assets, compiles .NET host (win-x64), and bundles runtime dependencies.
# ==============================================================================

param(
    [string]$OutputDir = "$PSScriptRoot/../release/LocalDesk-win-x64",
    [switch]$KeepRunningHost,
    [switch]$PublicRelease
)

$ErrorActionPreference = "Stop"

# Ensure .NET on PATH
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    if (Test-Path "C:\Program Files\dotnet\dotnet.exe") {
        $env:Path = "C:\Program Files\dotnet;$env:Path"
    } else {
        Write-Error ".NET SDK not found. Please install .NET 10 SDK."
    }
}

$root = Resolve-Path "$PSScriptRoot/.."
Set-Location $root

Write-Host "═══════════════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host "         LocalDesk Release Packaging Pipeline          " -ForegroundColor Cyan
Write-Host "═══════════════════════════════════════════════════════" -ForegroundColor Cyan

# 1. Build Frontend
Write-Host "`n[1/4] Building web client (React + Vite PWA)..." -ForegroundColor Yellow
npm.cmd --prefix web run build
if ($LASTEXITCODE -ne 0) {
    Write-Error "Frontend build failed."
}

# Resolve and validate before touching any release directory.
$absOutputDir = [System.IO.Path]::GetFullPath($OutputDir)
$releaseRoot = [System.IO.Path]::GetFullPath((Join-Path $root 'release')) + [System.IO.Path]::DirectorySeparatorChar
if (-not $absOutputDir.StartsWith($releaseRoot, [System.StringComparison]::OrdinalIgnoreCase)) {
    throw 'OutputDir must name a child directory inside this repository/release folder.'
}
$runningHosts = @(Get-Process -Name 'LocalDesk.Host' -ErrorAction SilentlyContinue)
if ($KeepRunningHost) {
    foreach ($runningHost in $runningHosts) {
        if ($runningHost.Path -and [System.IO.Path]::GetDirectoryName($runningHost.Path).Equals($absOutputDir, [System.StringComparison]::OrdinalIgnoreCase)) {
            throw 'The output folder is running. Choose a different OutputDir with -KeepRunningHost.'
        }
    }
} else {
    $runningHosts | Stop-Process -Force
    Start-Sleep -Milliseconds 500
}

# 2. Publish .NET Host
Write-Host "Publishing Windows host (.NET 10 win-x64)..." -ForegroundColor Yellow
if (Test-Path -LiteralPath $absOutputDir) {
    Remove-Item -LiteralPath $absOutputDir -Recurse -Force
}

$publishOptions = @()
if ($PublicRelease) {
    $publishOptions = @('-p:DebugType=None', '-p:DebugSymbols=false', '-p:ContinuousIntegrationBuild=true', "-p:PathMap=$root=/_/")
}
dotnet publish host/LocalDesk.Host/LocalDesk.Host.csproj `
    -c Release `
    -r win-x64 `
    --self-contained $PublicRelease.IsPresent.ToString().ToLowerInvariant() `
    @publishOptions `
    -o $absOutputDir

if ($LASTEXITCODE -ne 0) {
    Write-Error "Host publish failed."
}

# 3. Bundle Web Distribution
Write-Host "`n[3/4] Bundling web client distribution into release..." -ForegroundColor Yellow
$releaseWebDist = Join-Path $absOutputDir "web/dist"
New-Item -ItemType Directory -Path $releaseWebDist -Force | Out-Null
Copy-Item -Path "web/dist/*" -Destination $releaseWebDist -Recurse -Force

# 4. Copy FFmpeg Shared Libraries (if available in winget packages)
Write-Host "`n[4/4] Bundling FFmpeg 8.x codecs..." -ForegroundColor Yellow
$wingetDir = "$env:LOCALAPPDATA\Microsoft\WinGet\Packages"
if (!$PublicRelease -and (Test-Path $wingetDir)) {
    $ffmpegDlls = Get-ChildItem -Path $wingetDir -Filter "avcodec-62.dll" -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($ffmpegDlls) {
        $ffmpegBin = $ffmpegDlls.DirectoryName
        Write-Host "Found FFmpeg DLLs at: $ffmpegBin"
        Copy-Item -Path "$ffmpegBin/*.dll" -Destination $absOutputDir -Force
        Write-Host "Copied FFmpeg DLLs to release package."
    }
}

# Bundle the optional driver setup script and iPad instructions.
$releaseScripts = Join-Path $absOutputDir 'scripts'
$releaseDocs = Join-Path $absOutputDir 'docs'
New-Item -ItemType Directory -Path $releaseScripts, $releaseDocs -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $root 'scripts/setup-virtual-display.ps1') -Destination $releaseScripts -Force
Copy-Item -LiteralPath (Join-Path $root 'docs/IPAD_DISPLAY.md') -Destination $releaseDocs -Force

if ($PublicRelease) {
    $projectAssets = Get-Content -LiteralPath 'host/LocalDesk.Host/obj/project.assets.json' -Raw | ConvertFrom-Json
    $runtimeTarget = $projectAssets.targets.'net10.0-windows/win-x64'
    $dependencies = @(
        foreach ($package in $runtimeTarget.PSObject.Properties) {
            if (!$package.Value.runtime) { continue }
            $id, $version = $package.Name.ToLowerInvariant().Split('/')
            foreach ($asset in $package.Value.runtime.PSObject.Properties.Name) {
                if ($asset.EndsWith('/_._')) { continue }
                $file = Join-Path $absOutputDir (Split-Path -Leaf $asset)
                if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Missing published dependency $asset" }
                @{
                    Package = $id
                    Version = $version
                    Asset = $asset
                    Sha256 = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
                }
                Remove-Item -LiteralPath $file
            }
        }
    )
    ConvertTo-Json -InputObject $dependencies | Set-Content -LiteralPath (Join-Path $absOutputDir 'dependencies.json') -Encoding ascii

    Copy-Item -LiteralPath 'scripts/install-release-dependencies.ps1', 'scripts/setup-firewall.ps1' -Destination $releaseScripts
    Copy-Item -LiteralPath 'docs/DOWNLOAD.md' -Destination $absOutputDir
    $notices = New-Item -ItemType Directory -Path (Join-Path $absOutputDir 'notices')
    foreach ($library in 'react', 'react-dom', 'scheduler', 'lucide-react') {
        Copy-Item -LiteralPath "web/node_modules/$library/LICENSE" -Destination (Join-Path $notices "$library.txt")
    }
    $runtimeConfig = Get-Content -LiteralPath (Join-Path $absOutputDir 'LocalDesk.Host.runtimeconfig.json') -Raw | ConvertFrom-Json
    foreach ($framework in $runtimeConfig.runtimeOptions.includedFrameworks) {
        $relativePath = "$($framework.name.ToLowerInvariant()).runtime.win-x64/$($framework.version)"
        $frameworkFolder = $projectAssets.packageFolders.PSObject.Properties.Name |
            ForEach-Object { Join-Path $_ $relativePath } |
            Where-Object { Test-Path -LiteralPath $_ -PathType Container } |
            Select-Object -First 1
        if (!$frameworkFolder) { throw "Missing runtime notices for $($framework.name)" }
        Get-ChildItem -LiteralPath $frameworkFolder -File |
            Where-Object { $_.Name -match '^(LICENSE|THIRD-PARTY-NOTICES)(\.TXT)?$' } |
            ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $notices "$($framework.name)-$($_.Name)") }
    }
    Get-ChildItem -LiteralPath $absOutputDir -Filter '*.pdb' -File -Recurse | Remove-Item
}

# Create convenient launcher script
$launcherScript = @"
@echo off
title LocalDesk Host
cd /d "%~dp0"
echo Starting LocalDesk Host...
if exist dependencies.json if not exist .dependencies-installed (
    echo Run scripts\install-release-dependencies.ps1 first. See DOWNLOAD.md.
    pause
    exit /b 1
)
LocalDesk.Host.exe
pause
"@
Set-Content -Path (Join-Path $absOutputDir "Start-LocalDesk.cmd") -Value $launcherScript

Write-Host "`n═══════════════════════════════════════════════════════" -ForegroundColor Green
Write-Host "✅ Release build successfully packaged:" -ForegroundColor Green
Write-Host "   Directory: $absOutputDir"
Write-Host "   Launcher:  Start-LocalDesk.cmd"
Write-Host "═══════════════════════════════════════════════════════" -ForegroundColor Green

