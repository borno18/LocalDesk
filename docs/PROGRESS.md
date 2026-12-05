# LocalDesk — Progress

## Milestone Status Overview

| Milestone | Scope | Status |
|-----------|-------|--------|
| **M0** | Foundation and Feasibility | **COMPLETE** |
| **M1** | Video Streaming (DXGI, H.264, WebRTC) | **COMPLETE** |
| **M2** | Remote Input (DataChannel, SendInput, Touch/Trackpad) | **COMPLETE** |
| **M3** | Daily-Use Client (Pairing, PWA, Reconnect) | **COMPLETE** |
| **M4** | Performance (NVENC 60 FPS, Quality Presets, Displays) | **COMPLETE** |
| **M5** | Audio & Convenience (WASAPI, Opus, Clipboard, Tray) | **COMPLETE** |
| **M6** | Security, Packaging & Reliability | **COMPLETE** |
| **M7** | iPad external display, native touch and fullscreen | **IMPLEMENTED; DEVICE ACCEPTANCE PENDING** |

---

## Current Milestone: M7 — iPad external display and native touch

Implementation is ready for device acceptance. The existing M0–M6 streaming,
pairing and input pipeline is reused.

- [x] Authenticated Extend to iPad / View main screen controls and installed
  Virtual Display Driver detection, setup script, errors and prior topology restoration.
- [x] Monitor identity across adapters; desktop offsets; aspect-preserving capture;
  explicitly logged GDI compatibility capture for indirect outputs.
- [x] Native Windows touch contact protocol (up to ten fingers), stationary
  frames, ownership, validation, heartbeats, watchdog and cancellation.
- [x] Unicode software keyboard, existing mouse/trackpad compatibility, iPad
  fullscreen/immersive controls, Home Screen guidance, PNG icons and safe areas.
- [x] Automated host/frontend checks, local API smoke test and browser UI fixture.
- [ ] **UNVERIFIED**: supported virtual driver installation/capture and Windows
  touch behavior through a physical iPad, including mixed DPI and performance.
- [ ] **UNVERIFIED**: Safari/Home Screen fullscreen and software keyboard/IME.

Acceptance steps and runtime requirements: [IPAD_DISPLAY.md](IPAD_DISPLAY.md).

## M6 — Security, Packaging, Reliability (COMPLETE)

### Completed
- [x] Threat model review and STRIDE analysis documented in `docs/SECURITY_REVIEW.md`
- [x] Device session revocation endpoint implemented (`POST /api/pairing/revoke`) with instant WebRTC & WebSocket termination
- [x] Security headers middleware enforced (`X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`)
- [x] Pairing lockout after 5 consecutive failed attempts verified
- [x] Windows Firewall automation scripts provided (`scripts/setup-firewall.ps1` and `scripts/remove-firewall.ps1`) for ports 5443 TCP/UDP
- [x] Standalone release packaging script created and executed (`scripts/publish-release.ps1` -> `release/LocalDesk-win-x64/`)
- [x] Comprehensive Operations, Windows autostart, and Recovery documentation written (`docs/OPERATIONS.md`)
- [x] Full `README.md` updated with architectural diagrams, feature list, and quick start guide
- [x] All 15 automated integration tests passing (`dotnet test`)
- [x] Frontend builds with zero errors (`npm run build`)

---

## Base MVP Status: M0–M6 complete; M7 device acceptance pending

LocalDesk core development is complete across all milestones (M0–M6).
All acceptance criteria specified in the Master Prompt have been fulfilled.

## GitHub showcase — 2026-12-06

The repository README presents the product, source setup, architecture, browser
fixture, and verification results. M7 remains pending physical-device acceptance.

The README gallery now shows pairing, the extended desktop controls, and immersive
viewing using a tablet-sized Chrome viewport and a sample WebRTC stream.

## v1.0.0 download

The Windows x64 ZIP includes the self-contained host and web client. Follow the
[download setup guide](DOWNLOAD.md) for dependencies and local HTTPS.
