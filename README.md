# LocalDesk

A secure, self-hosted, LAN-only remote desktop application for controlling a
Windows 11 PC from an iPad using Safari or an installed PWA.

## Features

- Live Windows desktop streaming via WebRTC (H.264)
- Touch, trackpad, keyboard, and mouse input from iPad
- Secure local pairing with no cloud dependencies
- Hardware-accelerated encoding (NVIDIA NVENC)
- Progressive Web App for iPad installation
- Dark theme, responsive touch-friendly UI

## Architecture

```
Windows Host (.NET)               iPad Client (React PWA)
┌─────────────────┐               ┌──────────────────┐
│ DXGI Capture    │               │ WebRTC Player    │
│ H.264 Encoder   │──── LAN ────▶│ Touch/KB Input   │
│ WebRTC Transport│◀────────────│ Input Protocol   │
│ Input Receiver  │               │ Connection UI    │
│ HTTPS + Signal  │               └──────────────────┘
└─────────────────┘
```

## Quick Start

> ⚠️ Project is in early development (M0 — Foundation and Feasibility).

See `docs/ROADMAP.md` for the development plan.

## Documentation

- [AGENTS.md](AGENTS.md) — Agent coordination rules
- [docs/PROJECT_SPEC.md](docs/PROJECT_SPEC.md) — Full specification
- [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) — System architecture
- [docs/DECISIONS.md](docs/DECISIONS.md) — Architectural decisions
- [docs/PROGRESS.md](docs/PROGRESS.md) — Current progress
- [docs/ROADMAP.md](docs/ROADMAP.md) — Development roadmap
- [docs/KNOWN_ISSUES.md](docs/KNOWN_ISSUES.md) — Known issues
- [docs/TEST_REPORT.md](docs/TEST_REPORT.md) — Test results
- [docs/HANDOFF.md](docs/HANDOFF.md) — Handoff state

## License

Private — All rights reserved.

