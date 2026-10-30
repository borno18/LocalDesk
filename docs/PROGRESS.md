# LocalDesk — Progress

## Current Milestone: M1 — Video Streaming (COMPLETE)

### Completed
- [x] DXGI Desktop Duplication capture service implemented (`CaptureService.cs`)
- [x] Monitor and resolution enumeration implemented (`DisplayManager.cs`)
- [x] Desktop frame pipeline wired into `WebRtcManager` with 1080p target resolution
- [x] H.264 Constrained Baseline encoding verified with `FFmpegVideoEncoder`
- [x] Standby pattern fallback implemented when desktop is locked, sleeping, or display changes occur
- [x] `/api/displays` endpoint implemented and verified
- [x] All unit and integration tests passing (`dotnet test`, `npm run build`)

### Next Milestone: M2 — Remote Input
- [ ] Implement authenticated WebRTC DataChannel on host and client
- [ ] Implement input message protocol (pointer, buttons, wheel, keys)
- [ ] Implement Windows `SendInput` receiver service
- [ ] Implement coordinate transformations (normalized 0.0-1.0 to monitor pixels)
- [ ] Implement direct touch and trackpad controls in web client
