#if HAMERSOFT_PERFETTO
using System;
using System.IO;
using Hamersoft.UnityPerfetto.Smoke;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Hamersoft.UnityPerfetto.Editor
{
    /// <summary>
    /// Hooks the standalone Android Perfetto smoke example into Unity's normal Build window /
    /// Build Profile flow. This processor (and the smoke scripts) compile only when
    /// HAMERSOFT_PERFETTO is defined; without the symbol nothing is wired up.
    ///
    /// Runtime wiring lives in PerfettoAndroidSmoke ([RuntimeInitializeOnLoadMethod]), so no
    /// scene edits or custom build button are needed. This hook validates the wiring on every
    /// Android player build.
    /// </summary>
    public sealed class PerfettoBuildProcessor : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        public int callbackOrder => 0;

        private const string Define = "HAMERSOFT_PERFETTO";
        private const string UaalDefine = "HAMERSOFT_PERFETTO_UAAL";
        private const string ReceiverTypeName = "Hamersoft.UnityPerfetto.Smoke.PerfettoCrossBoundaryReceiver";
        private const string NativeLibName = "libunityperfetto.so";

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.Android) return;

            // Compile-time check that the define-gated example script is present.
            var smokeType = typeof(PerfettoAndroidSmoke);

            var effectiveDefines = GetEffectiveAndroidDefines();
            var hasDefine = HasDefine(effectiveDefines, Define);
            if (!hasDefine)
            {
                Debug.LogWarning($"[UnityPerfetto] {Define} is not in the effective Android scripting define symbols; " +
                                 "the Perfetto smoke example will not be compiled into the player.");
            }

            // The UaaL receiver is only compiled for Gradle exports (UaaLExport adds HAMERSOFT_PERFETTO_UAAL),
            // so detect it by name rather than with a compile-time reference.
            var receiverType = FindRuntimeType(ReceiverTypeName);
            var hasUaalDefine = HasDefine(effectiveDefines, UaalDefine);
            if (hasUaalDefine && receiverType == null)
            {
                Debug.LogWarning($"[UnityPerfetto] {UaalDefine} is set but {ReceiverTypeName} was not found.");
            }

            var activeProfile = BuildProfile.GetActiveBuildProfile();
            var scenes = activeProfile != null && activeProfile.overrideGlobalScenes
                ? activeProfile.scenes
                : EditorBuildSettings.scenes;
            var enabledScenes = 0;
            foreach (var scene in scenes)
            {
                if (scene != null && scene.enabled && !string.IsNullOrEmpty(scene.path))
                    enabledScenes++;
            }
            if (enabledScenes == 0)
            {
                Debug.LogWarning("[UnityPerfetto] No enabled scenes in Build Settings; " +
                                 "the Android build cannot include the smoke example.");
            }

            if (!HasAndroidNativeLib())
            {
                Debug.LogWarning($"[UnityPerfetto] No Android {NativeLibName} found in the project/package. " +
                                 "Perfetto native calls will fail in the built APK.");
            }

            var wired = smokeType.Name + (receiverType != null ? ", " + receiverType.Name : "");
            Debug.Log($"[UnityPerfetto] {Define} active: Perfetto Android smoke example wired " +
                      $"({wired}, uaal={hasUaalDefine}, scenes={enabledScenes}, output={report.summary.outputPath}).");
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.Android) return;

            var path = report.summary.outputPath;
            var bytes = !string.IsNullOrEmpty(path) && File.Exists(path) ? new FileInfo(path).Length : 0;

            Debug.Log($"[UnityPerfetto] Android player build finished: {path} ({bytes} bytes). " +
                      "Install with adb install -r, tap 'Emit Marker (Perfetto.Instant)' then " +
                      "'Stop & Save Trace', and pull the .pftrace from Application.persistentDataPath.");
        }

        internal static string GetEffectiveAndroidDefines()
        {
            var activeProfile = BuildProfile.GetActiveBuildProfile();
            var profileDefines = activeProfile != null ? activeProfile.scriptingDefines : null;
            return profileDefines != null && profileDefines.Length > 0
                ? string.Join(";", profileDefines)
                : PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android);
        }

        internal static bool HasDefine(string defines, string name)
        {
            return Array.Exists((defines ?? string.Empty).Split(';'),
                d => string.Equals(d.Trim(), name, StringComparison.Ordinal));
        }

        private static Type FindRuntimeType(string typeName)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.IsDynamic) continue;
                var type = assembly.GetType(typeName, throwOnError: false);
                if (type != null) return type;
            }
            return null;
        }

        private static bool HasAndroidNativeLib()
        {
            foreach (var guid in AssetDatabase.FindAssets("libunityperfetto"))
            {
                var assetPath = AssetDatabase.GUIDToAssetPath(guid);
                if (assetPath.IndexOf("/Plugins/Android/libs/", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    assetPath.EndsWith(NativeLibName, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }
    }
}
#endif
