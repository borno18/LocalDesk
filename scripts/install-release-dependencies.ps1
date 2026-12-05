# Install the exact managed dependencies used to build the public Windows ZIP.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$manifest = Join-Path $root 'dependencies.json'
$dependencies = Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json
Add-Type -AssemblyName System.IO.Compression.FileSystem

foreach ($dependency in $dependencies) {
    $destination = Join-Path $root (Split-Path -Leaf $dependency.Asset)
    if ((Test-Path -LiteralPath $destination -PathType Leaf) -and
        (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash -eq $dependency.Sha256) {
        continue
    }

    $id = $dependency.Package
    $version = $dependency.Version
    Write-Host "Installing $id $version"
    $download = New-TemporaryFile
    $staging = New-TemporaryFile
    try {
        $base = 'https://api.nuget.org/v3-flatcontainer'
        Invoke-WebRequest -UseBasicParsing -Uri "$base/$id/$version/$id.$version.nupkg" -OutFile $download.FullName
        $archive = [IO.Compression.ZipFile]::OpenRead($download.FullName)
        try {
            $entry = $archive.GetEntry($dependency.Asset)
            if (!$entry) { throw "$id $version does not contain $($dependency.Asset)" }
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $staging.FullName, $true)
        } finally {
            $archive.Dispose()
        }

        if ((Get-FileHash -LiteralPath $staging.FullName -Algorithm SHA256).Hash -ne $dependency.Sha256) {
            throw "The downloaded assembly for $id $version did not match the release build."
        }
        Move-Item -LiteralPath $staging.FullName -Destination $destination -Force
    } finally {
        Remove-Item -LiteralPath $download.FullName, $staging.FullName -ErrorAction SilentlyContinue
    }
}

New-Item -ItemType File -Path (Join-Path $root '.dependencies-installed') -Force | Out-Null
Write-Host 'LocalDesk managed dependencies are ready.'
