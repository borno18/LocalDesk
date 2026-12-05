# LocalDesk — Known Issues

## Open Issues

### DISPLAY-001: External-display device acceptance pending
- **Status**: UNVERIFIED. The supported Virtual Display Driver still needs
  physical-device acceptance.
- **Required**: install/enable one supported virtual monitor on Windows, then
  perform docs/IPAD_DISPLAY.md's real iPad tests. Driver installer/UAC/signing
  behavior, capture compatibility, native gestures and mixed-DPI accuracy need
  device evidence. Never disable signing/integrity protections to work around setup.
- **Performance**: GDI compatibility capture allocates/scales CPU bitmaps;
  virtual-display FPS/CPU/latency and 30-minute stability are UNVERIFIED.
- **Recovery**: orderly disconnect restores Windows' saved topology; a prior
  extended topology remains extended. Crash/power-loss recovery is manual.

### IPAD-001: Fullscreen and software keyboard need real Safari verification
- **Status**: UNVERIFIED. Browser fixtures checked orientation layouts,
  controls, keyboard focus and immersive/fullscreen requests. They do not prove
  real iPad fullscreen, Home Screen behavior or IME. Use Add to Home Screen and
  keep Open as Web App enabled when offered. System gestures remain local.
- Pencil is mapped to a finger; pressure/tilt and physical HID enumeration are
  outside this implementation. Windows protected/elevated UI remains protected.

### CLIPBOARD-001: Existing native clipboard calls can encounter transient contention
- One full-suite run observed an empty clipboard protocol reply immediately
  after a successful read. The targeted rerun and final full suite passed.
  OpenClipboard currently has no bounded contention retry. This existing
  clipboard implementation was not rewritten as part of M7.


### CERT-001: Developer Certificate Untrusted on Client Devices
- **Severity**: Medium
- **Impact**: iPad Safari displays a certificate warning when accessing `https://<lan-ip>:5443` until the certificate/CA is trusted.
- **Remediation**: Use `mkcert` or generate a dedicated root CA profile for iPadOS installation (planned for M3/M6).

## Resolved Issues

### DISPLAY-002 / INPUT-001: Cross-adapter selection, desktop origins and letterboxing
- M7 identifies Windows monitors by device name, locates their DXGI adapter/output,
  includes negative desktop offsets, and maps touch within the rendered video.
  Contact/projection logic is covered by automated tests; real-device coverage
  remains under DISPLAY-001.

### PAIR-001: First pairing did not handle the SDP answer
- Pairing and reconnect now share one signaling message handler; the first-pair
  connected flow was exercised with the browser's mock host.

### SECURITY-001: Unauthenticated settings and LAN pairing-code disclosure
- Settings require an existing bearer token; topology changes also require a
  live authorized session. Pairing-code retrieval is loopback-only and rejects
  Origin-bearing browser requests. API smoke checks cover rejection paths.


### ENV-001: FFmpeg Not in PATH
- **Resolved**: Installed `BtbN.FFmpeg.GPL.Shared.8.0` via winget and added automatic discovery of `avcodec-62.dll` in `WebRtcManager.EnsureFFmpeg()`.

### BUILD-001: Target Framework Mismatch
- **Resolved**: Aligned `LocalDesk.Host.Tests` with `net10.0-windows` matching `LocalDesk.Host`.

### WEBRTC-001: SIPSorcery API Incompatibilities
- **Resolved**: Fixed `RTCIceCandidateInit`, static payload type IDs, and obsolete event hooks.

### Documentation check — 2026-12-06

The README distinguishes the browser fixture and encoder benchmark from physical
iPad acceptance. DISPLAY-001 and IPAD-001 remain open. Follow the
[physical-device checklist](IPAD_DISPLAY.md#verification-status-and-exact-device-acceptance-test)
to verify them.

### v1.0.0 setup requirements

The Windows download is an unsigned ZIP. First-time setup requires internet
access for NuGet and WinGet dependencies and a certificate trusted by the iPad.
The optional virtual display still needs physical-device acceptance.
