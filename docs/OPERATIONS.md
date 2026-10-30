# LocalDesk — Operations & Recovery Guide

## 1. Starting the Host

### Quick Launch
1. Ensure the Windows PC and iPad are connected to the same LAN / Wi-Fi network.
2. Run `scripts/setup-firewall.ps1` once as Administrator to allow inbound connections on port 5443.
3. Launch `LocalDesk.Host.exe` (or run `scripts/publish-release.ps1` and launch `release/LocalDesk-win-x64/Start-LocalDesk.cmd`).
4. LocalDesk will initialize:
   - System tray icon will appear in the Windows notification area.
   - The console will output your LAN IP (e.g. `<host-lan-ip>`) and a fresh 8-character pairing code (`XXXX-XXXX`).

---

## 2. Connecting from iPad

1. On your iPad, open Safari and navigate to:
   ```
   https://<HOST-LAN-IP>:5443
   ```
2. Accept the browser's local self-signed certificate notice (tap *Show Details* → *visit this website*).
3. Enter the 8-character pairing code displayed in the host console or copied from the host system tray icon.
4. Tap **Pair & Connect**.
5. The desktop will stream at low latency with hardware NVENC acceleration.
6. (Optional) In Safari, tap the **Share** button and select **Add to Home Screen** to install LocalDesk as a standalone, fullscreen PWA.

---

## 3. Launching on Windows Startup (Optional)

To start LocalDesk automatically when you log into Windows:
1. Press `Win + R`, type `shell:startup`, and press Enter.
2. Create a shortcut to `Start-LocalDesk.cmd` (or `LocalDesk.Host.exe`) in this Startup folder.
3. LocalDesk will start minimized to the system tray upon every user sign-in.

---

## 4. Troubleshooting & Edge Case Recovery

### Scenario A: Screen shows standby test pattern
- **Cause**: Windows is on the lock screen, display is in power-save mode, or an exclusive display duplicator is active.
- **Solution**: Unlock the Windows desktop or move the mouse. `CaptureService` automatically detects screen wake and seamlessly resumes live 60 FPS desktop capture without dropping the WebRTC session.

### Scenario B: Audio not playing on iPad
- **Cause**: iOS Safari requires a user gesture before unmuting audio.
- **Solution**: Tap the `🔊 Audio` button on the top toolbar of the LocalDesk client, or ensure the system tray icon on the host is not set to `Mute Audio Stream`.

### Scenario C: Connection refused or times out from iPad
- **Cause**: Windows Firewall blocking port 5443, or PC network is marked "Public".
- **Solution**:
  1. Ensure your PC's network profile is set to **Private** (`Settings > Network & internet > Properties > Private network`).
  2. Run `powershell -ExecutionPolicy Bypass -File scripts/setup-firewall.ps1` as Administrator.

### Scenario D: iPad device token lost or expired
- **Cause**: Browser cache cleared, or device was unshared.
- **Solution**: Right-click the LocalDesk system tray icon on Windows, click *Regenerate Pairing Code*, and enter the new code on the iPad.

