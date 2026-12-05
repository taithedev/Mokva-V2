using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Mokra {
    public static class MokraLiveNetworkInstaller {
        const string ScenePath = "Assets/Mokra/Maps/MainUPDATED.unity";
        const string Folder = "Assets/Mokra/LiveNetwork";

        [MenuItem("Mokra/LiveNetwork/Install into MainUPDATED")]
        public static void Install() {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath) {
                if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                scene = EditorSceneManager.OpenScene(ScenePath);
            }
            foreach (var transient in scene.GetRootGameObjects().Where(t=>t.name=="Mokra portrait lighting" &&
                t.transform.Find("Portrait turntable") && t.transform.Find("Mokra portrait camera")))
                Object.DestroyImmediate(transient);
            var player = InScene<MokraPlayer>(scene).Single();
            var rooms = InScene<MokraRooms>(scene).Single();
            var services = InScene<MokraServices>(scene).Single();
            var board = InScene<MokraWallBoard>(scene).Single();
            var computer = InScene<MokraWardrobe>(scene).Single(t => !t.WardrobeOnly && !t.portable);
            var safeZone = scene.GetRootGameObjects().Single(t => t.name == "SAFEZONE").GetComponent<BoxCollider>();
            if (!safeZone) throw new InvalidOperationException("SAFEZONE needs a BoxCollider.");
            computer.visibilityZone = safeZone;
            var model = scene.GetRootGameObjects().Single(t => t.name == "Wardrobe");
            var wardrobe = model.GetComponent<MokraWardrobe>() ?? model.AddComponent<MokraWardrobe>();
            var view = player.head.GetComponent<Camera>();
            computer.player = player; computer.rooms = rooms; computer.services = services;
            computer.loadout = rooms.loadout; computer.viewCamera = view;
            computer.canvas.worldCamera = view;
            board.player = player; board.services = services; board.account = services.account; board.view = view;
            board.GetComponent<Canvas>().worldCamera = view;
            // Lower the board so the player rows are easier to reach.
            if (board.transform.position.y > 59.35f) board.transform.position -= Vector3.up * .30f;

            wardrobe.player = player; wardrobe.rooms = rooms; wardrobe.services = services;
            wardrobe.viewCamera = view; wardrobe.loadout = rooms.loadout;
            wardrobe.startScreen = MokraOS.Screen.Wardrobe;
            wardrobe.visibilityZone = safeZone;
            var settings = new SerializedObject(wardrobe);
            settings.FindProperty("standalone").boolValue = true;
            settings.FindProperty("standaloneCatalog").objectReferenceValue = rooms.loadout.catalog;
            settings.ApplyModifiedPropertiesWithoutUndo();
            wardrobe.canvas = FitCanvas(model);
            wardrobe.canvas.worldCamera = view;
            var placeholder = model.transform.Find("Cosmetic preview source");
            if (placeholder && wardrobe.display && wardrobe.display.transform == placeholder) wardrobe.display=null;
            if (placeholder) Object.DestroyImmediate(placeholder.gameObject);

            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Mokra", "LiveNetwork");
            Save(computer.gameObject, "MOS Computer");
            Save(board.gameObject, "Leaderboard");
            Save(model, "Wardrobe");
            var playerRoot = player.transform.root;
            var servicesRoot = services.transform.root;
            var package = new GameObject("LiveNetwork Player");
            SceneManager.MoveGameObjectToScene(package, scene);
            package.transform.position = playerRoot.position;
            var playerOrder = playerRoot.GetSiblingIndex();
            var servicesOrder = servicesRoot.GetSiblingIndex();
            playerRoot.SetParent(package.transform, true);
            if (servicesRoot != playerRoot) servicesRoot.SetParent(package.transform, true);
            try { Save(package, "Player"); }
            finally {
                playerRoot.SetParent(null, true);
                playerRoot.SetSiblingIndex(playerOrder);
                if (servicesRoot != playerRoot) {
                    servicesRoot.SetParent(null, true);
                    servicesRoot.SetSiblingIndex(servicesOrder);
                }
                Object.DestroyImmediate(package);
            }

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save MainUPDATED.");
            AssetDatabase.SaveAssets();
            Verify();
        }

        static T[] InScene<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<T>(false)).ToArray();

        static void Save(GameObject root, string name) {
            if (!PrefabUtility.SaveAsPrefabAsset(root, Folder + "/" + name + ".prefab"))
                throw new InvalidOperationException("Could not save " + name + " prefab.");
        }

        static Canvas FitCanvas(GameObject model) {
            var mesh = model.GetComponent<MeshFilter>().sharedMesh;
            // Material slot 1 is the authored, planar black display inset.
            int[] indices = mesh.GetTriangles(1);
            var vertices = mesh.vertices;
            var screen = indices.Distinct().Select(index => model.transform.TransformPoint(vertices[index])).ToArray();
            var center = screen.Aggregate(Vector3.zero, (sum, point) => sum + point) / screen.Length;
            Vector3 normal = Vector3.zero;
            for (int i=0;i<indices.Length;i+=3) {
                var a=model.transform.TransformPoint(vertices[indices[i]]);
                var b=model.transform.TransformPoint(vertices[indices[i+1]]);
                var c=model.transform.TransformPoint(vertices[indices[i+2]]);
                normal+=Vector3.Cross(b-a,c-a);
            }
            normal.Normalize();
            var up=Vector3.ProjectOnPlane(Vector3.up,normal).normalized;
            var right=Vector3.Cross(normal,up).normalized;
            if(normal.sqrMagnitude<.99f || up.sqrMagnitude<.99f) throw new InvalidOperationException("Wardrobe screen surface is invalid.");
            float minX=screen.Min(p=>Vector3.Dot(p-center,right)), maxX=screen.Max(p=>Vector3.Dot(p-center,right));
            float minY=screen.Min(p=>Vector3.Dot(p-center,up)), maxY=screen.Max(p=>Vector3.Dot(p-center,up));
            var root = model.transform.Find("Wardrobe screen");
            if (!root) {
                root = new GameObject("Wardrobe screen",typeof(RectTransform),typeof(Canvas)).transform;
                root.SetParent(model.transform,false);
            }
            root.SetPositionAndRotation(center+right*((minX+maxX)*.5f)+up*((minY+maxY)*.5f)+normal*.009f,
                Quaternion.LookRotation(-normal,up));
            var modelScale=model.transform.lossyScale;
            ((RectTransform)root).sizeDelta = MokraWardrobe.ScreenPixels;
            root.localScale = new Vector3((maxX-minX)*.91f/(MokraWardrobe.ScreenPixels.x*modelScale.x),
                (maxY-minY)*.92f/(MokraWardrobe.ScreenPixels.y*modelScale.y),1/modelScale.z);
            root.gameObject.layer=LayerMask.NameToLayer("UI");
            var canvas=root.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.WorldSpace;
            return canvas;
        }

        public static void Verify() {
            var scene = SceneManager.GetActiveScene();
            var wardrobe = InScene<MokraWardrobe>(scene).Single(t => t.WardrobeOnly);
            var player = InScene<MokraPlayer>(scene).Single();
            var computer = InScene<MokraWardrobe>(scene).Single(t => !t.WardrobeOnly && !t.portable);
            var zone = scene.GetRootGameObjects().Single(t => t.name == "SAFEZONE").GetComponent<BoxCollider>();
            if (!zone || wardrobe.visibilityZone != zone || computer.visibilityZone != zone ||
                !wardrobe.IsInsideVisibilityZone(zone.transform.TransformPoint(zone.center)) ||
                computer.IsInsideVisibilityZone(zone.transform.TransformPoint(zone.center + Vector3.right * zone.size.x)))
                throw new InvalidOperationException("SAFEZONE visibility is not bound to both panels.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/Player.prefab");
            var prefabPlayer=prefab.GetComponentInChildren<MokraPlayer>();
            var prefabRooms=prefab.GetComponentInChildren<MokraRooms>();
            var avatarBinding=player.GetComponent<MokraTrackedAvatarBinding>();
            if (!wardrobe.canvas || !wardrobe.loadout || !avatarBinding || !avatarBinding.avatar || !avatarBinding.outfit ||
                wardrobe.player!=player ||
                !prefabPlayer || !prefabRooms || prefabRooms.player!=prefabPlayer || !prefabRooms.loadout ||
                EditorBuildSettings.scenes.Count(s => s.enabled)!=1 || EditorBuildSettings.scenes.Single(s => s.enabled).path!=ScenePath)
                throw new InvalidOperationException("MainUPDATED or LiveNetwork prefab has incomplete references.");
            foreach(string name in new[]{"MOS Computer","Leaderboard","Wardrobe","Player"}){
                var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/"+name+".prefab");
                if(!asset || asset.GetComponentsInChildren<Transform>(true).Any(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)>0))
                    throw new InvalidOperationException("Missing prefab or script: "+name);
            }
            Debug.Log("LiveNetwork verification passed. MainUPDATED is the only enabled build scene.");
        }
    }
}
