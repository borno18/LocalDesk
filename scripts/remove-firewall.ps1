# ==============================================================================
# LocalDesk — Remove Inbound Firewall Rules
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
    Write-Warning "Administrator rights required to remove Windows Defender Firewall rules."
    Write-Host "Please re-run this script in an elevated PowerShell session (Run as Administrator)."
    exit 1
}

Write-Host "Removing LocalDesk Windows Defender Firewall rules..." -ForegroundColor Cyan

netsh advfirewall firewall delete rule name="LocalDesk Server (TCP-In)" 2>$null | Out-Null
netsh advfirewall firewall delete rule name="LocalDesk Media (UDP-In)" 2>$null | Out-Null

Write-Host "✅ LocalDesk firewall rules removed." -ForegroundColor Green

