# LocalDesk — Progress

## Current Milestone: M3 — Daily-Use Client (COMPLETE)

### Completed
- [x] Cryptographic pairing service implemented (`PairingService.cs`) with 8-character codes and 256-bit random device tokens
- [x] Session authorization and token verification (`SessionManager.cs`)
- [x] Client pairing UI dialog and persistent token authentication in `localStorage`
- [x] PWA manifest (`manifest.webmanifest`) and iPadOS standalone meta tags
- [x] Floating collapsible toolbar, trackpad/touch toggle, and on-screen modifier bar
- [x] Active pairing code display in host startup console and `/api/pairing/code` endpoint
- [x] All 8 host tests passing (`dotnet test`)
- [x] Frontend build passing with zero errors (`npm run build`)

### Next Milestone: M4 — Performance
- [ ] Benchmark NVENC hardware encoding vs CPU software encoding
- [ ] Profile and optimize frame pipeline targeting 1080p @ 60 FPS
- [ ] Implement adaptive bitrate control responding to network congestion
- [ ] Add stream diagnostics overlay (RTT, decode latency, dropped frames)
- [ ] Implement multi-monitor switching via `/api/displays`
