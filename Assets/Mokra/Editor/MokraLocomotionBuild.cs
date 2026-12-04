using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Mokra {
    [InitializeOnLoad]
    public static class MokraLocomotionBuild {
        static MokraLocomotionBuild() {
            EditorApplication.delayCall += () => {
                const string marker = "Temp/MokraLocomotionBuild.request";
                if (!File.Exists(marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
                File.Delete(marker);
                try { Build(); } catch (Exception error) { File.WriteAllText("Logs/MokraLocomotionBuild.txt", "FAILED\n" + error); Debug.LogException(error); }
            };
        }
        [MenuItem("Mokra/Locomotion/Build Verified Android APK")]
        public static void Build() {
            MokraLocomotionChecks.Verify();
            EditorSceneManager.SaveOpenScenes();
            string output = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "Mokra-VR-Locomotion.apk");
            var result = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                target = BuildTarget.Android, locationPathName = output, options = BuildOptions.Development
            });
            File.WriteAllText("Logs/MokraLocomotionBuild.txt", "Result: " + result.summary.result + "\nErrors: " + result.summary.totalErrors + "\nWarnings: " + result.summary.totalWarnings + "\nDuration: " + result.summary.totalTime + "\nOutput: " + output + "\nPhysical Quest/PCVR and two-client testing remain required.\n");
            if (result.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Android locomotion build failed. See Unity Console and Logs/MokraLocomotionBuild.txt");
        }
    }
}
