# Feature Requirements

## Metadata
- Feature ID: `DJI-PC-V1`
- Title: `PC supervisory control for original DJI Mavic Mini via Android bridge`
- Date: `2026-03-14`
- Owner: `Stefan / Codex`
- Status: `Implemented`

## Goal
Provide a first-iteration Windows operator app that can supervise and issue a small set of safe commands to an original DJI Mavic Mini through an Android bridge app.

## User Story
As a drone operator, I want a PC dashboard that shows aircraft status and sends high-level commands through an Android bridge, so that I can supervise the aircraft from a desktop without depending on a direct Windows DJI SDK path.

## In Scope
- Windows WPF operator app in C#/.NET
- Android bridge app skeleton in Kotlin
- JSON WebSocket protocol between the apps
- Supervisory commands and telemetry/status display
- Automated tests for the PC-side protocol and bridge behavior

## Out of Scope
- Continuous joystick/stick control
- Live video streaming
- Autonomous missions or waypoint programming
- Direct Windows-to-drone DJI SDK integration

## Functional Requirements
1. The PC app shall host a WebSocket endpoint and accept one Android bridge connection.
2. The Android bridge shall send `hello`, `connection_state`, `telemetry`, and `heartbeat` messages to the PC.
3. The PC app shall issue V1 supervisory commands and display their results and connection state.

## Acceptance Criteria
1. Given the Android bridge is connected, when it sends telemetry and connection-state messages, then the PC UI updates status, battery, GPS, altitude, flight mode, and log output.
2. Given the operator clicks a supported command in the PC app, when the Android bridge returns a result, then the PC UI shows success/failure and disables unsafe commands when the bridge or aircraft is unavailable.

## Edge Cases and Failure Modes
- Android bridge disconnects while a command is pending
- Aircraft disconnected but RC still present
- Unsupported or malformed protocol message
- Command timeout from the Android bridge

## Data Model Impact
- New tables/fields: `None`
- Migration required: `No`
- Backfill required: `No`

## API/Interface Impact
- Endpoints changed or added: `WebSocket endpoint /ws on the PC app`
- Request/response schema changes: `New protocol envelopes and payloads defined in docs/protocol.md`

## Validation and Security
- Input validation rules: reject unsupported protocol versions, unknown commands, and malformed JSON envelopes
- Auth rules: none in V1; intended for local operator-controlled networks only
- Ownership/authorization rules: single Android bridge session at a time

## Testing Plan
- Unit: protocol serialization, operator state transitions, command gating
- Integration: PC bridge server command round-trip with a simulated Android bridge client
- Manual scenarios: connect/disconnect bridge, command success/failure, telemetry refresh

## Rollback Plan
Delete the new scaffold and revert to an empty repository state; no persistent data or migrations are introduced.

## Open Questions
- Confirm the exact Android device/OS version selected for field testing with DJI Mobile SDK V4.
- Confirm the DJI application key and the sideload/install flow once Android tooling is installed.
