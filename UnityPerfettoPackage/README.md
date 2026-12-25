# UnityPerfettoPackage

Android-only Perfetto tracing bindings for Unity (`com.hamersoft.unityperfetto`).

The package exposes a small static C# API (`Hamersoft.UnityPerfetto.Perfetto`) backed by a
native `libunityperfetto` library (vendored Perfetto C SDK). Calls are safe on non-Android
targets and in the Unity Editor (they no-op / return `NotSupported`) so the API can compile
everywhere.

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
