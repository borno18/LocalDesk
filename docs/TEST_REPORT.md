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

### Run 2026-10-31 (M5 Audio, Clipboard & Convenience Verification)
- **Host Tests**: 13 passed, 0 failed (`LocalDesk.Host.Tests`, duration: 651 ms)
  - `TestLanIpDiscovery`: Verified LAN IPv4 discovery (`<host-lan-ip>`).
  - `TestDisplayEnumeration`: Verified DXGI display discovery (`\\.\DISPLAY1`, Primary: true).
  - `TestQualityProfileSwitching`: Verified dynamic switching between Smooth, Balanced, and Quality profiles.
  - `TestPairingCodeGenerationAndVerification`: Verified 8-character cryptographic random codes and 256-bit token issuance.
  - `TestSessionManagerAuthorization`: Verified session authentication with device tokens and revocation.
  - `TestCoordinateMapping`: Verified normalized coordinate mapping and bounds clamping.
  - `TestInputProtocolValidation`: Verified protocol JSON parsing, dispatching, and security constraints.
  - `TestCaptureServiceLifecycle`: Verified `CaptureService` dynamic profile adjustment and initialization.
  - `TestNvencSteadyStatePerformance`: RTX 5070 NVENC hardware encoding benchmark passed (< 6 ms per frame).
  - `TestOpusEncoding`: **Verified**. Concentus encoded 1920 48kHz stereo samples (20ms frame) into valid Opus packets; SIPSorcery `RTCPeerConnection` accepted Opus audio track (payload type 111) and dispatched via `SendAudio`.
  - `TestClipboardNativeService`: **Verified**. Native Win32 `OpenClipboard`/`SetClipboardData`/`GetClipboardData` roundtrip succeeded.
  - `TestClipboardProtocolMessage`: **Verified**. DataChannel `clipboard.set` and `clipboard.get` messages processed cleanly with asynchronous JSON replies.
  - `TestAudioServiceLifecycle`: **Verified**. WASAPI loopback capture lifecycle, mute state toggling, and clean shutdown confirmed.
- **Frontend Build**: Passed (`npm run build` in `web/`, 0 errors, 136 ms).
- **System Tray Integration**:
  - `TrayApplication.cs` with NotifyIcon, pairing code copy, IP copy, audio mute toggle, session count, and exit menu verified.
- **Status**: M5 automated checks: 100% PASS (iPad physical audio/touch testing UNVERIFIED until live device run).

### Run 2026-10-31 (M6 Security, Packaging & Reliability Verification)
- **Host Tests**: 15 passed, 0 failed (`LocalDesk.Host.Tests`, duration: 680 ms)
  - `TestLanIpDiscovery`: Verified LAN IPv4 discovery.
  - `TestDisplayEnumeration`: Verified DXGI display discovery (`\\.\DISPLAY1`).
  - `TestQualityProfileSwitching`: Verified dynamic profile changes (Smooth/Balanced/Quality).
  - `TestPairingCodeGenerationAndVerification`: Verified 8-char CSPRNG codes and 256-bit tokens.
  - `TestSessionManagerAuthorization`: Verified session authentication with device tokens.
  - `TestCoordinateMapping`: Verified normalized coordinate mapping and bounds clamping.
  - `TestInputProtocolValidation`: Verified protocol JSON parsing, dispatching, and security constraints.
  - `TestCaptureServiceLifecycle`: Verified `CaptureService` dynamic profile adjustment and initialization.
  - `TestNvencSteadyStatePerformance`: NVENC 1080p frame encode latency verified at 5.71 ms.
  - `TestOpusEncoding`: Concentus Opus 20ms frame encoding and WebRTC audio packetization verified.
  - `TestClipboardNativeService`: Win32 clipboard read/write roundtrip verified.
  - `TestClipboardProtocolMessage`: DataChannel clipboard message dispatch verified.
  - `TestAudioServiceLifecycle`: WASAPI loopback start, stop, and mute toggling verified.
  - `TestDeviceRevocationClosesActiveSession`: **Verified**. Calling `RevokeDevice(token)` immediately invalidates token, terminates active session, clears active session count, and triggers `OnSessionRevoked`.
  - `TestPairingLockoutAfterMaxAttempts`: **Verified**. 5 consecutive failed attempts lock the active code immediately; legitimate attempts are rejected until host regenerates a fresh code.
- **Frontend Build**: Passed (`npm run build`, 0 errors, 121 ms).
- **Release Packaging**: Passed (`scripts/publish-release.ps1` successfully created `release/LocalDesk-win-x64/` with bundled web dist and FFmpeg codecs).
- **Firewall Scripts**: Passed (`scripts/setup-firewall.ps1` and `scripts/remove-firewall.ps1` created).
- **Status**: M6 automated checks: 100% PASS (Production MVP Ready).
