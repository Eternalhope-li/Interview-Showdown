using System;
using System.Collections.Generic;
using System.IO;
using InterviewSimulator.UI;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace InterviewSimulator.EditorTools
{
    public static class ProjectBuilder
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";
        private static string BuildPath => Environment.GetEnvironmentVariable("INTERVIEW_WINDOWS_OUTPUT") ?? "Builds/Windows/面试对决.exe";
        private const string AndroidBuildPath = "Builds/Android/面试对决.apk";
        private const string ApplicationId = "com.interviewsimulator.game";

        [InitializeOnLoadMethod]
        private static void ScheduleInitialSetup()
        {
            EditorApplication.delayCall += EnsureInitialized;
        }

        private static void EnsureInitialized()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }

            bool missingScene = !File.Exists(ScenePath);
            bool missingBuildEntry = EditorBuildSettings.scenes.Length == 0;
            if (missingScene || missingBuildEntry)
            {
                InitializeProject();
            }
        }

        [MenuItem("Interview Simulator/Initialize Project")]
        public static void InitializeProject()
        {
            Directory.CreateDirectory("Assets/Scenes");
            if (!File.Exists(ScenePath))
            {
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                GameObject host = new GameObject("Interview Simulator");
                host.AddComponent<InterviewApp>();
                EditorSceneManager.SaveScene(scene, ScenePath);
            }

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };

            PlayerSettings.productName = "面试对决";
            PlayerSettings.companyName = "Interview Simulator";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, ApplicationId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, ApplicationId);
            PlayerSettings.bundleVersion = "1.3.1";
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1440;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = false;
            PlayerSettings.forceSingleInstance = true;
            ConfigureApplicationIcons();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Interview Simulator project initialized: " + ScenePath);
        }

        private static void ConfigureApplicationIcons()
        {
            int[] requiredSizes = PlayerSettings.GetIconSizesForTargetGroup(
                BuildTargetGroup.Standalone,
                IconKind.Application);
            List<Texture2D> icons = new List<Texture2D>();
            foreach (int size in requiredSizes)
            {
                string iconPath = size == 512
                    ? "Assets/Art/Branding/app_icon.png"
                    : "Assets/Art/Branding/app_icon_" + size + ".png";
                Texture2D icon = AssetDatabase.LoadAssetAtPath<Texture2D>(iconPath);
                if (icon == null)
                {
                    throw new BuildFailedException(
                        "Missing Windows application icon for Unity's required size " +
                        size + "x" + size + ": " + iconPath);
                }
                if (icon.width != size || icon.height != size)
                {
                    throw new BuildFailedException(
                        "Application icon has the wrong dimensions for Unity's required slot " +
                        size + "x" + size + ": " + iconPath);
                }
                icons.Add(icon);
            }
            PlayerSettings.SetIconsForTargetGroup(
                BuildTargetGroup.Standalone,
                icons.ToArray(),
                IconKind.Application);
            Debug.Log(
                "Configured Windows application icons for Unity slots: " +
                string.Join(", ", requiredSizes));
        }

        private static void ConfigureAndroidPlayer()
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, ApplicationId);
            PlayerSettings.Android.bundleVersionCode = 12;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel22;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.targetArchitectures =
                AndroidArchitecture.ARMv7 | AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(
                NamedBuildTarget.Android,
                ScriptingImplementation.IL2CPP);

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            int[] requiredSizes = PlayerSettings.GetIconSizesForTargetGroup(
                BuildTargetGroup.Android,
                IconKind.Application);
            List<Texture2D> icons = new List<Texture2D>();
            foreach (int size in requiredSizes)
            {
                string iconPath = "Assets/Art/Branding/app_icon_" + size + ".png";
                TextureImporter importer = AssetImporter.GetAtPath(iconPath) as TextureImporter;
                if (importer == null)
                {
                    throw new BuildFailedException(
                        "Missing Android application icon importer: " + iconPath);
                }
                bool needsReimport =
                    importer.npotScale != TextureImporterNPOTScale.None ||
                    importer.mipmapEnabled ||
                    !importer.alphaIsTransparency;
                if (importer.npotScale != TextureImporterNPOTScale.None)
                {
                    importer.npotScale = TextureImporterNPOTScale.None;
                }
                if (importer.mipmapEnabled)
                {
                    importer.mipmapEnabled = false;
                }
                if (!importer.alphaIsTransparency)
                {
                    importer.alphaIsTransparency = true;
                }
                if (needsReimport)
                {
                    importer.SaveAndReimport();
                }
                Texture2D icon = AssetDatabase.LoadAssetAtPath<Texture2D>(iconPath);
                if (icon == null)
                {
                    throw new BuildFailedException(
                        "Missing Android application icon for Unity's required size " +
                        size + "x" + size + ": " + iconPath);
                }
                if (icon.width != size || icon.height != size)
                {
                    throw new BuildFailedException(
                        "Android application icon has the wrong dimensions for Unity's required slot " +
                        size + "x" + size + ": " + iconPath);
                }
                icons.Add(icon);
            }
            PlayerSettings.SetIconsForTargetGroup(
                BuildTargetGroup.Android,
                icons.ToArray(),
                IconKind.Application);

            AssetDatabase.SaveAssets();
            Debug.Log(
                "Configured Android player: landscape, IL2CPP, ARMv7 + ARM64, icons: " +
                string.Join(", ", requiredSizes));
        }

        [MenuItem("Interview Simulator/Build Windows x64")]
        public static void BuildWindows()
        {
            InitializeProject();
            ValidateRuntimeContent();
            ValidateProfileSerialization();
            Directory.CreateDirectory(Path.GetDirectoryName(BuildPath));

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = BuildPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            Debug.Log(
                "Windows build result: " + summary.result +
                ", errors: " + summary.totalErrors +
                ", size: " + summary.totalSize +
                ", time: " + summary.totalTime +
                ", output: " + Path.GetFullPath(BuildPath));

            if (summary.result != BuildResult.Succeeded)
            {
                throw new BuildFailedException("Windows x64 build failed.");
            }
        }

        [MenuItem("Interview Simulator/Build Android APK")]
        public static void BuildAndroid()
        {
            InitializeProject();
            ConfigureAndroidPlayer();
            ValidateRuntimeContent();
            ValidateProfileSerialization();
            Directory.CreateDirectory(Path.GetDirectoryName(AndroidBuildPath));

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = AndroidBuildPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            Debug.Log(
                "Android build result: " + summary.result +
                ", errors: " + summary.totalErrors +
                ", size: " + summary.totalSize +
                ", time: " + summary.totalTime +
                ", output: " + Path.GetFullPath(AndroidBuildPath));

            if (summary.result != BuildResult.Succeeded)
            {
                throw new BuildFailedException("Android APK build failed.");
            }
        }

        [MenuItem("Interview Simulator/Validate Runtime Content")]
        public static void ValidateRuntimeContent()
        {
            System.Collections.Generic.IReadOnlyList<InterviewSimulator.Core.ResumeData> resumes =
                ResumeLibrary.LoadAll();
            Debug.Log("Runtime content validation passed: " + resumes.Count + " resumes.");
        }

        private static void ValidateProfileSerialization()
        {
            InterviewSimulator.Core.PlayerProfileData expected =
                InterviewSimulator.Core.PlayerProfileRules.CreateDefault();
            string json;
            string error;
            if (!InterviewSimulator.Persistence.PlayerProfileFileCodec.TryEncode(
                    expected,
                    out json,
                    out error))
            {
                throw new BuildFailedException("Player profile JSON encoding failed: " + error);
            }
            InterviewSimulator.Core.PlayerProfileData actual;
            if (!InterviewSimulator.Persistence.PlayerProfileFileCodec.TryDecode(
                    json,
                    out actual,
                    out error))
            {
                Directory.CreateDirectory("work");
                File.WriteAllText("work/profile-roundtrip-failed.json", json);
                throw new BuildFailedException(
                    "Player profile JSON roundtrip failed: " + error +
                    ". Dump: work/profile-roundtrip-failed.json");
            }
            Debug.Log("Profile serialization roundtrip passed.");
        }
    }
}
