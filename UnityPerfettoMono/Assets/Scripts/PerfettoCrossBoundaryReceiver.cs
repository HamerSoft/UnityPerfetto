#if HAMERSOFT_PERFETTO_UAAL
using System;
using UnityEngine;
using UnityEngine.Profiling;

namespace Hamersoft.UnityPerfetto.Smoke
{
    /// <summary>
    /// Receives cross-boundary async-span messages from the Android host via
    /// UnityPlayer.UnitySendMessage("PerfettoCrossBoundary", ...):
    /// - EndAsyncSlice(string cookie): ends the async span with "category|trackId".
    /// - CrossBoundaryMarker(string payload): "category|trackId|sentMonotonicNs|spanName".
    ///   Measures host-press -> Unity-detection latency, ends the async span,
    ///   records the latency + runtime metrics as Perfetto counters, and reports
    ///   them to the host's UaaLMetrics so they can be shown in the Android UI.
    /// </summary>
    public class PerfettoCrossBoundaryReceiver : MonoBehaviour
    {
        public struct MetricsSnapshot
        {
            public string SpanName;
            public string Cookie;
            public long LatencyUs;
            public long WorkUs;
            public float Fps;
            public float FrameMs;
            public long HeapBytes;
            public long GcBytes;
            public bool Ended;
            public int SampleCount;
        }

        private static MetricsSnapshot _last;
        private static int _sampleCount;
        private static long _latencySumUs;
        private static long _minLatencyUs = long.MaxValue;
        private static long _maxLatencyUs;

        public static MetricsSnapshot Last => _last;
        public static int SampleCount => _sampleCount;
        public static double AverageLatencyMs => _sampleCount > 0 ? _latencySumUs / (_sampleCount * 1000.0) : 0.0;
        public static double MinLatencyMs => _sampleCount > 0 ? _minLatencyUs / 1000.0 : 0.0;
        public static double MaxLatencyMs => _sampleCount > 0 ? _maxLatencyUs / 1000.0 : 0.0;

        public void EndAsyncSlice(string cookie)
        {
            var ok = Perfetto.EndAsync(cookie);
            Perfetto.Instant("unity", "uaal.cross_boundary_end");
            Debug.Log($"[UnityPerfetto] EndAsyncSlice cookie='{cookie}' ok={ok}");
        }

        public void CrossBoundaryMarker(string payload)
        {
            if (string.IsNullOrEmpty(payload)) return;

            // Payload: "category|trackId|sentMonotonicNs|spanName"
            // (the async cookie itself is "category|trackId").
            var parts = payload.Split('|');
            if (parts.Length < 4 ||
                !long.TryParse(parts[2], out var sentMonotonicNs))
            {
                Debug.LogWarning($"[UnityPerfetto] Malformed cross-boundary payload: {payload}");
                return;
            }

            var category = parts[0];
            var trackId = parts[1];
            var cookie = category + "|" + trackId;
            var spanName = parts[3];
            var detectedNs = MonotonicNowNs();
            var latencyUs = Math.Max(0, (detectedNs - sentMonotonicNs) / 1000);

            // End the host's async span so the cross-boundary slice is complete in the trace.
            var ended = Perfetto.EndAsync(cookie);

            // A small Unity-side slice representing actual detection work.
            var workStart = MonotonicNowNs();
            Perfetto.BeginSlice("unity", "uaal.unity_detection_work");
            Perfetto.Instant("unity", "uaal.cross_boundary_detected");
            Perfetto.SetCounter("unity", "uaal.cross_boundary_latency_us", latencyUs);
            Perfetto.EndSlice("unity");
            var workUs = Math.Max(0, (MonotonicNowNs() - workStart) / 1000);

            var fps = Time.deltaTime > 0f ? 1f / Time.deltaTime : 0f;
            var frameMs = Time.deltaTime * 1000f;
            var heapBytes = Profiler.GetMonoUsedSizeLong();
            var gcBytes = GC.GetTotalMemory(false);

            Perfetto.SetCounter("unity", "uaal.work_us", workUs);
            Perfetto.SetCounter("unity", "uaal.fps", fps);
            Perfetto.SetCounter("unity", "uaal.frame_ms", frameMs);
            Perfetto.SetCounter("unity", "uaal.mono_heap_bytes", heapBytes);
            Perfetto.SetCounter("unity", "uaal.gc_bytes", gcBytes);

            _sampleCount++;
            _latencySumUs += latencyUs;
            if (latencyUs < _minLatencyUs) _minLatencyUs = latencyUs;
            if (latencyUs > _maxLatencyUs) _maxLatencyUs = latencyUs;
            _last = new MetricsSnapshot
            {
                SpanName = spanName,
                Cookie = cookie,
                LatencyUs = latencyUs,
                WorkUs = workUs,
                Fps = fps,
                FrameMs = frameMs,
                HeapBytes = heapBytes,
                GcBytes = gcBytes,
                Ended = ended,
                SampleCount = _sampleCount,
            };

            Debug.Log($"[UnityPerfetto] CrossBoundary span='{spanName}' cookie='{cookie}' ended={ended} " +
                      $"latency={latencyUs / 1000.0:F2}ms work={workUs / 1000.0:F3}ms " +
                      $"fps={fps:F1} frame={frameMs:F2}ms heap={heapBytes} gc={gcBytes}");

#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var cls = new AndroidJavaClass("com.hamersoft.unityperfetto.UaaLMetrics"))
                {
                    cls.CallStatic("reportCrossBoundary",
                        spanName,
                        cookie,
                        latencyUs,
                        workUs,
                        fps,
                        frameMs,
                        heapBytes,
                        gcBytes);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[UnityPerfetto] Could not report metrics to host: " + ex.Message);
            }
#endif
        }

        // Host uses System.nanoTime() (CLOCK_MONOTONIC); Unity IL2CPP Stopwatch also
        // uses CLOCK_MONOTONIC, so converting via Stopwatch.Frequency yields the same clock.
        private static long MonotonicNowNs()
        {
            double ticks = System.Diagnostics.Stopwatch.GetTimestamp();
            return (long)(ticks * 1_000_000_000.0 / System.Diagnostics.Stopwatch.Frequency);
        }
    }
}
#endif
