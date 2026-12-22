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

### Notes

- The Unity export directory (`unityLibraryExport/`) is gitignored; generate it locally.
- Unity 7 / CoreCLR project can be wired the same way after the Mono path is validated.
- The perfetto bindings AAR/module is independent (`:perfetto-bindings`) and can be used with or without UaaL.
