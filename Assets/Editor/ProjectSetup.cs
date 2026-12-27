using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Elandrula.EditorTools
{
    public static class ProjectSetup
    {
        const string ScenePath = "Assets/Scenes/Main.unity";

        public static void SetupAndExport()
        {
            EditorPrefs.SetString("AndroidSDKRoot", "/home/hatch/Android");
            EditorPrefs.SetString("AndroidNDKRoot",
                "/home/hatch/Unity/Hub/Editor/6000.3.30f1/Editor/Data/PlaybackEngines/AndroidPlayer/NDK");
            EditorPrefs.SetString("AndroidNdkRoot",
                "/home/hatch/Unity/Hub/Editor/6000.3.30f1/Editor/Data/PlaybackEngines/AndroidPlayer/NDK");
            EditorPrefs.SetString("AndroidJavaRoot",
                "/home/hatch/workspace/jdk/jdk-17.0.21+9");

            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(
                NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("ElandrulaGame");
            go.AddComponent<ElandrulaGame>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true),
            };

            PlayerSettings.companyName = "Tuxun";
            PlayerSettings.productName = "Elandrula: The Cellar";
            PlayerSettings.bundleVersion = "0.6.137";
            // v0.6.27 audit: offline single-player game, no
            // network code anywhere. submitAnalytics (HW
            // statistics) is set 0 in ProjectSettings.asset
            // (API removed in Unity 6); INTERNET permission
            // is stripped from the manifest at packaging.
            // v0.6.27 audit: splash background was Unity's
            // default grey #1F1F20 flashing before the black
            // window/intro; match the black everywhere else.
            PlayerSettings.SplashScreen.backgroundColor =
                Color.black;
            PlayerSettings.SetApplicationIdentifier(
                BuildTargetGroup.Android, "com.tuxun.elandrula.cellar");
            PlayerSettings.Android.bundleVersionCode = 188;
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,
                new[] { GraphicsDeviceType.OpenGLES3 });
            // v0.6.61 perf (36 FPS audit): mobile
            // multithreaded rendering was explicitly
            // off (inherited template default, no
            // design reason on record), so culling
            // + draw submission for 2000+ renderers
            // ran serially on the main thread.
            // Standard Unity GLES3 path, no visual
            // change.
            PlayerSettings.SetMobileMTRendering(
                BuildTargetGroup.Android, true);
            PlayerSettings.Android.applicationEntry =
                AndroidApplicationEntry.Activity;
            PlayerSettings.Android.minSdkVersion =
                AndroidSdkVersions.AndroidApiLevel25;
            PlayerSettings.Android.targetSdkVersion =
                AndroidSdkVersions.AndroidApiLevel35;
            PlayerSettings.SetScriptingBackend(
                BuildTargetGroup.Android, ScriptingImplementation.Mono2x);
            PlayerSettings.Android.targetArchitectures =
                AndroidArchitecture.ARMv7;
            PlayerSettings.defaultInterfaceOrientation =
                UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            AssetDatabase.SaveAssets();

            string outDir = Path.GetFullPath(Path.Combine(
                Application.dataPath, "../hidden/export"));
            if (Directory.Exists(outDir))
                Directory.Delete(outDir, true);
            Directory.CreateDirectory(outDir);
            EditorUserBuildSettings.exportAsGoogleAndroidProject = true;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = outDir,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            });
            Debug.Log("[Elandrula] Export result: "
                + report.summary.result + " out=" + outDir);
            if (report.summary.result
                != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }
    }
}
