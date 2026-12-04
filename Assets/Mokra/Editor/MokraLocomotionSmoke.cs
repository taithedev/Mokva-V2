using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Prism.Locomotion.AYLYN;

namespace Mokra {
    [InitializeOnLoad]
    public static class MokraLocomotionSmoke {
        const string KeyName = "Mokra.LocomotionSmoke";
        static AYLYN solver;
        static Rigidbody body;
        static double started;
        static bool sampled, released, xr;
        static Vector3 position;
        static float travel, peakSpeed;
        static int exceptions;
        static readonly StringBuilder errors = new StringBuilder();
        static MokraLocomotionSmoke() {
            EditorApplication.playModeStateChanged += State;
            EditorApplication.update += Update;
            EditorApplication.delayCall += () => { if (File.Exists("Temp/MokraLocomotionSmoke.request") && !EditorApplication.isPlayingOrWillChangePlaymode) { File.Delete("Temp/MokraLocomotionSmoke.request"); Begin(); } };
        }
        [MenuItem("Mokra/Locomotion/Run Desktop Play Mode Smoke Check")]
        public static void Begin() {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
            SessionState.SetBool(KeyName, true); EditorApplication.EnterPlaymode();
        }
        static void State(PlayModeStateChange state) {
            if (!SessionState.GetBool(KeyName, false)) return;
            if (state == PlayModeStateChange.EnteredPlayMode) {
                started = EditorApplication.timeSinceStartup; sampled = released = false; exceptions = 0; errors.Clear();
                solver = UnityEngine.Object.FindObjectOfType<AYLYN>(); body = solver ? solver.GetComponent<Rigidbody>() : null;
                xr = UnityEngine.XR.XRSettings.isDeviceActive;
                Application.logMessageReceived += Log;
            }
            if (state == PlayModeStateChange.ExitingPlayMode) { Application.logMessageReceived -= Log; SessionState.SetBool(KeyName, false); }
        }
        static void Log(string condition, string stack, LogType type) { if (type == LogType.Exception) { exceptions++; errors.AppendLine(condition); } }
        static void Update() {
            if (!SessionState.GetBool(KeyName, false) || !EditorApplication.isPlaying || EditorApplication.isPaused || !body) return;
            double elapsed = EditorApplication.timeSinceStartup - started;
            if (elapsed < 2) return;
            if (!sampled) { sampled = true; position = body.position; travel = peakSpeed = 0; }
            if (!xr && Keyboard.current != null && elapsed < 3) InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(UnityEngine.InputSystem.Key.W));
            else if (!released && Keyboard.current != null) { InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState()); released = true; }
            travel = Mathf.Max(travel, Vector3.ProjectOnPlane(body.position - position, Vector3.up).magnitude);
            peakSpeed = Mathf.Max(peakSpeed, Vector3.ProjectOnPlane(body.velocity, Vector3.up).magnitude);
            if (elapsed < 5) return;
            var report = new StringBuilder("Mokra Play Mode smoke check\n");
            report.AppendLine("XR runtime active: " + xr);
            report.AppendLine("Aylyn initialized and running: " + (solver && solver.isActiveAndEnabled));
            report.AppendLine("Mode desktop: " + (solver && solver.IsPCActive));
            report.AppendLine("Injected W movement planar distance: " + travel.ToString("F3") + "m; peak speed: " + peakSpeed.ToString("F3") + "m/s");
            report.AppendLine("Desktop movement check: " + (xr ? "SKIPPED (live XR runtime)" : travel > .05f && peakSpeed > .1f ? "PASS" : "FAIL"));
            report.AppendLine("Managed exceptions after startup: " + exceptions + "\n" + errors);
            report.AppendLine("Physical VR poses, haptics and two-client networking were not tested.");
            report.AppendLine(MokraAylynSimulation.RunStepChecks()); File.WriteAllText("Logs/MokraLocomotionSmoke.txt", report.ToString());
            Application.logMessageReceived -= Log;
            SessionState.SetBool(KeyName, false); EditorApplication.ExitPlaymode();
        }
    }
}
