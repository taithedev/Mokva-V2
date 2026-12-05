using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.XR.Management;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;
using Prism.Locomotion.AYLYN;
using Object = UnityEngine.Object;

namespace Mokra {
    // Edit-mode checks exercise the actual Aylyn collision solver without moving the user's rig.
    // A pass establishes configuration and synthetic physics behavior, never headset feel.
    public static class MokraLocomotionChecks {
        const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        const string LocalPrefab = "Assets/Mokra/Prefabs/Mokra Main Local Rig.prefab";
        const string RemotePrefab = "Assets/Mokra/Prefabs/Mokra Network Avatar.prefab";
        static readonly StringBuilder report = new StringBuilder();
        static int passed, failed;

        [MenuItem("Mokra/Locomotion/Verify Configuration and Collision Solver")]
        public static void Verify() {
            if(Object.FindObjectOfType<GorillaLocomotion.Player>()){MokraGorillaMigration.Verify();return;}
            report.Clear(); passed = failed = 0;
            report.AppendLine("Mokra locomotion verification (Unity " + Application.unityVersion + ")");
            report.AppendLine(DateTime.UtcNow.ToString("u"));
            report.AppendLine("Tests run against real serialized references and Unity Physics queries in edit mode.");
            try {
                Section("Current scene");
                var scene = SceneManager.GetActiveScene();
                Check(scene.IsValid() && scene.isLoaded, "A loaded current scene is available");
                var locomotions = new List<AYLYN>();
                if (scene.IsValid() && scene.isLoaded) foreach (var root in scene.GetRootGameObjects())
                    foreach (var loco in root.GetComponentsInChildren<AYLYN>(true))
                        if (loco.isActiveAndEnabled) locomotions.Add(loco);
                Check(locomotions.Count == 1, "Exactly one active Aylyn locomotion in current scene (found " + locomotions.Count + ")");
                foreach (var loco in locomotions) ValidateRig(loco, "Scene");

                Section("Player prefab");
                var local = AssetDatabase.LoadAssetAtPath<GameObject>(LocalPrefab);
                Check(local, "Local player prefab exists");
                if (local) {
                    var prefabLocomotions = local.GetComponentsInChildren<AYLYN>(true);
                    Check(prefabLocomotions.Length == 1, "Local prefab has one Aylyn solver");
                    foreach (var loco in prefabLocomotions) ValidateRig(loco, "Prefab");
                }

                Section("Remote ownership");
                var remote = AssetDatabase.LoadAssetAtPath<GameObject>(RemotePrefab);
                Check(remote, "Network avatar prefab exists");
                if (remote) {
                    Check(remote.GetComponentsInChildren<AYLYN>(true).Length == 0, "Remote avatar has no locomotion solver");
                    Check(remote.GetComponentsInChildren<Camera>(true).Length == 0, "Remote avatar has no camera");
                    bool tracking = false, missing = false;
                    foreach (var component in remote.GetComponentsInChildren<MonoBehaviour>(true)) {
                        if (!component) { missing = true; continue; }
                        var name = component.GetType().Name;
                        if (name == "MokraXRTracking" || name == "TrackedPoseDriver" || name == "XRController" || name == "ActionBasedController") tracking = true;
                    }
                    Check(!missing, "Network avatar has no missing scripts");
                    Check(!tracking, "Network avatar has no local tracking/controller driver");
                    var avatar = remote.GetComponentInChildren<MokraAvatar>(true);
                    Check(avatar && !avatar.useLocalFingerInput, "Remote avatar receives network finger curls");
                }

                Section("XR build settings");
                Check(PlayerSettings.colorSpace == ColorSpace.Linear, "Color space is Linear");
                Check((PlayerSettings.Android.targetArchitectures & AndroidArchitecture.ARM64) != 0, "Android ARM64 is enabled");
                Check((int)PlayerSettings.Android.minSdkVersion >= 29, "Android minimum API is at least 29");
                if (EditorBuildSettings.TryGetConfigObject<XRGeneralSettingsPerBuildTarget>(XRGeneralSettings.k_SettingsKey, out var xr)) {
                    foreach (var target in new[] {BuildTargetGroup.Android, BuildTargetGroup.Standalone}) {
                        var settings = xr.SettingsForBuildTarget(target);
                        var manager = settings ? settings.Manager : null;
                        bool openxr = false;
                        if (manager) foreach (var loader in manager.activeLoaders) if (loader is OpenXRLoader) openxr = true;
                        Check(settings && settings.InitManagerOnStart && openxr, target + " starts OpenXR automatically");
                        var features = OpenXRSettings.GetSettingsForBuildTargetGroup(target);
                        var touch = features ? features.GetFeature<OculusTouchControllerProfile>() : null;
                        Check(touch && touch.enabled, target + " Oculus Touch interaction profile enabled");
                    }
                } else Check(false, "XR Management settings are registered");

                Section("Pose input validation");
                var driverType = FindTrackingType();
                var validation = driverType?.GetMethod("ValidPose", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] {typeof(Vector3),typeof(Quaternion)}, null);
                Check(validation != null, "Tracking driver exposes finite pose validation");
                if (validation != null) {
                    Check((bool)validation.Invoke(null,new object[]{Vector3.zero,Quaternion.identity}), "A finite origin pose is accepted");
                    Check(!(bool)validation.Invoke(null,new object[]{new Vector3(float.NaN,0,0),Quaternion.identity}), "NaN position is rejected");
                    Check(!(bool)validation.Invoke(null,new object[]{Vector3.zero,new Quaternion(float.PositiveInfinity,0,0,1)}), "Infinite rotation is rejected");
                    Check(!(bool)validation.Invoke(null,new object[]{Vector3.zero,new Quaternion(0,0,0,0)}), "Zero quaternion is rejected");
                }

                Section("Synthetic hand collision tests");
                CollisionTests();
            } catch (Exception error) {
                Check(false, "Verification exception: " + (error is TargetInvocationException && error.InnerException != null ? error.InnerException : error));
            } finally {
                Section("Verification limits");
                report.AppendLine("NOT TESTED: physical Quest/PCVR tracking, tracking loss/recenter with a live runtime, perceived latency, wall climbing feel, haptic motors, impact loudness, two-client Photon delivery, or Quest frame-time/thermal performance.");
                report.AppendLine("PlayFab, wardrobe and Mokra OS service behavior are outside these checks.");
                report.AppendLine("Result: " + passed + " passed; " + failed + " failed.");
                Directory.CreateDirectory("Logs");
                File.WriteAllText("Logs/MokraLocomotionChecks.txt", report.ToString());
            }
            if (failed != 0) throw new InvalidOperationException("Mokra locomotion verification failed (" + failed + "). See Logs/MokraLocomotionChecks.txt");
            Debug.Log("Mokra locomotion configuration and synthetic collision checks passed (" + passed + "). Physical headset and two-client tests still required. See Logs/MokraLocomotionChecks.txt");
        }

        static void ValidateRig(AYLYN loco, string label) {
            Check(loco.headCollider && loco.bodyCollider && loco.leftHandTransform && loco.rightHandTransform && loco.leftHandFollower && loco.rightHandFollower, label + ": all Aylyn tracking/collision references assigned");
            Check(loco.leftHandTransform != loco.rightHandTransform && loco.leftHandFollower != loco.leftHandTransform && loco.rightHandFollower != loco.rightHandTransform && loco.leftHandFollower != loco.rightHandFollower, label + ": raw tracking and resolved contact targets are distinct");
            Check(loco.GetComponent<Rigidbody>() != null, label + ": locomotion owns a Rigidbody");
            var body = loco.GetComponent<Rigidbody>();
            Check(body && !body.isKinematic && (body.constraints & RigidbodyConstraints.FreezeRotation) == RigidbodyConstraints.FreezeRotation, label + ": local Rigidbody is dynamic with rotation constrained");
            if (loco.bodyCollider) Check((loco.locomotionEnabledLayers.value & (1 << loco.bodyCollider.gameObject.layer)) == 0, label + ": locomotion casts exclude own body layer");
            if (loco.headCollider) Check((loco.locomotionEnabledLayers.value & (1 << loco.headCollider.gameObject.layer)) == 0, label + ": locomotion casts exclude own head layer");
            Check(loco.locomotionEnabledLayers.value != 0, label + ": hand collision mask is nonempty");
            var root = loco.transform.root;
            bool missing = false;
            foreach (var child in root.GetComponentsInChildren<Transform>(true)) if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) != 0) missing = true;
            Check(!missing, label + ": rig hierarchy has no missing scripts");
            var trackingType = FindTrackingType();
            var tracking = trackingType != null ? loco.GetComponent(trackingType) : null;
            Check(tracking, label + ": explicit XR tracking owner is installed on locomotion object");
            if (tracking) {
                var space = GetField<Transform>(tracking,"trackingSpace");
                var head = GetField<Transform>(tracking,"head");
                var left = GetField<Transform>(tracking,"leftController");
                var right = GetField<Transform>(tracking,"rightController");
                Check(space && loco.headCollider && head == loco.headCollider.transform && left == loco.leftHandTransform && right == loco.rightHandTransform, label + ": XR head/left/right assignments match Aylyn");
                Check(space && head && left && right && head.parent == space && left.parent == space && right.parent == space, label + ": head and controllers share their dedicated tracking space");
            }
            var player = loco.GetComponent<MokraPlayer>();
            Check(player && loco.headCollider && player.externalTracking && player.head == loco.headCollider.transform && player.leftHand == loco.leftHandTransform && player.rightHand == loco.rightHandTransform, label + ": Mokra gameplay proxy uses the same external tracking owner");
        }

        static void CollisionTests() {
            var objects = new List<GameObject>();
            var origin = new Vector3(15000,15000,15000);
            try {
                var solverObject = new GameObject("Mokra collision verification solver"); objects.Add(solverObject);
                solverObject.hideFlags = HideFlags.HideAndDontSave; solverObject.SetActive(false);
                var solver = solverObject.AddComponent<AYLYN>();
                solver.locomotionEnabledLayers = 1 << 31;
                // Match runtime: Unity 2022 requires an enabled native query shape.
                // Isolate its trigger on Ignore Raycast; ComputePenetration gets explicit poses.
                var probeObject = new GameObject("Mokra collision verification overlap query"); objects.Add(probeObject);
                probeObject.hideFlags = HideFlags.HideAndDontSave;
                probeObject.layer=2; probeObject.transform.position=new Vector3(100000,100000,100000);
                var probe = probeObject.AddComponent<SphereCollider>(); probe.isTrigger = true; probe.enabled = true; probe.radius = .075f;
                var probeField = typeof(AYLYN).GetField("overlapProbe", PrivateInstance);
                if (probeField != null) probeField.SetValue(solver, probe);
                var wall = Box(objects, origin + new Vector3(1,1,0), new Vector3(.02f,4,4), false);
                var floor = Box(objects, origin + new Vector3(0,-.1f,0), new Vector3(8,.2f,8), false);
                Physics.SyncTransforms();
                var cast = typeof(AYLYN).GetMethod("IterColSphereCast", PrivateInstance);
                Check(cast != null, "Actual Aylyn iterative collision method is available");
                if (cast == null) return;
                var start = origin + Vector3.up;
                bool hit = Cast(cast,solver,start,.075f,Vector3.right*2,out var end);
                Check(hit && end.x <= origin.x+.94f && end.x >= origin.x+.80f, "Hand sweep stops outside a thin wall");
                hit = Cast(cast,solver,start,.075f,Vector3.down*2,out end);
                Check(hit && end.y >= origin.y+.06f && end.y < origin.y+.12f, "Downward hand sweep stops above floor");
                hit = Cast(cast,solver,start-Vector3.right*4,.075f,Vector3.right*10,out end);
                Check(hit && end.x <= origin.x+.94f, "Fast swept hand cannot tunnel through thin wall");
                wall.enabled = false; floor.enabled = false;
                var trigger = Box(objects, origin + new Vector3(1,1,0),new Vector3(.02f,4,4),true);
                Physics.SyncTransforms();
                hit = Cast(cast,solver,start,.075f,Vector3.right*2,out end);
                Check(!hit, "Trigger volumes do not block hand locomotion");
                trigger.enabled = false; wall.enabled = true;
                var friction = typeof(AYLYN).GetField("defaultSurfaceFriction", BindingFlags.Instance | BindingFlags.Public);
                Check(friction != null, "Surface friction setting is exposed");
                if (friction != null) {
                    friction.SetValue(solver,0f); Physics.SyncTransforms();
                    hit = Cast(cast,solver,start,.075f,new Vector3(2,0,1),out var slippery);
                    friction.SetValue(solver,1f);
                    bool highHit = Cast(cast,solver,start,.075f,new Vector3(2,0,1),out var grippy);
                    Check(hit && highHit && slippery.z > grippy.z+.15f && slippery.x <= origin.x+.94f, "Low friction slides farther along wall while preserving collision");
                }
                if (probeField != null) {
                    hit = Cast(cast,solver,origin+new Vector3(1,1,0),.075f,Vector3.left*.5f,out end);
                    bool penetrated=Physics.ComputePenetration(probe,origin+new Vector3(1,1,0),Quaternion.identity,wall,wall.transform.position,wall.transform.rotation,out var depenetrationDirection,out float depenetrationDistance);
                    report.AppendLine("Overlap recovery diagnostics: hit="+hit+", endRelative="+(end-origin).ToString("F5")+", computePenetration="+penetrated+", direction="+depenetrationDirection.ToString("F5")+", distance="+depenetrationDistance.ToString("F5")+", probeActive="+probe.gameObject.activeInHierarchy+", probeEnabled="+probe.enabled);
                    Check(hit && Mathf.Abs(end.x-(origin.x+1)) >= .08f, "Hand starting inside thin wall is recovered outside penetration");
                }
                MomentumTests(solver);
            } finally {
                for (int i=objects.Count-1;i>=0;i--) if (objects[i]) Object.DestroyImmediate(objects[i]);
                Physics.SyncTransforms();
            }
        }

        static BoxCollider Box(List<GameObject> objects, Vector3 position, Vector3 size, bool trigger) {
            var obj = new GameObject("Mokra synthetic collider"); objects.Add(obj);
            obj.hideFlags = HideFlags.HideAndDontSave; obj.layer = 31; obj.transform.position = position;
            var collider = obj.AddComponent<BoxCollider>(); collider.size = size; collider.isTrigger = trigger; return collider;
        }
        static bool Cast(MethodInfo method, AYLYN solver, Vector3 start, float radius, Vector3 move, out Vector3 end) {
            var args = new object[] {start,radius,move,.995f,Vector3.zero,true};
            bool hit = (bool)method.Invoke(solver,args); end = (Vector3)args[4]; return hit;
        }
        static void MomentumTests(AYLYN solver) {
            var store = typeof(AYLYN).GetMethod("StoreVels",PrivateInstance,null,new[] {typeof(Vector3),typeof(bool),typeof(float)},null);
            var clear = typeof(AYLYN).GetMethod("ClearMomentum",PrivateInstance);
            var average = typeof(AYLYN).GetField("avgVel",PrivateInstance);
            Check(store != null && clear != null && average != null,"Actual Aylyn duration-based momentum integrator is available");
            if (store == null || clear == null || average == null) return;
            Vector3[] results = new Vector3[2];
            int[] rates = {72,90};
            for(int run=0;run<rates.Length;run++) {
                clear.Invoke(solver,null);
                float dt=1f/rates[run];
                for(int frame=0;frame<rates[run];frame++) store.Invoke(solver,new object[]{Vector3.up*(3f*dt),true,dt});
                results[run]=(Vector3)average.GetValue(solver);
            }
            Check(Vector3.Distance(results[0],Vector3.up*3)<.01f && Vector3.Distance(results[0],results[1])<.01f,"Equal physical motion yields equal momentum at 72 and 90 FPS");
            clear.Invoke(solver,null);
            store.Invoke(solver,new object[]{Vector3.up*50,true,1f/90});
            var bounded=(Vector3)average.GetValue(solver);
            Check(bounded.magnitude <= solver.maxCorrectionSpeed+.01f,"Extreme correction sample is limited before entering launch momentum");
            store.Invoke(solver,new object[]{Vector3.zero,false,1f/90});
            Check(((Vector3)average.GetValue(solver)).sqrMagnitude<.00001f,"Momentum history clears when hand contact ends");
        }
        static Type FindTrackingType() => typeof(MokraPlayer).Assembly.GetType("Mokra.MokraXRTracking");
        static T GetField<T>(Component target,string name) where T : Object => target.GetType().GetField(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)?.GetValue(target) as T;
        static void Section(string title) { report.AppendLine(); report.AppendLine("== " + title + " =="); }
        static void Check(bool condition,string message) { if(condition)passed++;else failed++;report.AppendLine((condition?"PASS ":"FAIL ")+message); }
    }
}
