# Fly Runbook

## One-Time Setup

1. Add your DJI application key in `apps/android-bridge/app/src/main/AndroidManifest.xml`.
2. Build the Android bridge app:
   - `cd apps/android-bridge`
   - `.\gradlew.bat assembleDebug testDebugUnitTest`
3. Install the APK on the Android phone:
   - `apps/android-bridge/app/build/outputs/apk/debug/app-debug.apk`
   - or with ADB: `adb install -r apps/android-bridge/app/build/outputs/apk/debug/app-debug.apk`
4. Build the PC app:
   - `dotnet build apps/pc-control/PcControl.Wpf/PcControl.Wpf.csproj`
5. If Windows prompts for firewall access when the PC app starts listening, allow private-network access.

## Before You Fly

1. Charge the aircraft battery, remote controller, phone, and PC.
2. Confirm you are flying legally and in an appropriate open area.
3. Keep a pilot ready on the physical DJI controller at all times.
4. Remember that this V1 app is supervisory only:
   - no live video
   - no continuous stick control
   - no autonomous missions

## Startup Sequence

1. Power on the DJI remote controller.
2. Power on the original Mavic Mini.
3. Connect the Android phone to the controller in the normal DJI cable path.
4. Put the Android phone and the PC on the same reachable local network.
5. Start the PC app:
   - `dotnet run --project apps/pc-control/PcControl.Wpf/PcControl.Wpf.csproj`
6. In the PC app, note the advertised WebSocket endpoint shown in the Connection panel.
   - It should look like `ws://192.168.x.x:8787/ws`.
7. Start the Android bridge app on the phone.
8. Grant the requested Android permissions.
9. Paste the PC endpoint into the Android app and press `Connect`.

## Pre-Command Checks

Do not send any flight-affecting command until all of these are true:

1. The Android app reports that the DJI SDK registered successfully.
2. The Android app shows the socket connected to the PC.
3. The PC app shows the Android bridge connected.
4. The PC app shows `RC connected: True`.
5. The PC app shows `Aircraft connected: True`.
6. Telemetry is updating:
   - battery
   - satellites
   - altitude
   - flight mode

## Commands In V1

Supported commands:

- `refresh_status`
- `takeoff`
- `land`
- `rth`
- `capture_photo`
- `start_recording`
- `stop_recording`

## Recommended First Field Test

1. Connect everything and confirm telemetry only.
2. Test `refresh_status`.
3. Test camera commands while still on the ground.
4. Test `takeoff` only in a safe, legal, low-risk area.
5. Be ready to override on the physical controller immediately.
6. Test `land` and `rth` only after verifying stable telemetry and connection.

## If It Does Not Connect

1. Check that the PC app endpoint is not `127.0.0.1`.
2. Check that the phone can reach the PC over the same network.
3. Check that Windows Firewall allowed the PC app on private networks.
4. Check that the DJI app key was added correctly.
5. Check that the Android app has location, phone-state, and Bluetooth permissions.
6. Check that the controller-aircraft link is healthy without the PC system involved.
