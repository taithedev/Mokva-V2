using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Prism.Locomotion.AYLYN;

namespace Mokra {
    [InitializeOnLoad]
    public static class MokraLocomotionRepair {
        const string Request = "Temp/MokraLocomotionRepair.request";
        static readonly string[] Prefabs = {
            "Assets/PRISM/Scripts/Locomotion/AYLYN/Prefabs/Rig.prefab",
            "Assets/Mokra/Prefabs/Mokra Main Local Rig.prefab",
            "Assets/Mokra/Prefabs/Mokra Local Player.prefab",
            "Assets/Mokra/Prefabs/Mokra Network Avatar.prefab"
        };
        static MokraLocomotionRepair() { EditorApplication.delayCall += RunRequested; }
        static void RunRequested() {
            if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
            bool verifyOnly = File.ReadAllText(Request).Trim() == "verify"; File.Delete(Request);
            try { if(verifyOnly) MokraLocomotionChecks.Verify(); else Repair(); } catch (Exception e) { Directory.CreateDirectory("Logs"); File.WriteAllText("Logs/MokraLocomotionRepair.failure.txt", e.ToString()); Debug.LogException(e); }
        }
        [MenuItem("Mokra/Locomotion/Repair and Validate")]
        public static void Repair() {
            if(UnityEngine.Object.FindObjectOfType<GorillaLocomotion.Player>()){MokraGorillaMigration.Apply();return;}
            if (EditorApplication.isPlaying || Lightmapping.isRunning) throw new InvalidOperationException("Stop Play Mode and lighting bake before locomotion repair.");
            Directory.CreateDirectory("Logs");
            string backup = "Logs/LocomotionBackup-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
            Directory.CreateDirectory(backup);
            var setup = EditorSceneManager.GetSceneManagerSetup();
            var scenePaths = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path)
                .Concat(setup.Select(s => s.path)).Where(p => !string.IsNullOrEmpty(p)).Distinct().ToArray();
            foreach (string path in Prefabs.Concat(scenePaths).Concat(new[] { "ProjectSettings/ProjectSettings.asset", "ProjectSettings/TagManager.asset", "Assets/Mokra/Settings/XR Management.asset", "Assets/XR/Settings/OpenXR Package Settings.asset" })) {
                if (!File.Exists(path)) continue;
                string dest = Path.Combine(backup, path); Directory.CreateDirectory(Path.GetDirectoryName(dest)); File.Copy(path, dest, true);
            }
            EditorSceneManager.SaveOpenScenes();
            var report = new StringBuilder("Mokra locomotion repair\n");
            // A dedicated player layer keeps own compound colliders out of hand queries.
            var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tags.FindProperty("layers");
            int layer = LayerMask.NameToLayer("Mokra Player");
            if (layer < 0) { for (int i = 8; i < 30; i++) if (string.IsNullOrEmpty(layers.GetArrayElementAtIndex(i).stringValue)) { layer = i; layers.GetArrayElementAtIndex(i).stringValue = "Mokra Player"; break; } tags.ApplyModifiedProperties(); }
            if (layer < 0) throw new InvalidOperationException("No free layer for Mokra Player.");
            try {
                foreach (string path in Prefabs) {
                    if (!AssetDatabase.LoadAssetAtPath<GameObject>(path)) continue;
                    var root = PrefabUtility.LoadPrefabContents(path);
                    try { Configure(root, layer, false, report); PrefabUtility.SaveAsPrefabAsset(root, path); }
                    finally { PrefabUtility.UnloadPrefabContents(root); }
                }
                foreach (string path in scenePaths) {
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    var roots = scene.GetRootGameObjects();
                    var locals = roots.SelectMany(r => r.GetComponentsInChildren<AYLYN>(true)).Where(a => a.gameObject.activeInHierarchy && a.enabled).ToArray();
                    if (locals.Length != 1) throw new InvalidOperationException(path + ": expected one active Aylyn rig, found " + locals.Length);
                    Configure(locals[0].transform.root.gameObject, layer, true, report);
                    foreach (var player in roots.SelectMany(r => r.GetComponentsInChildren<MokraPlayer>(true)).Where(p => p.isActiveAndEnabled && p.gameObject != locals[0].gameObject)) {
                        player.enabled = false;
                        foreach (var other in player.GetComponents<Behaviour>()) if (other is GorillaLocomotion.Player || other.GetType().Name == "MokraDesktopView") other.enabled = false;
                        report.AppendLine("Disabled conflicting active legacy player: " + player.name);
                    }
                    foreach (var surfaceCollider in roots.SelectMany(r => r.GetComponentsInChildren<Collider>(false))) {
                        if (!surfaceCollider.enabled || surfaceCollider.isTrigger || surfaceCollider.GetComponentInParent<MokraPlayer>() || surfaceCollider.GetComponentInParent<MokraHitSurface>()) continue;
                        var renderer = surfaceCollider.GetComponent<Renderer>();
                        string label = (surfaceCollider.name + " " + (renderer ? string.Join(" ", renderer.sharedMaterials.Where(m => m).Select(m => m.name)) : "")).ToLowerInvariant();
                        var kind = label.Contains("metal") || label.Contains("steel") || label.Contains("iron") || label.Contains("pipe") || label.Contains("grate") ? MokraHitSurface.MaterialKind.Metal
                            : label.Contains("wood") || label.Contains("timber") || label.Contains("plank") ? MokraHitSurface.MaterialKind.Wood
                            : label.Contains("rock") || label.Contains("stone") || label.Contains("cave") ? MokraHitSurface.MaterialKind.Rock
                            : label.Contains("dirt") || label.Contains("soil") || label.Contains("mud") || label.Contains("sand") ? MokraHitSurface.MaterialKind.Dirt : MokraHitSurface.MaterialKind.Concrete;
                        if (kind == MokraHitSurface.MaterialKind.Concrete) continue;
                        var surface = surfaceCollider.gameObject.AddComponent<MokraHitSurface>(); surface.material = kind;
                        surface.friction = kind == MokraHitSurface.MaterialKind.Metal ? .8f : kind == MokraHitSurface.MaterialKind.Dirt ? .98f : .95f;
                    }
                    int floorCount = roots.SelectMany(r => r.GetComponentsInChildren<Collider>(false)).Count(c => c.enabled && !c.isTrigger && !c.GetComponentInParent<MokraPlayer>() && (locals[0].locomotionEnabledLayers.value & (1 << c.gameObject.layer)) != 0);
                    if (floorCount == 0) throw new InvalidOperationException(path + ": collision mask contains no solid world surfaces.");
                    report.AppendLine(path + ": one active Aylyn, " + floorCount + " solid collision surfaces.");
                    EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
                }
                PlayerSettings.colorSpace = ColorSpace.Linear;
                MokraQuestSetup.Configure();
                AssetDatabase.SaveAssets();
            } finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
            report.AppendLine("Backups: " + backup);
            report.AppendLine("Headset / two-client / audio feel and Quest frame timing require physical testing.");
            File.WriteAllText("Logs/MokraLocomotionRepair.txt", report.ToString());
            MokraLocomotionChecks.Verify();
            Debug.Log("Mokra locomotion repair and structural/collision checks completed. See Logs/MokraLocomotionRepair.txt and Logs/MokraLocomotionChecks.txt.");
        }
        static void Configure(GameObject root, int layer, bool scene, StringBuilder report) {
            foreach (var a in root.GetComponentsInChildren<AYLYN>(true)) {
                if (!a.headCollider || !a.bodyCollider || !a.leftHandTransform || !a.rightHandTransform || !a.leftHandFollower || !a.rightHandFollower) throw new InvalidOperationException("Incomplete Aylyn references in " + root.name);
                var driver = a.GetComponent<MokraXRTracking>();
                bool firstInstall = !driver;
                if (!driver) driver = a.gameObject.AddComponent<MokraXRTracking>();
                if (scene && firstInstall) {
                    Physics.SyncTransforms();
                    if (Physics.Raycast(a.headCollider.transform.position + Vector3.up * .1f, Vector3.down, out var floor, 12, a.locomotionEnabledLayers, QueryTriggerInteraction.Ignore)) {
                        Vector3 position = a.transform.position; position.y = floor.point.y + .025f; a.transform.position = position;
                    }
                }
                Transform space = a.transform.Find("Mokra Tracking Space");
                if (!space) { space = new GameObject("Mokra Tracking Space").transform; space.SetParent(a.transform, false); }
                // Body is owned by locomotion, rather than being carried by the tracked camera.
                if (a.bodyCollider.transform != a.transform) a.bodyCollider.transform.SetParent(a.transform, true);
                foreach (var target in new[] { a.headCollider.transform, a.leftHandTransform, a.rightHandTransform }) {
                    GameObjectUtility.RemoveMonoBehavioursWithMissingScript(target.gameObject);
                    foreach (var behaviour in target.GetComponents<Behaviour>()) {
                        string type = behaviour.GetType().FullName;
                        if (type.Contains("TrackedPoseDriver") || type == "UnityEngine.XR.Interaction.Toolkit.XRController") behaviour.enabled = false;
                    }
                    target.SetParent(space, true);
                }
                driver.locomotion = a; driver.trackingSpace = space; driver.head = a.headCollider.transform;
                driver.leftController = a.leftHandTransform; driver.rightController = a.rightHandTransform;
                driver.preferFloorTracking = true; driver.deviceEyeHeight = 1.6f;
                if (firstInstall) { driver.head.localPosition = Vector3.up * 1.6f; driver.leftController.localPosition = new Vector3(-.32f, 1.2f, .48f); driver.rightController.localPosition = new Vector3(.32f, 1.2f, .48f); }
                foreach (var origin in root.GetComponentsInChildren<MonoBehaviour>(true).Where(b => b && b.GetType().FullName == "Unity.XR.CoreUtils.XROrigin")) {
                    var serialized = new SerializedObject(origin);
                    serialized.FindProperty("m_CameraFloorOffsetObject").objectReferenceValue = space.gameObject;
                    serialized.FindProperty("m_OriginBaseGameObject").objectReferenceValue = a.gameObject;
                    serialized.FindProperty("m_RequestedTrackingOriginMode").intValue = 2;
                    serialized.FindProperty("m_CameraYOffset").floatValue = 1.6f;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    // MokraXRTracking exclusively owns floor/device origin and recenter reset.
                    origin.enabled = false;
                }
                a.gameObject.layer = layer;
                foreach (var c in a.GetComponentsInChildren<Collider>(true)) c.gameObject.layer = layer;
                a.locomotionEnabledLayers = a.locomotionEnabledLayers.value & ~(1 << layer) & ~(1 << 2) & ~(1 << 4) & ~(1 << 5) & ~(1 << 30);
                if (a.locomotionEnabledLayers.value == 0) a.locomotionEnabledLayers = 1;
                a.maxArmLength = 1.15f; a.minRaycastDist = .065f; a.unStickDistance = .35f;
                a.maxJumpSpeed = 7.5f; a.jumpMultiplier = 1.15f; a.velocityLimit = .4f;
                a.momentumWindow = .08f; a.maxCorrectionSpeed = 8; a.defaultSurfaceFriction = .95f;
                a.bodyFollowHead = true;
                a.bodyCollider.radius = .2f; a.bodyCollider.height = 1.3f; a.bodyCollider.enabled = true;
                a.headCollider.radius = .15f; a.headCollider.isTrigger = true;
                var rb = a.GetComponent<Rigidbody>();
                rb.isKinematic = false; rb.useGravity = true; rb.constraints = RigidbodyConstraints.FreezeRotation;
                rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                rb.solverIterations = 8; rb.solverVelocityIterations = 3; rb.maxDepenetrationVelocity = 3;
                var proxy = a.GetComponent<MokraPlayer>();
                if (proxy) {
                    proxy.externalTracking = true; proxy.enabled = true; proxy.head = driver.head; proxy.leftHand = driver.leftController; proxy.rightHand = driver.rightController;
                    proxy.handSurfaces = a.locomotionEnabledLayers; proxy.handRadius = a.minRaycastDist; proxy.armReach = a.maxArmLength;
                    foreach (var capsule in a.GetComponents<CapsuleCollider>()) if (capsule != a.bodyCollider) capsule.enabled = false;
                    var feedback = a.GetComponent<MokraHitFeedback>() ?? a.gameObject.AddComponent<MokraHitFeedback>();
                    feedback.concrete = Clips("Assets/Locomotion/slap sound"); feedback.rock = Clips("Assets/Locomotion/walk sound");
                    feedback.metal = Clips("Assets/Mokra/Audio/Hand Impacts/Metal"); feedback.wood = Clips("Assets/Mokra/Audio/Hand Impacts/Wood"); feedback.dirt = Clips("Assets/Mokra/Audio/Hand Impacts/Dirt"); feedback.other = Clips("Assets/Mokra/Audio/Hand Impacts/Other");
                }
                foreach (var conflict in a.GetComponentsInChildren<Behaviour>(true)) if (conflict is GorillaLocomotion.Player || conflict.GetType().Name == "MokraDesktopView" || conflict.GetType().Name == "PhysicsRig" || conflict.GetType().Name == "ArmSwingerMovement" || conflict.GetType().Name == "InpactSound") conflict.enabled = false;
                var binding = a.GetComponent<MokraTrackedAvatarBinding>();
                if (binding && binding.avatar) {
                    if (!binding.leftTarget) binding.leftTarget = Child(a.transform, "Left IK Target");
                    if (!binding.rightTarget) binding.rightTarget = Child(a.transform, "Right IK Target");
                    binding.leftTarget.SetPositionAndRotation(a.leftHandFollower.position, a.leftHandTransform.rotation);
                    binding.rightTarget.SetPositionAndRotation(a.rightHandFollower.position, a.rightHandTransform.rotation);
                    binding.avatar.head = driver.head; binding.avatar.leftHand = binding.leftTarget; binding.avatar.rightHand = binding.rightTarget;
                    binding.avatar.useLocalFingerInput = true;
                    DisableBoneWriters(binding.avatar.gameObject);
                }
                EditorUtility.SetDirty(a); EditorUtility.SetDirty(driver); if (binding) EditorUtility.SetDirty(binding); if (proxy) EditorUtility.SetDirty(proxy);
                report.AppendLine(root.name + ": explicit head/L/R XR poses, dedicated tracking space, Aylyn, collision mask=" + a.locomotionEnabledLayers.value);
            }
            foreach (var remote in root.GetComponentsInChildren<MokraRemoteRig>(true)) {
                if (remote.avatar) { DisableBoneWriters(remote.avatar); var avatar = remote.avatar.GetComponent<MokraAvatar>(); if (avatar) avatar.useLocalFingerInput = false; }
                foreach (var b in remote.GetComponentsInChildren<Behaviour>(true)) if (b is MokraXRTracking || b is AYLYN || b is MokraPlayer || b is Camera || b is AudioListener || b.GetType().FullName.Contains("TrackedPoseDriver")) b.enabled = false;
            }
        }
        static Transform Child(Transform parent, string name) { var t = new GameObject(name).transform; t.SetParent(parent, false); return t; }
        static void DisableBoneWriters(GameObject avatar) { foreach (var b in avatar.GetComponentsInChildren<Behaviour>(true)) if (b is Animator || b.GetType().FullName == "UnityEngine.Animations.Rigging.RigBuilder") b.enabled = false; }
        static AudioClip[] Clips(string folder) { if (!AssetDatabase.IsValidFolder(folder)) return Array.Empty<AudioClip>(); return AssetDatabase.FindAssets("t:AudioClip", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p).Select(AssetDatabase.LoadAssetAtPath<AudioClip>).Where(c => c).ToArray(); }
    }
}
