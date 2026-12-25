# UnityPerfetto Example

For **regular Android APK** tracing you do not need any sample code: add the runtime
`PerfettoBootstrap` component (**Add Component > Perfetto > Perfetto Bootstrap**) to a GameObject in
your startup scene. It uses `InProcess` by default, starts a session on Enable, provides an optional
IMGUI **Start Tracing / Stop & Save Trace** panel (`showOnScreenControls = false` to hide it), and
saves a timestamped `.pftrace` to `Application.persistentDataPath`. See the package README
(`Getting started in 5 minutes`, Recipe 1) for install, trace pull commands, and gotchas.

This sample's `PerfettoCrossBoundaryReceiver.cs` is for **UaaL**: an Android host starts a trace
span and hands a cookie to Unity so Unity can end that same span via
`UnityPlayer.UnitySendMessage`.

## Cross-boundary (UaaL / Android host)

Use case: the Android host starts a trace span, sends work into Unity (`UnitySendMessage`), and Unity ends that same span.
Because both sides share the same `libunityperfetto.so` in one process, the numeric track id resolves to the same Perfetto event.

### Android (Kotlin) host

```kotlin
import com.hamersoft.unityperfetto.Backend
import com.hamersoft.unityperfetto.Perfetto
import com.unity3d.player.UnityPlayer

fun traceIntoUnity() {
    Perfetto.init(Backend.IN_PROCESS)
    Perfetto.startSession()

    // 1) Start async span on the host and get a cookie ("category|trackId")
    val cookie = Perfetto.beginAsync("android", "host_to_unity")

    // 2) Hand the cookie to Unity (Unity receives it as the SendMessage string argument)
    UnityPlayer.UnitySendMessage("PerfettoCrossBoundary", "EndAsyncSlice", cookie)
}
```

### Unity (C#) receiver

Attach `PerfettoCrossBoundaryReceiver` to a GameObject named `PerfettoCrossBoundary`:

```csharp
// See PerfettoCrossBoundaryReceiver.cs
// public void EndAsyncSlice(string cookie) => Perfetto.EndAsync(cookie);
```

Manual C# equivalent (if you wire your own message):

```csharp
using Hamersoft.UnityPerfetto;

public void EndAsyncSlice(string cookie)
{
    // Parses "category|trackId" and ends the matching async track.
    Perfetto.EndAsync(cookie);
}
```

### Notes
- Cookie format is `category|trackId` (e.g. `android|42`). You can also pass the raw id and category separately if you control both sides.
- `Perfetto.EndAsync(cookie)` is a safe no-op when the cookie is malformed.
- `BeginAsync/EndAsync` use a named track keyed by the numeric id, so they work across threads/bindings in the same process.
- Session ownership: the native library is a process-global singleton. Either the host owns
  `Perfetto.init` / `startSession` / stop/save (disable `PerfettoBootstrap.autoStartSession` and
  `startOnEnable` in Unity), or Unity owns them and the host only calls `beginAsync` after Unity is
  ready. Do not double-start or stop/shutdown each other's session.
- Install `PerfettoBindings-<version>.aar` in the host (`implementation(files("libs/PerfettoBindings-<version>.aar"))`
  or the `:perfetto-bindings` module). Full steps and trace pull commands are in Recipe 2 of the
  package README.
