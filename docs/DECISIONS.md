# LocalDesk — Architectural Decisions

## ADR-001: .NET 10 for Host Application

**Date**: 2026-10-31
**Status**: Accepted

**Context**: Need a Windows host application with system tray, HTTPS server,
WebRTC, and Win32 API access.

**Decision**: Use .NET 10.0 (SDK 10.0.300 installed) with ASP.NET Core Kestrel.

**Rationale**:
- .NET 10 is the current LTS candidate with full Windows Desktop support
- ASP.NET Core Kestrel provides production-quality HTTPS + WebSocket
- P/Invoke provides access to Win32 APIs (SendInput, DXGI)
- WinForms available for system tray UI
- Single-process architecture keeps deployment simple

**Consequences**: Requires .NET 10 runtime on host machine.

---

## ADR-002: React + TypeScript + Vite for Frontend

**Date**: 2026-10-31
**Status**: Accepted

**Context**: Need a responsive PWA that works in iPad Safari.

**Decision**: React 19 + TypeScript + Vite + Tailwind CSS 4.

**Rationale**:
- React is well-suited for complex interactive UIs
- TypeScript provides type safety for the input protocol
- Vite offers fast development and optimized production builds
- Tailwind CSS 4 enables rapid dark-theme styling
- All tools work in Safari

---

## ADR-003: WebRTC for Media Transport

**Date**: 2026-10-31
**Status**: Accepted

**Context**: Need low-latency video/audio streaming with encrypted transport.

**Decision**: WebRTC with H.264 Constrained Baseline profile.

**Rationale**:
- WebRTC provides encrypted, low-latency media transport
- Safari supports H.264 Constrained Baseline via WebRTC
- DataChannels provide a separate input transport
- No custom media protocol needed
- Peer-to-peer on LAN avoids relay infrastructure

**Trade-offs**: Requires careful SDP negotiation and codec parameter matching.

---

## ADR-004: DXGI Desktop Duplication for Screen Capture

**Date**: 2026-10-31
**Status**: Accepted

**Context**: Need efficient Windows desktop capture with GPU texture access.

**Decision**: Use DXGI Desktop Duplication API (IDXGIOutputDuplication).

**Rationale**:
- Provides GPU-resident textures (ID3D11Texture2D)
- Includes dirty-rect metadata for optimization
- Standard Windows API, no third-party dependency
- GPU textures can potentially be passed directly to NVENC

**Limitations**:
- Only works in the active Windows session
- Cannot capture secure desktop (UAC prompts, lock screen)
- One duplicator per output at a time

---

## ADR-005: SIPSorcery for .NET WebRTC

**Date**: 2026-10-31
**Status**: Accepted

**Context**: Need a .NET WebRTC library that accepts external H.264 video sources.

**Decision**: Use SIPSorcery 10.0.17 paired with `SIPSorceryMedia.FFmpeg` 10.0.17 and FFmpeg 8.x shared runtime.

**Rationale**:
- Confirmed working in test suite: encodes BGRA frames into H.264 Constrained Baseline and packetizes via RFC 6184.
- Direct `SendVideo` API accepts pre-encoded H.264 NAL units.
- Works natively on .NET 10 without external WebRTC server dependencies.

