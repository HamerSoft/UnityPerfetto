package com.hamersoft.unityperfetto

import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow

/** One host-press -> Unity-detection measurement, reported by Unity via JNI. */
data class CrossBoundarySample(
    val spanName: String,
    val cookie: String,
    val latencyUs: Long,
    val workUs: Long,
    val fps: Float,
    val frameMs: Float,
    val heapBytes: Long,
    val gcBytes: Long,
)

data class HostTraceInfo(
    val status: String = "-",
    val path: String? = null,
    val sizeBytes: Long = 0L,
    val lastError: String = "ok",
)

/**
 * Shared in-process bridge for on-device validation metrics.
 *
 * Unity calls [reportCrossBoundary] through AndroidJavaClass from
 * PerfettoCrossBoundaryReceiver.CrossBoundaryMarker; Compose observes [samples]
 * and [trace] to display the measured latency and runtime metrics in the host UI.
 */
object UaaLMetrics {
    /**
     * App-scoped coroutine for smoke sequences: Unity's UnityPlayerGameActivity uses
     * singleTask launchMode, so launching it can finish MainActivity and cancel any
     * Activity-bound coroutine before the measurement completes.
     */
    val appScope = CoroutineScope(SupervisorJob() + Dispatchers.Main.immediate)

    private val _samples = MutableStateFlow<List<CrossBoundarySample>>(emptyList())
    val samples: StateFlow<List<CrossBoundarySample>> = _samples.asStateFlow()

    private val _trace = MutableStateFlow(HostTraceInfo())
    val trace: StateFlow<HostTraceInfo> = _trace.asStateFlow()

    @JvmStatic
    fun reportCrossBoundary(
        spanName: String,
        cookie: String,
        latencyUs: Long,
        workUs: Long,
        fps: Float,
        frameMs: Float,
        heapBytes: Long,
        gcBytes: Long,
    ) {
        val sample = CrossBoundarySample(
            spanName = spanName,
            cookie = cookie,
            latencyUs = latencyUs,
            workUs = workUs,
            fps = fps,
            frameMs = frameMs,
            heapBytes = heapBytes,
            gcBytes = gcBytes,
        )
        _samples.value = (_samples.value + sample).takeLast(20)

        // Also mirror the measured metrics into the Perfetto trace.
        Perfetto.instant("unity", "uaal.cross_boundary_detected")
        Perfetto.counter("unity", "uaal.cross_boundary_latency_us", latencyUs)
        Perfetto.counter("unity", "uaal.fps", fps.toDouble())
        Perfetto.counter("unity", "uaal.frame_ms", frameMs.toDouble())
        Perfetto.counter("unity", "uaal.mono_heap_bytes", heapBytes)
        Perfetto.counter("unity", "uaal.gc_bytes", gcBytes)

        android.util.Log.i(
            "UnityPerfetto.UaaL",
            "Unity reported span=$spanName cookie=$cookie latency=${latencyUs / 1000.0}ms " +
                "work=${workUs / 1000.0}ms fps=$fps frame=${frameMs}ms heap=$heapBytes gc=$gcBytes",
        )
    }

    @JvmStatic
    fun reportTrace(status: String, path: String?, sizeBytes: Long, lastError: String) {
        _trace.value = HostTraceInfo(status, path, sizeBytes, lastError)
    }

    fun reset() {
        _samples.value = emptyList()
        _trace.value = HostTraceInfo()
    }
}
