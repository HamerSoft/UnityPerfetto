# UnityPerfetto Example

This sample shows the core C# API and the Android-host -> Unity cross-boundary async span flow.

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
