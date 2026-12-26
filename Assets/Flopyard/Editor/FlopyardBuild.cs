using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Flopyard.EditorTools
{
    // Menu: Flopyard > Build Android APK. Needs the Android Build Support module from Unity Hub.
    public static class FlopyardBuild
    {
        const string ScenePath = "Assets/Flopyard/Flopyard.unity";

        // Runs whenever the project opens, so a cloud builder that never sees the menus gets the same settings.
        [InitializeOnLoadMethod]
        static void ApplySettings()
        {
            PlayerSettings.companyName = "Flopyard"; PlayerSettings.productName = "Flopyard Unity"; PlayerSettings.bundleVersion = "0.2"; PlayerSettings.Android.bundleVersionCode = 2;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.flopyard.unity"); // its own id, so it installs next to the web version
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        }

        // For Unity Build Automation: Advanced settings, Pre-export method name.
        public static void CloudPrepare()
        {
            ApplySettings();
            if (!File.Exists(ScenePath)) EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single), ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        [MenuItem("Flopyard/Create Scene")]
        public static void CreateScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Scene s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); // the game builds everything itself
            EditorSceneManager.SaveScene(s, ScenePath);
        }

        [MenuItem("Flopyard/Build Android APK")]
        public static void Build()
        {
            if (!File.Exists(ScenePath)) CreateScene();
            if (!File.Exists(ScenePath)) { Debug.LogError("Flopyard: the scene was not created, so nothing was built."); return; }
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android)) { Debug.LogError("Flopyard: install Android Build Support in Unity Hub first."); return; }

            ApplySettings();
            EditorUserBuildSettings.buildAppBundle = false;

            Directory.CreateDirectory("Builds");
            BuildPlayerOptions o = new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = "Builds/Flopyard.apk", target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, options = BuildOptions.None };
            UnityEditor.Build.Reporting.BuildReport r = BuildPipeline.BuildPlayer(o);
            if (r.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded) { Debug.Log("Flopyard: built " + Path.GetFullPath(o.locationPathName)); EditorUtility.RevealInFinder(o.locationPathName); }
            else Debug.LogError("Flopyard: the build failed with " + r.summary.totalErrors + " errors. Scroll up in the Console for the first one.");
        }
    }
}
