using UnityEngine;

namespace Hamersoft.UnityPerfetto.Smoke
{
    /// <summary>
    /// Receives cross-boundary async span cookies from the Android host via
    /// UnityPlayer.UnitySendMessage("PerfettoCrossBoundary", "EndAsyncSlice", cookie).
    /// </summary>
    public class PerfettoCrossBoundaryReceiver : MonoBehaviour
    {
        public void EndAsyncSlice(string cookie)
        {
            var ok = Perfetto.EndAsync(cookie);
            Perfetto.Instant("unity", "uual.cross_boundary_end");
            Debug.Log($"[UnityPerfetto] EndAsyncSlice cookie='{cookie}' ok={ok}");
        }
    }
}
