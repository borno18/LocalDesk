# LocalDesk — Architecture

## 1. System Overview

```
┌────────────────────────────────────────────┐
│            Windows Host (.NET 10)           │
│                                            │
│  ┌──────────┐  ┌──────────┐  ┌──────────┐ │
│  │ DXGI     │  │ NVENC/SW │  │ WebRTC   │ │
│  │ Capture  │─▶│ Encoder  │─▶│ Transport│─┼──▶ LAN
│  └──────────┘  └──────────┘  └──────────┘ │
│                                    ▲       │
│  ┌──────────┐  ┌──────────┐       │       │
│  │ SendInput│◀─│ Input    │◀──────┘       │
│  │ (Win32)  │  │ Handler  │  DataChannel  │
│  └──────────┘  └──────────┘               │
│                                            │
│  ┌──────────┐  ┌──────────┐  ┌──────────┐ │
│  │ Kestrel  │  │ Pairing  │  │ Session  │ │
│  │ HTTPS/WS │  │ Service  │  │ Manager  │ │
│  └──────────┘  └──────────┘  └──────────┘ │
│                                            │
│  ┌──────────┐                              │
│  │ Tray UI  │                              │
│  └──────────┘                              │
└────────────────────────────────────────────┘
         │ HTTPS / WSS / WebRTC (DTLS-SRTP)
         ▼
┌────────────────────────────────────────────┐
│          iPad Safari / PWA                  │
│                                            │
│  ┌──────────┐  ┌──────────┐  ┌──────────┐ │
│  │ WebRTC   │  │ Video    │  │ Touch &  │ │
│  │ Client   │  │ Renderer │  │ Keyboard │ │
│  └──────────┘  └──────────┘  └──────────┘ │
│                                            │
│  ┌──────────┐  ┌──────────┐  ┌──────────┐ │
│  │ Signal   │  │ Input    │  │ Connect  │ │
│  │ Client   │  │ Protocol │  │ UI       │ │
│  └──────────┘  └──────────┘  └──────────┘ │
└────────────────────────────────────────────┘
```

## 2. Host Modules

| Module | Responsibility | Implementation |
|--------|---------------|----------------|
| `CaptureService` | Capture desktop frames | DXGI Desktop Duplication |
| `DisplayManager` | Enumerate monitors and resolutions | Win32 / DXGI |
| `IVideoEncoder` | Encode frames to H.264 | Interface |
| `NvencEncoder` | Hardware H.264 encoding | NVIDIA NVENC |
| `SoftwareEncoder` | Software H.264 fallback | FFmpeg/libx264 |
| `WebRtcService` | WebRTC peer connection management | SIPSorcery |
| `AudioService` | System audio capture | WASAPI loopback |
| `InputService` | Apply authorized remote inputs | Win32 SendInput |
| `CoordinateMapper` | Transform normalized coords to screen | Math |
| `PairingService` | Device pairing flow | ASP.NET Core |
| `SessionManager` | Connection state and authorization | .NET |
| `SignalingHandler` | WebSocket SDP/ICE exchange | ASP.NET Core WebSocket |
| `HostServer` | Serve PWA and signaling | Kestrel HTTPS |
| `TrayApplication` | Local user controls | WinForms tray |

## 3. Video Pipeline

```
Windows Desktop (4K 160Hz monitor)
        │
        ▼
DXGI Desktop Duplication
  (GPU texture, ID3D11Texture2D)
        │
        ▼
GPU Processing (optional scale/convert)
  (D3D11 compute or pixel shader)
        │
        ▼
NVENC H.264 Encoding
  (Constrained Baseline, low-latency preset)
  (Input: GPU texture or NV12 buffer)
        │
        ▼
H.264 NAL Units
        │
        ▼
RTP Packetization (SIPSorcery)
        │
        ▼
DTLS-SRTP over UDP (WebRTC)
        │
        ▼
iPad Safari Hardware Decoder
        │
        ▼
<video> element render
```

### Key Design Decisions

1. **GPU-resident frames**: DXGI provides ID3D11Texture2D on GPU. If NVENC
   accepts D3D11 textures directly, frames never touch CPU memory.
2. **Constrained Baseline**: Required for Safari WebRTC interop. No B-frames.
3. **Low-latency encoding**: Zero-latency preset, no lookahead, single slice.
4. **Keyframe interval**: Every 2 seconds (or on demand for error recovery).

## 4. Input Protocol

Transport: WebRTC DataChannel (ordered, reliable for buttons/keys;
unordered for pointer moves).

### Message Types

```typescript
// Pointer movement (unreliable channel OK)
{ "type": "pointer.move", "x": 0.45, "y": 0.72 }

// Button press/release (reliable, ordered)
{ "type": "pointer.button", "button": "left"|"right"|"middle", "state": "down"|"up" }

// Scroll
{ "type": "pointer.scroll", "deltaX": 0, "deltaY": -120 }

// Keyboard (reliable, ordered)
{ "type": "keyboard.key", "code": "KeyA", "state": "down"|"up" }

// Keyboard with modifiers context
{ "type": "keyboard.key", "code": "KeyC", "state": "down",
  "modifiers": { "ctrl": true, "shift": false, "alt": false, "meta": false } }
```

All coordinates are normalized 0.0–1.0 relative to the captured display.

### Validation Rules
- `x`, `y` must be in [0.0, 1.0]
- `button` must be one of: left, right, middle
- `state` must be: down, up
- `code` must be a valid KeyboardEvent.code value
- Maximum message size: 1 KB
- Rate limit: 1000 messages/second per channel

## 5. Signaling Flow

```
iPad                        Windows Host
  │                              │
  │──── HTTPS GET /           ──▶│  Serve PWA
  │◀─── HTML/JS/CSS          ───│
  │                              │
  │──── WSS /signal           ──▶│  WebSocket upgrade
  │                              │
  │──── { type: "pair",       ──▶│  Pairing request
  │       code: "ABCD-1234" }    │
  │◀─── { type: "paired",    ───│  Issue device token
  │       token: "..." }         │
  │                              │
  │──── { type: "offer",      ──▶│  SDP offer
  │       sdp: "..." }          │
  │◀─── { type: "answer",    ───│  SDP answer
  │       sdp: "..." }          │
  │                              │
  │◀──▶ ICE candidates        ◀▶│  ICE exchange
  │                              │
  │════ WebRTC Media (H.264) ═══│  Encrypted video
  │════ WebRTC DataChannel   ═══│  Input messages
```

## 6. Security Architecture

1. **Transport**: All HTTP is HTTPS. WebRTC uses DTLS-SRTP.
2. **Certificate**: Self-signed CA installed on iPad for local trust.
3. **Pairing**: 8-character code, 5-minute expiry, 5 attempt limit.
4. **Device tokens**: 256-bit random, stored encrypted on Windows (DPAPI).
5. **Sessions**: Token required for WebRTC negotiation. Input only accepted
   from authorized sessions.
6. **Network**: Kestrel bound to specific LAN interface. Firewall allows
   only the configured port range.

## 7. Frontend Architecture

```
src/
├── App.tsx                 — Router and layout
├── pages/
│   ├── ConnectPage.tsx     — Pairing and connection
│   └── DesktopPage.tsx     — Remote desktop view
├── components/
│   ├── RemoteScreen.tsx    — Video element and touch handling
│   ├── FloatingToolbar.tsx — Collapsible control bar
│   ├── VirtualTrackpad.tsx — Trackpad mode overlay
│   ├── KeyboardOverlay.tsx — Virtual keyboard + modifiers
│   └── ConnectionStats.tsx — Stream diagnostics
├── hooks/
│   ├── useWebRTC.ts        — WebRTC connection lifecycle
│   ├── useRemoteInput.ts   — Touch/keyboard event mapping
│   └── useSignaling.ts     — WebSocket signaling
├── services/
│   ├── signaling.ts        — Signaling protocol
│   └── inputProtocol.ts    — Input message encoding
└── types/
    └── protocol.ts         — Shared type definitions
```



## 8. M7 implementation additions

The shipped frontend currently keeps connection/toolbar logic in App.tsx;
remoteInput.ts supplies testable video-coordinate mapping and contact IDs.
Native touch travels over the existing ordered input DataChannel to
InputProtocol and TouchInjectionService. Windows input is scoped to the selected
monitor's physical desktop bounds. Per-client held keys/buttons/contacts are
released when the channel/session disappears, and replies target that client.

DisplayManager combines fresh Windows monitor enumeration with DXGI output
lookup. CaptureService creates its D3D device on the selected adapter, keeps
monitor identity through retries, and serializes capture/reconfiguration.
Indirect monitors can use logged GDI compatibility capture. Quality presets
bound dimensions while retaining source aspect ratio; the iPad preset is
1728x1200 at a 60 FPS target (virtual-display performance UNVERIFIED).

VirtualDisplayService wraps saved Windows topology query/apply/restore; it
requires the separately installed supported driver. WebRtcManager serializes
extension ownership and restores on disconnect/revocation. All sessions still
share one stream/display/profile. /api/settings/* requires a pairing bearer
credential; display-mode changes additionally require a live session.

The packaged client is preferred over the development web/dist directory.
LocalDesk:Port defaults to 5443; LocalDesk__Port=55443 supports isolated testing.
See IPAD_DISPLAY.md for setup, recovery and hardware acceptance.
