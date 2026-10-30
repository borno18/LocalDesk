# LocalDesk — Test Report

## Test Runs

### Run 2026-10-31 (M1 Live Screen Capture & Streaming Verification)
- **Host Tests**: 4 passed, 0 failed (`LocalDesk.Host.Tests`)
  - `TestLanIpDiscovery`: Verified LAN IPv4 discovery (`<host-lan-ip>`).
  - `TestDisplayEnumeration`: Verified DXGI display discovery (`\\.\DISPLAY1`, Primary: true).
  - `TestCaptureServiceLifecycle`: Verified `CaptureService` instantiation, staging texture allocation, and graceful handling of display states.
  - `TestFFmpeg8InitAndEncode`: Verified H.264 Constrained Baseline encoding with FFmpeg 8.x.
- **Frontend Build**: Passed (`web@0.0.0 build` via Vite + TypeScript, 0 errors).
- **API Endpoints**:
  - `GET https://127.0.0.1:5443/health`: Returns 200 OK with server stats.
  - `GET https://127.0.0.1:5443/api/displays`: Returns active displays list JSON.
  - `GET https://127.0.0.1:5443/`: Serves client web application.
- **Streaming Pipeline**:
  - Wired `CaptureService` into `WebRtcManager` streaming loop at 1080p target resolution.
  - Integrated nearest-neighbor software scaler mapping source display resolution to 1080p stream.
  - Standby pattern fallback implemented when desktop is locked or sleeping.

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
- M1 automated checks: 100% PASS
