# Session Log

## 2026-03-14

### Goal
- Move the V1 scaffold from documentation-only Android assumptions to a locally buildable, installable PC + Android system.

### Work Completed
- Installed Android Studio, Android SDK command-line tools, platform tools, and build/platform packages.
- Generated the Gradle wrapper for `apps/android-bridge`.
- Fixed the Android SDK path configuration in `local.properties`.
- Corrected DJI Mobile SDK 4.18 API usage in `LegacyDjiFacade.kt`.
- Built the Android debug APK and ran Android unit tests successfully.
- Fixed the PC bridge default binding so the Android device can connect over the network.
- Added a runnable `.NET` bridge simulator for local UI testing without Android or DJI hardware.
- Added an operator runbook for flight-day startup and verification.

### Verification
- `dotnet test DjiFromPcFlightControl.slnx`
- `dotnet build apps/pc-control/PcControl.Wpf/PcControl.Wpf.csproj`
- `cd apps/android-bridge && .\gradlew.bat assembleDebug testDebugUnitTest`
- `dotnet run --project apps/bridge-simulator/PcControl.BridgeSimulator.csproj` against the real WPF app on `ws://127.0.0.1:8787/ws`

### Artifacts
- Android APK: `apps/android-bridge/app/build/outputs/apk/debug/app-debug.apk`
- Runbook: `docs/fly-runbook.md`

### Remaining Open Items
- Add the real DJI app key in `apps/android-bridge/app/src/main/AndroidManifest.xml`.
- Install the APK on a real Android phone and bench-test with the actual controller and aircraft.
- Validate the advertised PC endpoint on the real network used for field operation.
