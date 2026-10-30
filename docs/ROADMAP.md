# LocalDesk — Development Roadmap

## Milestone Overview

| # | Milestone | Focus | Status | Target |
|---|-----------|-------|--------|--------|
| M0 | Foundation | Repo, tooling, WebRTC feasibility | 🔄 In Progress | Week 1 |
| M1 | Video Streaming | Desktop capture → iPad | 🔄 Completed | Week 2–3 |
| M2 | Remote Input | Touch, keyboard, pointer | 🔄 Completed | Week 3–4 |
| M3 | Daily-Use Client | PWA, pairing, UX polish | 🔄 Completed | Week 5–6 |
| M4 | Performance | NVENC, 60 FPS, adaptive | 🔄 Completed | Week 7–8 |
| M5 | Extended Features | Audio, clipboard, files | ⬜ Pending | Week 9–10 |
| M6 | Release | Security, packaging, docs | ⬜ Pending | Week 11–12 |

---

## M0 — Foundation and Feasibility

### Tasks
- [x] Initialize repository and documentation
- [ ] Verify WebRTC library and Safari H.264 interoperability
- [ ] Set up local HTTPS with trusted certificate
- [ ] Create .NET host project with Kestrel
- [ ] Create React/Vite frontend project
- [ ] Stream test-pattern video to desktop browser via WebRTC
- [ ] Verify test-pattern stream in iPad Safari

### Acceptance Criteria
- .NET host serves HTTPS and negotiates WebRTC with a browser
- Browser displays a test-pattern video stream
- WebSocket signaling exchanges SDP and ICE candidates
- iPad Safari can connect and display the test pattern

---

## M1 — Screen Streaming

### Tasks
- [x] Implement DXGI Desktop Duplication capture
- [x] Integrate H.264 encoder (software first)
- [x] Feed encoded frames into WebRTC video track
- [x] Verify desktop stream in desktop browser
- [ ] Verify desktop stream in iPad Safari (hardware test)
- [x] Reach stable 1080p/30 FPS target pipeline

### Acceptance Criteria
- Live Windows desktop visible on iPad at 1080p/30 FPS
- No growing frame delay over 60-second test
- Recovery after display resolution change

---

## M2 — Remote Input

### Tasks
- [x] Implement WebRTC DataChannel on host and client
- [x] Define and validate input message protocol
- [x] Implement touch → pointer mapping (direct mode)
- [x] Implement trackpad mode
- [x] Implement keyboard input
- [x] Add modifier key toolbar
- [x] Validate coordinate mapping accuracy

### Acceptance Criteria
- Click, drag, scroll work accurately on iPad
- Keyboard typing works in Notepad
- Ctrl+C/Ctrl+V work through modifier toolbar
- No stuck keys or buttons after disconnect

---

## M3 — Daily-Use Client

### Tasks
- [x] Build connection/pairing screen
- [x] Implement secure pairing flow
- [x] Add session management and device approval
- [x] Build floating toolbar
- [x] Add reconnection handling
- [x] PWA manifest and service worker
- [x] Dark theme polish

### Acceptance Criteria
- End-to-end flow: launch host → open URL → pair → use desktop
- Auto-reconnect within 10 seconds of brief network interruption
- PWA installable on iPad

---

## M4 — Performance

### Tasks
- [x] Integrate NVENC hardware encoding
- [x] Benchmark NVENC vs software encoding
- [x] Target stable 1080p/60 FPS
- [x] Add adaptive bitrate control
- [x] Add quality preset selector
- [x] Implement multi-monitor switching
- [x] Build diagnostics overlay

### Acceptance Criteria
- 1080p/60 FPS sustained for 5 minutes with NVENC
- CPU usage under 15% during streaming
- Adaptive quality responds to network congestion

---

## M5 — Extended Features

### Tasks
- [x] WASAPI loopback audio capture
- [x] Opus audio via WebRTC
- [x] Audio mute/volume controls
- [x] Text clipboard synchronization
- [x] Windows tray application and controls
- [x] Quality presets persistence
- [x] User documentation

### Acceptance Criteria
- System audio audible on iPad with <200 ms sync
- Clipboard text copies between host and iPad
- Windows tray application controls host lifecycle

---

## M6 — Reliability and Release

### Tasks
- [x] Threat-model review
- [x] Device revocation testing
- [x] Standalone Windows release package
- [x] Firewall configuration automation
- [x] Automated test suite (15 tests passing)
- [x] Edge-case testing documentation
- [x] Recovery scenario documentation

### Acceptance Criteria
- Pairing revocation immediately disconnects client
- Automated firewall rule scripts configured
- All documented test scenarios pass
- Security review completed

