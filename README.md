# DJI From PC Flight Control

First iteration of a `PC + Android` control system for the original DJI Mavic Mini.

## Architecture

- `apps/pc-control/PcControl.Wpf`: Windows WPF operator app in C#/.NET 10
- `src/PcControl.Protocol`: shared JSON message contract for the PC side
- `src/PcControl.Core`: WebSocket bridge server, operator state, and view models
- `apps/android-bridge`: Kotlin Android bridge app that owns DJI SDK integration

The PC app hosts a local WebSocket endpoint. The Android app connects to it, relays DJI telemetry, and executes supervisory commands such as `takeoff`, `land`, and `rth`.

## Local Tooling In This Workspace

- `.NET SDK 10.0.103` with Windows Desktop runtime
- `Node.js 24.10.0` / `npm 11.6.2`
- `Python 3.9.13`
- `Android Studio` at `C:\Program Files\Android\Android Studio`
- `Android SDK` at `C:\Users\stefa\AppData\Local\Android\Sdk`
- `ADB 37.0.0`

## Frameworks And Languages In This Repo

- `C# / .NET 10 / WPF` for the Windows operator application
- `Kotlin / Android` for the DJI bridge app
- `JSON over WebSocket` for PC-to-Android communication

Other frameworks available on this machine, but not used for V1, are `TypeScript/Node.js` and `Python`.

## Getting Started

1. Build and test the PC solution:
   - `dotnet test DjiFromPcFlightControl.slnx`
   - `dotnet build apps/pc-control/PcControl.Wpf/PcControl.Wpf.csproj`
2. Build the Android bridge:
   - Open `apps/android-bridge` in Android Studio, or run `.\gradlew.bat assembleDebug testDebugUnitTest`
3. Add your DJI app key in `apps/android-bridge/app/src/main/AndroidManifest.xml`.
4. Install the Android app from `apps/android-bridge/app/build/outputs/apk/debug/app-debug.apk`.
5. Start the PC app and use the endpoint it shows in the Connection section.
6. Enter that endpoint in the Android app and connect from the same network.

## What Works Now

- Windows app builds and tests pass
- Android bridge app builds and unit tests pass
- Local bridge simulation is available through `apps/bridge-simulator`
- A debug APK is produced at `apps/android-bridge/app/build/outputs/apk/debug/app-debug.apk`
- The PC bridge now listens on all interfaces and advertises a LAN-usable WebSocket endpoint

## Local Simulation

You can exercise the PC app on this machine without the phone or drone:

1. Start the WPF app:
   - `dotnet run --project apps/pc-control/PcControl.Wpf/PcControl.Wpf.csproj`
2. In a second terminal, start the simulator:
   - `dotnet run --project apps/bridge-simulator/PcControl.BridgeSimulator.csproj`
3. The simulator connects to `ws://127.0.0.1:8787/ws` by default and behaves like a fake Android bridge.
4. The PC app should show:
   - bridge connected
   - RC connected
   - aircraft connected
   - live telemetry
5. Try `Refresh Status`, `Takeoff`, `Land`, `Return To Home`, and the camera commands in the PC UI.

You can point the simulator at a different endpoint with:

- `dotnet run --project apps/bridge-simulator/PcControl.BridgeSimulator.csproj -- --endpoint=ws://192.168.x.x:8787/ws`

## Fly-Day Runbook

Use `docs/fly-runbook.md` for the full checklist. The short version is:

1. Power on the remote controller and the original Mavic Mini.
2. Connect the Android phone to the DJI controller as normal.
3. Put the phone and PC on the same local network, or use USB tethering/hotspot so the phone can reach the PC.
4. Start `PcControl.Wpf` on the PC and note the advertised `ws://.../ws` endpoint.
5. Start the Android bridge app, paste that endpoint, and connect.
6. Wait until the Android app shows RC and aircraft connected and the PC app shows telemetry.
7. Only then use supervisory commands such as `takeoff`, `land`, `rth`, or camera actions.

The first time the PC app listens on the network, Windows Defender Firewall may prompt for access. Allow it on your private network or the phone will not be able to connect.

## Current Scope

- Supervisory control only
- No live video
- No continuous stick control
- No waypoint/autonomous missions

See `docs/protocol.md` for the wire contract, `docs/fly-runbook.md` for operating steps, and `docs/workflows/` for the feature requirements, plan, and session record for this iteration.
