# Installs the third-party Virtual Display Driver through its WinGet package.
# Windows may display its normal installer/UAC prompt. No signing or integrity settings are changed.
$ErrorActionPreference = 'Stop'
$wingetCommand = Get-Command winget -ErrorAction SilentlyContinue
$wingetPath = if ($wingetCommand) { $wingetCommand.Source } else { Join-Path $env:LOCALAPPDATA 'Microsoft/WindowsApps/winget.exe' }
if (-not (Test-Path -LiteralPath $wingetPath)) {
    throw 'WinGet is unavailable. Install Virtual Driver Control from https://github.com/VirtualDrivers/Virtual-Display-Driver/releases and use its Install button.'
}
& $wingetPath install --id VirtualDrivers.Virtual-Display-Driver --exact --source winget
if ($LASTEXITCODE -ne 0) { throw "Virtual Display Driver setup failed (exit $LASTEXITCODE). Use the official installer and review the Windows prompt." }
Write-Host 'Open Virtual Driver Control and enable ONE virtual monitor.'
Write-Host 'Keep your physical monitor as the main display. Choose a landscape resolution such as 1728x1200 if offered.'
Write-Host 'Reconnect LocalDesk on the iPad, then select Extend to iPad.'
Write-Host 'To uninstall later, use Windows Settings > Apps > Installed apps > Virtual Display Driver.'
