using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Hamersoft.UnityPerfetto.Editor
{
    /// <summary>
    /// Exports UnityPerfettoMono as an Android Gradle project (Unity as a Library) for integration
    /// into the UnityPerfettoAndroid host app.
    ///
    /// Menu:
    ///   UnityPerfetto/UaaL/Export Android Gradle Project
    ///   UnityPerfetto/UaaL/Create Android UaaL Build Profile
    /// Batchmode:
    ///   -batchmode -quit -projectPath UnityPerfettoMono -executeMethod Hamersoft.UnityPerfetto.Editor.UaaLExport.ExportBatch
    /// Optional:
    ///   -uaalExportPath <absolute-or-relative-path>
    ///   env UNITYPERFETTO_UAAL_EXPORT_PATH
    ///
    /// The export produces a Gradle project root at:
    ///   UnityPerfettoAndroid/unityLibraryExport/
    /// containing unityLibrary/ (and shared/). The Android host settings.gradle.kts includes
    /// :unityLibrary from that location when present.
    /// </summary>
    public static class UaaLExport
    {
        // Application.dataPath = <repo>/UnityPerfettoMono/Assets
        private const string DefaultExportPath = "../../UnityPerfettoAndroid/unityLibraryExport";
        private const string BuildProfileAssetPath = "Assets/Settings/Build Profiles/AndroidUaaL.asset";
        private const string ApkBuildProfileAssetPath = "Assets/Settings/Build Profiles/AndroidApk.asset";

        [MenuItem("UnityPerfetto/UaaL/Export Android Gradle Project")]
        public static void ExportMenu()
        {
            ExportTo(GetExportPath());
        }

        [MenuItem("UnityPerfetto/Android/Build APK (Dev)")]
        public static void BuildApkMenu()
        {
            BuildApk(GetApkPath());
        }

        [MenuItem("UnityPerfetto/UaaL/Create Android UaaL Build Profile")]
        public static void CreateBuildProfileMenu()
        {
            CreateOrUpdateBuildProfile();
        }

        [MenuItem("UnityPerfetto/Android/Create Android APK Build Profile")]
        public static void CreateApkBuildProfileMenu()
        {
            CreateOrUpdateApkBuildProfile();
        }

        public static void CreateOrUpdateBuildProfile()
        {
            Directory.CreateDirectory("Assets/Settings/Build Profiles");

            var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(BuildProfileAssetPath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<BuildProfile>();
                AssetDatabase.CreateAsset(profile, BuildProfileAssetPath);
            }

            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            EditorUserBuildSettings.exportAsGoogleAndroidProject = true;

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = profile;
            Debug.Log("[UnityPerfetto] Android UaaL build profile ready: " + BuildProfileAssetPath);
        }

        public static void CreateOrUpdateApkBuildProfile()
        {
            Directory.CreateDirectory("Assets/Settings/Build Profiles");

            var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(ApkBuildProfileAssetPath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<BuildProfile>();
                AssetDatabase.CreateAsset(profile, ApkBuildProfileAssetPath);
            }

            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = profile;
            Debug.Log("[UnityPerfetto] Android APK build profile ready: " + ApkBuildProfileAssetPath);
        }

        // Batchmode entrypoint.
        public static void ExportBatch()
        {
            try
            {
                ExportTo(GetExportPath());
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError("[UnityPerfetto] UaaL export failed: " + ex);
                EditorApplication.Exit(1);
            }
        }

        // Batchmode entrypoint for regular APK build.
        public static void BuildApkBatch()
        {
            try
            {
                BuildApk(GetApkPath());
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError("[UnityPerfetto] APK build failed: " + ex);
                EditorApplication.Exit(1);
            }
        }

        public static string GetApkPath()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-apkPath", StringComparison.OrdinalIgnoreCase))
                    return Path.GetFullPath(args[i + 1]);
            }

            var env = Environment.GetEnvironmentVariable("UNITYPERFETTO_APK_PATH");
            if (!string.IsNullOrEmpty(env)) return Path.GetFullPath(env);

            return Path.GetFullPath(Path.Combine(Application.dataPath, "../../Builds/Android/UnityPerfettoMono.apk"));
        }

        public static void BuildApk(string apkPath)
        {
            if (string.IsNullOrEmpty(apkPath))
                throw new ArgumentException("apkPath is required", nameof(apkPath));

            apkPath = Path.GetFullPath(apkPath);
            var dir = Path.GetDirectoryName(apkPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            EditorUserBuildSettings.development = true;

            var scenes = GetEnabledScenes();
            if (scenes.Length == 0)
                throw new InvalidOperationException("No enabled scenes in Build Settings. Add at least one enabled scene.");

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = apkPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.Development,
            };

            Debug.Log("[UnityPerfetto] Building Android APK to: " + apkPath);
            Debug.Log("[UnityPerfetto] Scenes: " + string.Join(", ", scenes));

            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            Debug.Log($"[UnityPerfetto] APK build result: {summary.result} (errors={summary.totalErrors}, warnings={summary.totalWarnings}, time={summary.totalTime}, output={summary.outputPath})");

            if (summary.result != BuildResult.Succeeded)
            {
                throw new Exception($"Unity Android APK build failed: {summary.result} ({summary.totalErrors} errors).");
            }
        }

        public static string GetExportPath()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-uaalExportPath", StringComparison.OrdinalIgnoreCase))
                    return Path.GetFullPath(args[i + 1]);
            }

            var env = Environment.GetEnvironmentVariable("UNITYPERFETTO_UAAL_EXPORT_PATH");
            if (!string.IsNullOrEmpty(env)) return Path.GetFullPath(env);

            return Path.GetFullPath(Path.Combine(Application.dataPath, DefaultExportPath));
        }

        public static void ExportTo(string exportPath)
        {
            if (string.IsNullOrEmpty(exportPath))
                throw new ArgumentException("exportPath is required", nameof(exportPath));

            exportPath = Path.GetFullPath(exportPath);
            if (Directory.Exists(exportPath))
            {
                // Unity expects to own this directory; clean stale export to avoid merge leftovers.
                Directory.Delete(exportPath, recursive: true);
            }
            Directory.CreateDirectory(exportPath);

            // Configure Android Gradle export (UaaL).
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            EditorUserBuildSettings.exportAsGoogleAndroidProject = true;
            EditorUserBuildSettings.development = false;

            var originalDefines = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android);
            var uaalDefines = AddDefine(AddDefine(originalDefines, "HAMERSOFT_PERFETTO"), "HAMERSOFT_PERFETTO_UAAL");
            PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Android, uaalDefines);

            var summary = default(BuildSummary);
            try
            {
                var scenes = GetEnabledScenes();
                if (scenes.Length == 0)
                    throw new InvalidOperationException("No enabled scenes in Build Settings. Add at least one enabled scene.");

                var options = new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = exportPath,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = BuildOptions.None,
                };

                Debug.Log("[UnityPerfetto] Exporting Android Gradle project (UaaL) to: " + exportPath);
                Debug.Log("[UnityPerfetto] Scenes: " + string.Join(", ", scenes));
                Debug.Log("[UnityPerfetto] exportAsGoogleAndroidProject=" + EditorUserBuildSettings.exportAsGoogleAndroidProject);
                Debug.Log("[UnityPerfetto] Android defines for UaaL export: " + uaalDefines);

                var report = BuildPipeline.BuildPlayer(options);
                summary = report.summary;
                Debug.Log($"[UnityPerfetto] Export result: {summary.result} (errors={summary.totalErrors}, warnings={summary.totalWarnings}, time={summary.totalTime}, output={summary.outputPath})");
            }
            finally
            {
                PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Android, originalDefines);
            }

            if (summary.result != BuildResult.Succeeded)
            {
                throw new Exception($"Unity Android UaaL export failed: {summary.result} ({summary.totalErrors} errors).");
            }

            // Unity exports a Gradle root project containing unityLibrary/ and shared/.
            // Keep that structure intact; the Android host includes :unityLibrary from <export>/unityLibrary.
            var unityLibrary = Path.Combine(exportPath, "unityLibrary");
            if (!Directory.Exists(unityLibrary))
            {
                // Some layouts may export the module directly.
                unityLibrary = exportPath;
            }

            if (!File.Exists(Path.Combine(unityLibrary, "build.gradle")) &&
                !File.Exists(Path.Combine(unityLibrary, "build.gradle.kts")))
            {
                Debug.LogWarning("[UnityPerfetto] Export completed but unityLibrary build.gradle was not found. Verify export output: " + exportPath);
            }
            else
            {
                Debug.Log("[UnityPerfetto] UaaL export ready. unityLibrary module: " + unityLibrary);
                Debug.Log("[UnityPerfetto] Android host will include it when present (UnityPerfettoAndroid/settings.gradle.kts). ");
            }
        }

        private static string AddDefine(string defines, string define)
        {
            var parts = (defines ?? string.Empty).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var part in parts)
            {
                if (string.Equals(part.Trim(), define, StringComparison.Ordinal))
                    return defines;
            }
            var list = new List<string>(parts);
            list.Add(define);
            return string.Join(";", list);
        }

        private static string[] GetEnabledScenes()
        {
            var scenes = EditorBuildSettings.scenes;
            var list = new System.Collections.Generic.List<string>(scenes.Length);
            foreach (var s in scenes)
            {
                if (s != null && s.enabled && !string.IsNullOrEmpty(s.path))
                    list.Add(s.path);
            }
            return list.ToArray();
        }
    }
}
