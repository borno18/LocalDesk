# LocalDesk — Progress

## Current Milestone: M2 — Remote Input (COMPLETE)

### Completed
- [x] WebRTC DataChannel transport implemented on host (`WebRtcManager.cs`) and client (`App.tsx`)
- [x] Structured input protocol implemented (`InputProtocol.cs`) with coordinate clamping and payload validation
- [x] Win32 `SendInput` and `SetCursorPos` input injection implemented (`InputService.cs`)
- [x] Normalized coordinate mapping [0.0, 1.0] to display pixels (`CoordinateMapper.cs`)
- [x] Touch interactions for iPad: tap to click, drag to drag, long-press to right click, two-finger scroll
- [x] Direct Touch mode and Virtual Trackpad mode switchable in client UI
- [x] On-screen modifier key toolbar (Esc, Tab, Win, Enter, Del, Ctrl+C/V/Z/A)
- [x] All 6 unit and integration tests passing (`dotnet test`)
- [x] Frontend build passing with zero errors (`npm run build`)

### Next Milestone: M3 — Daily-Use Client
- [ ] Implement pairing flow with cryptographically random short-lived pairing codes
- [ ] Session authentication and token management (`PairingService.cs`, `SessionManager.cs`)
- [ ] PWA manifest and service worker for full-screen iPad installation
- [ ] Disconnect and auto-reconnect handling
- [ ] Host system tray indicator and session approval/revocation UI
