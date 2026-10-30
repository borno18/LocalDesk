# LocalDesk

A high-performance, low-latency, LAN-only remote desktop application built to view and control a Windows 11 PC from an Apple iPad using Safari or an installed Progressive Web App (PWA).

LocalDesk delivers a fluid desktop experience with NVIDIA NVENC hardware acceleration, system audio streaming, full touch & trackpad control, modifier keys, bi-directional clipboard synchronization, and Windows system tray integration—with zero cloud servers, zero relays, and zero external subscriptions.

---

## ✨ Features

- **High-Framerate Video Streaming**: DXGI Desktop Duplication + NVIDIA NVENC hardware H.264 encoding targeting 60 FPS (steady-state frame encode latency ~5.7 ms).
- **Selectable Quality Presets**:
  - ⚡ **Smooth**: 720p @ 60 FPS (4 Mbps)
  - ⚖️ **Balanced**: 1080p @ 60 FPS (8 Mbps)
  - ✨ **Quality**: 1440p @ 30 FPS (14 Mbps)
- **Multi-Monitor Selection**: Dynamic display switching between connected physical monitors.
- **System Audio Streaming**: Windows WASAPI loopback capture encoded to Opus 48 kHz stereo via Concentus and streamed synchronously with video.
- **iPad Remote Control**:
  - Direct Touch mode (tap = click, long-press = right-click, 2-finger scroll, touch-drag).
  - Virtual Trackpad mode for precision desktop workflows.
  - External mouse, trackpad, and physical keyboard support.
  - On-screen modifier key toolbar (`Ctrl`, `Alt`, `Shift`, `Win`, `Esc`, `Tab`, `Ctrl+C/V/Z/A`).
- **Bi-directional Clipboard Sync**: Instant text copy and paste between Windows host and iPad via WebRTC DataChannel.
- **Windows System Tray App**: Running in notification area with click-to-copy pairing code, LAN URL, active session count, audio mute toggle, and exit.
- **Cryptographic Security**:
  - 8-character pairing code with 5-minute TTL and 5-attempt brute-force lockout.
  - 256-bit CSPRNG device tokens with instant session revocation.
  - Local HTTPS & WSS with DTLS-SRTP media encryption.
  - LAN-only binding (no cloud telemetry, no public relays).
- **Standalone PWA**: Fullscreen iPadOS Safari PWA installation with dark theme.

---

## 🏗️ Architecture

```
         Windows 11 Host (.NET 10)                         iPad Client (React 19 PWA)
┌─────────────────────────────────────────┐               ┌───────────────────────────┐
│ • DXGI Desktop Duplication Capture     │               │ • Fullscreen Video Stream │
│ • NVIDIA NVENC Hardware H.264 Encoder   │── RTP Video ─▶│ • Opus Audio Player       │
│ • WASAPI Loopback Audio + Opus Encoder  │── RTP Audio ─▶│ • Touch / Trackpad Input  │
│ • Win32 Input Injection (SendInput)     │◀─ DataChannel ─│ • Modifier Key Toolbar    │
│ • Win32 Native Clipboard Service        │◀─ DataChannel ─│ • Clipboard Sync Actions  │
│ • ASP.NET Core Kestrel (HTTPS & WSS)    │◀─ Signaling ──│ • Pairing & Reconnect UI  │
│ • Windows System Tray (NotifyIcon)      │               │ • Installable PWA Shell   │
└─────────────────────────────────────────┘               └───────────────────────────┘
                    ▲                                                   │
                    └──────────────── Home LAN Only ────────────────────┘
```

---

## 🚀 Quick Start

### Prerequisites
- **Host**: Windows 11 PC with .NET 10 SDK and NVIDIA GPU (RTX series recommended for NVENC).
- **Client**: iPad Air / Pro connected to the same home LAN.

### 1. Configure Windows Firewall
Run once in an elevated PowerShell session (Run as Administrator):
```powershell
powershell -ExecutionPolicy Bypass -File scripts/setup-firewall.ps1
```

### 2. Launch LocalDesk Host
Run the host application:
```powershell
$env:Path = "C:\Program Files\dotnet;$env:Path"
cd host/LocalDesk.Host
dotnet run
```
*Alternatively, generate a standalone release package using `scripts/publish-release.ps1` and double-click `Start-LocalDesk.cmd`.*

### 3. Connect from iPad Safari
1. Open Safari on your iPad and navigate to `https://<YOUR-PC-LAN-IP>:5443` (displayed in the console and tray menu).
2. Accept the local self-signed certificate warning.
3. Enter the 8-character pairing code (`XXXX-XXXX`) and tap **Pair & Connect**.
4. (Optional) Tap **Share → Add to Home Screen** in Safari to install as a standalone PWA.

---

## 🛠️ Development & Testing

### Running Host Unit Tests
```powershell
$env:Path = "C:\Program Files\dotnet;$env:Path"
dotnet test host/LocalDesk.Host.Tests/LocalDesk.Host.Tests.csproj
```
*(All 15 integration tests passing: NVENC performance, Opus encoding, native clipboard, coordinate mapping, pairing security, token revocation)*

### Building Frontend
```powershell
npm --prefix web run build
```

### Packaging Release
```powershell
powershell -ExecutionPolicy Bypass -File scripts/publish-release.ps1
```

---

## 📚 Documentation

- [AGENTS.md](AGENTS.md) — Agent coordination standards & milestone tracker
- [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) — System architecture breakdown
- [docs/SECURITY_REVIEW.md](docs/SECURITY_REVIEW.md) — Threat model & security analysis
- [docs/OPERATIONS.md](docs/OPERATIONS.md) — Operations, autostart & troubleshooting guide
- [docs/DECISIONS.md](docs/DECISIONS.md) — Architectural decision records (ADRs 001–007)
- [docs/PROGRESS.md](docs/PROGRESS.md) — Milestone completion log
- [docs/TEST_REPORT.md](docs/TEST_REPORT.md) — Verified test results & benchmarks
- [docs/HANDOFF.md](docs/HANDOFF.md) — Continuation record

---

## 📄 License

Private — All rights reserved.


### iPad external display, native touch and fullscreen (M7)

Implementation and a separate `release/LocalDesk-win-x64-ipad/` package are ready.
Install/enable the supported Windows Virtual Display Driver, start the new build
after exiting the old host, then select **Extend to iPad** and **Native touch**.
For an app-like fullscreen window, use Safari **Share > Add to Home Screen** and
open LocalDesk from that icon. **Fullscreen**, **Hide controls** and **Keyboard**
are available in-session. Physical iPad/driver acceptance remains **UNVERIFIED**.
See [setup, limitations and exact acceptance steps](docs/IPAD_DISPLAY.md).
