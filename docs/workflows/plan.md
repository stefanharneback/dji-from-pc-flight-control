# Plan

- Date: `2026-03-14`
- Work item (Feature/Story/Task): `Initial V1 scaffold for PC supervisory control + Android bridge`
- Owner: `Stefan / Codex`
- Links: `docs/workflows/feature-requirements.md`, `docs/protocol.md`

## Goal
- Create a usable repository foundation for a Windows WPF control panel, a testable PC bridge server, and a Kotlin Android bridge shell sharing one explicit protocol.

## Scope
- In scope:
  - `.NET 10` solution, protocol library, core bridge server, WPF operator UI, and tests
  - Android bridge project skeleton and protocol-aligned Kotlin source layout
  - Documentation for the feature and the wire contract
- Out of scope:
  - Real-hardware validation
  - Live video
  - Stick control

## Assumptions / Dependencies
- Original `DJI Mavic Mini`
- Android bridge will use legacy DJI Mobile SDK V4-era integration
- Android toolchain is not yet installed in this workspace
- PC will host the WebSocket server and Android will act as the client
- Field use requires the PC bridge to be reachable from the Android phone over the local network

## Tasks & Milestones
1. [x] Create workflow docs and the shared protocol definition.
2. [x] Create the .NET solution with protocol, core, WPF, and test projects.
3. [x] Implement the PC bridge server, operator state model, and WPF command dashboard.
4. [x] Add Android bridge project skeleton and command-routing structure.
5. [x] Run .NET tests and record build limitations for Android.
6. [x] Install Android Studio / SDK tooling, generate the Gradle wrapper, and verify the Android debug build plus unit tests.
7. [x] Fix the PC bridge to advertise a LAN-usable endpoint instead of loopback-only.

## Verification Plan
- Lint: `Not configured in V1`
- Typecheck: `dotnet build` / `dotnet test` / `.\gradlew.bat assembleDebug testDebugUnitTest`
- Tests: protocol tests + bridge server integration tests + Android bridge unit tests
- Manual checks: run WPF app, verify advertised LAN endpoint, connect a simulated client, inspect telemetry and command results

## Risks & Mitigations
- DJI Mobile SDK V4 is legacy: keep Android integration isolated behind `DjiFacade`
- Android tooling drift: pin the generated Gradle wrapper and document the installed SDK/JBR setup
- Supervisory control still touches flight operations: disable buttons when bridge/aircraft state is not healthy
- PC loopback-only hosting would block the phone: listen on all interfaces and advertise a resolved LAN IP

## Exit Criteria / Definition of Done
- PC solution builds and tests cleanly
- WPF app exposes the V1 commands and live state placeholders
- Android bridge skeleton reflects the same protocol and command set
- Documentation captures protocol, scope, and known limits
- Android debug build and unit tests pass locally
- The PC app exposes a phone-reachable WebSocket endpoint

## Artifacts to Update
- Requirements
- Session log
- Retrospective / notes
- ADR / architecture (if affected)
