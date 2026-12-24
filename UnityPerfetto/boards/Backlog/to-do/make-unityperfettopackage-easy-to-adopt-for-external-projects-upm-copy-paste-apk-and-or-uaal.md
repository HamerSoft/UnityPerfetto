---
title: Make UnityPerfettoPackage easy to adopt for external projects (UPM/copy-paste, APK and/or UaaL)
reporter: Ruben Hamers
priority: medium
---

## Behaviour
- Goal: another developer can load `com.hamersoft.unityperfetto` via Unity Package Manager (or copy/paste the package folder into `Packages/`) and get working Perfetto traces without reading our demo project or adding custom scripting defines/build hooks.
- Add a "Getting started in 5 minutes" quickstart to `UnityPerfettoPackage/README.md`:
  - Install options (UPM git URL / local path / release zip into `Packages/`), what ships in the package (`Runtime/Perfetto.cs`, 3-ABI `libunityperfetto.so`, `Samples~/Example`).
  - Minimal copy-paste C# example: `Init(InProcess)` -> `StartSession()` -> `BeginSlice`/`ScopedSlice`/`Instant`/`SetCounter`/`BeginAsync`+`EndAsync` -> `StopSessionToFile(Application.persistentDataPath/...)` or `StopSession(out byte[])` -> `Shutdown`.
  - How to pull the `.pftrace` with `adb pull` and open it in https://ui.perfetto.dev.
  - Rules/gotchas: Android runtime only (Editor/desktop safe no-op), fixed categories (`default`, `unity`, `android`, `cpu`, `frame`), default vs custom binary `TraceConfig` bytes, `InProcess` vs `System` backend, process-global native singleton (one owner of Init/StartSession), `LastError` for diagnosing swallowed void-helper errors.
- Add a ready-to-drop-in sample component in `UnityPerfettoPackage/Samples~/Example/` for regular APK tracing (e.g. `PerfettoBootstrap.cs` MonoBehaviour / `[RuntimeInitializeOnLoadMethod]` helper) with serialized configuration for backend, session autostart, category/naming, and a simple stop-and-save trigger. No custom defines or editor scripts required.
- Provide clear integration recipes for all three target setups, either in `UnityPerfettoPackage/README.md` and/or `Samples~/Example/README.md`:
  1. **Regular Android APK only**: add package, drop in bootstrap or call the static API, build APK normally, pull trace.
  2. **UaaL (Android host + Unity)**: install `PerfettoBindings-<version>.aar` in the host (`implementation(files("..."))`), copy `PerfettoCrossBoundaryReceiver.cs` onto a GameObject named `PerfettoCrossBoundary`, use `UnityPlayer.UnitySendMessage` with `category|trackId` cookies from Kotlin `Perfetto.beginAsync`, coordinate init/session ownership between host and Unity, and pull the trace.
  3. **Both**: how to share the same integration so regular APK builds work standalone and UaaL builds add the host→Unity cross-boundary spans.
- Keep the public C# API (`Hamersoft.UnityPerfetto.Perfetto`) backwards compatible; do not require consumers to enable scripting defines or modify ProjectSettings/Build Profiles.
- Verification: build a fresh throwaway Unity project that only references the package, produce a `.pftrace` on device from the copy-paste sample, and walk through the UaaL recipe (host + exported `unityLibrary`) to confirm the steps are complete; run package EditMode/PlayMode tests.

## Open Questions
- Distribution channel for UPM: git URL with version tags, release zip in `Packages/`, or both?
- Should the drop-in bootstrap live in `Samples~/Example` only, or be shipped as an optional runtime component in `Runtime/`?
- Configuration style: serialized MonoBehaviour fields, a ScriptableObject profile, or environment/define switches? Should it expose an on-device trigger UI (like the demo's smoke UI) or stay minimal?
- Should we add small convenience helpers for common cases (e.g. automatic session name/category defaults, `StopAndSaveToFile`) or keep consumers on the raw static API? Related: `trace-config-helper-loaders` card.
- How much Android/Kotlin host boilerplate should be included in the package sample vs. documented as a snippet?
