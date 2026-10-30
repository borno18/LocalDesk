# LocalDesk Development Handoff

## Current Milestone
M1 — Screen Streaming

## Last Completed Task
M0 completed and verified:
- WebRTC video pipeline verified with SIPSorcery 10.0.17 + FFmpeg 8.x shared runtime.
- H.264 Constrained Baseline encoder pipeline producing valid NAL units.
- Kestrel HTTPS + WebSocket signaling operational on port 5443 (`https://<host-lan-ip>:5443`).
- React 19 + TypeScript + Vite + Tailwind CSS frontend built and served.
- Automated tests passing.

## Verified
- Host builds and tests pass (`dotnet test` -> 3 passed).
- Web client builds without error (`npm run build`).
- Host starts on port 5443 and serves `/health`, `/m0`, and `/` over local HTTPS.
- FFmpeg 8.0 shared libraries discoverable and functional.
- WebRTC H.264 NAL unit encoding with `FFmpegVideoEncoder` verified.

## Unverified
- Real iPad Safari connection and manual verification on actual hardware (UNVERIFIED).
- Real DXGI desktop capture.

## Current Blockers
None.

## Next Exact Task
Implement M1: DXGI Desktop Duplication capture service (`Capture/CaptureService.cs`), feed live desktop frames into the H.264 encoder in `WebRtcManager`, and verify 1080p/30 FPS desktop streaming.

## Relevant Files
- `host/LocalDesk.Host/Streaming/WebRtcManager.cs`
- `host/LocalDesk.Host/Capture/CaptureService.cs`
- `host/LocalDesk.Host/Program.cs`
- `web/src/App.tsx`

## Last Test Commands
```powershell
$env:Path = "C:\Program Files\dotnet;$env:Path"
cd host; dotnet test
cd ../web; npm run build
```

## Last Git Commit
(Ready to commit M0 milestone)

## Rules for Next Agent
- Read `AGENTS.md` and `docs/ARCHITECTURE.md`.
- Keep changes surgical and modular per ponytail rules.
- Run tests (`dotnet test`, `npm run build`) before and after code changes.
