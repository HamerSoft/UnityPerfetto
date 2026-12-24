# Regular Android APK Perfetto Example (Mono)

## Intent / why
We already have a UaaL Android host demo. We also need a “regular” Unity-built Android APK that is instrumented with UnityPerfetto, so a user building an APK from Unity’s normal Build Settings/Build Profile flow gets a working on-device Perfetto smoke example (emit markers/counters, stop/save a `.pftrace`).

## Goals
- Regular Unity Android APK build (Mono project) includes Perfetto smoke instrumentation.
- Wiring is hooked into the normal build process via a build processor, gated by scripting define `HAMERSOFT_PERFETTO`.
- Keep existing custom UaaL/APK menu/batch entrypoints as backup.
- Document how to build, run, and pull the trace.

## Non-goals / anti-goals
- No new UaaL host behavior.
- No CoreCLR/Unity 7 project changes in this card (Mono only).
- No CI/device-farm automation; manual on-device smoke is the test.

## Constraints
- Must work with normal Unity Build window / Build Profile flow (not only custom menus).
- When `HAMERSOFT_PERFETTO` is not defined, Perfetto example wiring/build hook is skipped.
- Reuse existing smoke code (`PerfettoAndroidSmoke`, `PerfettoCrossBoundaryReceiver`).

## Approaches
1. **Define-gated build processor + define-gated runtime bootstrap (picked).** Add `HAMERSOFT_PERFETTO` to Mono Android scripting defines; add an `IPreprocessBuildWithReport`/post processor that only compiles/runs under the define and validates Android smoke wiring; wrap smoke bootstrap under the define. Works from normal Build window, easy to disable by removing define.
2. **Runtime-only, no define.** Rely on existing `RuntimeInitializeOnLoadMethod` (already works). Simple but does not satisfy the requested define/build-process hook.
3. **Custom menu only.** Rejected; user explicitly wants normal build process wiring.

Picked #1 because it satisfies the define + build-window hook requirement while keeping the existing runtime smoke.

## Decided (how)
- Add `HAMERSOFT_PERFETTO` to `UnityPerfettoMono/ProjectSettings/ProjectSettings.asset` scriptingDefineSymbols (Android/overall as appropriate for player build).
- Add `Assets/Editor/PerfettoBuildProcessor.cs` guarded by `#if HAMERSOFT_PERFETTO`; on Android pre-build log/warn (e.g. no enabled scenes) confirming Perfetto example wiring.
- Guard `PerfettoAndroidSmoke`/bootstrap with `#if HAMERSOFT_PERFETTO` so the example compiles out when define is absent.
- Split the UaaL-only host→Unity `SendMessage` path into `HAMERSOFT_PERFETTO_UAAL`: `PerfettoCrossBoundaryReceiver`, its GameObject in `Bootstrap`, the cross-boundary `OnGUI` card, and host metric reporting. `UaaLExport.ExportTo` adds `HAMERSOFT_PERFETTO_UAAL` (plus `HAMERSOFT_PERFETTO`) only around the Android Gradle export and restores the original Android defines in `finally`. Regular APK builds therefore have no dead host-SendMessage UI; `UnitySendMessage` is in-process and cannot work across a standalone APK/host boundary.
- Keep `UaaLExport` menus/batchmethods as backup.
- Update `UnityPerfettoAndroid/README.md` (and/or docs) with regular-APK build steps.

## Builder notes
- Confirm symbol is applied for Android player builds (ProjectSettings scriptingDefineSymbols format is Unity-version specific; verify).
- `RuntimeInitializeOnLoadMethod` already runs in player builds; processor is for build-window hook/validation.
- Manual test: build APK via normal Build/Build Profile, install on device, emit marker, stop & save, `adb pull` trace.
