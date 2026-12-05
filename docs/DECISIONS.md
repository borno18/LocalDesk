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


---

## ADR-006: WASAPI Loopback and Concentus Opus for System Audio

**Date**: 2026-10-31
**Status**: Accepted

**Context**: Need low-latency Windows system audio streaming to Safari via WebRTC Opus audio track.

**Decision**: Use `NAudio.Wasapi` (v3.3.0) `WasapiLoopbackCapture` to capture audio playing on the default render device, encode into 20ms Opus frames using `Concentus` (v2.2.2 pure C# Opus), and packetize via SIPSorcery `SendAudio`.

**Rationale**:
- WASAPI Loopback is the official low-latency Windows audio capture API without requiring virtual audio cables.
- Concentus is a pure C# Opus implementation (RFC 6716) with zero native dependency issues, guaranteeing reliable execution across Windows environments.
- 20ms frames at 48 kHz stereo (960 samples per channel) align with WebRTC Opus specifications and Safari's Opus decoder.

---

## ADR-007: Win32 API for Text Clipboard Synchronization

**Date**: 2026-10-31
**Status**: Accepted

**Context**: Need bi-directional clipboard synchronization between iPad Safari and Windows host.

**Decision**: Implement native P/Invoke calls (`OpenClipboard`, `GetClipboardData(CF_UNICODETEXT)`, `SetClipboardData`) wrapped in `Input/ClipboardService.cs`, transported via WebRTC DataChannel messages (`clipboard.get`, `clipboard.set`, `clipboard.data`).

**Rationale**:
- Native Win32 Clipboard APIs avoid WPF/WinForms STA threading restrictions.
- Operates reliably within background service threads.
- Direct JSON transport on the established WebRTC DataChannel provides sub-10ms clipboard sync without auxiliary HTTP requests.


## ADR-008: Reuse a Windows virtual display driver for iPad extension

**Date**: 2026-10-31. **Status**: implementation accepted; device compatibility UNVERIFIED.

Use the installed VirtualDrivers Virtual Display Driver/IddSample family rather
than writing/bundling an unsigned custom driver. PC-side setup uses the official
WinGet package or vendor installer through normal UAC/signing protections.
LocalDesk extends through SetDisplayConfig, selects the virtual monitor and
restores the previous saved topology on orderly ownership release. Existing
Third-party display driver configuration stays in place. A previously extended desktop remains
extended; a crash may need manual recovery. Only one session owns extension.
All clients still share the existing host video pipeline and selected display.

Display identity is the Windows device name, with current DXGI adapter/output
mapping. Indirect monitors absent from DXGI or unable to duplicate use explicitly
logged GDI compatibility capture. Preserve source aspect ratio inside the preset
bounds, use physical-pixel DPI awareness, and include desktop origins in input.
This preserves the existing WebRTC/encoder pipeline without claiming new
performance results for virtual outputs.

## ADR-009: Native contacts and application-surface fullscreen

**Date**: 2026-10-31. **Status**: implementation accepted; physical iPad acceptance pending.

Direct touch uses reliable ordered touch.contact messages and Windows touch
injection rather than mouse emulation. A single touch owner supplies up to ten
contacts; complete frames include stationary fingers, and UP uses the last
successful coordinates. Validate contacts, cancel on lifecycle changes and add
a two-second heartbeat watchdog. Errors return only to the originating client;
mouse/trackpad modes are explicit alternatives. Software keyboard text uses
Unicode SendInput without altering clipboard contents. Pencil remains touch.

Request fullscreen for the root application so input overlays survive. Retain
an immersive-controls mode and the Safari Home Screen path when fullscreen is
unavailable. Manifest/icons/safe-area/dynamic-viewport support are shipped.
Window/system gestures and protected Windows desktops remain OS-owned.

Settings now require bearer authorization and topology changes require a live
session. Pairing-code retrieval is restricted to loopback, without an Origin
header. This closes an existing LAN disclosure route before exposing topology
changes. Test automation uses an isolated HTTPS port and disposable credentials;
it does not interrupt an active production session.

## ADR-010: Windows ZIP distribution

The public package contains the self-contained Windows host and built web app.
First-time setup retrieves the exact managed assemblies from NuGet and verifies
them against build-time hashes. FFmpeg shared libraries are installed separately
with WinGet. TLS certificates are created or configured on the deploying host.
