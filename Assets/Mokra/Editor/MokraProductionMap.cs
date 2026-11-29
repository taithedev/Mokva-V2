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
    public static class MokraProductionMap {
        const string ScenePath = Root + "/Generated/TestMap.unity";
        const string WingPath = Maps + "/Production";
        const string Portable = Os + "/Prefabs/Mokra Portable Screen.prefab";
        static readonly string[] Screens = {
            Os + "/Prefabs/Mokra OS Terminal.prefab", Os + "/Prefabs/Mokra Account Terminal.prefab",
            Os + "/Prefabs/Mokra Settings Terminal.prefab", Wardrobe + "/Prefabs/Mokra Wardrobe.prefab"
        };
        static readonly StaticEditorFlags BakeFlags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI |
            StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic;

        [MenuItem("Mokra/Facility/Install Production Layout")]
        public static void Install() {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(ScenePath);
            foreach (string path in Screens) {
                var source = PrefabUtility.LoadPrefabContents(path);
                FlattenDisplay(source);
                PrefabUtility.SaveAsPrefabAsset(source,path);
                PrefabUtility.UnloadPrefabContents(source);
            }

            var mobile = PrefabUtility.LoadPrefabContents(Screens[0]);
            mobile.name = "Mokra Portable Screen";
            var mobileScreen = mobile.GetComponent<MokraWardrobe>();
            mobileScreen.portable = true;
            mobileScreen.canvas.transform.localPosition = Vector3.zero;
            mobileScreen.canvas.sortingOrder = 20;
            mobile.SetActive(false);
            var portable = PrefabUtility.SaveAsPrefabAsset(mobile,Portable).GetComponent<MokraWardrobe>();
            PrefabUtility.UnloadPrefabContents(mobile);

            var player = MokraFacilityRelease.InScene<MokraPlayer>(scene).Single();
            var rooms = MokraFacilityRelease.InScene<MokraRooms>(scene).Single();
            var account = MokraFacilityRelease.InScene<MokraPlayFab>(scene).Single();
            var wardrobe = MokraFacilityRelease.InScene<MokraWardrobe>(scene).ToArray();
            var service = rooms.GetComponent<MokraServices>() ?? rooms.gameObject.AddComponent<MokraServices>();
            service.account = account;
            service.rooms = rooms;
            rooms.services = service;
            rooms.loadout.services = service;
#if PHOTON_UNITY_NETWORKING && PUN_2_OR_NEWER
            var voice = rooms.GetComponent<MokraVoiceLink>() ?? rooms.gameObject.AddComponent<MokraVoiceLink>();
            voice.UsePunAuthValues = false;
            voice.enabled = false;
#endif
            var menu = player.GetComponent<MokraOSMenu>() ?? player.gameObject.AddComponent<MokraOSMenu>();
            menu.player = player;
            menu.services = service;
            menu.template = wardrobe.First();
            menu.portableScreen = portable;
            foreach (var station in wardrobe) {
                station.services = service;
                PrefabUtility.RecordPrefabInstancePropertyModifications(station);
            }
            PlaceWing(scene);
            MokraLightingProfile.Apply();
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Production scene could not be saved.");
            AssetDatabase.SaveAssets();
            MokraFacilityRelease.Validate();
            ValidateProduction(scene);
        }

        internal static void FlattenDisplay(GameObject root) {
            var terminal = root.GetComponent<MokraWardrobe>();
            if (!terminal || !terminal.canvas || !terminal.display) return;
            Transform modelParent = terminal.display.transform.parent;
            if (modelParent.name != "Preview asset") {
                var model = Child(root.transform, "Preview asset", Vector3.zero);
                terminal.display.transform.SetParent(model, false);
                model.gameObject.SetActive(false);
            }
            var modelRoot = terminal.display.transform.parent;
            var allowed = new[] {terminal.canvas.transform,modelRoot};
            var obsolete = root.transform.Cast<Transform>().Where(tr => !allowed.Contains(tr)).ToArray();
            foreach (var item in obsolete) Object.DestroyImmediate(item.gameObject);
            terminal.homeKey = terminal.backKey = terminal.displayTurntable = null;
            terminal.canvas.transform.localPosition = new Vector3(0,1.45f,0);
        }

        static void PlaceWing(Scene scene) {
            var lighting = MokraFacilityRelease.InScene<MokraFacilityLighting>(scene).Single();
            var old = scene.GetRootGameObjects().FirstOrDefault(obj => obj.name == "Mokra Pressure District");
            if (old) {
                lighting.fixtures = lighting.fixtures.Where(light => light && !light.transform.IsChildOf(old.transform)).ToArray();
                Object.DestroyImmediate(old);
            }
            var district = new GameObject("Mokra Pressure District");
            var materials = MakeMaterials();
            var transit = BuildTransit(materials);
            var filter = BuildFilter(materials);
            var relay = BuildRelay(materials);
            void Instantiate(GameObject prefab, Vector3 position) {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);
                go.transform.SetParent(district.transform,false);
                go.transform.position = position;
            }
            Instantiate(transit,new Vector3(0,0,-18));
            Instantiate(filter,new Vector3(-12.5f,0,-21));
            Instantiate(relay,new Vector3(12f,0,-21));
            lighting.fixtures = lighting.fixtures.Where(light => light).Concat(district.GetComponentsInChildren<Light>()).ToArray();
            lighting.maxRealtimeLights = 5;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.225f,.245f,.272f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(.095f,.111f,.125f);
            RenderSettings.fogStartDistance = 19;
            RenderSettings.fogEndDistance = 65;
        }

        sealed class Surface {
            public Material concrete, lining, tread, metal, rust, lamp, stripe;
        }

        static Surface MakeMaterials() => new Surface {
            concrete = Material("Pressure Concrete", new Color(.61f,.63f,.65f), "Concrete",.16f),
            lining = Material("Pressure Stained Tile", new Color(.51f,.67f,.66f), "GlazedBrick",.26f),
            tread = Material("Pressure Deck Plate", new Color(.61f,.63f,.66f), "TreadPlate",.18f),
            metal = Material("Pressure Blue Steel", new Color(.40f,.51f,.58f), "Steel",.29f),
            rust = Material("Pressure Oxide", new Color(.66f,.51f,.43f), "Rust",.24f),
            lamp = Material("Pressure Field Light", new Color(.76f,.90f,.92f), emission:1.05f),
            stripe = Material("Pressure Safety Stripe", new Color(.89f,.83f,.62f), "HazardStripe",.2f)
        };

        static GameObject BuildTransit(Surface mat) {
            var root = new GameObject("Pressure Concourse");
            Box(root.transform,"Raised track", new Vector3(0,.044f,0),new Vector3(6,.088f,19),mat.tread,true);
            for (int side = -1; side <= 1; side += 2) {
                Box(root.transform,"Guide stripe",new Vector3(side*2.1f,.098f,0),new Vector3(.16f,.02f,19),mat.stripe);
                for (int bay = -3; bay <= 3; bay++) {
                    float z = bay*2.65f;
                    Box(root.transform,"Bent rib",new Vector3(side*3.04f,2.1f,z),new Vector3(.26f,4.2f,.32f),mat.metal,true);
                    Box(root.transform,"Gusset",new Vector3(side*2.72f,3.47f,z),new Vector3(.25f,1.17f,.27f),mat.metal,false,side*-39);
                    Box(root.transform,"Ceiling rib",new Vector3(0,3.87f,z),new Vector3(6.18f,.23f,.27f),mat.metal);
                    Box(root.transform,"Track lamp",new Vector3(side*2.3f,3.69f,z),new Vector3(.93f,.054f,.098f),mat.lamp);
                }
            }
            AddPool(root.transform,new Vector3(0,3.5f,-5),new Color(.70f,.84f,1),8);
            AddPool(root.transform,new Vector3(0,3.5f,4),new Color(1,.79f,.60f),8);
            return StoreRoom(root,"Pressure Concourse");
        }

        static GameObject BuildFilter(Surface mat) {
            var root = new GameObject("Filter Works");
            Room(root.transform,mat,false);
            for (int bay = 0; bay < 3; bay++) {
                float z = -3.55f + bay*2.8f;
                var tank = Part(root.transform,"Filter vessel",new Vector3(-3.15f,1.40f,z),new Vector3(1.63f,1.34f,1.63f),
                    mat.rust,true,PrimitiveType.Cylinder);
                GameObjectUtility.SetStaticEditorFlags(tank,BakeFlags);
                for (int band = 0; band < 3; band++) {
                    var flange = Part(root.transform,"Vessel flange",new Vector3(-3.15f,.53f+band*.86f,z),new Vector3(1.73f,.065f,1.73f),
                        mat.metal,shape:PrimitiveType.Cylinder);
                    GameObjectUtility.SetStaticEditorFlags(flange,BakeFlags);
                }
                Box(root.transform,"Piping brace",new Vector3(-3.15f,3.27f,z),new Vector3(1.92f,.14f,.16f),mat.metal);
            }
            Box(root.transform,"Service balcony",new Vector3(2.95f,1.86f,-2.98f),new Vector3(2.40f,.18f,3.75f),mat.tread,true);
            for (int rung=0; rung<5; rung++)
                Box(root.transform,"Climb grip",new Vector3(2.9f,.36f+rung*.33f,-1.03f),new Vector3(1.18f,.12f,.24f),mat.metal,true);
            AddPool(root.transform,new Vector3(0,3.4f,-2.5f),new Color(.96f,.73f,.50f),8);
            return StoreRoom(root,"Filter Works");
        }

        static GameObject BuildRelay(Surface mat) {
            var root = new GameObject("Survey Relay");
            Room(root.transform,mat,true);
            for (int rack=0;rack<4;rack++) {
                float z = -3.75f+rack*2.3f;
                Box(root.transform,"Relay enclosure",new Vector3(3.12f,1.36f,z),new Vector3(1.38f,2.72f,1.65f),mat.metal,true);
                for (int blade=0;blade<6;blade++)
                    Box(root.transform,"Relay tray",new Vector3(2.34f,.55f+blade*.33f,z),new Vector3(.24f,.17f,1.45f),mat.tread);
                Box(root.transform,"Relay status strip",new Vector3(2.18f,2.35f,z),new Vector3(.035f,.055f,1.24f),mat.lamp);
            }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Art/EnvironmentModels/Machinery/ControlDesk.obj");
            if (model) {
                var desk = (GameObject)PrefabUtility.InstantiatePrefab(model,root.transform);
                desk.name = "Telemetry desk";
                desk.transform.localPosition = new Vector3(-1.5f,0,-3.4f);
                desk.transform.localScale = Vector3.one * 1.15f;
                foreach (var renderer in desk.GetComponentsInChildren<MeshRenderer>(true)) {
                    renderer.sharedMaterial = mat.metal;
                    GameObjectUtility.SetStaticEditorFlags(renderer.gameObject,BakeFlags);
                }
            }
            AddPool(root.transform,new Vector3(.15f,3.4f,2.15f),new Color(.61f,.81f,1),8);
            return StoreRoom(root,"Survey Relay");
        }

        static void Room(Transform root, Surface mat, bool glazed) {
            Box(root,"Sealed slab",new Vector3(0,.062f,0),new Vector3(9.1f,.124f,10.6f),mat.tread,true);
            for (int side=-1;side<=1;side+=2) {
                for (int part=-1;part<=1;part+=2)
                    Box(root,"Bulkhead with portal",new Vector3(part*3.12f,1.92f,side*5.40f),
                        new Vector3(3.02f,3.84f,.32f),glazed?mat.lining:mat.concrete,true);
                Box(root,"Portal header",new Vector3(0,3.34f,side*5.4f),new Vector3(3.22f,.9f,.38f),mat.metal,true);
                Box(root,"Service wall",new Vector3(side*4.56f,1.88f,0),new Vector3(.31f,3.76f,10.6f),mat.concrete,true);
                Box(root,"Dado rail",new Vector3(side*4.37f,.44f,0),new Vector3(.085f,.48f,9.95f),mat.lining);
                for (int z=-3;z<=3;z+=3) {
                    Box(root,"Lamp chase",new Vector3(side*3.24f,3.52f,z),new Vector3(.96f,.15f,.36f),mat.metal);
                    Box(root,"Tube diffuser",new Vector3(side*3.24f,3.42f,z),new Vector3(.57f,.052f,.14f),mat.lamp);
                }
            }
            var group = Child(root, "Local light probes",Vector3.zero).gameObject.AddComponent<LightProbeGroup>();
            var probes = new List<Vector3>();
            for (int x=-3;x<=3;x+=3) for (int z=-4;z<=4;z+=4)
                foreach (float y in new[] {.65f,1.6f,2.8f}) probes.Add(new Vector3(x,y,z));
            group.probePositions = probes.ToArray();
        }

        static GameObject Box(Transform root,string name,Vector3 at,Vector3 size,Material material,bool solid=false,float roll=0) {
            var part = Part(root,name,at,size,material,solid,rotation:Quaternion.Euler(0,0,roll));
            MokraSurfaceMesh.Apply(part,size,1.8f);
            GameObjectUtility.SetStaticEditorFlags(part, BakeFlags);
            if (!solid) part.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            return part;
        }

        static void AddPool(Transform root,Vector3 at,Color tint,float range) {
            var light=Child(root,"Mixed light pool",at).gameObject.AddComponent<Light>();
            MokraSceneBuilder.ConfigurePoint(light,range,2.2f,tint);
        }

        static GameObject StoreRoom(GameObject root,string name) {
            Ensure(WingPath);
            var entries = root.transform.Cast<Transform>().Where(tr => tr.TryGetComponent<MeshFilter>(out _) &&
                tr.TryGetComponent<MeshRenderer>(out _) && !tr.GetComponent<Collider>())
                .GroupBy(tr => tr.GetComponent<MeshRenderer>().sharedMaterial).ToArray();
            foreach (var group in entries.Where(group => group.Count() > 2)) {
                var sources = group.ToArray();
                string path = WingPath + "/" + name + " - " + group.Key.name + ".asset";
                var mesh = new Mesh { name = name + " / " + group.Key.name };
                mesh.CombineMeshes(sources.Select(tr => new CombineInstance { mesh = tr.GetComponent<MeshFilter>().sharedMesh,
                    transform = root.transform.worldToLocalMatrix * tr.localToWorldMatrix }).ToArray(),true,true);
                Unwrapping.GenerateSecondaryUVSet(mesh);
                var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (saved) { EditorUtility.CopySerialized(mesh,saved); Object.DestroyImmediate(mesh); }
                else { AssetDatabase.CreateAsset(mesh,path); saved = mesh; }
                var target = Child(root.transform,group.Key.name,Vector3.zero).gameObject;
                target.AddComponent<MeshFilter>().sharedMesh = saved;
                var renderer=target.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = group.Key;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                GameObjectUtility.SetStaticEditorFlags(target,BakeFlags);
                foreach (var source in sources) Object.DestroyImmediate(source.gameObject);
            }
            return Store(root,WingPath + "/" + name + ".prefab");
        }

        static void ValidateProduction(Scene scene) {
            if (MokraFacilityRelease.InScene<MokraOSMenu>(scene).Count() != 1 ||
                MokraFacilityRelease.InScene<MokraServices>(scene).Count() != 1 ||
                MokraFacilityRelease.InScene<MokraWardrobe>(scene).Any(terminal => !terminal.services || terminal.GetComponentsInChildren<Collider>(true).Length != 0) ||
                scene.GetRootGameObjects().Count(root => root.name == "Mokra Pressure District") != 1)
                throw new InvalidOperationException("Production scene bindings failed");
            Debug.Log("Mokra production scene validated: console prefab, portrait rigs, three screens, PlayFab/Photon services and Pressure District.");
        }
    }
}
