# LocalDesk — Known Issues

## Open Issues

### CERT-001: Developer Certificate Untrusted on Client Devices
- **Severity**: Medium
- **Impact**: iPad Safari displays a certificate warning when accessing `https://<lan-ip>:5443` until the certificate/CA is trusted.
- **Remediation**: Use `mkcert` or generate a dedicated root CA profile for iPadOS installation (planned for M3/M6).

## Resolved Issues

### ENV-001: FFmpeg Not in PATH
- **Resolved**: Installed `BtbN.FFmpeg.GPL.Shared.8.0` via winget and added automatic discovery of `avcodec-62.dll` in `WebRtcManager.EnsureFFmpeg()`.

### BUILD-001: Target Framework Mismatch
- **Resolved**: Aligned `LocalDesk.Host.Tests` with `net10.0-windows` matching `LocalDesk.Host`.

### WEBRTC-001: SIPSorcery API Incompatibilities
- **Resolved**: Fixed `RTCIceCandidateInit`, static payload type IDs, and obsolete event hooks.
