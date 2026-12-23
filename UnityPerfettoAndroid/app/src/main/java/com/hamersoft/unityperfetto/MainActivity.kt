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
import androidx.compose.material3.Button
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.unit.dp
import com.hamersoft.unityperfetto.ui.theme.UnityPerfettoTheme
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import java.io.File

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
    val scope = rememberCoroutineScope()
    var status by remember {
        mutableStateOf("Ready (Unity exported: ${hasUnityClass(UNITY_GAME_ACTIVITY)})")
    }

    Column(
        modifier = modifier.fillMaxSize().padding(16.dp),
        verticalArrangement = Arrangement.spacedBy(8.dp),
    ) {
        Text("UnityPerfetto UaaL Smoke", style = MaterialTheme.typography.headlineSmall)
        Text(status, style = MaterialTheme.typography.bodyMedium)

        Button(
            onClick = {
                scope.launch {
                    status = startTrace()
                    status = launchUnity(context)
                    delay(4000)
                    status = beginAsyncAndSendToUnity()
                    delay(1000)
                    status = stopAndSaveTrace(context)
                }
            },
            modifier = Modifier.fillMaxWidth(),
        ) {
            Text("Run Full UaaL Cross-Boundary Smoke")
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
private const val TAG = "UnityPerfetto.UaaL"

private fun hasUnityClass(name: String): Boolean = runCatching { Class.forName(name) }.isSuccess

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
    val cookie = Perfetto.beginAsync("android", "uual.host_to_unity")
    val send = Class.forName(UNITY_PLAYER).getMethod(
        "UnitySendMessage",
        String::class.java,
        String::class.java,
        String::class.java,
    )
    send.invoke(null, "PerfettoCrossBoundary", "EndAsyncSlice", cookie)
    val msg = "Sent cookie=$cookie"
    Log.i(TAG, msg)
    msg
}.getOrElse { "Send failed: $it" }

private fun stopAndSaveTrace(context: Context): String = runCatching {
    val path = File(context.filesDir, "uual-${System.currentTimeMillis()}.pftrace").absolutePath
    val status = Perfetto.stopSessionToFile(path)
    val msg = "stop=$status path=$path lastError=${Perfetto.lastError()}"
    Log.i(TAG, msg)
    msg
}.getOrElse { "Stop failed: $it" }
