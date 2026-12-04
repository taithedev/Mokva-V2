using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Mokra {
    public static class MokraMonsterInstaller {
        public const string Root = "Assets/Mokra/BecomeMonster";
        public const string Prefabs = Root + "/Prefabs";
        public const string Catalog = Root + "/Map Catalog.asset";
        public const string Assembly = Prefabs + "/Mokra Become the Monster.prefab";

        [MenuItem("Mokra/Become the Monster/Build UI Prefabs")]
        public static void Build() {
            Directory.CreateDirectory(Prefabs); Directory.CreateDirectory(Root + "/Maps");
            AssetDatabase.Refresh();
            var catalog = AssetDatabase.LoadAssetAtPath<MokraMonsterCatalog>(Catalog);
            if (!catalog) {
                catalog = ScriptableObject.CreateInstance<MokraMonsterCatalog>();
                catalog.maps = Enumerable.Range(1, 4).Select(i => new MokraMonsterCatalog.Map {
                    id = "map_" + i.ToString("00"), title = "MAP " + i.ToString("00"), description = "A new area is being prepared"
                }).ToArray();
                AssetDatabase.CreateAsset(catalog, Catalog);
            }
            Material frame = MaterialAsset("Board Frame", new Color(.045f, .047f, .05f));
            Material rim = MaterialAsset("Board Trim", new Color(.22f, .23f, .24f));
            const string signalPath = Prefabs + "/Mokra Monster Signal.prefab";
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(signalPath)) {
                var signalMaterial = MaterialAsset("Monster Signal", new Color(.85f, .12f, .08f));
                signalMaterial.EnableKeyword("_EMISSION"); signalMaterial.SetColor("_EmissionColor", new Color(.8f, .06f, .02f));
                var signal = new GameObject("Mokra Monster Signal");
                Cube(signal.transform, "Monster role diamond", new Vector3(0, .42f, 0), new Vector3(.15f, .15f, .06f), signalMaterial);
                var diamond = signal.transform.GetChild(0); diamond.localRotation = Quaternion.Euler(0, 0, 45);
                Object.DestroyImmediate(diamond.GetComponent<Collider>());
                PrefabUtility.SaveAsPrefabAsset(signal, signalPath); Object.DestroyImmediate(signal);
            }
            foreach (MokraMonsterBoard.Display display in Enum.GetValues(typeof(MokraMonsterBoard.Display))) {
                string path = BoardPath(display);
                // Explicitly building the bundled boards preserves their asset GUIDs.
                var root = new GameObject("Mokra " + BoardName(display));
                var board = root.AddComponent<MokraMonsterBoard>(); board.display = display;
                board.canvas = Canvas(root.transform);
                Cube(root.transform, "Steel enclosure", new Vector3(0, 0, .075f), new Vector3(3.08f, 1.78f, .14f), frame);
                for (int i = 0; i < 4; i++) {
                    float x = i % 2 == 0 ? -1.48f : 1.48f, y = i < 2 ? -.82f : .82f;
                    Cube(root.transform, "Recessed fastener", new Vector3(x, y, -.006f), new Vector3(.025f, .025f, .01f), rim);
                }
                board.RenderPreview();
                PrefabUtility.SaveAsPrefabAsset(root, path); Object.DestroyImmediate(root);
            }
            var assembly = new GameObject("Mokra Become the Monster");
            var game = assembly.AddComponent<MokraMonsterGame>(); game.catalog = catalog;
            game.monsterEffect = AssetDatabase.LoadAssetAtPath<GameObject>(signalPath);
            assembly.AddComponent<MokraMonsterStaff>().game = game;
            var spawn = new GameObject("Lobby return / place on safe ground").transform;
            spawn.SetParent(assembly.transform, false); spawn.localPosition = new Vector3(0, -1.6f, -3); game.lobbySpawn = spawn;
            AddBoard(assembly.transform, game, MokraMonsterBoard.Display.RoundClock, new Vector3(0, 2.05f, 0), new Vector3(1, .74f, 1));
            AddBoard(assembly.transform, game, MokraMonsterBoard.Display.MapVote, new Vector3(0, .1f, 0), new Vector3(1.45f, 1, 1));
            AddBoard(assembly.transform, game, MokraMonsterBoard.Display.MonsterChance, new Vector3(-3.55f, .2f, 0), new Vector3(.78f, .84f, 1));
            AddBoard(assembly.transform, game, MokraMonsterBoard.Display.Staff, new Vector3(3.95f, .2f, 0), Vector3.one);
            PrefabUtility.SaveAsPrefabAsset(assembly, Assembly); Object.DestroyImmediate(assembly);
            AssetDatabase.SaveAssets();
            Debug.Log("Become the Monster: four UI prefabs, server assembly and map catalog built. Map assets and scenes preserved.");
        }
        public static string BoardPath(MokraMonsterBoard.Display display) => Prefabs + "/Mokra " + BoardName(display) + ".prefab";
        static string BoardName(MokraMonsterBoard.Display display) => display switch {
            MokraMonsterBoard.Display.RoundClock => "Monster Round Clock",
            MokraMonsterBoard.Display.MapVote => "Monster Map Voting",
            MokraMonsterBoard.Display.MonsterChance => "Monster Chance",
            _ => "Monster Staff Panel"
        };
        static Material MaterialAsset(string name, Color color) {
            string path = Root + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline ? Shader.Find("Universal Render Pipeline/Lit") : Shader.Find("Standard");
            if (material) { material.shader=shader; material.color=color; EditorUtility.SetDirty(material); return material; }
            material = new Material(shader) { color = color };
            material.SetFloat("_Glossiness", .3f); AssetDatabase.CreateAsset(material, path); return material;
        }
        static void Cube(Transform parent, string name, Vector3 position, Vector3 scale, Material material) {
            var node = GameObject.CreatePrimitive(PrimitiveType.Cube); node.name = name;
            node.transform.SetParent(parent, false); node.transform.localPosition = position; node.transform.localScale = scale;
            node.GetComponent<Renderer>().sharedMaterial = material;
        }
        static Canvas Canvas(Transform parent) {
            var node = new GameObject("Screen / 1200 x 680", typeof(RectTransform), typeof(Canvas));
            node.layer = LayerMask.NameToLayer("UI"); node.transform.SetParent(parent, false);
            var canvas = node.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)node.transform; rect.sizeDelta = new Vector2(1200, 680);
            rect.localScale = Vector3.one * .0025f; rect.localPosition = new Vector3(0, 0, -.004f);
            return canvas;
        }
        static void AddBoard(Transform root, MokraMonsterGame game, MokraMonsterBoard.Display display, Vector3 position, Vector3 scale) {
            var board = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BoardPath(display)));
            board.transform.SetParent(root, false); board.transform.localPosition = position; board.transform.localScale = scale;
            board.GetComponent<MokraMonsterBoard>().game = game;
        }

        [MenuItem("Mokra/Become the Monster/Place Server and Boards")]
        public static void Place() {
            if (Object.FindObjectOfType<MokraMonsterGame>(true)) { Debug.LogWarning("This scene already has a Become the Monster server. Select and move its boards."); return; }
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(Assembly)) Build();
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Assembly));
            Undo.RegisterCreatedObjectUndo(root, "Place Become the Monster");
            var view = SceneView.lastActiveSceneView;
            if (view && view.camera) {
                Vector3 forward = Vector3.ProjectOnPlane(view.camera.transform.forward, Vector3.up).normalized;
                if (forward.sqrMagnitude < .5f) forward = Vector3.forward;
                root.transform.SetPositionAndRotation(view.camera.transform.position + forward * 5, Quaternion.LookRotation(forward));
            }
            var game = root.GetComponent<MokraMonsterGame>();
            game.player = Object.FindObjectOfType<MokraPlayer>(); game.rooms = Object.FindObjectOfType<MokraRooms>();
            game.services = Object.FindObjectOfType<MokraServices>(); game.account = Object.FindObjectOfType<MokraPlayFab>();
            if (game.player) game.lobbySpawn.SetPositionAndRotation(game.player.transform.position, game.player.transform.rotation);
            EditorUtility.SetDirty(game); PrefabUtility.RecordPrefabInstancePropertyModifications(game);
            Selection.activeGameObject = root; EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }

        [MenuItem("Mokra/Become the Monster/Create Map From Selected Prefab")]
        public static void WrapMap() {
            var selected = Selection.activeObject as GameObject;
            if (!selected || !PrefabUtility.IsPartOfPrefabAsset(selected)) { Debug.LogError("Select your map model prefab in the Project window first."); return; }
            Directory.CreateDirectory(Root + "/Maps"); AssetDatabase.Refresh();
            string path = AssetDatabase.GenerateUniqueAssetPath(Root + "/Maps/" + selected.name + " Monster Map.prefab");
            var root = new GameObject(selected.name + " Monster Map");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(selected); model.transform.SetParent(root.transform, false);
            var map = root.AddComponent<MokraMonsterMap>();
            map.runnerSpawns = Enumerable.Range(0, 9).Select(i => Marker(root.transform, "Runner spawn " + (i + 1), new Vector3(i % 4 * 1.5f, .1f, i / 4 * 1.5f))).ToArray();
            map.monsterSpawn = Marker(root.transform, "Monster spawn / move away from runners", new Vector3(0, .1f, 10));
            var saved = PrefabUtility.SaveAsPrefabAsset(root, path); Object.DestroyImmediate(root);
            Selection.activeObject = saved; EditorGUIUtility.PingObject(saved);
            Debug.Log("Map wrapper created. Open its prefab, place the spawn markers on safe floors, verify colliders, then assign it to the Map Catalog. Source map preserved.");
        }
        static Transform Marker(Transform root, string name, Vector3 position) {
            var node = new GameObject(name).transform; node.SetParent(root, false); node.localPosition = position; return node;
        }

        [MenuItem("Mokra/Become the Monster/Validate Prefabs and Rules")]
        public static void Validate() {
            int checks = 0;
            void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks++; }
            Require(Math.Abs(MokraMonsterRules.Chance(0, new[] { 0, 0, 0, 0 }) - 25) < .01f, "Equal starting chances");
            Require(Math.Abs(MokraMonsterRules.Chance(2, new[] { 0, 2 }) - 75) < .01f, "Weighted chance matches selection");
            Require(MokraMonsterRules.PickWeighted(new[] { 0, 2 }, .24) == 0 && MokraMonsterRules.PickWeighted(new[] { 0, 2 }, .25) == 1, "Weighted selection boundary");
            Require(MokraMonsterRules.Weight(100) == 21 && MokraMonsterRules.Weight(-5) == 1, "Weight limits");
            Require(MokraMonsterRules.TimeLeft(60.1) == "01:01" && MokraMonsterRules.TimeLeft(-1) == "00:00", "Clock rounds up and clamps");
            var votes = new System.Collections.Generic.Dictionary<string, int> { ["a"] = 1, ["b"] = 3, ["c"] = 3 };
            Require(MokraMonsterRules.PickMap(new[] { "a", "b", "c" }, votes, 0) == "b" && MokraMonsterRules.PickMap(new[] { "a", "b", "c" }, votes, .99) == "c", "Only tied leaders can win");
            Require(MokraMonsterRules.PickMap(new[] { "a", "b" }, new System.Collections.Generic.Dictionary<string, int>(), .99) == "b", "No votes still picks a map");
            var catalog = AssetDatabase.LoadAssetAtPath<MokraMonsterCatalog>(Catalog);
            Require(catalog, "Map catalog exists");
            var ids = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            foreach (var map in catalog.maps) {
                Require(map != null && System.Text.RegularExpressions.Regex.IsMatch(map.id ?? "", "^[A-Za-z0-9_-]{1,48}$") && ids.Add(map.id), "Unique safe map IDs");
                if (map.prefab) Require(map.prefab.Ready, "Map spawn references: " + map.title);
            }
            Require(Resources.Load<TMPro.TMP_FontAsset>("MokraTerminalTMP"), "Shared Mokra font");
            foreach (MokraMonsterBoard.Display display in Enum.GetValues(typeof(MokraMonsterBoard.Display))) {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BoardPath(display)); Require(prefab, "Board exists: " + display);
                var board = prefab.GetComponent<MokraMonsterBoard>(); Require(board && board.canvas && board.display == display, "Board references: " + display);
                Require(board.canvas.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true).Length > 0, "Board has baked preview: " + display);
            }
            var server = AssetDatabase.LoadAssetAtPath<GameObject>(Assembly); Require(server, "Server assembly exists");
            Require(server.GetComponent<MokraMonsterGame>().catalog == catalog && server.GetComponent<MokraMonsterGame>().lobbySpawn, "Server catalog and lobby spawn");
            var effect = server.GetComponent<MokraMonsterGame>().monsterEffect;
            Require(effect && effect.GetComponentsInChildren<Collider>(true).Length == 0, "Monster role signal has no gameplay colliders");
            Require(server.GetComponentsInChildren<MokraMonsterBoard>(true).All(board => board.game == server.GetComponent<MokraMonsterGame>()), "All boards bound to one server");
            foreach (var node in server.GetComponentsInChildren<Transform>(true)) Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject) == 0, "Missing scripts: " + node.name);
            Debug.Log("BECOME THE MONSTER VALIDATION PASSED / " + checks + " checks. Configured playable maps: " + catalog.PlayableMaps().Count);
        }
        // Batch entry point creates only this feature's assets; it never opens or saves user scenes.
        public static void BuildAndValidate() { Build(); Validate(); }
    }
}
