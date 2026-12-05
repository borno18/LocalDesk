# LocalDesk

**View and control your Windows 11 desktop from an iPad over your local network.**

LocalDesk is a self-hosted remote desktop for iPad Safari. The Windows host serves the web app, streams the selected display and system audio over WebRTC, and receives touch, trackpad, and keyboard input. The PC and iPad connect directly on the same network without a cloud account or relay.

`Windows 11` · `iPadOS Safari / PWA` · `.NET 10` · `React 19` · `WebRTC`

[Screenshots](#screenshots) · [Quick start](#quick-start) · [Architecture](#architecture) · [Verification](#verification) · [Documentation](#documentation)

## What you can do

| Feature | Experience |
| --- | --- |
| **View your desktop** | Switch between Windows monitors and choose a quality preset from the iPad. |
| **Control Windows** | Use touch as a mouse, switch to the on-screen trackpad, or connect a physical keyboard or pointer. The in-session toolbar provides modifier keys and shortcuts. |
| **Hear and copy** | Stream Windows system audio and copy text between the PC and iPad in either direction. |
| **Connect from Safari** | Pair with a short-lived code from the Windows host. Add LocalDesk to the Home Screen to launch it as a web app. |
| **Try a second display** | The experimental extension mode uses a separately installed Windows virtual display driver. It adds native multitouch, a software keyboard, and immersive viewing controls. Physical-device acceptance is pending. |

## Screenshots

These previews show the LocalDesk web client in a tablet-sized Chrome viewport. The pairing code is an example. Connected views use a simulated host and a sample WebRTC stream.

![LocalDesk connected with Extend to iPad and Native touch selected, showing a sample workspace and the keyboard shortcut bar](docs/screenshots/extended-desktop.png)

| Pair with Windows | Hide session controls |
| --- | --- |
| ![LocalDesk pairing dialog with an example code, device name field, and Pair & Connect button](docs/screenshots/pair-with-windows.png) | ![Sample workspace in immersive mode with only the Controls button visible](docs/screenshots/immersive-desktop.png) |

## Download

[**Download LocalDesk v1.0.0 for Windows 11 x64**](https://github.com/borno18/LocalDesk/releases/download/v1.0.0/LocalDesk-v1.0.0-win-x64.zip) · [Release notes and checksum](https://github.com/borno18/LocalDesk/releases/tag/v1.0.0)

Extract the ZIP and follow the [installation guide](docs/DOWNLOAD.md). The ZIP includes the Windows host, .NET runtime, and web app. First-time setup installs the remaining dependencies and configures local HTTPS.

## Quick start

You need a **Windows 11 x64 PC**, the **.NET 10 SDK**, and **Node.js 22.12 or later** on the host. Use an iPad with Safari on the same trusted LAN. Install the FFmpeg 8 shared build for H.264 encoding. A compatible NVIDIA GPU enables NVENC acceleration, with FFmpeg software encoding as a fallback.

### 1. Build the Windows host and web app

From PowerShell 7:

```powershell
git clone https://github.com/borno18/LocalDesk.git
cd LocalDesk
winget install --id BtbN.FFmpeg.GPL.Shared.8.0 --exact
npm.cmd --prefix web ci
.\scripts\publish-release.ps1 -KeepRunningHost
```

The package is written to `release/LocalDesk-win-x64/`. Set up an HTTPS certificate for the LAN host address and trust its issuing CA on the iPad. For a custom certificate, configure the Kestrel settings below in the PowerShell session that will start LocalDesk.

```powershell
$env:ASPNETCORE_Kestrel__Certificates__Default__Path = 'C:\path\to\localdesk.pfx'
$env:ASPNETCORE_Kestrel__Certificates__Default__Password = Read-Host 'Certificate password' -MaskInput
```

### 2. Start the host and pair

1. From an administrator PowerShell session in the repository, run `.\scripts\setup-firewall.ps1` once to add the project's Windows Firewall rules for the default port.
2. From your regular PowerShell session, run `.\release\LocalDesk-win-x64\Start-LocalDesk.cmd`. The host prints its HTTPS LAN address and pairing code.
3. Open that address in iPad Safari, enter the code, and tap **Pair & Connect**.
4. To launch LocalDesk from the Home Screen, use Safari’s **Share → Add to Home Screen**.

Use LocalDesk on a trusted LAN and leave router port forwarding disabled for the host. For extended display setup, follow the [virtual driver and iPad guide](docs/IPAD_DISPLAY.md).

## Architecture

```mermaid
flowchart LR
    subgraph PC["Windows 11 host"]
        Screen["DXGI desktop capture"] --> Video["H.264 · NVENC / FFmpeg"]
        Sound["WASAPI loopback"] --> Audio["Opus"]
        Input["Win32 mouse, keyboard, and touch"]
        Server["Kestrel · HTTPS / WSS"]
    end
    subgraph Tablet["iPad Safari / Home Screen web app"]
        Client["React + TypeScript"]
    end
    Video -->|WebRTC video| Client
    Audio -->|WebRTC audio| Client
    Client -->|WebRTC DataChannel| Input
    Server <-->|Web app, pairing, and signaling| Client
```

The host uses ASP.NET Core and SIPSorcery. Pairing codes expire after five minutes, and the host can revoke active device sessions. HTTPS protects signaling, and WebRTC encrypts media and input in transit. See the [architecture](docs/ARCHITECTURE.md) and [security model](docs/SECURITY_REVIEW.md) for details.

## Verification

| Check | Result |
| --- | --- |
| Windows host tests | 27 passed |
| Web client tests and production build | 4 passed, build succeeded |
| Recorded NVENC benchmark | **5.71 ms** average per 1080p frame on an RTX 5070, measured at the encoder |
| Real iPad and virtual display driver | **UNVERIFIED** for display extension, native touch, fullscreen, software keyboard/IME, and sustained performance |

To reproduce the automated checks from the repository root after installing the web dependencies:

```powershell
dotnet test host/LocalDesk.Host.Tests/LocalDesk.Host.Tests.csproj
npm.cmd --prefix web run test
npm.cmd --prefix web run build
```

The [test report](docs/TEST_REPORT.md) documents the measurements and fixture coverage. The [physical-device checklist](docs/IPAD_DISPLAY.md#verification-status-and-exact-device-acceptance-test) covers driver setup, mixed DPI and touch, Safari behavior, and a 30-minute session.

## Documentation

| Guide | Covers |
| --- | --- |
| [Operations](docs/OPERATIONS.md) | Host launch, firewall setup, and troubleshooting |
| [iPad display and touch](docs/IPAD_DISPLAY.md) | Virtual driver, Home Screen setup, and device acceptance |
| [Architecture decisions](docs/DECISIONS.md) | Design choices behind capture, input, and session handling |
| [Project status](docs/PROGRESS.md) | Completed milestones and remaining device checks |
| [Known issues](docs/KNOWN_ISSUES.md) | Compatibility and reliability limits |

## License

All rights reserved.
