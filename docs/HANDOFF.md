# LocalDesk Development Handoff

## Current Milestone
M2 — Remote Input

## Last Completed Task
M1 completed and verified:
- DXGI Desktop Duplication capture service implemented (`CaptureService.cs`).
- Monitor and resolution enumeration implemented (`DisplayManager.cs`).
- Live screen capture pipeline hooked into `WebRtcManager` with 1080p target resolution and standby fallback.
- Added `/api/displays` endpoint to host.
- Verified test suite (`dotnet test` -> 4/4 passing, `npm run build` -> 0 errors).

## Verified
- Host builds and tests pass (`dotnet test` -> 4 passed).
- Web client builds without error (`npm run build`).
- Host runs and serves `/health`, `/api/displays`, `/m0`, and `/` over local HTTPS.
- Display manager correctly identifies `\\.\DISPLAY1`.
- Capture service handles active, locked, and sleep states with automatic reconnection.

## Unverified
- Physical iPad Safari streaming verification on real iPad hardware (UNVERIFIED).

## Current Blockers
None.

## Next Exact Task
Implement M2:
1. Create `Input/InputService.cs` using Win32 `SendInput` (mouse move, left/right click, wheel scroll, keyboard keystroke).
2. Create `Input/CoordinateMapper.cs` mapping normalized coordinates (0.0 to 1.0) to actual monitor pixel coordinates.
3. Hook WebRTC DataChannel in `WebRtcManager` and `web/src/App.tsx`.
4. Implement touch and virtual trackpad modes in the web client.

## Relevant Files
- `host/LocalDesk.Host/Input/InputService.cs`
- `host/LocalDesk.Host/Input/CoordinateMapper.cs`
- `host/LocalDesk.Host/Streaming/WebRtcManager.cs`
- `web/src/App.tsx`

## Last Test Commands
```powershell
$env:Path = "C:\Program Files\dotnet;$env:Path"
cd host; dotnet test
cd ../web; npm run build
```

## Last Git Commit
(Ready to commit M1 milestone)
