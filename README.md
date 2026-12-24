# UnityPerfetto

Generated repository for developing the UPM package `com.hamersoft.unityperfetto` against two
Unity editor generations.

## Structure

| Path | Purpose |
| --- | --- |
| `README.md` | Repository overview |
| `LICENSE.md` | Copy of the package license |
| `UnityPerfettoCoreCLR/` | Unity 7+ project (editor `7000.0.0a12`), product name `UnityPerfettoCoreCLR` |
| `UnityPerfettoMono/` | pre-6.7 Mono project (editor `6000.4.11f1`), product name `UnityPerfettoMono` |
| `UnityPerfettoPackage/` | The UPM package, display name `UnityPerfettoPackage` |
| `Docs/` | Additional documentation |
| `.github/workflows/` | GameCI package test and release workflows |

## Package binding

Both projects declare the package in `Packages/manifest.json` as:

```json
"com.hamersoft.unityperfetto": "file:../../UnityPerfettoPackage"
```

The path is relative to each project directory, so the repository can be moved
or cloned anywhere without editing the manifests.

## Working on the package

1. Open `UnityPerfettoCoreCLR/` with Unity `7000.0.0a12`.
2. Open `UnityPerfettoMono/` with Unity `6000.4.11f1`.
3. Edit files under `UnityPerfettoPackage/`; both projects resolve them directly from disk.
4. Run the EditMode and PlayMode tests in either project with the Unity Test Runner.

Use `unity open <project-path>` from the new Unity CLI to open a project with
its pinned editor version.

## Android bindings / AAR

- Native source of truth: `native/` (C API + vendored Perfetto C SDK). Rebuild/copy Android libs with `./native/build_android.sh` (requires `ANDROID_NDK_HOME`).
- Unity package ships prebuilt `libunityperfetto.so` for `arm64-v8a`, `armeabi-v7a`, `x86_64` under `UnityPerfettoPackage/Plugins/Android/libs/`.
- Android/Kotlin host bindings: `UnityPerfettoAndroid/perfetto-bindings` (`com.hamersoft.unityperfetto.Perfetto`). The host app depends on it via `implementation(project(":perfetto-bindings"))`; build with `cd UnityPerfettoAndroid && ./gradlew :perfetto-bindings:assembleDebug`.

### Cross-boundary async span (Android host -> Unity, UaaL)

1. Android host starts a span and gets a cookie (`category|trackId`):
   ```kotlin
   val cookie = Perfetto.beginAsync("android", "host_to_unity")
   UnityPlayer.UnitySendMessage("PerfettoCrossBoundary", "EndAsyncSlice", cookie)
   ```
2. Unity ends the same span using the cookie:
   ```csharp
   public void EndAsyncSlice(string cookie) { Perfetto.EndAsync(cookie); }
   ```

Both sides share the same native library in one process, so the numeric track id matches. See `UnityPerfettoPackage/README.md` and `UnityPerfettoPackage/Samples~/Example/` for the full example.

### Regular Android APK (Unity Build window)

`UnityPerfettoMono` also provides a standalone Android APK smoke example. With `HAMERSOFT_PERFETTO` defined for Android (enabled by default), `Assets/Editor/PerfettoBuildProcessor.cs` hooks into the normal Build window / Build Profile flow and `Assets/Scripts/PerfettoAndroidSmoke.cs` bootstraps the on-device UI (emit marker/counters, runtime metrics, stop/save `.pftrace`). The host→Unity `SendMessage` receiver and UI are UaaL-only (`HAMERSOFT_PERFETTO_UAAL`, added temporarily by `UaaLExport.ExportTo`). Without `HAMERSOFT_PERFETTO`, the example and build hook compile out. See `UnityPerfettoAndroid/README.md` for build and trace-pull steps.

## CI

GameCI package tests run on Unity 6000.4.11f1 only (Unity 7 is excluded until GameCI supports it).

`package-tests.yml` uses [GameCI](https://game.ci/) `unity-test-runner` in package mode and runs against the package (`UnityPerfettoPackage`) only, not the Unity projects. It runs EditMode and PlayMode tests on Unity 6000.4.11f1.

`package-release.yml` runs on pushes to `main` and creates/updates a GitHub release tagged from `UnityPerfettoPackage/package.json` version. The release archive contains only the `UnityPerfettoPackage/` folder (the Unity projects are not included).

Configure these repository secrets before running the test workflow:

- `UNITY_LICENSE`
- `UNITY_EMAIL`
- `UNITY_PASSWORD`
