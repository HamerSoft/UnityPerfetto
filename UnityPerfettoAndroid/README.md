# UnityPerfettoAndroid

Android host app + `:perfetto-bindings` library for UnityPerfetto.

## Modules

- `:app` - demo host app (depends on `:perfetto-bindings`)
- `:perfetto-bindings` - Android/Kotlin JNI bindings (AAR)

## Build

```bash
cd UnityPerfettoAndroid
./gradlew :perfetto-bindings:assembleDebug
./gradlew :app:assembleDebug
```

## Regular Android APK (Unity Build window / Build Profile, Unity 6 / UnityPerfettoMono)

A plain Unity-built APK gets the same on-device Perfetto smoke example, without the Android host app or UaaL export.

- Wiring is gated by the scripting define `HAMERSOFT_PERFETTO` (enabled by default for Android in `UnityPerfettoMono/ProjectSettings/ProjectSettings.asset`).
- When the define is present, `Assets/Editor/PerfettoBuildProcessor.cs` (`IPreprocessBuildWithReport` / `IPostprocessBuildWithReport`) runs on every normal Android player build and checks the define, enabled scenes, and Android `libunityperfetto.so` plugin. The runtime `PerfettoAndroidSmoke` bootstrap (`RuntimeInitializeOnLoadMethod`) also compiles in.
- The UaaL-only `PerfettoCrossBoundaryReceiver`, its "Cross-boundary validation (host -> Unity)" UI card, and host metric reporting are gated by `HAMERSOFT_PERFETTO_UAAL`. `UaaLExport.ExportTo` adds both defines only while exporting the Android Gradle project, then restores the project defines; regular APK builds do not include the receiver or dead host-SendMessage UI.
- When `HAMERSOFT_PERFETTO` is absent, the processor and smoke scripts compile out, so nothing is wired up.
- Open `UnityPerfettoMono`, select **File > Build Profiles > Android** (or Build Settings > Android), and press **Build** to an `.apk` path. No custom menu is needed.
- Backup batch entrypoint: `Hamersoft.UnityPerfetto.Editor.UaaLExport.BuildApkBatch` (menu `UnityPerfetto/Android/Build APK (Dev)`), default output `Builds/Android/UnityPerfettoMono.apk`.

On-device smoke:

```bash
adb install -r Builds/Android/UnityPerfettoMono.apk
# Tap "Emit Marker (Perfetto.Instant)", then "Stop & Save Trace"
adb shell ls /sdcard/Android/data/com.hamersoft.unityperfetto/files/*.pftrace
adb pull /sdcard/Android/data/com.hamersoft.unityperfetto/files/unityperfetto-<timestamp>.pftrace
```

Note: the standalone APK and UaaL host app share the application id `com.hamersoft.unityperfetto`, so install one at a time on the same device.

## Unity as a Library (UaaL) integration (Unity 6 / UnityPerfettoMono)

The host app can optionally include a Unity-exported `unityLibrary` module.

### 1. Export from Unity (Unity 6 project)

From the Unity editor (open `UnityPerfettoMono/`):

- Menu: `UnityPerfetto/UaaL/Create Android UaaL Build Profile` (creates `Assets/Settings/Build Profiles/AndroidUaaL.asset`)
- Menu: `UnityPerfetto/UaaL/Export Android Gradle Project`

Or batchmode:

```bash
/home/plcbo/Unity/Hub/Editor/6000.4.11f1/Editor/Unity \
  -batchmode -nographics -quit \
  -projectPath UnityPerfettoMono \
  -executeMethod Hamersoft.UnityPerfetto.Editor.UaaLExport.ExportBatch \
  -logFile /tmp/unity-uaal-export.log
```

Optional export path override:
- arg: `-uaalExportPath <path>`
- env: `UNITYPERFETTO_UAAL_EXPORT_PATH=...`

Default export location: `UnityPerfettoAndroid/unityLibraryExport/` (Gradle root containing `unityLibrary/`).

### 2. Build the Android host with Unity

`settings.gradle.kts` auto-includes `:unityLibrary` when `UnityPerfettoAndroid/unityLibraryExport/unityLibrary` exists.
`app/build.gradle.kts` adds `implementation(project(":unityLibrary"))` when present.

Manual override:

```bash
./gradlew :app:assembleDebug -PunityLibraryDir=/absolute/path/to/unityLibrary
```

### 3. On-device cross-boundary validation UI

With the UaaL export present, `MainActivity` shows a **Cross-Boundary Validation** card:

- **Run Full UaaL Cross-Boundary Smoke (3 samples)** starts the trace, launches Unity, sends 3 `Perfetto.beginAsync` cookies via `UnityPlayer.UnitySendMessage("PerfettoCrossBoundary", "CrossBoundaryMarker", "category|trackId|sentMonotonicNs|spanName")`, saves the `.pftrace`, and returns to the host UI.
- **Measure Cross-Boundary Latency** sends a single cookie (retrying until Unity is loaded) and displays the result.

Unity's `PerfettoCrossBoundaryReceiver` compares the host `System.nanoTime()` timestamp with its monotonic clock on receipt, ends the async span, and reports metrics back to `UaaLMetrics` (via `AndroidJavaClass`):

- Host-press -> Unity-detected latency (last, avg, min, max in ms/us)
- Unity detection work time
- Async span name + cookie + `EndAsync` result
- FPS, frame time, Mono heap, GC total memory
- Saved trace path/status/size and Perfetto `lastError`

The same latency, runtime metrics, and host send time are recorded as Perfetto counters (`uual.cross_boundary_latency_us`, `uual.work_us`, `uual.fps`, `uual.frame_ms`, `uual.mono_heap_bytes`, `uual.gc_bytes`, `uual.host_send_us`) alongside the `uual.host_to_unity` async slice. The standalone Unity APK (`PerfettoAndroidSmoke`) displays runtime metrics in its `OnGUI` and records `smoke.*` counters, but intentionally omits the host→Unity cross-boundary section because `UnitySendMessage` only applies to the embedded UaaL player.

### Notes

- The Unity export directory (`unityLibraryExport/`) is gitignored; generate it locally.
- Unity 7 / CoreCLR project can be wired the same way after the Mono path is validated.
- The perfetto bindings AAR/module is independent (`:perfetto-bindings`) and can be used with or without UaaL.
