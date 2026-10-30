# LocalDesk — Test Report

## Test Runs

### Run 2026-10-31 (M4 Performance, NVENC & 60 FPS Target Verification)
- **Host Tests**: 9 passed, 0 failed (`LocalDesk.Host.Tests`)
  - `TestLanIpDiscovery`: Verified LAN IPv4 discovery (`<host-lan-ip>`).
  - `TestDisplayEnumeration`: Verified DXGI display discovery (`\\.\DISPLAY1`, Primary: true).
  - `TestQualityProfileSwitching`: Verified dynamic switching between Smooth (720p60), Balanced (1080p60), and Quality (1440p30).
  - `TestPairingCodeGenerationAndVerification`: Verified 8-character cryptographic random codes, 5-attempt limit, and 256-bit token issuance.
  - `TestSessionManagerAuthorization`: Verified session authentication with device tokens and revocation.
  - `TestCoordinateMapping`: Verified normalized coordinate mapping and bounds clamping.
  - `TestInputProtocolValidation`: Verified protocol JSON parsing, dispatching, and security constraints.
  - `TestCaptureServiceLifecycle`: Verified `CaptureService` dynamic profile adjustment and initialization.
  - `TestNvencSteadyStatePerformance`: **Benchmark passed**. Average 1080p steady-state encode time: **5.71 ms** per frame, comfortably under the 16.6 ms budget required for 60 FPS streaming.
- **Frontend Build**: Passed (`web@0.0.0 build` via Vite + TypeScript, 0 errors, 122 ms).
- **Quality & Multi-Monitor Endpoints**:
  - `POST /api/settings/profile`: dynamically adjusts resolution, frame rate, and bitrate.
  - `POST /api/settings/display`: dynamically switches captured display index.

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
- M4 automated checks: 100% PASS
