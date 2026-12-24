#if HAMERSOFT_PERFETTO
using System;
using System.IO;
using UnityEngine;
using UnityEngine.Profiling;

namespace Hamersoft.UnityPerfetto.Smoke
{
    /// <summary>
    /// Minimal on-device smoke UI for Android builds.
    /// - Initializes Perfetto (in-process) and starts a session.
    /// - "Emit Marker" records an instant marker (and a counter) so it shows up in the trace.
    /// - "Stop & Save Trace" stops the session and writes a .pftrace under persistentDataPath.
    ///
    /// Safe in Editor/non-Android (Perfetto calls no-op / return NotSupported).
    /// </summary>
    public class PerfettoAndroidSmoke : MonoBehaviour
    {
        private bool _sessionActive;
        private string _status = "Idle";
        private string _lastTracePath;
        private int _markerCount;
        private float _fps;
        private float _frameMs;
        private long _heapBytes;
        private long _gcBytes;

        private float _uiScale;
        private Vector2 _scroll;
        private GUIStyle _titleStyle;
        private GUIStyle _sectionStyle;
        private GUIStyle _labelStyle;
#if HAMERSOFT_PERFETTO_UAAL
        private GUIStyle _highlightStyle;
#endif
        private GUIStyle _buttonStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindObjectOfType<PerfettoAndroidSmoke>() == null)
            {
                var go = new GameObject("PerfettoSmoke");
                DontDestroyOnLoad(go);
                go.AddComponent<PerfettoAndroidSmoke>();
            }

#if HAMERSOFT_PERFETTO_UAAL
            if (GameObject.Find("PerfettoCrossBoundary") == null)
            {
                var receiver = new GameObject("PerfettoCrossBoundary");
                DontDestroyOnLoad(receiver);
                receiver.AddComponent<PerfettoCrossBoundaryReceiver>();
            }
#endif
        }

        private void Awake()
        {
            Application.logMessageReceived += OnLog;
            TryStartSession();
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
            TryStopAndSave(auto: true);
            Perfetto.Shutdown();
        }

        private void TryStartSession()
        {
            try
            {
                var init = Perfetto.Init(PerfettoBackend.InProcess);
                var start = Perfetto.StartSession();
                // In UaaL mode the host may have already started the shared in-process session.
                _sessionActive = start == PerfettoStatus.Ok || start == PerfettoStatus.InvalidArgument;
                _status = $"Init={init} Start={start} Initialized={Perfetto.IsInitialized} LastError={Perfetto.LastError}";
                Debug.Log($"[UnityPerfetto] {_status}");
                Perfetto.Instant("unity", "smoke.app_start");
            }
            catch (Exception ex)
            {
                _sessionActive = false;
                _status = "Start failed: " + ex.Message;
                Debug.LogError("[UnityPerfetto] " + _status);
            }
        }

        private void Update()
        {
            _frameMs = Time.deltaTime * 1000f;
            _fps = Time.deltaTime > 0f ? 1f / Time.deltaTime : 0f;
            _heapBytes = Profiler.GetMonoUsedSizeLong();
            _gcBytes = GC.GetTotalMemory(false);
        }

        private void EmitMarker()
        {
            _markerCount++;
            var name = $"button_press.{_markerCount}";

            // Visible event in trace: instant marker + small slice + counters.
            Perfetto.Instant("unity", name);
            Perfetto.SetCounter("unity", "smoke.button_presses", _markerCount);
            Perfetto.BeginSlice("unity", "smoke.button_press");
            Perfetto.EndSlice("unity");
            Perfetto.SetCounter("unity", "smoke.fps", _fps);
            Perfetto.SetCounter("unity", "smoke.frame_ms", _frameMs);
            Perfetto.SetCounter("unity", "smoke.mono_heap_bytes", _heapBytes);
            Perfetto.SetCounter("unity", "smoke.gc_bytes", _gcBytes);

            _status = $"Marker emitted: {name} (sessionActive={_sessionActive}, initialized={Perfetto.IsInitialized})";
            Debug.Log($"[UnityPerfetto] {_status}");
        }

        private void TryStopAndSave(bool auto)
        {
            if (!_sessionActive && !auto) return;
            try
            {
                var fileName = $"unityperfetto-{DateTime.Now:yyyyMMdd-HHmmss}.pftrace";
                var path = Path.Combine(Application.persistentDataPath, fileName);
                var status = Perfetto.StopSessionToFile(path);

                if (status == PerfettoStatus.Ok)
                {
                    _lastTracePath = path;
                    _status = $"Trace saved: {path}";
                    Debug.Log($"[UnityPerfetto] {_status}");
                }
                else
                {
                    // Fallback: try in-memory readback then write ourselves.
                    var stopStatus = Perfetto.StopSession(out var bytes);
                    if (stopStatus == PerfettoStatus.Ok && bytes != null && bytes.Length > 0)
                    {
                        File.WriteAllBytes(path, bytes);
                        _lastTracePath = path;
                        _status = $"Trace saved (bytes): {path} ({bytes.Length} bytes)";
                        Debug.Log($"[UnityPerfetto] {_status}");
                    }
                    else
                    {
                        _status = $"Stop failed: file={status} bytes={stopStatus} lastError={Perfetto.LastError}";
                        Debug.LogWarning($"[UnityPerfetto] {_status}");
                    }
                }
            }
            catch (Exception ex)
            {
                _status = "Stop/save failed: " + ex.Message;
                Debug.LogError("[UnityPerfetto] " + _status);
            }
            finally
            {
                _sessionActive = false;
            }
        }

        private void OnLog(string condition, string stackTrace, LogType type)
        {
            // Keep a tiny breadcrumb for unexpected errors; avoid spamming counters.
            if (type == LogType.Exception || type == LogType.Error)
            {
                Perfetto.Instant("unity", "smoke.log_error");
            }
        }

        private void EnsureStyles()
        {
            // Unity's default IMGUI font (~13px) is too small on high-DPI phones.
            var scale = Mathf.Clamp(Screen.dpi / 160f, 1.5f, 3.2f);
            if (_labelStyle != null && Mathf.Approximately(scale, _uiScale)) return;
            _uiScale = scale;

            var pad = Mathf.RoundToInt(6 * scale);
            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(20 * scale),
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                margin = new RectOffset(0, 0, 0, pad),
            };
            _sectionStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(16 * scale),
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                margin = new RectOffset(0, 0, pad * 2, pad / 2),
            };
            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(14 * scale),
                wordWrap = true,
                margin = new RectOffset(0, 0, pad / 3, pad / 3),
            };
#if HAMERSOFT_PERFETTO_UAAL
            _highlightStyle = new GUIStyle(_labelStyle)
            {
                fontStyle = FontStyle.Bold,
            };
            _highlightStyle.normal.textColor = new Color(0.6f, 1f, 0.6f);
#endif
            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = Mathf.RoundToInt(16 * scale),
                fontStyle = FontStyle.Bold,
                wordWrap = true,
                padding = new RectOffset(pad, pad, pad, pad),
                margin = new RectOffset(0, 0, pad / 2, pad / 2),
            };
        }

        private void OnGUI()
        {
            EnsureStyles();

            var margin = 16 * _uiScale;
            var rect = new Rect(margin, margin, Screen.width - margin * 2, Screen.height - margin * 2);
            var buttonHeight = 46 * _uiScale;
            GUILayout.BeginArea(rect, GUI.skin.box);
            _scroll = GUILayout.BeginScrollView(_scroll);
            GUILayout.Label("UnityPerfetto Android Smoke", _titleStyle);
            GUILayout.Label("Status: " + _status, _labelStyle);
            GUILayout.Label($"Initialized: {Perfetto.IsInitialized}   SessionActive: {_sessionActive}", _labelStyle);
            GUILayout.Label("Markers: " + _markerCount, _labelStyle);
            GUILayout.Label("Last trace: " + (_lastTracePath ?? "(none)"), _labelStyle);

            GUILayout.Label("Runtime metrics", _sectionStyle);
            GUILayout.Label($"FPS: {_fps:F1}   Frame: {_frameMs:F2} ms", _labelStyle);
            GUILayout.Label($"Mono heap: {_heapBytes / (1024.0 * 1024.0):F2} MB   GC: {_gcBytes / (1024.0 * 1024.0):F2} MB", _labelStyle);

#if HAMERSOFT_PERFETTO_UAAL
            GUILayout.Label("Cross-boundary validation (host -> Unity)", _sectionStyle);
            var cb = PerfettoCrossBoundaryReceiver.Last;
            if (cb.SampleCount == 0)
            {
                GUILayout.Label("Waiting for host UnitySendMessage...", _labelStyle);
            }
            else
            {
                GUILayout.Label($"Last latency: {cb.LatencyUs / 1000.0:F2} ms ({cb.LatencyUs} us)", _highlightStyle);
                GUILayout.Label($"Detection work: {cb.WorkUs / 1000.0:F3} ms   Span ended: {cb.Ended}", _labelStyle);
                GUILayout.Label($"Span: {cb.SpanName}   cookie: {cb.Cookie}", _labelStyle);
                GUILayout.Label($"Samples: {cb.SampleCount}   avg: {PerfettoCrossBoundaryReceiver.AverageLatencyMs:F2} ms" +
                                $"   min: {PerfettoCrossBoundaryReceiver.MinLatencyMs:F2} ms" +
                                $"   max: {PerfettoCrossBoundaryReceiver.MaxLatencyMs:F2} ms", _labelStyle);
            }
#endif
            GUILayout.Space(8 * _uiScale);

            if (GUILayout.Button("Emit Marker (Perfetto.Instant)", _buttonStyle, GUILayout.Height(buttonHeight)))
            {
                EmitMarker();
            }

            if (GUILayout.Button(_sessionActive ? "Stop & Save Trace" : "Start Session", _buttonStyle, GUILayout.Height(buttonHeight)))
            {
                if (_sessionActive) TryStopAndSave(auto: false);
                else TryStartSession();
            }

            GUILayout.Space(6 * _uiScale);
            GUILayout.Label("Trace path is under Application.persistentDataPath. Pull with adb after Stop & Save.", _labelStyle);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}
#endif
