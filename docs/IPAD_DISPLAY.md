# iPad external display, fullscreen and touch

## Start the updated build

The running host was left alone while M7 was tested. A separate build is in
`release/LocalDesk-win-x64-ipad/`. When ready, exit the old host from its tray
menu and launch `release/LocalDesk-win-x64-ipad/Start-LocalDesk.cmd`.
The existing desktop shortcut still starts the original release until you run
`scripts/publish-release.ps1` with its default output folder. That command stops
running LocalDesk hosts, so finish your session first. Restarting may require
pairing again because approved credentials are currently held in memory.

## Enable an external Windows display (one-time PC setup)

1. Run `powershell -File scripts/setup-virtual-display.ps1` on the PC, or download
   Virtual Driver Control from the [official releases page](https://github.com/VirtualDrivers/Virtual-Display-Driver/releases).
2. Complete the normal installer/UAC prompts. Use a release accepted by Windows
   driver signing protections; do not enable test signing or disable integrity
   protections. If Windows refuses the package, report the installer error.
3. In Virtual Driver Control, enable **one** virtual monitor. Leave the physical
   monitor as the main display. Choose a supported iPad-like resolution such as
   1728x1200 if offered. Resolution is configured in Windows/the driver;
   stream-quality presets do not change the Windows monitor resolution.
4. Connect on the iPad and select **Extend to iPad**. LocalDesk asks Windows to
   extend its desktop and selects the virtual monitor. Arrange its position in
   Windows Settings > System > Display.
5. Drag a window from the main monitor onto the iPad. Choose **Native touch**.
   Use **View main screen** to return to viewing the primary display.

This integration reuses an installed Virtual Display Driver/IddSample-family
monitor. It does not install a driver from the iPad or modify an existing third-party display
installation. Missing/disabled drivers produce an instructional error.

Windows' previous saved display topology is restored when the owning session
ends, is revoked, or returns to View main screen, and on orderly host disposal.
If Windows was already extended, that prior extended topology remains; an
already-enabled virtual monitor is not unplugged. Custom layouts/modes use
Windows' saved topology database. Following a crash/power loss, use Windows
Display Settings or Virtual Driver Control to restore/disable the monitor.

## Fullscreen on iPad

1. Open LocalDesk in Safari with the configured local HTTPS certificate/CA trusted.
2. Tap **Share > Add to Home Screen**. Keep **Open as Web App** enabled if shown.
3. Launch from the Home Screen icon. Pair again if its separate storage asks for
   a code. Keep the app in a full-size iPad window rather than Split View.
4. Tap **Fullscreen** when available. **Hide controls** removes app bars;
   **Controls** brings them back. Fullscreen targets the entire interactive
   surface, rather than invoking a video-only player.
5. If Safari refuses fullscreen, the setup guide appears. Home Screen launch is
   the alternative. iPadOS retains control of system gestures and system UI.

The manifest supports fullscreen with standalone fallback, PNG Home Screen
icons, safe-area padding and a dynamic viewport for the software keyboard.
LocalDesk requires the live LAN host; it does not cache a desktop offline.

## Touch and keyboard

- **Native touch** sends up to ten simultaneous contacts through Windows'
  `InitializeTouchInjection`/`InjectTouchInput`. Tap, drag, press-and-hold,
  scrolling and pinch/zoom are interpreted by the target Windows app. Gesture
  support varies by app. Pencil currently acts as a finger, without pen
  pressure, tilt, or palm rejection guarantees.
- **Keyboard** opens the iPad software keyboard and sends Unicode text,
  composition, Enter and Backspace. The key bar supplies shortcuts/navigation;
  physical keyboards remain supported. Windows does not automatically open
  the iPad keyboard; tap Keyboard when typing is needed.
- **Touch as mouse** and **Trackpad** retain mouse-oriented compatibility modes.
- Coordinates exclude letterboxing and include the selected monitor's desktop
  origin, including negative offsets. The stream retains the source aspect
  ratio within the quality preset's maximum dimensions.
- Fingers are cancelled on pointer cancellation, loss of capture, mode/display
  change, page hiding, disconnect and revocation. A watchdog also cancels
  contacts after two seconds without client heartbeats. Errors are visible;
  native touch does not silently become mouse input.
- Secure desktops, UAC prompts and higher-integrity windows remain protected.
  The iPad is not enumerated as a physical USB HID touchscreen. iPadOS system
  gestures remain local to iPadOS.

## Verification status and exact device acceptance test

**UNVERIFIED on a real iPad and supported virtual display driver.** Contact and
protocol tests and desktop-browser fixtures do not prove driver capture,
Windows gesture behavior, or Safari fullscreen behavior.

1. Keep a recovery keyboard/mouse available on the PC. Install/enable the driver
   as above. Confirm Windows shows two independent displays and the physical
   monitor remains primary.
2. Choose Extend to iPad. Move an identifiable window onto it and confirm live
   updates. Confirm the main monitor remains independently usable.
3. Place the virtual display to the right, left (negative X), then above
   (negative Y). At each position, tap four corners and drag a window by its
   title bar. Repeat with mixed DPI scaling (100%/150%). Touches must not land
   on the main monitor.
4. In a touch-aware Windows browser, test tap, press-and-hold context menu,
   finger scrolling, pinch/zoom, and dragging. Lift one finger while another
   remains down. Confirm no duplicate mouse clicks.
5. While dragging/holding, open iPad Control Center, switch apps, rotate, change
   input/display mode, and disconnect Wi-Fi. Confirm Windows releases every
   contact/button/key and normal local input remains available.
6. Use Keyboard in Notepad: Latin and non-Latin text, Enter, Backspace, and IME
   composition. Each character should appear once.
7. Launch from Home Screen. Test both orientations, Fullscreen, Hide
   controls/Controls, software keyboard open/close, and physical keyboard.
   Browser address/tab bars should be absent. Page scrolling must not steal
   touches from the remote surface.
8. Return to View main screen, disconnect, then test device revocation from
   the PC. Confirm the previous Windows topology is restored and input stops.
   Reconnect/re-extend. A prior Extend topology should remain Extend.
9. Test sleep/wake, lock/unlock, resolution change and a 30-minute session.
   Record driver/OS versions, capture backend (DXGI or logged GDI compatibility
   capture), achieved FPS, latency and failures.

Indirect outputs that cannot be duplicated through DXGI use logged GDI
compatibility capture. Its CPU use/FPS/latency are **UNVERIFIED**; no 60 FPS claim
has been made for virtual monitors.

References: [Microsoft indirect displays](https://learn.microsoft.com/en-us/windows-hardware/drivers/display/indirect-display-driver-model-overview),
[Microsoft touch injection](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-injecttouchinput),
and [WebKit Home Screen web apps](https://webkit.org/blog/13878/).
