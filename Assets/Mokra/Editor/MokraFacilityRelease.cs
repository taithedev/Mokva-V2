using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using static Mokra.MokraWorkshopAssets;
using Object = UnityEngine.Object;

namespace Mokra {
    public static class MokraFacilityRelease {
        const string Map = "Assets/Mokra/Generated/TestMap.unity";
        const string OsPrefab = Os + "/Prefabs/Mokra OS Terminal.prefab";
        const string WardrobePrefab = Wardrobe + "/Prefabs/Mokra Wardrobe.prefab";
        const string AccountPrefab = Os + "/Prefabs/Mokra Account Terminal.prefab";
        const string SettingsPrefab = Os + "/Prefabs/Mokra Settings Terminal.prefab";

        [MenuItem("Mokra/Facility/Install Facility Upgrade")]
        public static void Install() {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(Map, OpenSceneMode.Single);
            InstallInScene(scene);
            MokraQuestSetup.Configure();
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Facility scene could not be saved.");
            AssetDatabase.SaveAssets();
            Validate();
        }

        internal static void InstallInScene(Scene scene) {
            var player = InScene<MokraPlayer>(scene).Single();
            if (!player.TryGetComponent<MokraDesktopView>(out _)) player.gameObject.AddComponent<MokraDesktopView>();
            var account = InScene<MokraPlayFab>(scene).Single();
            var round = InScene<MokraRound>(scene).Single();
            var lighting = InScene<MokraFacilityLighting>(scene).Single();
            var oldAssembly = scene.GetRootGameObjects().SingleOrDefault(root => root.name == "Mokra Facility Systems");
            if (oldAssembly) {
                round.spawnPoints = round.spawnPoints.Where(spawn => spawn && !spawn.IsChildOf(oldAssembly.transform)).ToArray();
                lighting.fixtures = lighting.fixtures.Where(light => light && !light.transform.IsChildOf(oldAssembly.transform)).ToArray();
                Object.DestroyImmediate(oldAssembly);
            }

            var catalog = BuildCatalog();
            var remote = BuildRemote(catalog);
            var osPrefab = BuildTerminal(OsPrefab, MokraOS.Screen.Home, catalog);
            var wardrobePrefab = BuildTerminal(WardrobePrefab, MokraOS.Screen.Wardrobe, catalog);
            BuildTerminal(AccountPrefab, MokraOS.Screen.Account, catalog);
            BuildTerminal(SettingsPrefab, MokraOS.Screen.Settings, catalog);
            var wingPrefab = MokraIntakeBuilder.Build();

            var systems = new GameObject("Mokra Facility Systems");
            SceneManager.MoveGameObjectToScene(systems, scene);
            var loadout = systems.AddComponent<MokraLoadout>();
            loadout.catalog = catalog;
            loadout.account = account;
            loadout.player = player;
            var rooms = systems.AddComponent<MokraRooms>();
            rooms.loadout = loadout;
            rooms.player = player;
            rooms.remoteRig = remote;

            void Place(GameObject prefab, string name, Vector3 position, float yaw) {
                var instance = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, scene)).GetComponent<MokraWardrobe>();
                instance.name = name;
                instance.transform.SetParent(systems.transform, false);
                instance.transform.SetPositionAndRotation(position, Quaternion.Euler(0,yaw,0));
                instance.loadout = loadout;
                instance.player = player;
                instance.rooms = rooms;
                instance.round = round;
                instance.viewCamera = player.head.GetComponent<Camera>();
                PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
            }

            Place(osPrefab, "Intake Operations Terminal", new Vector3(-8.15f,0,-5.55f), 0);
            Place(wardrobePrefab, "Equipment Exchange", new Vector3(40,0,-31.4f), 180);
            Place(wardrobePrefab, "Relay Equipment Station", new Vector3(10.9f,0,-37.72f), 180);

            var wing = (GameObject)PrefabUtility.InstantiatePrefab(wingPrefab, scene);
            wing.transform.SetParent(systems.transform, false);
            wing.transform.position = MokraIntakeBuilder.Origin;
            var sluice = wing.GetComponentInChildren<MokraSluiceControl>(true);
            sluice.player = player;
            PrefabUtility.RecordPrefabInstancePropertyModifications(sluice);
            round.spawnPoints = round.spawnPoints.Where(spawn => spawn).Concat(
                wing.GetComponentsInChildren<Transform>(true).Where(t => t.name.EndsWith("Scrap Cache", StringComparison.Ordinal))).ToArray();
            lighting.maxRealtimeLights = 5;
            lighting.fixtures = lighting.fixtures.Where(light => light).Concat(wing.GetComponentsInChildren<Light>()).Distinct().ToArray();
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.29f,.30f,.32f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(.105f,.117f,.125f);
            RenderSettings.fogStartDistance = 22f;
            RenderSettings.fogEndDistance = 68f;
            var viewCamera = player.head.GetComponent<Camera>();
            viewCamera.clearFlags = CameraClearFlags.SolidColor;
            viewCamera.backgroundColor = RenderSettings.fogColor;
            viewCamera.farClipPlane = 76f;

            foreach (var legacy in InScene<MokraTerminal>(scene)) Object.DestroyImmediate(legacy.gameObject);
            EditorUtility.SetDirty(lighting);
            EditorUtility.SetDirty(round);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        static GameObject BuildTerminal(string path, MokraOS.Screen page, MokraCosmeticCatalog catalog) {
            var root = new GameObject(System.IO.Path.GetFileNameWithoutExtension(path));
            var terminal = root.AddComponent<MokraWardrobe>();
            terminal.startScreen = page;
            if (page == MokraOS.Screen.Wardrobe) {
                var settings = new SerializedObject(terminal);
                settings.FindProperty("standalone").boolValue = true;
                settings.FindProperty("standaloneCatalog").objectReferenceValue = catalog;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            var steel = Material("Terminal Charcoal", new Color(.105f,.111f,.118f), smoothness: .36f);
            var side = Material("Terminal Porcelain", new Color(.70f,.72f,.72f), smoothness: .37f);
            var rubber = Material("Graphite Rubber", new Color(.06f,.065f,.07f), smoothness: .16f);
            var lamp = Material("Terminal Locator", new Color(.82f,.86f,.85f), emission: .48f);
            var transform = root.transform;
            Part(transform, "Floor plate", new Vector3(0,.074f,.035f), new Vector3(1.53f,.148f,.66f), rubber, true);
            Part(transform, "Service column", new Vector3(0,.56f,.11f), new Vector3(.74f,.99f,.47f), steel, true);
            Part(transform, "Display housing", new Vector3(0,1.43f,.05f), new Vector3(1.87f,1.10f,.25f), steel, true);
            Part(transform, "Lower apron", new Vector3(0,.908f,-.094f), new Vector3(1.74f,.13f,.145f), side);
            Part(transform, "Top locator", new Vector3(0,1.953f,-.105f), new Vector3(.62f,.021f,.032f), lamp);
            for (int edge = -1; edge <= 1; edge += 2) {
                Part(transform, "Porcelain edge", new Vector3(edge*.9f,1.44f,-.078f), new Vector3(.046f,.995f,.063f), side);
                for (int vent = 0; vent < 4; vent++)
                    Part(transform, "Service vent", new Vector3(edge*.36f,.68f-vent*.072f,-.140f),
                        new Vector3(.051f,.026f,.028f), rubber);
            }

            terminal.homeKey = Part(transform, "Home key", new Vector3(-.69f,.908f,-.183f), new Vector3(.13f,.04f,.072f),
                lamp, shape: PrimitiveType.Cylinder, rotation: Quaternion.Euler(90,0,0)).transform;
            terminal.backKey = Part(transform, "Back key", new Vector3(.69f,.908f,-.18f), new Vector3(.14f,.12f,.07f), rubber).transform;

            var surface = new GameObject("Display", typeof(RectTransform), typeof(Canvas));
            surface.layer = 2;
            var rect = (RectTransform)surface.transform;
            rect.SetParent(transform, false);
            rect.sizeDelta = MokraWardrobe.ScreenPixels;
            rect.localPosition = new Vector3(0,1.437f,-.092f);
            rect.localScale = Vector3.one * .00143f;
            terminal.canvas = surface.GetComponent<Canvas>();
            terminal.canvas.renderMode = RenderMode.WorldSpace;

            var podium = Child(transform, "Equipment Preview Podium", new Vector3(1.57f,0,.1f));
            Part(podium, "Podium enclosure", new Vector3(0,.33f,0), new Vector3(.85f,.33f,.85f), steel, true, PrimitiveType.Cylinder);
            Part(podium, "Podium marker", new Vector3(0,.65f,0), new Vector3(.87f,.02f,.87f), side, shape: PrimitiveType.Cylinder);
            Part(podium, "Turntable mat", new Vector3(0,.672f,0), new Vector3(.80f,.008f,.80f), rubber, shape: PrimitiveType.Cylinder);
            terminal.displayTurntable = Child(podium, "Display Turntable", new Vector3(0,.70f,0));
            var previewRoot = Child(terminal.displayTurntable, "Preview Model", Vector3.zero);
            var avatar = Avatar(previewRoot);
            terminal.display = CreateDisplay(avatar, catalog);
            var face = Bone(avatar.transform, "Eye.L").position - Bone(avatar.transform, "Head").position;
            if (face.z > 0) previewRoot.Rotate(Vector3.up, 180);
            var renderers = avatar.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = renderers.First().bounds;
            foreach (var renderer in renderers) {
                bounds.Encapsulate(renderer.bounds);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            float scale = .94f / Mathf.Max(.01f, bounds.size.y, bounds.size.x);
            var middle = previewRoot.InverseTransformPoint(new Vector3(bounds.center.x,bounds.min.y,bounds.center.z));
            previewRoot.localScale = Vector3.one * scale;
            previewRoot.localPosition -= previewRoot.localRotation * middle * scale;
            MokraProductionMap.FlattenDisplay(root);
            return Store(root, path);
        }

        internal static IEnumerable<T> InScene<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true));

        [MenuItem("Mokra/Facility/Validate Installed Facility")]
        public static void Validate() {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != Map) throw new InvalidOperationException("Open the facility scene first.");
            var errors = new List<string>();
            void Check(bool condition, string name) { if (!condition) errors.Add(name); }
            var player = InScene<MokraPlayer>(scene).Single();
            var loadout = InScene<MokraLoadout>(scene).Single();
            var rooms = InScene<MokraRooms>(scene).Single();
            var catalog = loadout.catalog;
            Check(player.head && player.leftHand && player.rightHand && player.GetComponent<Rigidbody>(), "Player rig references");
            Check(loadout.player == player && loadout.account && catalog, "Loadout references");
            Check(rooms.player == player && rooms.loadout == loadout && rooms.remoteRig && rooms.remoteRig.outfit, "Room references");
            if (catalog) {
                var entries = catalog.items ?? Array.Empty<MokraCosmeticCatalog.Item>();
                Check(entries.All(item => item != null && !string.IsNullOrWhiteSpace(item.id)), "Valid cosmetic IDs");
                Check(entries.Where(item => item != null).Select(item => item.id).Distinct().Count() == entries.Length, "Unique cosmetic IDs");
                foreach (var item in entries) if (item != null) Check(item.model && item.model.GetComponentInChildren<Renderer>(true), item.id);
            }
            foreach (var terminal in InScene<MokraWardrobe>(scene))
                Check(terminal.loadout == loadout && terminal.rooms == rooms && terminal.player == player && terminal.canvas &&
                    terminal.display && terminal.viewCamera, terminal.name);
            Check(InScene<MokraWardrobe>(scene).Count() == 3, "Three integrated terminals");
            var gate = InScene<MokraSluiceControl>(scene).Single();
            Check(gate.player == player && gate.gate && gate.handle && gate.statusLamps.Length == 2, "Sluice interlock");
            foreach (var root in scene.GetRootGameObjects())
                foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                    Check(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(tr.gameObject) == 0, "Missing script on " + tr.name);
            foreach (var path in new[] { OsPrefab,WardrobePrefab,AccountPrefab,SettingsPrefab }) {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Check(prefab && prefab.GetComponent<MokraWardrobe>().canvas && prefab.GetComponent<MokraWardrobe>().display, path);
            }
            Check(EditorBuildSettings.scenes.Any(entry => entry.enabled && entry.path == Map), "Facility scene enabled for builds");
            if (errors.Count != 0) throw new InvalidOperationException("Facility validation failed: " + string.Join("; ", errors));
            Debug.Log("Mokra facility verified: player references, scene bindings, three terminals, four station prefabs, developer cosmetics, network rig and sluice.");
        }
    }
}
