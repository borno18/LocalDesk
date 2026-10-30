# LocalDesk — Agent Coordination

## Project Identity

**LocalDesk** is a LAN-only, low-latency remote desktop application that streams
a Windows 11 desktop to an iPad via Safari or an installed PWA. It uses WebRTC
for transport, H.264 for video encoding, and WebRTC DataChannels for input.

## Before Modifying Code

Every agent (Antigravity, Codex, human) **must**:

1. Read this file (`AGENTS.md`).
2. Read `docs/PROJECT_SPEC.md` and `docs/ARCHITECTURE.md`.
3. Read `docs/PROGRESS.md` and `docs/HANDOFF.md`.
4. Run `git status` and review recent commits.
5. Identify the current milestone and its acceptance criteria.
6. Continue existing work — do not reimplement completed components.

## After Completing a Bounded Task

1. Run applicable tests (`dotnet test`, `npm run test`).
2. Record verified results in `docs/TEST_REPORT.md`.
3. Update `docs/PROGRESS.md` and `docs/KNOWN_ISSUES.md`.
4. Document architectural decisions in `docs/DECISIONS.md`.
5. Update `docs/HANDOFF.md` with the next exact task.
6. Commit changes with a descriptive message.

## Ownership Rules

- One implementation owner per component at a time.
- Do not edit files another agent is actively working on.
- Coordinate through `docs/HANDOFF.md`.

## Technical Standards

- **Host**: C# / .NET 10, ASP.NET Core, Windows APIs.
- **Frontend**: React, TypeScript, Vite, Tailwind CSS.
- **Protocol**: WebRTC (H.264 video, Opus audio, DataChannel input).
- **Security**: Local HTTPS, pairing codes, session tokens, encrypted transport.
- Strongly typed interfaces and explicit error handling throughout.
- No hardcoded credentials or silent security fallbacks.
- Never bypass UAC, Windows Firewall, or integrity protections.

## Milestone Sequence

| Milestone | Focus | Status |
|-----------|-------|--------|
| M0 | Foundation and feasibility | Complete |
| M1 | Video streaming | Complete |
| M2 | Remote input | Complete |
| M3 | Daily-use client | Complete |
| M4 | Performance | Complete |
| M5 | Audio and convenience | Complete |
| M6 | Security, packaging, reliability | Complete |

## Key Constraint

Never claim a feature works without testing it. If hardware or iPad testing
cannot be performed, mark the feature **UNVERIFIED** and provide exact manual
test instructions.

