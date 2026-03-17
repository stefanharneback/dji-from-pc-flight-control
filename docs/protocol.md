# PC <-> Android Bridge Protocol

Protocol version: `1`

Transport: `WebSocket`

- PC hosts: `ws://<pc-ip>:8787/ws`
- Android bridge connects as the client

Every message is a JSON envelope:

```json
{
  "protocolVersion": 1,
  "type": "telemetry",
  "payload": {}
}
```

## Message Types

- `hello`
- `heartbeat`
- `connection_state`
- `telemetry`
- `command_request`
- `command_result`
- `error`

## Payloads

### `hello`

Sent by both sides after the WebSocket is established.

```json
{
  "role": "android-bridge",
  "deviceName": "Pixel 7",
  "appVersion": "0.1.0",
  "supportedCommands": [
    "refresh_status",
    "takeoff",
    "land",
    "rth",
    "capture_photo",
    "start_recording",
    "stop_recording"
  ],
  "timestampUtc": "2026-03-14T12:00:00Z"
}
```

### `heartbeat`

```json
{
  "timestampUtc": "2026-03-14T12:00:00Z"
}
```

### `connection_state`

```json
{
  "bridgeConnected": true,
  "rcConnected": true,
  "aircraftConnected": true,
  "homePointSet": true,
  "aircraftModel": "Mavic Mini",
  "statusMessage": "Ready",
  "timestampUtc": "2026-03-14T12:00:00Z"
}
```

### `telemetry`

```json
{
  "rcConnected": true,
  "aircraftConnected": true,
  "batteryPercent": 82,
  "satelliteCount": 13,
  "altitudeMeters": 4.2,
  "flightMode": "GPS",
  "homePointSet": true,
  "timestampUtc": "2026-03-14T12:00:00Z"
}
```

### `command_request`

Commands supported in V1:

- `refresh_status`
- `takeoff`
- `land`
- `rth`
- `capture_photo`
- `start_recording`
- `stop_recording`

```json
{
  "requestId": "7d8170837e8a4ee48f9798bbfd959a09",
  "command": "takeoff",
  "timestampUtc": "2026-03-14T12:00:00Z"
}
```

### `command_result`

```json
{
  "requestId": "7d8170837e8a4ee48f9798bbfd959a09",
  "command": "takeoff",
  "success": true,
  "errorCode": null,
  "message": "Takeoff accepted by DJI SDK.",
  "timestampUtc": "2026-03-14T12:00:02Z"
}
```

### `error`

```json
{
  "requestId": "7d8170837e8a4ee48f9798bbfd959a09",
  "code": "unsupported_command",
  "message": "The bridge does not support command 'foo'.",
  "timestampUtc": "2026-03-14T12:00:00Z"
}
```

## Behavioral Rules

- Reject envelopes whose `protocolVersion` does not equal `1`.
- `command_result.requestId` must match the originating `command_request.requestId`.
- Android should send `connection_state` and `telemetry` immediately after `hello`.
- Android should continue sending `heartbeat` even when aircraft telemetry is unchanged.
- PC should treat bridge disconnect as a loss of supervisory control and disable flight/camera commands immediately.
