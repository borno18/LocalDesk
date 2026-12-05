# LocalDesk — Test Report

## Test Runs

### Run 2026-10-31 (M4 Performance, NVENC & 60 FPS Target Verification)
- **Host Tests**: 9 passed, 0 failed (`LocalDesk.Host.Tests`)
  - `TestLanIpDiscovery`: Verified LAN IPv4 discovery.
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
  - `TestLanIpDiscovery`: Verified LAN IPv4 discovery.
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


### Run 2026-10-31 — M7 iPad external display, native touch and fullscreen

- **Final host suite: PASS, 27 tests, 0 failures**, about 2 seconds of test time.
  Command: `dotnet test host/LocalDesk.Host.Tests/LocalDesk.Host.Tests.csproj`.
  New coverage includes negative monitor offsets, supported-driver recognition,
  complete multi-contact frames, last-position UP, cancellation and ownership,
  invalid contacts, injection failure, targeted replies, a real two-second
  heartbeat timeout with a fake native sink, and live-session token ownership.
  Actual new Windows touch injection was not exercised by these fake-sink tests.
- **Frontend tests: PASS, 4 tests**, `npm --prefix web run test` (Node 22.14.0).
  Covers letterbox/pillarbox projection, portrait mapping, stable contact IDs,
  ten-contact bounds, duplicate events and cancellation. One initial assertion
  used exact equality at a floating-point edge; it was corrected to a tolerance.
- **Frontend production build: PASS**, `npm --prefix web run build`; TypeScript
  and Vite, about 130–220 ms Vite compilation. No frontend compilation errors.
- **PowerShell syntax: PASS** for setup-virtual-display.ps1 and publish-release.ps1.
  Impeccable detector identified one inherited bouncing toast; it was removed.
- **Local API smoke: PASS** against an isolated source host and then the packaged
  executable on HTTPS port 55443. `python scripts/smoke-extended-display.py`
  verified unauthorized settings, invalid bearer, monitor metadata, loopback
  pairing-origin rejection, disposable WebSocket pairing, invalid mode/display,
  authenticated iPad profile, 409 missing-driver guidance without changing mode,
  token revocation and rejected use of the revoked token. The test accepts the
  local development certificate only inside the test process. No persistent
  certificate/security settings were changed, and no input was injected.
- **Packaged static assets: PASS**. Confirmed the executable serves its bundled
  web/dist (rather than workspace assets), fullscreen manifest, and all three
  PNG icons (180/192/512). Release and FFmpeg codec packaging succeeded using:
  `./scripts/publish-release.ps1 -OutputDir ./release/LocalDesk-win-x64-ipad -KeepRunningHost`.
  A separate output preserved the user's existing active host on port 5443.
- **Desktop-browser fixture: PASS with mocked host/media**, not physical iPad
  evidence. First pairing reached connected state; Extend selected the mock
  virtual display; Native touch was available; Hide controls/Controls worked;
  keyboard focus was set inside the tap handler; fullscreen requests preserved
  the application surface. Inspected 1180x820 landscape and 820x1180 portrait:
  no horizontal page overflow; header buttons/selects measured >=44 px high.
  Evidence: `docs/screenshots/ipad-controls-fixture.png`, explicitly labeled mock
  host/test stream. Test storage, temporary browser overrides/tabs and servers
  were cleaned up.
- **Existing clipboard test flake**: one suite run returned empty clipboard data
  after a successful read. The targeted test and final 27-test suite passed.
  This is consistent with transient native clipboard contention; root cause is
  not proven. Recorded as CLIPBOARD-001; production clipboard code was retained.
- **Existing build warnings** remain: unnecessary System.Drawing.Common package
  reference and deprecated NAudio/Concentus APIs. No new compiler errors.

**UNVERIFIED**: supported driver installation/activation, virtual output capture
and topology restoration, physical iPad native touch gestures, mixed DPI,
Safari/Home Screen fullscreen, software keyboard/IME, Pencil behavior, sustained
FPS/latency and 30-minute reliability. No feature has been declared working on
those devices based only on unit tests or mock screenshots. Exact acceptance
steps are in `docs/IPAD_DISPLAY.md`. M7 remains device-acceptance pending.

### Run 2026-12-06 — GitHub README and packaging check

- Host suite passed with 27 tests and zero failures.
- Web suite passed with four tests and zero failures. The production build passed.
- Release packaging succeeded in a separate output directory with
  `-KeepRunningHost`. The host executable, bundled web app, and FFmpeg shared
  libraries were present.
- All 15 local README links and image/heading targets resolved. GitHub's Markdown
  API accepted the README. No new physical iPad or virtual driver tests were run.

### Run 2026-12-06 — Windows v1.0.0 download

- Host suite passed with 27 tests. Web suite passed with four tests. The web
  production build succeeded.
- Extracted the Windows release ZIP and installed all 23 managed dependency
  assemblies using the packaged Windows PowerShell script. Every assembly
  matched the build digest.
- Started the extracted self-contained host on an isolated port with a
  locally generated certificate. Verified the trusted HTTPS handshake,
  v1.0.0 health response, bundled web app, and PWA manifest.
- The packaged host passed the local API smoke checks for pairing, settings
  access, revocation, and missing-driver recovery.
- The package excludes local certificates, debug symbols, logs, and machine
  data. No physical-iPad acceptance was performed.

### Run 2026-12-06 — README screenshot gallery

- Host suite passed with 27 tests. Web suite passed with four tests and the
  production build succeeded. The host build still reports the existing
  System.Drawing.Common and deprecated audio API warnings.
- Captured the production web client in Chrome at a 1180×820 CSS viewport.
  The pairing form accepted an example code, a local WebRTC peer delivered the
  1728×1200 sample stream, the simulated host accepted Extend to iPad, and
  Hide controls replaced the toolbar with a Controls button.
- Visually checked all three PNGs and verified their README image paths.
  Physical iPad and virtual display testing remains UNVERIFIED.
