# Creates a 1-click shortcut on the current user's Windows Desktop
$WshShell = New-Object -ComObject WScript.Shell
$DesktopPath = [Environment]::GetFolderPath("Desktop")
$ShortcutPath = Join-Path $DesktopPath "LocalDesk.lnk"
$TargetFile = Join-Path $PSScriptRoot "..\Start-LocalDesk.cmd"

$Shortcut = $WshShell.CreateShortcut($ShortcutPath)
$Shortcut.TargetPath = [System.IO.Path]::GetFullPath($TargetFile)
$Shortcut.WorkingDirectory = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot ".."))
$Shortcut.Description = "Launch LocalDesk Remote Desktop Host"
$Shortcut.IconLocation = "$env:SystemRoot\System32\shell32.dll,15" # Display / screen icon
$Shortcut.Save()

Write-Host "✅ Desktop shortcut created: $ShortcutPath" -ForegroundColor Green

