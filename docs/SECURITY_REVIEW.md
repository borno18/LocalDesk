# LocalDesk — Security Review & Threat Model

## 1. Executive Summary

LocalDesk is an authenticated, encrypted, LAN-only remote desktop streaming solution designed specifically to view and control a Windows 11 host from iPadOS Safari. This document details the security posture, threat model, cryptographic controls, and validation procedures implemented across the application.

---

## 2. Threat Model (STRIDE)

| Threat Category | Potential Attack Vector | LocalDesk Mitigation | Status |
|-----------------|------------------------|----------------------|--------|
| **Spoofing** | Rogue client claiming to be an authorized iPad on LAN | Ephemeral cryptographic pairing code (8 chars, 5-min TTL, 5-attempt lockout); issuance of 256-bit CSPRNG token (`PairingService.cs`). | **Mitigated** |
| **Tampering** | Man-in-the-middle on LAN altering video, audio, or input | TLS 1.3 for HTTPS / WSS signaling; DTLS-SRTP for all WebRTC audio/video and DataChannel packets. | **Mitigated** |
| **Repudiation** | Client disputing remote keystroke or click injection | All pairing, authorization, and session lifecycle events logged to host console with client IDs and timestamps. | **Mitigated** |
| **Information Disclosure** | Passive LAN eavesdropper snooping desktop screen or microphone | End-to-end encryption via WebRTC DTLS; token revocation endpoint (`POST /api/pairing/revoke`); tokens never printed in plaintext logs. | **Mitigated** |
| **Denial of Service** | Rogue device brute-forcing pairing codes | 5-attempt limit locks the current code immediately; invalid JSON or oversized messages (>1KB for input, >64KB for clipboard) discarded without host crash. | **Mitigated** |
| **Elevation of Privilege** | Attacker attempting to bypass UAC or inject SYSTEM commands | DXGI Desktop Duplication does not run on Secure Desktop; input injected via `SendInput` runs strictly at the interactive user's Windows integrity level; no UAC bypasses. | **Mitigated** |

---

## 3. Cryptographic Controls & Architecture

### Pairing & Session Tokens
- **Pairing Codes**: Generated using `RandomNumberGenerator.Fill` from character set `ABCDEFGHJKLMNPQRSTUVWXYZ23456789` (unambiguous, no `O/0`, `1/I`). 8 characters formatted as `XXXX-XXXX`.
- **Token Entropy**: 256-bit (32 bytes) CSPRNG hexadecimal strings (`Convert.ToHexString`).
- **Token Invalidation**: Immediate session termination upon revocation (`POST /api/pairing/revoke` or host tray exit), instantly closing both WebRTC and WebSocket channels.

### Input Bounds & Protocol Sanitization
- Pointer coordinates are normalized `[0.0, 1.0]` floats clamped via `Math.Clamp` before multiplying by physical display resolution (`CoordinateMapper.cs`).
- Remote mouse events validate button types (`left`, `right`, `middle`) and states (`down`, `up`).
- Keyboard inputs validate against standardized web `code` identifiers before mapping to Win32 Virtual Key codes (`InputService.cs`).

### Network Perimeter & Firewall
- Inbound Windows Defender Firewall rules created strictly for **Private** and **Domain** network profiles (`scripts/setup-firewall.ps1`).
- Public network profile is excluded by default.
- No cloud relay, STUN/TURN public servers, or third-party telemetries are contacted.

---

## 4. Verification Evidence
- 15 automated integration tests passing (`dotnet test`):
  - Cryptographic token generation and 256-bit length check.
  - 5-attempt lockout on pairing brute force.
  - Instant session termination and token invalidation on revocation.
  - Coordinate normalization and bounds checking.
  - Input protocol message size and malformed JSON safety.

