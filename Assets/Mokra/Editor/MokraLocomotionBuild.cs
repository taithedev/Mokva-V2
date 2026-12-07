using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using Gorilla = GorillaLocomotion.Player;

namespace Mokra {
    [InitializeOnLoad]
    public static class MokraLocomotionBuild {
        internal const string MainScene = "Assets/Mokra/Maps/MainUPDATED.unity";
        internal const string MonsterScene = "Assets/Mokra/Maps/BecomeThemonster.unity";
        static readonly string[] Scenes = { MainScene, MonsterScene };
        internal static void ConfigureBuildScenes() => EditorBuildSettings.scenes =
            Scenes.Select(path => new EditorBuildSettingsScene(path, true)).ToArray();
        internal static bool HasQuestBuildScenes() =>
            EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).SequenceEqual(Scenes);
        const string RequestPath = "Temp/MokraLocomotionBuild.request";
        const string ReportPath = "Logs/MokraQuestRelease.txt";

        static MokraLocomotionBuild() => EditorApplication.update += CheckRequest;

        static void CheckRequest() {
            if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isUpdating || !File.Exists(RequestPath)) return;
            string request = File.ReadAllText(RequestPath).Trim();
            File.Delete(RequestPath);
            try {
                if (request == "prepare") Prepare();
                else if (request == "verify") MokraComputerChecks.Run();
                else if (request == "smoke") MokraLocomotionSmoke.Begin();
                else Build();
            } catch (Exception error) {
                File.AppendAllText(ReportPath, "FAILED\n" + error + "\n");
                Debug.LogException(error);
            }
        }

        [MenuItem("Mokra/Release/Prepare Main Updated and Become the Monster")]
        public static void Prepare() {
            var active = SceneManager.GetActiveScene();
            if (active.path != MainScene) throw new InvalidOperationException("Open MainUPDATED before preparing the Quest release.");
            if (Lightmapping.isRunning) throw new InvalidOperationException("Wait for lighting bake to finish before saving MainUPDATED.");
            Directory.CreateDirectory("Logs");
            File.WriteAllText(ReportPath, "");
            ConfigureBuildScenes();
            foreach (string path in Scenes) {
                var scene = SceneManager.GetSceneByPath(path);
                bool opened = !scene.isLoaded;
                if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try {
                    PrepareScene(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException($"Could not save {scene.name}.");
                } finally {
                    if (opened) EditorSceneManager.CloseScene(scene, true);
                }
            }
            File.AppendAllText(ReportPath, "Prepared both Quest build scenes.\n");
        }

        static void PrepareScene(Scene scene) {
            var roots = scene.GetRootGameObjects();
            var gorilla = roots.SelectMany(root => root.GetComponentsInChildren<Gorilla>()).Single(solver => solver.enabled);
            var player = gorilla.GetComponent<MokraPlayer>();
            var tracker = gorilla.GetComponent<MokraXRTracking>();
            var camera = player && player.head ? player.head.GetComponent<Camera>() : null;
            var binding = gorilla.GetComponent<MokraTrackedAvatarBinding>();
            if (!player || !camera || !tracker || !binding || !binding.avatar || !gorilla.bodyCollider ||
                !gorilla.leftHandFollower || !gorilla.rightHandFollower || !tracker.trackingSpace)
                throw new InvalidOperationException($"{scene.name} has incomplete VR rig references.");
            if (roots.SelectMany(root => root.GetComponentsInChildren<Prism.Locomotion.AYLYN.AYLYN>()).Any(legacy => legacy.enabled))
                throw new InvalidOperationException($"{scene.name} has an active legacy locomotion component.");

            Undo.RecordObjects(new UnityEngine.Object[] { player, gorilla, tracker, binding }, "Configure Quest tracking");
            player.externalTracking = true;
            gorilla.externallyTracked = true;
            tracker.gorilla = gorilla;
            tracker.locomotion = null;
            tracker.head = player.head;
            tracker.leftController = player.leftHand;
            tracker.rightController = player.rightHand;
            binding.gorilla = gorilla;
            binding.locomotion = null;
            binding.proxy = player;
            foreach (var desktop in roots.SelectMany(root => root.GetComponentsInChildren<MokraDesktopView>(true)))
                Undo.DestroyObjectImmediate(desktop);

            var screens = roots.SelectMany(root => root.GetComponentsInChildren<MokraWardrobe>()).Where(screen => !screen.portable).ToArray();
            if (screens.Count(screen => !screen.WardrobeOnly) != 1 || screens.Any(screen => !screen.canvas))
                throw new InvalidOperationException($"{scene.name} needs one physical computer and valid screen canvases.");
            foreach (var screen in screens) {
                Undo.RecordObjects(new UnityEngine.Object[] { screen, screen.canvas }, "Link Quest computer and wardrobe");
                screen.player = player;
                screen.viewCamera = camera;
                screen.canvas.worldCamera = camera;
                if (!screen.WardrobeOnly) screen.startScreen = MokraOS.Screen.Home;
                PrefabUtility.RecordPrefabInstancePropertyModifications(screen);
                PrefabUtility.RecordPrefabInstancePropertyModifications(screen.canvas);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            File.AppendAllText(ReportPath, $"{scene.name}: one Gorilla solver, local tracked avatar, {screens.Length} bound world screens.\n");
        }

        [MenuItem("Mokra/Release/Build Quest APK")]
        public static void Build() {
            if (!HasQuestBuildScenes())
                throw new InvalidOperationException("Quest builds must contain MainUPDATED followed by BecomeThemonster.");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android ||
                PlayerSettings.Android.targetArchitectures != AndroidArchitecture.ARM64 ||
                PlayerSettings.GetScriptingBackend(BuildTargetGroup.Android) != ScriptingImplementation.IL2CPP)
                throw new InvalidOperationException("Quest builds require Android, ARM64 and IL2CPP.");
            var settings = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android);
            if (!settings || !settings.InitManagerOnStart || !settings.Manager ||
                settings.Manager.activeLoaders.Count != 1 || !(settings.Manager.activeLoaders[0] is OpenXRLoader))
                throw new InvalidOperationException("Quest builds require the Android OpenXR loader to start automatically.");
            foreach (string path in Scenes) {
                var scene = SceneManager.GetSceneByPath(path);
                if (scene.isLoaded && scene.isDirty && !EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException($"Could not save {scene.name} before building.");
            }

            string output = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "Mokra-Quest-Main-Updated.apk");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = Scenes,
                target = BuildTarget.Android,
                locationPathName = output,
                options = BuildOptions.None
            });
            var summary = report.summary;
            File.AppendAllText(ReportPath, $"Result: {summary.result}\nErrors: {summary.totalErrors}\nWarnings: {summary.totalWarnings}\nDuration: {summary.totalTime}\nOutput: {output}\n");
            if (summary.result != BuildResult.Succeeded || summary.totalErrors != 0)
                throw new InvalidOperationException("Quest build reported errors. See the Unity build log.");
        }
    }
}
