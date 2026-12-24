using UnityEngine;

namespace Hamersoft.UnityPerfetto.Example
{
    /// <summary>
    /// Unity-side receiver for cross-boundary async spans started on the Android host.
    ///
    /// Android (Kotlin/Java) side:
    ///   val cookie = Perfetto.beginAsync("android", "host_to_unity")
    ///   UnityPlayer.UnitySendMessage("PerfettoCrossBoundary", "EndAsyncSlice", cookie)
    ///
    /// Place this component on a GameObject named "PerfettoCrossBoundary".
    /// </summary>
    public class PerfettoCrossBoundaryReceiver : MonoBehaviour
    {
        // Called via UnityPlayer.UnitySendMessage("PerfettoCrossBoundary", "EndAsyncSlice", cookie)
        public void EndAsyncSlice(string cookie)
        {
            if (!Perfetto.EndAsync(cookie))
            {
                Debug.LogWarning($"[UnityPerfetto] Ignored malformed async cookie: '{cookie}'");
            }
        }
    }
}
