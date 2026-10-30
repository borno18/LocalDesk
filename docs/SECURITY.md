# LocalDesk — Security

## Threat Model

### Trust Boundaries
1. **Host ↔ LAN**: Kestrel binds to specific LAN interface only
2. **LAN ↔ Client**: HTTPS + WSS + DTLS-SRTP encryption
3. **Client ↔ User**: Pairing code verification, session authorization

### Attack Surface
| Surface | Threat | Mitigation |
|---------|--------|------------|
| HTTPS port | Unauthorized access | Pairing required, rate limiting |
| WebSocket | Message injection | Session token validation |
| DataChannel | Malicious input | Message validation, coordinate bounds |
| Certificate | MITM | Fingerprint verification during setup |
| Pairing code | Brute force | Short expiry, attempt limits |

### Security Controls
1. TLS 1.2+ for all HTTP connections
2. DTLS-SRTP for WebRTC media and data
3. Pairing codes: 8 characters, 5-minute expiry, 5 attempts max
4. Device tokens: 256-bit random, stored with DPAPI
5. Session tokens: Required for all input commands
6. Input validation: Type, range, rate, size checks
7. No credential logging
8. Firewall: Allow only configured LAN port range
9. No elevated privileges required for MVP
10. Active session indicator on host

### Out of Scope (Will Not Implement)
- UAC bypass or secure desktop interaction
- Credential harvesting or keylogging
- Stealth access or persistence without user consent
- Antivirus or firewall disabling

