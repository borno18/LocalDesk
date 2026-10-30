# LocalDesk — Progress

## Current Milestone: M0 — Foundation and Feasibility (COMPLETE)

### Completed
- [x] Repository initialized with Git and standard `.gitignore`
- [x] Full documentation suite created (`AGENTS.md`, `PROJECT_SPEC.md`, `ARCHITECTURE.md`, `ROADMAP.md`, `DECISIONS.md`, `KNOWN_ISSUES.md`, `SECURITY.md`, `TEST_REPORT.md`, `HANDOFF.md`)
- [x] Host solution and projects scaffolded on .NET 10 (`LocalDesk.Host` and `LocalDesk.Host.Tests`)
- [x] SIPSorcery WebRTC 10.0.17 integrated and verified
- [x] BtbN FFmpeg 8.0 shared libraries installed and linked with `SIPSorceryMedia.FFmpeg`
- [x] H.264 Constrained Baseline encoding pipeline implemented and verified
- [x] ASP.NET Core Kestrel HTTPS server + WebSocket signaling handler implemented on port 5443
- [x] React 19 + TypeScript + Vite + Tailwind CSS client built and served from Kestrel
- [x] LAN IP detection verified (`<host-lan-ip>:5443`)
- [x] Automated unit and integration tests passing (`dotnet test`, `npm run build`)

### Next Milestone: M1 — Screen Streaming
- [ ] Implement DXGI Desktop Duplication capture (`CaptureService.cs`)
- [ ] Feed DXGI desktop frames to H.264 encoder in place of test pattern
- [ ] Test desktop stream in iPad Safari
- [ ] Reach stable 1080p/30 FPS
