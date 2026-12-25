using System;
using UnityEngine;

namespace Hamersoft.UnityPerfetto
{
    [AddComponentMenu("Perfetto/Perfetto Bootstrap")]
    [DisallowMultipleComponent]
    public class PerfettoBootstrap : MonoBehaviour
    {
        public PerfettoBackend backend = PerfettoBackend.InProcess;
        public bool autoStartSession = true;
        public bool startOnEnable = true;
        public bool stopAndSaveOnDisable = true;
        public string traceFilePrefix = "unityperfetto";
        public bool showOnScreenControls = true;
        public bool logToConsole = true;

        private bool _startedByThisComponent;

        public bool SessionActive { get; private set; }
        public string LastTracePath { get; private set; }
        public PerfettoStatus LastStatus { get; private set; }
        public string LastErrorMessage { get; private set; }

        public PerfettoStatus StartTracing()
        {
            try
            {
                if (SessionActive && _startedByThisComponent)
                {
                    LastStatus = PerfettoStatus.AlreadyInitialized;
                    LastErrorMessage = "Perfetto session is already active for this component.";
                    if (logToConsole)
                    {
                        Debug.Log("[PerfettoBootstrap] StartTracing skipped: " + LastErrorMessage);
                    }

                    return LastStatus;
                }

                var initStatus = Perfetto.Init(backend);
                LastStatus = initStatus;
                LastErrorMessage = Perfetto.LastError;

                if (autoStartSession)
                {
                    var startStatus = Perfetto.StartSession();
                    LastStatus = startStatus;
                    LastErrorMessage = Perfetto.LastError;
                    SessionActive = startStatus == PerfettoStatus.Ok;
                    _startedByThisComponent = SessionActive;
                    if (logToConsole)
                    {
                        Debug.Log("[PerfettoBootstrap] StartTracing init=" + initStatus + " start=" + startStatus + " active=" + SessionActive + " error=" + LastErrorMessage);
                    }

                    return startStatus;
                }

                SessionActive = false;
                _startedByThisComponent = false;
                if (logToConsole)
                {
                    Debug.Log("[PerfettoBootstrap] StartTracing init=" + initStatus + " (autoStartSession disabled) error=" + LastErrorMessage);
                }

                return initStatus;
            }
            catch (Exception e)
            {
                LastStatus = PerfettoStatus.Internal;
                LastErrorMessage = e.Message;
                if (!_startedByThisComponent)
                {
                    SessionActive = false;
                }

                if (logToConsole)
                {
                    Debug.LogError("[PerfettoBootstrap] StartTracing failed: " + e);
                }

                return LastStatus;
            }
        }

        public PerfettoStatus StopAndSaveTrace()
        {
            try
            {
                if (!SessionActive)
                {
                    LastStatus = PerfettoStatus.NoSession;
                    LastErrorMessage = "No active Perfetto session owned by this component.";
                    if (logToConsole)
                    {
                        Debug.LogWarning("[PerfettoBootstrap] StopAndSaveTrace: " + LastErrorMessage);
                    }

                    return LastStatus;
                }

                var status = PerfettoTrace.StopSessionAndSave(out var savedPath, out var error, null, traceFilePrefix);
                LastStatus = status;
                LastErrorMessage = error ?? Perfetto.LastError;

                if (status == PerfettoStatus.Ok)
                {
                    LastTracePath = savedPath;
                    SessionActive = false;
                }
                else if (status == PerfettoStatus.NoSession || status == PerfettoStatus.NotInitialized || status == PerfettoStatus.NotSupported)
                {
                    SessionActive = false;
                }

                if (logToConsole)
                {
                    Debug.Log("[PerfettoBootstrap] StopAndSaveTrace status=" + status + " path=" + LastTracePath + " error=" + LastErrorMessage);
                }

                return status;
            }
            catch (Exception e)
            {
                LastStatus = PerfettoStatus.Internal;
                LastErrorMessage = e.Message;
                SessionActive = false;
                if (logToConsole)
                {
                    Debug.LogError("[PerfettoBootstrap] StopAndSaveTrace failed: " + e);
                }

                return LastStatus;
            }
        }

        public void StopTracing()
        {
            try
            {
                if (!SessionActive)
                {
                    LastStatus = PerfettoStatus.NoSession;
                    LastErrorMessage = "No active Perfetto session owned by this component.";
                    if (logToConsole)
                    {
                        Debug.LogWarning("[PerfettoBootstrap] StopTracing: " + LastErrorMessage);
                    }

                    return;
                }

                var status = Perfetto.StopSession(out _);
                LastStatus = status;
                LastErrorMessage = Perfetto.LastError;
                SessionActive = false;

                if (logToConsole)
                {
                    Debug.Log("[PerfettoBootstrap] StopTracing status=" + status + " error=" + LastErrorMessage);
                }
            }
            catch (Exception e)
            {
                LastStatus = PerfettoStatus.Internal;
                LastErrorMessage = e.Message;
                SessionActive = false;
                if (logToConsole)
                {
                    Debug.LogError("[PerfettoBootstrap] StopTracing failed: " + e);
                }
            }
        }

        public void ShutdownTracing()
        {
            try
            {
                if (SessionActive && _startedByThisComponent)
                {
                    if (stopAndSaveOnDisable)
                    {
                        StopAndSaveTrace();
                    }
                    else
                    {
                        StopTracing();
                    }
                }

                if (_startedByThisComponent)
                {
                    Perfetto.Shutdown();
                    _startedByThisComponent = false;
                    if (logToConsole)
                    {
                        Debug.Log("[PerfettoBootstrap] ShutdownTracing complete (owned session).");
                    }
                }
                else
                {
                    if (logToConsole)
                    {
                        Debug.Log("[PerfettoBootstrap] ShutdownTracing skipped (session not owned by this component).");
                    }
                }
            }
            catch (Exception e)
            {
                LastStatus = PerfettoStatus.Internal;
                LastErrorMessage = e.Message;
                if (logToConsole)
                {
                    Debug.LogError("[PerfettoBootstrap] ShutdownTracing failed: " + e);
                }
            }
        }

        private void OnEnable()
        {
            try
            {
                if (startOnEnable && autoStartSession)
                {
                    StartTracing();
                }
            }
            catch (Exception e)
            {
                LastStatus = PerfettoStatus.Internal;
                LastErrorMessage = e.Message;
                if (logToConsole)
                {
                    Debug.LogError("[PerfettoBootstrap] OnEnable failed: " + e);
                }
            }
        }

        private void OnDisable()
        {
            try
            {
                if (stopAndSaveOnDisable && SessionActive)
                {
                    StopAndSaveTrace();
                }
            }
            catch (Exception e)
            {
                LastStatus = PerfettoStatus.Internal;
                LastErrorMessage = e.Message;
                if (logToConsole)
                {
                    Debug.LogError("[PerfettoBootstrap] OnDisable failed: " + e);
                }
            }
        }

        private void OnDestroy()
        {
            try
            {
                if (_startedByThisComponent)
                {
                    if (SessionActive)
                    {
                        if (stopAndSaveOnDisable)
                        {
                            StopAndSaveTrace();
                        }
                        else
                        {
                            StopTracing();
                        }
                    }

                    Perfetto.Shutdown();
                    if (logToConsole)
                    {
                        Debug.Log("[PerfettoBootstrap] OnDestroy shutdown complete (owned session).");
                    }
                }
            }
            catch (Exception e)
            {
                LastStatus = PerfettoStatus.Internal;
                LastErrorMessage = e.Message;
                if (logToConsole)
                {
                    Debug.LogError("[PerfettoBootstrap] OnDestroy failed: " + e);
                }
            }
        }

        private void OnGUI()
        {
            if (!showOnScreenControls)
            {
                return;
            }

            const int width = 360;
            const int height = 150;
            var areaStarted = false;
            try
            {
                GUILayout.BeginArea(new Rect(10, 10, width, height), GUI.skin.box);
                areaStarted = true;
                GUILayout.Label("Perfetto (" + backend + ")");
                GUILayout.Label("Active: " + SessionActive + " Status: " + LastStatus);
                GUILayout.Label("Last: " + (string.IsNullOrEmpty(LastTracePath) ? "(none)" : LastTracePath));

                if (!SessionActive)
                {
                    if (GUILayout.Button("Start Tracing"))
                    {
                        StartTracing();
                    }
                }
                else
                {
                    if (GUILayout.Button("Stop & Save Trace"))
                    {
                        StopAndSaveTrace();
                    }
                }
            }
            catch (Exception e)
            {
                LastStatus = PerfettoStatus.Internal;
                LastErrorMessage = e.Message;
                if (logToConsole)
                {
                    Debug.LogError("[PerfettoBootstrap] OnGUI failed: " + e);
                }
            }
            finally
            {
                if (areaStarted)
                {
                    GUILayout.EndArea();
                }
            }
        }
    }
}
