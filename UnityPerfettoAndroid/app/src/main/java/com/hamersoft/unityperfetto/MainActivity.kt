package com.hamersoft.unityperfetto

import android.content.Context
import android.content.Intent
import android.os.Bundle
import android.util.Log
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.unit.dp
import com.hamersoft.unityperfetto.ui.theme.UnityPerfettoTheme
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import java.io.File
import java.util.Locale

class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContent {
            UnityPerfettoTheme {
                Scaffold(modifier = Modifier.fillMaxSize()) { innerPadding ->
                    UaaLSmokeScreen(modifier = Modifier.padding(innerPadding))
                }
            }
        }
    }
}

@Composable
private fun UaaLSmokeScreen(modifier: Modifier = Modifier) {
    val context = LocalContext.current
    val scope = UaaLMetrics.appScope
    val samples by UaaLMetrics.samples.collectAsState()
    val trace by UaaLMetrics.trace.collectAsState()
    var status by remember {
        mutableStateOf("Ready (Unity exported: ${hasUnityClass(UNITY_GAME_ACTIVITY)})")
    }

    Column(
        modifier = modifier
            .fillMaxSize()
            .verticalScroll(rememberScrollState())
            .padding(16.dp),
        verticalArrangement = Arrangement.spacedBy(8.dp),
    ) {
        Text("UnityPerfetto UaaL Smoke", style = MaterialTheme.typography.headlineSmall)
        Text(status, style = MaterialTheme.typography.bodyMedium)

        Text("Cross-Boundary Validation", style = MaterialTheme.typography.titleMedium)
        if (samples.isEmpty()) {
            Text("No Unity samples yet. Press a button below to measure.", style = MaterialTheme.typography.bodyMedium)
        } else {
            val last = samples.last()
            val latencies = samples.map { it.latencyUs }
            Text(
                "Host press -> Unity detected: %.2f ms (%d us)".format(Locale.US, last.latencyUs / 1000.0, last.latencyUs),
                style = MaterialTheme.typography.titleLarge,
            )
            Text(
                "Span: ${last.spanName}  cookie=${last.cookie}",
                style = MaterialTheme.typography.bodyMedium,
            )
            Text(
                "Unity detection work: %.3f ms  (ended=${last.cookie.isNotBlank()})".format(Locale.US, last.workUs / 1000.0),
                style = MaterialTheme.typography.bodyMedium,
            )
            Text(
                "FPS: %.1f  frame: %.2f ms".format(Locale.US, last.fps, last.frameMs),
                style = MaterialTheme.typography.bodyMedium,
            )
            Text(
                "Mono heap: %.2f MB  GC total: %.2f MB".format(
                    Locale.US,
                    last.heapBytes / (1024.0 * 1024.0),
                    last.gcBytes / (1024.0 * 1024.0),
                ),
                style = MaterialTheme.typography.bodyMedium,
            )
            Text(
                "Samples: ${samples.size}  avg: %.2f ms  min: %.2f ms  max: %.2f ms".format(
                    Locale.US,
                    latencies.average() / 1000.0,
                    latencies.min() / 1000.0,
                    latencies.max() / 1000.0,
                ),
                style = MaterialTheme.typography.bodySmall,
            )
        }

        HorizontalDivider()
        Text("Trace", style = MaterialTheme.typography.titleMedium)
        Text("status=${trace.status}  size=${trace.sizeBytes} B  lastError=${trace.lastError}")
        Text(trace.path ?: "(no trace saved yet)", style = MaterialTheme.typography.bodySmall)
        HorizontalDivider()

        Button(
            onClick = {
                scope.launch {
                    UaaLMetrics.reset()
                    status = startTrace()
                    status = launchUnity(context)
                    status = sendUntilUnityResponds(initialDelayMs = 3500)
                    repeat(2) {
                        delay(600)
                        status = beginAsyncAndSendToUnity()
                    }
                    delay(1000)
                    status = stopAndSaveTrace(context)
                    bringHostToFront(context)
                }
            },
            modifier = Modifier.fillMaxWidth(),
        ) {
            Text("Run Full UaaL Cross-Boundary Smoke (3 samples)")
        }

        Button(
            onClick = {
                scope.launch {
                    status = startTrace()
                    status = launchUnity(context)
                    status = sendUntilUnityResponds(initialDelayMs = 3500)
                    delay(500)
                    bringHostToFront(context)
                }
            },
            modifier = Modifier.fillMaxWidth(),
        ) {
            Text("Measure Cross-Boundary Latency")
        }

        Spacer(Modifier.height(4.dp))

        Button(onClick = { status = startTrace() }, modifier = Modifier.fillMaxWidth()) {
            Text("Start Trace Session")
        }
        Button(onClick = { status = launchUnity(context) }, modifier = Modifier.fillMaxWidth()) {
            Text("Launch Unity")
        }
        Button(onClick = { status = beginAsyncAndSendToUnity() }, modifier = Modifier.fillMaxWidth()) {
            Text("Begin Async + Send Cookie to Unity")
        }
        Button(onClick = { status = stopAndSaveTrace(context) }, modifier = Modifier.fillMaxWidth()) {
            Text("Stop & Save Trace")
        }
    }
}

private const val UNITY_GAME_ACTIVITY = "com.unity3d.player.UnityPlayerGameActivity"
private const val UNITY_PLAYER = "com.unity3d.player.UnityPlayer"
private const val UNITY_RECEIVER = "PerfettoCrossBoundary"
private const val TAG = "UnityPerfetto.UaaL"

private fun hasUnityClass(name: String): Boolean = runCatching { Class.forName(name) }.isSuccess

private fun bringHostToFront(context: Context) {
    runCatching {
        val flags = Intent.FLAG_ACTIVITY_NEW_TASK or
            Intent.FLAG_ACTIVITY_REORDER_TO_FRONT or
            Intent.FLAG_ACTIVITY_SINGLE_TOP
        context.applicationContext.startActivity(Intent(context.applicationContext, MainActivity::class.java).addFlags(flags))
    }
}

private suspend fun sendUntilUnityResponds(initialDelayMs: Long): String {
    delay(initialDelayMs)
    val before = UaaLMetrics.samples.value.size
    var last = "No send attempted"
    repeat(12) { attempt ->
        last = beginAsyncAndSendToUnity()
        repeat(7) {
            delay(100)
            if (UaaLMetrics.samples.value.size > before) {
                Log.i(TAG, "Unity responded after attempt ${attempt + 1}: $last")
                return last
            }
        }
    }
    return "$last (Unity did not respond within 12 attempts)"
}

private fun startTrace(): String = runCatching {
    val init = Perfetto.init(Backend.IN_PROCESS)
    val start = Perfetto.startSession()
    val msg = "init=$init start=$start lastError=${Perfetto.lastError()}"
    Log.i(TAG, msg)
    msg
}.getOrElse { "Start failed: $it" }

private fun launchUnity(context: Context): String = runCatching {
    val activity = Class.forName(UNITY_GAME_ACTIVITY)
    context.startActivity(Intent(context, activity))
    "Launched Unity (in-process UaaL)"
}.getOrElse { "Launch Unity failed: $it" }

private fun beginAsyncAndSendToUnity(): String = runCatching {
    Perfetto.instant("android", "uual.button_press")
    val cookie = Perfetto.beginAsync("android", "uual.host_to_unity")
    val sentMonotonicNs = System.nanoTime()
    val send = Class.forName(UNITY_PLAYER).getMethod(
        "UnitySendMessage",
        String::class.java,
        String::class.java,
        String::class.java,
    )
    // Payload: "category|trackId|sentMonotonicNs|spanName" -> Unity's
    // PerfettoCrossBoundaryReceiver.CrossBoundaryMarker measures the latency
    // from this host timestamp to Unity detection, ends the async span and
    // reports metrics back to UaaLMetrics.
    val payload = "$cookie|$sentMonotonicNs|uual.host_to_unity"
    send.invoke(null, UNITY_RECEIVER, "CrossBoundaryMarker", payload)
    val sendUs = (System.nanoTime() - sentMonotonicNs) / 1000
    Perfetto.counter("android", "uual.host_send_us", sendUs)
    val msg = "Sent cookie=$cookie send=${sendUs}us"
    Log.i(TAG, msg)
    msg
}.getOrElse { "Send failed: $it" }

private fun stopAndSaveTrace(context: Context): String = runCatching {
    val path = File(context.filesDir, "uual-${System.currentTimeMillis()}.pftrace").absolutePath
    val status = Perfetto.stopSessionToFile(path)
    val size = runCatching { File(path).length() }.getOrDefault(0L)
    UaaLMetrics.reportTrace(status.toString(), path, size, Perfetto.lastError())
    val msg = "stop=$status size=${size}B path=$path lastError=${Perfetto.lastError()}"
    Log.i(TAG, msg)
    msg
}.getOrElse {
    UaaLMetrics.reportTrace("FAILED", null, 0L, it.toString())
    "Stop failed: $it"
}
