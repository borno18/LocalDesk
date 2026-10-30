# LocalDesk — Test Report

## Test Runs

### Run 2026-10-31 (M2 Remote Input & WebRTC DataChannel Verification)
- **Host Tests**: 6 passed, 0 failed (`LocalDesk.Host.Tests`)
  - `TestLanIpDiscovery`: Verified LAN IPv4 discovery (`<host-lan-ip>`).
  - `TestDisplayEnumeration`: Verified DXGI display discovery (`\\.\DISPLAY1`, Primary: true).
  - `TestCoordinateMapping`: Verified normalized coordinate mapping [0.0, 1.0] to screen pixels, including edge cases and clamping protection.
  - `TestInputProtocolValidation`: Verified parsing and dispatching of pointer movement, clicks, scrolling, and keyboard events; verified payload size limit (1024 bytes) and malformed JSON safety.
  - `TestCaptureServiceLifecycle`: Verified `CaptureService` instantiation, staging texture allocation, and graceful handling of display states.
  - `TestFFmpeg8InitAndEncode`: Verified H.264 Constrained Baseline encoding with FFmpeg 8.x.
- **Frontend Build**: Passed (`web@0.0.0 build` via Vite + TypeScript, 0 errors, 106 ms).
- **WebRTC DataChannel**:
  - Attached DataChannel handler in `WebRtcManager` on host.
  - Configured ordered low-latency input channel (`input`) in client.
  - Implemented Direct Touch and Virtual Trackpad control modes.
  - Implemented on-screen modifier bar for iPad (Ctrl, Alt, Shift, Win, Esc, Tab, Enter, Backspace, shortcuts).

## Test Infrastructure

### Host Tests
- Framework: xUnit 2.9.3 (.NET 10.0-windows)
- Runner: `dotnet test`
- Location: `host/LocalDesk.Host.Tests/`

### Frontend Tests
- Framework: TypeScript + Vite compiler check
- Runner: `npm run build`
- Location: `web/`

### Status
- M2 automated checks: 100% PASS
