using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Mokra {
    [InitializeOnLoad]
    public static partial class MokraMonsterSceneSetup {
        public const string ScenePath = "Assets/Mokra/Maps/BecomeThemonster.unity";
        static MokraMonsterSceneSetup() { EditorApplication.update += Poll; }
        static void Poll() {
            const string path = "Temp/MokraMonsterScene.request";
            if (!File.Exists(path) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string action = File.ReadAllText(path).Trim(); File.Delete(path);
            try {
                if (SceneManager.GetActiveScene().path != ScenePath) throw new InvalidOperationException("Keep BecomeThemonster open for this operation.");
                if (action == "inspect") Inspect();
                if (action == "install") Install();
                if (action == "validate") Validate();
                if (action == "refresh") Refresh();
                if (action == "test") MokraMonsterSceneVerification.Begin();
                if (action == "maincomputer") InspectMainComputer();
                if (action == "compact") CorrectLobby();
                if (action == "updatedplayeraudit") InspectUpdatedPlayer();
                if (action == "lobbydestinations") InstallLobbyDestinations();
                if (action == "repairservices") RepairLobbyServices();
            } catch(Exception error) { File.WriteAllText("Logs/MokraMonsterScene.error", error.ToString()); Debug.LogException(error); }
        }
        [MenuItem("Mokra/Become the Monster/Inspect Current Lobby")]
        public static void Inspect() {
            var scene = SceneManager.GetActiveScene();
            var all = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/MokraMonsterSceneInspection.json", JsonConvert.SerializeObject(new {
                scene = scene.path, dirty = scene.isDirty,
                objects = all.Select(t => new { path = PathOf(t), position = V(t.position), rotation = V(t.eulerAngles), scale = V(t.lossyScale),
                    components = t.GetComponents<Component>().Where(c => c).Select(c => c.GetType().Name),
                    bounds = BoundsOf(t), vertices = VerticesOf(t) })
            }, Formatting.Indented));
        }
        static string PathOf(Transform t) => t.parent ? PathOf(t.parent) + "/" + t.name : t.name;
        static object BoundsOf(Transform t) { var r = t.GetComponent<Renderer>(); return r ? new { center = V(r.bounds.center), size = V(r.bounds.size) } : null; }
        static object VerticesOf(Transform t) { var m = t.GetComponent<MeshFilter>(); return m && m.sharedMesh ? m.sharedMesh.vertices.Select(p => V(t.TransformPoint(p))).ToArray() : null; }
        static float[] V(Vector3 v) => new[] { v.x, v.y, v.z };
    }
}
