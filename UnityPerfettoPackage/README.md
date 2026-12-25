# UnityPerfettoPackage

Android-only Perfetto tracing bindings for Unity (`com.hamersoft.unityperfetto`).

The package exposes a small static C# API (`Hamersoft.UnityPerfetto.Perfetto`) backed by a
native `libunityperfetto` library (vendored Perfetto C SDK). Calls are safe on non-Android
targets and in the Unity Editor (they no-op / return `NotSupported`) so the API can compile
everywhere.

## Getting started in 5 minutes

### Install (pick one)

**Option A — UPM git URL:** in Unity Package Manager choose **Add package from git URL**, or add
an entry to `Packages/manifest.json`:

```json
"com.hamersoft.unityperfetto": "https://github.com/HamerSoft/UnityPerfetto.git?path=UnityPerfettoPackage#main"
```

Pin a release tag instead of `main` for reproducible builds, e.g.
`https://github.com/HamerSoft/UnityPerfetto.git?path=UnityPerfettoPackage#<tag>`.

**Option B — local path / copy into `Packages/`:** clone or download this repo, then either copy
`UnityPerfettoPackage/` into `<YourUnityProject>/Packages/com.hamersoft.unityperfetto/`, or add a
local path entry to `Packages/manifest.json`:

```json
"com.hamersoft.unityperfetto": "file:../UnityPerfetto/UnityPerfettoPackage"
```

No scripting defines, ProjectSettings changes, or editor/build hooks are required for consumers.

**What ships:**
- Runtime C# API (`Perfetto`, `PerfettoMarker`, `PerfettoTraceConfig`, `PerfettoTrace`) plus the
  drop-in `PerfettoBootstrap` MonoBehaviour.
- Vendored native `libunityperfetto.so` for 3 Android ABIs: `arm64-v8a`, `armeabi-v7a`, `x86_64`.
- `Samples~/Example` (import via **Window > Package Manager > UnityPerfettoPackage > Samples > Example**),
  including the ready-to-copy `PerfettoCrossBoundaryReceiver.cs` for UaaL.

### No-code drop-in (regular Android APK)

Add the `PerfettoBootstrap` component (**Add Component > Perfetto > Perfetto Bootstrap**) to a
GameObject in your startup scene. Defaults: `backend = InProcess`, `autoStartSession = true`,
`startOnEnable = true`, `stopAndSaveOnDisable = true`, `traceFilePrefix = "unityperfetto"`,
`showOnScreenControls = true`, `logToConsole = true`.

On Android it starts a session on Enable, shows a small IMGUI panel with **Start Tracing** /
**Stop & Save Trace**, and writes `<prefix>-<timestamp>.pftrace` to `Application.persistentDataPath`
when stopped or disabled. Set `showOnScreenControls = false` to hide the IMGUI. Drive it from code
via `SessionActive`, `LastTracePath`, `LastStatus`, `LastErrorMessage` and `StartTracing()`,
`StopAndSaveTrace()`, `StopTracing()`, `ShutdownTracing()`. In the Editor / on desktop it is a safe
no-op.

### Minimal copy-paste C# example

```csharp
using Hamersoft.UnityPerfetto;
using UnityEngine;

public class QuickstartTrace : MonoBehaviour
{
    void Start()
    {
        var status = Perfetto.Init(PerfettoBackend.InProcess);
        if (status != PerfettoStatus.Ok)
        {
            Debug.LogError($"Perfetto.Init failed: {status} ({Perfetto.LastError})");
            return;
        }

        status = Perfetto.StartSession(); // default binary TraceConfig, 64KB buffer
        if (status != PerfettoStatus.Ok)
        {
            Debug.LogError($"Perfetto.StartSession failed: {status} ({Perfetto.LastError})");
            return;
        }

        using (Perfetto.ScopedSlice("unity", "Boot"))
        {
            Perfetto.Instant("unity", "Boot.Instant");
            Perfetto.SetCounter("cpu", "frame.ms", 16.6);
        }

        ulong id = Perfetto.NextFlowId();
        Perfetto.BeginAsync("unity", "LoadScene", id);
        // ... work ...
        Perfetto.EndAsync("unity", id);

        // Saves <prefix>-<timestamp>.pftrace to Application.persistentDataPath,
        // falling back from StopSessionToFile to StopSession(out byte[]).
        status = PerfettoTrace.StopSessionAndSave(out var savedPath, out var error);
        Debug.Log(status == PerfettoStatus.Ok
            ? $"Perfetto trace saved: {savedPath}"
            : $"Perfetto save failed: {status} ({error})");

        Perfetto.Shutdown();
    }
}
```

`PerfettoTrace.GetDefaultTraceDirectory()`, `PerfettoTrace.MakeTracePath(directory, filePrefix)`
and `PerfettoTrace.StopSessionAndSave(out savedPath, out error, directory, filePrefix)` let you
choose the directory/prefix. To handle trace bytes yourself, use
`Perfetto.StopSession(out byte[] trace)` and `File.WriteAllBytes(path, trace)`.

### Pull and open the trace

`Application.persistentDataPath` on Android is the app-private `files/` directory
(`/data/data/<app-id>/files`). For a debuggable Android APK, use `run-as`:

```bash
adb shell run-as <app-id> ls files/
adb exec-out run-as <app-id> cat files/unityperfetto-<timestamp>.pftrace > trace.pftrace
```

`adb pull` only applies where the file is shell-readable — e.g. if you configure a directory under
shared/external storage (`/sdcard/Android/data/<app-id>/files/`):

```bash
adb pull /sdcard/Android/data/<app-id>/files/unityperfetto-<timestamp>.pftrace trace.pftrace
```

Open `trace.pftrace` in **https://ui.perfetto.dev** (drag-and-drop / load the file locally; no
server required).

### Rules / gotchas

- **Android runtime only.** Editor and non-Android targets are safe no-ops / return `NotSupported`
  and never throw, so the API compiles everywhere.
- **Fixed categories:** `default`, `unity`, `android`, `cpu`, `frame`. Unknown categories return an
  error status from the native layer (and are ignored by the void C# helpers).
- **Default vs custom config:** `StartSession()`, `StartSession(null)` and
  `StartSession(Array.Empty<byte>())` use a built-in default binary `TraceConfig` (track events for
  the fixed categories, 64KB buffer). Custom configs must be serialized **binary**
  `TraceConfig` protobuf bytes (`.binpb`/`.pb`), not textproto; see `PerfettoTraceConfig` loaders below.
- **`InProcess` vs `System`:** only `InProcess` owns a session and supports
  `StopSession` / `StopSessionToFile` / `PerfettoTrace.StopSessionAndSave` / custom `TraceConfig`.
  `System` emits to the system Perfetto service — in-process session start/stop/readback is not
  supported there.
- **Process-global native singleton:** one owner of `Init` / `StartSession` / `Shutdown`. In UaaL,
  the Android host and Unity share one native library in one process; do not double-init,
  double-start, or stop/shutdown each other's session (see Recipe 2).
- **Error surface:** check returned `PerfettoStatus` values and `Perfetto.LastError`;
  `PerfettoBootstrap` also exposes `LastStatus` and `LastErrorMessage`.

### Recipes

#### 1. Regular Android APK

1. Install the package (git URL or local `Packages/` entry/copy).
2. Add `PerfettoBootstrap` to a startup scene GameObject (or call the static API from your own
   script). Optionally set `traceFilePrefix`, `showOnScreenControls = false`, or
   `stopAndSaveOnDisable = false`.
3. Build your Android APK as usual (no defines or build hooks needed) and install/run it.
4. Tap **Stop & Save Trace** (or disable the component / call `StopAndSaveTrace()`), note the
   `LastTracePath` in logcat, then pull the `.pftrace` with the `run-as` commands above and open it
   in https://ui.perfetto.dev.

#### 2. UaaL (Android host + Unity)

1. **Install the bindings in the Android host:** place `PerfettoBindings-<version>.aar` in the
   host app's `libs/` folder and add:

   ```kotlin
   dependencies {
       implementation(files("libs/PerfettoBindings-<version>.aar"))
   }
   ```

   or depend on the `:perfetto-bindings` module (`implementation(project(":perfetto-bindings"))`;
   build it with `./gradlew :perfetto-bindings:assembleDebug` in `UnityPerfettoAndroid`). The host
   and embedded Unity player share `libunityperfetto.so` in the same process.
2. **Copy `Samples~/Example/PerfettoCrossBoundaryReceiver.cs`** into your Unity project and attach
   it to a GameObject named exactly `PerfettoCrossBoundary`.
3. **Host starts a cross-boundary async span and hands the cookie to Unity:**

   ```kotlin
   import com.hamersoft.unityperfetto.Backend
   import com.hamersoft.unityperfetto.Perfetto
   import com.unity3d.player.UnityPlayer

   Perfetto.init(Backend.IN_PROCESS)
   Perfetto.startSession()

   val cookie = Perfetto.beginAsync("android", "host_to_unity") // "category|trackId"
   UnityPlayer.UnitySendMessage("PerfettoCrossBoundary", "EndAsyncSlice", cookie)
   ```

   The cookie format is `category|trackId` (e.g. `android|42`).
   `PerfettoCrossBoundaryReceiver.EndAsyncSlice(cookie)` calls `Perfetto.EndAsync(cookie)`, which
   parses the cookie and ends the matching async track; malformed cookies are a safe no-op
   returning `false`. See the detailed section below and `Samples~/Example/README.md` for more.
4. **Coordinate session ownership (required):** because the native singleton is process-global,
   exactly one side owns `Init`/`StartSession`/stop/save/`Shutdown`:
   - *Host owns the session (recommended for UaaL):* host calls `Perfetto.init` /
     `Perfetto.startSession` and stops/saves the trace; on the Unity side set
     `PerfettoBootstrap.autoStartSession = false` and `startOnEnable = false` (and do not call
     `Init`/`StartSession` from Unity scripts).
   - *Unity owns the session:* `PerfettoBootstrap` (or your Unity code) calls `Init`/`StartSession`
     and stops/saves; the host only calls `Perfetto.beginAsync` after Unity is ready and never
     calls `init`/`startSession`/`shutdown` or stops Unity's session.
   Never let both sides blindly call `init`/`startSession` or stop/shutdown each other's session.
5. **Pull the trace** from wherever the owning side saved it — typically
   `adb shell run-as <host-app-id> ls files/` then
   `adb exec-out run-as <host-app-id> cat files/<trace>.pftrace > trace.pftrace` — and open it in
   https://ui.perfetto.dev.

#### 3. Both (standalone APK and UaaL from one Unity project)

- Use the same `PerfettoBootstrap` / static `Perfetto` API for the standalone APK build; no Android
  host AAR or cross-boundary receiver is required there.
- For the UaaL build, the Android host adds the bindings AAR/module and sends
  `UnityPlayer.UnitySendMessage("PerfettoCrossBoundary", "EndAsyncSlice", cookie)` using cookies
  returned by `Perfetto.beginAsync(...)`; copy `PerfettoCrossBoundaryReceiver.cs` onto a GameObject
  named `PerfettoCrossBoundary`.
- Keep **one** session owner in the UaaL configuration: recommended is host-owned
  `init`/`startSession`/stop/save with Unity's auto-start disabled or gated
  (`autoStartSession = false` / `startOnEnable = false`, e.g. via a scene variant or runtime check),
  while the standalone APK keeps auto-start enabled. Alternatively gate the host init and let Unity
  own the session. Pull traces with the same `run-as` commands in both builds.

## Supported

- Android runtime (arm64-v8a, armeabi-v7a, x86_64). Editor/non-Android: safe no-op.
- Backends: `InProcess` (app-owned capture) and `System` (emits to the system Perfetto service).
- Session control, slices, instants, int64/double counters, async begin/end (numeric track id),
  flow ids, thread naming.

## Basic usage (in-process capture)

```csharp
using System.IO;
using Hamersoft.UnityPerfetto;
using UnityEngine;

public class PerfettoExample : MonoBehaviour
{
    void Start()
    {
        Perfetto.Init(PerfettoBackend.InProcess);
        Perfetto.StartSession(); // default config (track_event, 64KB buffer)

        Perfetto.BeginSlice("unity", "Boot");
        Perfetto.Instant("unity", "Boot.Instant");
        Perfetto.SetCounter("cpu", "frame.ms", 16.6);

        ulong id = Perfetto.NextFlowId();
        Perfetto.BeginAsync("unity", "LoadScene", id);
        // ... work ...
        Perfetto.EndAsync("unity", id);
        Perfetto.EndSlice("unity");

        if (Perfetto.StopSession(out byte[] trace) == PerfettoStatus.Ok && trace != null)
        {
            var path = Path.Combine(Application.persistentDataPath, "trace.pftrace");
            File.WriteAllBytes(path, trace);
            Debug.Log($"Perfetto trace written: {path} ({trace.Length} bytes)");
        }

        Perfetto.Shutdown();
    }
}
```

`ScopedSlice` is also available:

```csharp
using (Perfetto.ScopedSlice("frame", "UpdateWork"))
{
    // traced work
}
```

## Custom session config (raw TraceConfig proto bytes)

`StartSession()` / `StartSession(null)` / `StartSession(Array.Empty<byte>())` uses a sensible
default config (track events enabled for the fixed categories `default, unity, android, cpu, frame`,
64KB buffer). For custom capture, pass a raw Perfetto `TraceConfig` protobuf as bytes:

```csharp
using System.IO;
using Hamersoft.UnityPerfetto;

byte[] config = File.ReadAllBytes("/sdcard/Download/my_trace_config.binpb");
var status = Perfetto.StartSession(config);
if (status != PerfettoStatus.Ok)
{
    Debug.LogError($"StartSession failed: {status} ({Perfetto.LastError})");
}
```

Notes:
- The bytes must be a serialized Perfetto `TraceConfig` protobuf (binary `.binpb`/`.pb`), not the
  textproto form. For example, produce one from a textproto config with Perfetto tooling:
  `protoc --encode=perfetto.protos.TraceConfig perfetto_config.proto < config.textproto > config.binpb`.
- Custom config is only used for the **InProcess** backend (the app owns the session). The
  **System** backend emits to the system Perfetto service, so in-process session start/stop/readback
  is not supported there.
- The built-in default config is a good starting point; only supply bytes when you need custom
  buffers, data sources, or durations.

## Default tracking helpers

For everyday scope tracking without specifying a category each time, use `PerfettoMarker`
(ProfilerMarker-style) or the single-argument `Perfetto.ScopedSlice`. Both default to the `"unity"`
category (`PerfettoMarker.DefaultCategory`) and are safe no-ops off Android / in the Editor.

```csharp
using Hamersoft.UnityPerfetto;
using UnityEngine;

public class WorkExample : MonoBehaviour
{
    private static readonly PerfettoMarker s_UpdateMarker = new PerfettoMarker("UpdateWork");

    void Update()
    {
        // using scope (supports nesting, dispose is idempotent)
        using (s_UpdateMarker.Auto())
        {
            // traced work
        }

        // or explicit begin/end pairs
        s_UpdateMarker.Begin();
        try
        {
            // traced work
        }
        finally
        {
            s_UpdateMarker.End();
        }
    }
}
```

`Perfetto.ScopedSlice(name)` is a one-line equivalent for the default category:

```csharp
using (Perfetto.ScopedSlice("UpdateWork"))
{
    // traced work in category "unity"
}
```

Pass a custom category with `new PerfettoMarker("UpdateWork", "frame")` or
`Perfetto.ScopedSlice("frame", "UpdateWork")`.

## Loading a TraceConfig

`PerfettoTraceConfig` loads binary Perfetto `TraceConfig` bytes for `Perfetto.StartSession(byte[])`.
Every helper is runtime-safe (never throws), validates input, and publishes error details to
`Perfetto.LastError`.

**From disk** (synchronous, returns `PerfettoStatus`):

```csharp
using Hamersoft.UnityPerfetto;

var status = PerfettoTraceConfig.StartSessionFromFile(
    "/sdcard/Download/my_trace_config.binpb", out string error);
if (status != PerfettoStatus.Ok)
{
    Debug.LogError($"StartSessionFromFile failed: {status} ({error})");
}
```

To just read the bytes, use `PerfettoTraceConfig.TryLoadFromFile(path, out byte[] config, out string error)`
(and pass `config` to `Perfetto.StartSession(config)`).

**From Unity Resources** (synchronous): place a binary `.bytes` file such as
`Assets/Resources/perfetto_config.bytes` (imported as a `TextAsset` with binary bytes intact) and
load it by resource path without the extension:

```csharp
var status = PerfettoTraceConfig.StartSessionFromResources("perfetto_config", out string error);
// or: PerfettoTraceConfig.TryLoadFromResources("perfetto_config", out byte[] config, out string error);
```

**From a web URI (coroutine)**, with an `http`/`https` URL:

```csharp
IEnumerator StartFromWeb()
{
    yield return PerfettoTraceConfig.LoadFromUri("https://example.com/config.binpb",
        (byte[] config, PerfettoStatus status, string error) =>
        {
            if (status == PerfettoStatus.Ok)
                Debug.Log($"Loaded {config.Length} config bytes");
            else
                Debug.LogError($"Load failed: {status} ({error})");
        });

    // Or download and start in one step:
    yield return PerfettoTraceConfig.StartSessionFromUri("https://example.com/config.binpb",
        (PerfettoStatus status, string error) =>
        {
            if (status != PerfettoStatus.Ok)
                Debug.LogError($"StartSessionFromUri failed: {status} ({error})");
        });
}
```

**From a web URI (async Task)**:

```csharp
var result = await PerfettoTraceConfig.LoadFromUriAsync("https://example.com/config.binpb");
if (result.IsOk)
{
    var status = Perfetto.StartSession(result.Config);
    if (status != PerfettoStatus.Ok)
        Debug.LogError($"StartSession failed: {status} ({Perfetto.LastError})");
}
else
{
    Debug.LogError($"Load failed: {result.Status} ({result.Error})");
}

// Or download and start in one step:
var status = await PerfettoTraceConfig.StartSessionFromUriAsync("https://example.com/config.binpb");
if (status != PerfettoStatus.Ok)
    Debug.LogError($"StartSessionFromUriAsync failed: {status} ({Perfetto.LastError})");
```

Notes:
- Config bytes must be a serialized Perfetto `TraceConfig` protobuf in **binary** form
  (`.binpb`/`.pb`), **not** the textproto form. Convert textproto with Perfetto tooling, e.g.
  `protoc --encode=perfetto.protos.TraceConfig perfetto_config.proto < config.textproto > config.binpb`.
- `ValidateConfigBytes(byte[], out string)` checks non-empty and the `MaxConfigBytes` cap (1 MiB);
  `ValidateHttpUri(string, out string)` requires an absolute `http`/`https` URI. Web requests use
  `DefaultTimeoutSeconds` (10 s).
- Coroutine callbacks are invoked exactly once (with `config == null` on failure); Task loaders
  return `PerfettoTraceConfigLoadResult` (`Status`, `Config`, `Error`, `IsOk`).
- The bytes are passed through to native `StartSession`, which decides protobuf structural validity;
  loaders do not parse protobuf in C#.

## Notes

- Fixed compile-time categories (v1): `default`, `unity`, `android`, `cpu`, `frame`. Unknown
  categories return an error status from the native layer (and are ignored by the void C# helpers).
- `StopSession`/`StopSessionToFile` return trace data only for `InProcess` sessions.
- `NextFlowId()` returns a process-unique, monotonic, non-zero id (usable for cross-binding async
  spans).

## Cross-boundary async span (Android host -> Unity, UaaL)

For Unity-as-a-Library, the Android host can start an async span and hand a cookie to Unity via
`UnityPlayer.UnitySendMessage`. Unity ends the same span using the cookie (same process, same
native library, same numeric track id).

**Android (Kotlin) host:**
```kotlin
import com.hamersoft.unityperfetto.Backend
import com.hamersoft.unityperfetto.Perfetto
import com.unity3d.player.UnityPlayer

Perfetto.init(Backend.IN_PROCESS)
Perfetto.startSession()

val cookie = Perfetto.beginAsync("android", "host_to_unity") // returns "category|trackId"
UnityPlayer.UnitySendMessage("PerfettoCrossBoundary", "EndAsyncSlice", cookie)
```

**Unity (C#) receiver (on a GameObject named `PerfettoCrossBoundary`):**
```csharp
using UnityEngine;
using Hamersoft.UnityPerfetto;

public class PerfettoCrossBoundaryReceiver : MonoBehaviour
{
    // Called via UnityPlayer.UnitySendMessage("PerfettoCrossBoundary", "EndAsyncSlice", cookie)
    public void EndAsyncSlice(string cookie)
    {
        if (!Perfetto.EndAsync(cookie))
            Debug.LogWarning($"[UnityPerfetto] Malformed async cookie: '{cookie}'");
    }
}
```

Notes:
- Cookie format: `category|trackId` (e.g. `android|42`). You can also pass category/id separately.
- `EndAsync(cookie)` returns `false` / is a safe no-op for malformed cookies.
- A ready-to-copy receiver script is included in the package sample: `Samples~/Example/PerfettoCrossBoundaryReceiver.cs`.
