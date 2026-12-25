# UnityPerfetto Package Adoption (Runtime Bootstrap + Helpers) Design

**Date:** 2026-12-25  
**Status:** Approved (user)  
**Card:** `UnityPerfetto/boards/Backlog/in-progress/make-unityperfettopackage-easy-to-adopt-for-external-projects-upm-copy-paste-apk-and-or-uaal.md`

## Intent

Make `com.hamersoft.unityperfetto` easy to adopt in an external Unity Android project (UPM git URL / local path / copy into `Packages/`) with no demo-project reading and no custom scripting defines/build hooks. Provide a 5-minute quickstart, a drop-in runtime bootstrap for regular APK tracing, and clear recipes for APK, UaaL, and both.

## Goals / non-goals

- Goals: copy-paste install + first trace, drop-in runtime component, small convenience save helper, APK/UaaL/both recipes, keep API backwards compatible.
- Non-goals: new native features, Editor tracing, custom build processor/defines, changing existing static API behavior.

## Constraints

- Android runtime only; Editor/non-Android remains safe no-op / `NotSupported`.
- Fixed categories (`default`, `unity`, `android`, `cpu`, `frame`); process-global native singleton (one Init/StartSession owner).
- `InProcess` supports session start/stop/readback; `System` backend does not support in-process session stop/readback.
- No scripting defines or ProjectSettings changes required.

## Approaches considered

- **A. Minimal runtime bootstrap (sample/docs only convenience).** Add a drop-in `MonoBehaviour` in `Runtime/` and document install/recipes. *Tradeoff:* basic IMGUI UI, no new static API surface.
- **B. Bootstrap + convenience helper API (picked).** A plus small additive static helpers (`PerfettoTrace`) for default path/name and stop-and-save-to-file with fallback. *Tradeoff:* slightly larger public surface, but much easier common path.
- **C. ScriptableObject profile + bootstrap.** Config asset referenced by bootstrap. *Tradeoff:* cleaner for large projects, more setup than a 5-minute drop-in.

**Picked:** B — easiest adoption while keeping the raw static API stable.

## Design

### Runtime bootstrap (`Runtime/PerfettoBootstrap.cs`)
Optional `MonoBehaviour` (`Hamersoft.UnityPerfetto`, namespace matches package). Serialized config:
- `backend` (`PerfettoBackend`, default `InProcess`)
- `autoStartSession` (default `true`)
- `startOnEnable` (default `true`)
- `stopAndSaveOnDisable` (default `true`)
- `traceFilePrefix` (default `"unityperfetto"`)
- `showOnScreenControls` (default `true`, simple IMGUI Start/Stop & Save + status/path)
- `logToConsole` (default `true`)

Public members: `SessionActive`, `LastTracePath`, `LastStatus`, `LastErrorMessage`; `StartTracing()`, `StopAndSaveTrace()`, `StopTracing()` (discard), `ShutdownTracing()`.
Behavior: on enable (if configured) call `Init` + `StartSession`; on Stop & Save/disable save `.pftrace` to `Application.persistentDataPath` via helper; report status/`Perfetto.LastError`. Safe on non-Android/Editor. Does not force ownership; surfaces errors so host/UaaL coordination is visible.

### Convenience helper (`Runtime/PerfettoTrace.cs`)
Additive static helper (uses `UnityEngine.Application.persistentDataPath`):
- `GetDefaultTraceDirectory()` / `MakeTracePath(directory = null, filePrefix = "unityperfetto")` (timestamped `.pftrace`).
- `StopSessionAndSave(out string savedPath, out string error, string directory = null, string filePrefix = "unityperfetto")` returns `PerfettoStatus`: tries `Perfetto.StopSessionToFile`, falls back to `StopSession` + `File.WriteAllBytes`; validates/creates directory; publishes/surfaces errors.

### Docs / sample
- `UnityPerfettoPackage/README.md`: “Getting started in 5 minutes” (install: UPM git URL and local path/copy `Packages/`; what ships), minimal copy-paste static API example, adb pull + `https://ui.perfetto.dev`, rules/gotchas (Android-only/Editor no-op, fixed categories, default vs custom binary `TraceConfig`, InProcess vs System, process-global singleton/ownership, `LastError`), and 3 recipes:
  1. **Regular APK**: add package, add `PerfettoBootstrap` (or call static API), build APK, pull trace.
  2. **UaaL**: install `PerfettoBindings-<version>.aar` (`implementation(files(...))`), copy `PerfettoCrossBoundaryReceiver` onto `PerfettoCrossBoundary`, use `UnityPlayer.UnitySendMessage` with `category|trackId` from Kotlin `Perfetto.beginAsync`, coordinate init/session ownership, pull trace.
  3. **Both**: same Unity bootstrap/API for standalone APK; UaaL adds host AAR + cross-boundary messages, host owns or defers session explicitly.
- `UnityPerfettoPackage/Samples~/Example/README.md`: points to `PerfettoBootstrap` for regular APK; keeps cross-boundary receiver/UaaL Kotlin snippet. `Samples~/Example/PerfettoCrossBoundaryReceiver.cs` remains.

### Verification
- EditMode tests for helper path/name/sanitization/error behavior and bootstrap default/config surface (where feasible).
- Run package EditMode/PlayMode tests with Unity 6000.4.11f1.
- Manual smoke (documented): fresh Unity project referencing package, add bootstrap, build Android, emit/stop/save, `adb pull` trace; UaaL recipe validated against existing `UnityPerfettoAndroid`/Mono export flow.
