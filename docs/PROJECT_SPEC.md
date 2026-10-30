# LocalDesk — Project Specification

## 1. Product Summary

LocalDesk is a LAN-only remote desktop application that lets an iPad view and
control a Windows 11 computer using Safari or an installed Progressive Web App.
It delivers an experience resembling AnyDesk for everyday desktop operation,
while respecting browser and Windows security limitations.

## 2. Hardware Environment

### Host Computer
- OS: Windows 11
- CPU: x64 CPU
- GPU: NVIDIA RTX 5070 (12 GB, Compute 12.0)
- Monitor: DXGI-compatible display
- .NET SDK: 10.0.300

### Client
- iPad
- iPadOS Safari
- Optional Bluetooth keyboard, mouse, or trackpad

### Network
- Same home LAN (Ethernet + Wi-Fi)
- No internet required during operation
- No cloud relay, external auth, or subscription

## 3. Functional Requirements

### 3.1 Video Streaming
- DXGI Desktop Duplication for screen capture
- H.264 Constrained Baseline for Safari compatibility
- NVENC hardware encoding (software fallback)
- 720p, 1080p, 1440p quality presets
- 30 FPS initial, 60 FPS optimization target
- Adaptive bitrate control
- WebRTC encrypted transport

### 3.2 Remote Input
- WebRTC DataChannel input protocol
- Normalized coordinates (0–1)
- Touch: tap=click, double-tap=double-click, long-press=right-click
- Two-finger swipe=scroll, drag=mouse drag
- Direct touch mode and trackpad mode
- Physical and virtual keyboard support
- Modifier key toolbar (Ctrl, Alt, Shift, Escape, Tab, Win)
- Windows SendInput for input injection

### 3.3 iPad UI
- React + TypeScript + Vite PWA
- Connection/pairing screen
- Full-screen remote desktop view
- Floating toolbar (auto-hide)
- Quality/FPS/monitor selectors
- Touch/trackpad mode switch
- Connection statistics overlay
- Dark theme
- PWA install support

### 3.4 Windows Host
- .NET 10 console/tray application
- ASP.NET Core Kestrel for HTTPS + WebSocket signaling
- System tray with start/stop, IP display, device management
- Pairing code generation
- Session approval and revocation
- Structured logging
- Optional auto-start at login

### 3.5 Security
- Bind to local network interfaces only
- HTTPS/WSS with locally-trusted certificate
- Pairing codes: cryptographically secure, expiring, rate-limited
- Device credentials stored securely on Windows
- Session authorization required for input
- Visible active-session indicator on host
- Immediate session revocation
- Message validation (types, coordinates, sizes, rates)
- Never log secrets or tokens

### 3.6 Audio and Extended Features (Post-MVP)
- WASAPI loopback audio capture
- Opus audio via WebRTC
- Text clipboard synchronization
- File upload/download
- Multi-monitor switching

## 4. Quality Profiles

| Profile  | Resolution  | FPS Target | Starting Bitrate |
|----------|-------------|------------|------------------|
| Smooth   | 1280×720    | 60         | 3–6 Mbps         |
| Balanced | 1920×1080   | 60         | 6–12 Mbps        |
| Quality  | 2560×1440   | 30–60      | 12–20 Mbps       |

## 5. Performance Targets

- 1080p @ 30 FPS (initial functional target)
- 1080p @ 60 FPS (optimization target)
- Sub-50 ms motion-to-photon latency (favorable conditions)
- Hardware encoding to minimize CPU usage
- No growing frame queues or accumulated delay

## 6. Performance Metrics to Record

- Capture time, encode time, network RTT
- Frame rate, bitrate, packet loss
- Decode/render metrics (where measurable)
- Connection drops, CPU/GPU usage
- End-to-end latency (documented technique)

## 7. Technology Stack

| Component | Technology |
|-----------|-----------|
| Host runtime | .NET 10 (C#) |
| Web server | ASP.NET Core Kestrel |
| Screen capture | DXGI Desktop Duplication |
| Video encoding | NVENC (primary) / FFmpeg (fallback) |
| WebRTC | SIPSorcery (evaluation) |
| Input injection | Windows SendInput |
| Audio capture | WASAPI loopback |
| Frontend | React 19 + TypeScript + Vite |
| Styling | Tailwind CSS 4 |
| Frontend tests | Vitest |
| Host tests | xUnit |
| E2E tests | Playwright (desktop browser) |



## 8. M7 extension: iPad touch monitor

Add an optional external display through a separately installed Windows virtual
monitor driver. Reuse LAN WebRTC transport; expose View main screen/Extend to
iPad, native multi-contact touch and explicit mouse/trackpad compatibility,
software keyboard, application fullscreen/immersive controls and Home Screen
instructions. Preserve monitor origins and source aspect ratio. Restore the
previous saved topology on orderly session release and surface setup/input
errors. This does not enumerate a physical HID touchscreen or bypass protected
Windows/iPadOS UI. Device acceptance follows docs/IPAD_DISPLAY.md and remains
UNVERIFIED until real driver/iPad tests are recorded.
