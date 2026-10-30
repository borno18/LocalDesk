# ==============================================================================
# LocalDesk — Inbound Firewall Rule Setup
# Requires Administrator privileges.
# ==============================================================================

param(
    [int]$Port = 5443
)

$ErrorActionPreference = "Stop"

function Test-Admin {
    $currentPrincipal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
    return $currentPrincipal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

if (-not (Test-Admin)) {
    Write-Warning "Administrator rights required to configure Windows Defender Firewall."
    Write-Host "Please re-run this script in an elevated PowerShell session (Run as Administrator)."
    exit 1
}

Write-Host "Configuring Windows Defender Firewall for LocalDesk on port $Port..." -ForegroundColor Cyan

# 1. Allow TCP 5443 (Local HTTPS & WebSocket signaling)
netsh advfirewall firewall delete rule name="LocalDesk Server (TCP-In)" protocol=TCP localport=$Port 2>$null | Out-Null
netsh advfirewall firewall add rule name="LocalDesk Server (TCP-In)" dir=in action=allow protocol=TCP localport=$Port profile=private,domain description="LocalDesk HTTPS and WebSocket signaling for LAN remote desktop" | Out-Null

# 2. Allow UDP 5443 (WebRTC ICE & media streaming)
netsh advfirewall firewall delete rule name="LocalDesk Media (UDP-In)" protocol=UDP localport=$Port 2>$null | Out-Null
netsh advfirewall firewall add rule name="LocalDesk Media (UDP-In)" dir=in action=allow protocol=UDP localport=$Port profile=private,domain description="LocalDesk WebRTC media streaming for LAN remote desktop" | Out-Null

Write-Host "✅ Firewall rules created successfully:" -ForegroundColor Green
Write-Host "   - TCP Port $Port (Inbound, Private/Domain profiles)"
Write-Host "   - UDP Port $Port (Inbound, Private/Domain profiles)"
Write-Host "Local iPad devices on your home LAN can now connect to https://<LAN-IP>:$Port"

