using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Slot = Mokra.MokraCosmeticCatalog.Slot;
using Object = UnityEngine.Object;

namespace Mokra {
    internal static class MokraWorkshopAssets {
        internal const string Root = "Assets/Mokra";
        internal const string Wardrobe = Root + "/Mokra Wardrobe";
        internal const string Os = Root + "/Mokra OS";
        internal const string Maps = Root + "/Maps";
        internal const string Parts = Root + "/Prefabs";
        internal const string Materials = Root + "/Materials";
        internal const string PlayerModel = Root + "/Art/Player/MokraV2_Player.fbx";
        internal const string CatalogPath = Wardrobe + "/Facility Issue.asset";
        internal const string RemotePath = Parts + "/Mokra Network Avatar.prefab";

        internal static Material Material(string name, Color color, string texture = null, float smoothness = .25f, float emission = 0f) {
            Ensure(Materials);
            string path = Materials + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path) ?? new Material(Shader.Find("Standard"));
            if (!AssetDatabase.Contains(material)) AssetDatabase.CreateAsset(material, path);
            if (!string.IsNullOrEmpty(texture)) {
                var source = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Textures/Materials/" + texture + ".mat");
                if (source) material.CopyPropertiesFromMaterial(source);
            }
            material.color = color;
            material.SetFloat("_Glossiness", smoothness);
            if (emission > 0) {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emission);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        internal static Transform Child(Transform parent, string name, Vector3 pos, Quaternion rotation = default) {
            var item = new GameObject(name).transform;
            item.SetParent(parent, false);
            item.localPosition = pos;
            item.localRotation = rotation == default ? Quaternion.identity : rotation;
            return item;
        }

        internal static GameObject Part(Transform parent, string name, Vector3 pos, Vector3 size, Material material,
            bool collider = false, PrimitiveType shape = PrimitiveType.Cube, Quaternion rotation = default) {
            var item = GameObject.CreatePrimitive(shape);
            item.name = name;
            item.transform.SetParent(parent, false);
            item.transform.localPosition = pos;
            item.transform.localScale = size;
            item.transform.localRotation = rotation == default ? Quaternion.identity : rotation;
            var renderer = item.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (!collider) Object.DestroyImmediate(item.GetComponent<Collider>());
            return item;
        }

        internal static void Ensure(string path) {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = path.Substring(0, path.LastIndexOf('/'));
            Ensure(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(parent.Length + 1));
        }

        internal static GameObject Store(GameObject root, string path) {
            Ensure(path.Substring(0, path.LastIndexOf('/')));
            var saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            if (!saved) throw new InvalidOperationException("Could not write " + path);
            return saved;
        }

        internal static MokraCosmeticCatalog BuildCatalog() {
            Ensure(Wardrobe + "/Prefabs/Equipment");
            var ink = Material("Pewter Alloy", new Color(.16f,.18f,.19f), smoothness: .4f);
            var silver = Material("Brushed Nickel", new Color(.65f,.69f,.70f), smoothness: .46f);
            var enamel = Material("Ivory Enamel", new Color(.87f,.87f,.81f), smoothness: .32f);
            var black = Material("Graphite Rubber", new Color(.06f,.065f,.07f), smoothness: .16f);
            var blue = Material("Signal Glass", new Color(.31f,.54f,.63f), smoothness: .68f, emission: .38f);
            var gold = Material("Survey Brass", new Color(.73f,.47f,.18f), smoothness: .4f);
            var catalog = AssetDatabase.LoadAssetAtPath<MokraCosmeticCatalog>(CatalogPath);
            if (!catalog) {
                catalog = ScriptableObject.CreateInstance<MokraCosmeticCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            MokraCosmeticCatalog.Item Item(string id, string label, string description, Slot slot, bool standard, Action<Transform> model) {
                var root = new GameObject(label);
                model(root.transform);
                return new MokraCosmeticCatalog.Item {
                    id = id, label = label, description = description, slot = slot, standardIssue = standard,
                    model = Store(root, Wardrobe + "/Prefabs/Equipment/" + label + ".prefab")
                };
            }

            void Box(Transform root, string name, Vector3 pos, Vector3 size, Material mat, float roll = 0) =>
                Part(root, name, pos, size, mat, rotation: Quaternion.Euler(0, 0, roll));
            void Disc(Transform root, string name, Vector3 pos, Vector3 size, Material mat, Vector3 angles) =>
                Part(root, name, pos, size, mat, shape: PrimitiveType.Cylinder, rotation: Quaternion.Euler(angles));

            catalog.items = new[] {
                Item("issue_helmet", "Intake Helmet", "Ivory impact shell with a charcoal brim.", Slot.Hat, true, root => {
                    Disc(root, "Reinforced rim", new Vector3(0,.018f,0), new Vector3(.43f,.014f,.39f), ink, Vector3.zero);
                    Part(root, "Impact dome", new Vector3(0,.081f,-.012f), new Vector3(.37f,.21f,.35f), enamel, shape: PrimitiveType.Sphere);
                    Box(root, "Crown rib", new Vector3(0,.148f,0), new Vector3(.061f,.034f,.28f), ink);
                }),
                Item("mokra_survey_lamp", "Survey Lamp", "Brass lamp on a segmented graphite headband.", Slot.Hat, false, root => {
                    Disc(root, "Headband", new Vector3(0,.016f,0), new Vector3(.38f,.03f,.35f), black, Vector3.zero);
                    Disc(root, "Lamp frame", new Vector3(0,.035f,.18f), new Vector3(.138f,.04f,.138f), gold, new Vector3(90,0,0));
                    Disc(root, "Lens", new Vector3(0,.035f,.221f), new Vector3(.105f,.006f,.105f), blue, new Vector3(90,0,0));
                }),
                Item("issue_badge", "Shift Badge", "Beveled nickel shift plate with twin enamel bars.", Slot.Body, true, root => {
                    Box(root, "Nickel frame", Vector3.zero, new Vector3(.162f,.113f,.025f), silver);
                    Box(root, "Enamel insert", new Vector3(0,0,.015f), new Vector3(.138f,.086f,.01f), black);
                    for (int i = -1; i <= 1; i += 2)
                        Box(root, "Shift bar", new Vector3(i * .025f,0,.024f), new Vector3(.014f,.065f,.006f), enamel, -18);
                }),
                Item("mokra_dispatch_harness", "Dispatch Harness", "A twin-buckle chest harness from the relay crews.", Slot.Body, false, root => {
                    for (int i = -1; i <= 1; i += 2) {
                        Box(root, "Load strap", new Vector3(i * .116f,0,-.025f), new Vector3(.056f,.39f,.028f), black, i * 16);
                        Box(root, "Brass buckle", new Vector3(i * .093f,-.065f,0), new Vector3(.07f,.059f,.027f), gold);
                    }
                    Box(root, "Tie bar", new Vector3(0,-.025f,-.01f), new Vector3(.23f,.043f,.034f), ink);
                }),
                Item("issue_cuffs", "Grip Cuffs", "Paired corrugated guards with white retaining rings.", Slot.Hands, true, root => {
                    Disc(root, "Cuff core", new Vector3(0,0,-.09f), new Vector3(.135f,.054f,.135f), black, new Vector3(90,0,0));
                    for (int i = -1; i <= 1; i += 2)
                        Disc(root, "Retaining ring", new Vector3(0,0,-.09f+i*.049f), new Vector3(.154f,.009f,.154f), enamel, new Vector3(90,0,0));
                }),
                Item("mokra_relay_gauntlets", "Relay Gauntlets", "Graphite cuffs with a cool glass indicator.", Slot.Hands, false, root => {
                    Disc(root, "Insulated cuff", new Vector3(0,0,-.075f), new Vector3(.15f,.054f,.15f), ink, new Vector3(90,0,0));
                    Box(root, "Relay shell", new Vector3(0,.084f,-.07f), new Vector3(.076f,.040f,.11f), black);
                    Box(root, "Signal window", new Vector3(0,.108f,-.07f), new Vector3(.052f,.009f,.075f), blue);
                }),
                Item("issue_canister", "Filter Canister", "A sealed pack with gasket rings and an enamel endcap.", Slot.Back, true, root => {
                    Disc(root, "Filter cylinder", Vector3.zero, new Vector3(.245f,.186f,.22f), ink, Vector3.zero);
                    for (int i = -1; i <= 1; i += 2)
                        Disc(root, "White gasket ring", new Vector3(0,i*.151f,0), new Vector3(.267f,.018f,.242f), enamel, Vector3.zero);
                    Box(root, "Mounting plate", new Vector3(0,0,.105f), new Vector3(.27f,.35f,.057f), black);
                }),
                Item("mokra_rescue_pack", "Rescue Pack", "Twin brass cartridges mounted in a black aluminum cage.", Slot.Back, false, root => {
                    Box(root, "Pack frame", new Vector3(0,0,.08f), new Vector3(.365f,.4f,.06f), black);
                    for (int i = -1; i <= 1; i += 2) {
                        Disc(root, "Cartridge", new Vector3(i*.09f,0,0), new Vector3(.15f,.22f,.15f), gold, Vector3.zero);
                        Disc(root, "Vented cap", new Vector3(i*.09f,.224f,0), new Vector3(.112f,.022f,.112f), ink, Vector3.zero);
                    }
                    Box(root, "Locking crossbar", new Vector3(0,-.04f,-.085f), new Vector3(.355f,.055f,.025f), ink);
                }),
                Item("issue_goggles", "Dust Goggles", "Smoked twin lenses in a pale rubber frame.", Slot.Face, true, root => {
                    Box(root, "Bridge", new Vector3(0,0,.015f), new Vector3(.215f,.051f,.039f), enamel);
                    for (int i = -1; i <= 1; i += 2) {
                        Disc(root, "Lens gasket", new Vector3(i*.087f,0,0), new Vector3(.129f,.022f,.106f), ink, new Vector3(90,0,0));
                        Disc(root, "Smoked lens", new Vector3(i*.087f,0,.026f), new Vector3(.104f,.009f,.084f), blue, new Vector3(90,0,0));
                    }
                }),
                Item("mokra_weld_visor", "Weld Visor", "A hinged dark visor with an amber sight slot.", Slot.Face, false, root => {
                    Box(root, "Visor face", new Vector3(0,-.054f,.012f), new Vector3(.29f,.175f,.054f), ink);
                    Box(root, "Sight frame", new Vector3(0,.007f,.046f), new Vector3(.245f,.057f,.028f), black);
                    Box(root, "Amber filter", new Vector3(0,.007f,.064f), new Vector3(.191f,.029f,.01f), gold);
                })
            };
            EditorUtility.SetDirty(catalog);
            return catalog;
        }

        internal static Transform Bone(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).Single(t => t.name == name);

        internal static MokraCosmeticDisplay CreateDisplay(GameObject avatar, MokraCosmeticCatalog catalog) {
            var root = avatar.transform;
            var head = Bone(root, "Head");
            var eyes = (Bone(root, "Eye.L").position + Bone(root, "Eye.R").position) * .5f;
            Vector3 forward = Vector3.ProjectOnPlane(eyes - head.position, root.up).normalized;
            if (forward.sqrMagnitude < .5f) forward = root.forward;
            var facing = Quaternion.LookRotation(forward, root.up);
            var trunk = head.parent;
            var result = avatar.AddComponent<MokraCosmeticDisplay>();
            result.catalog = catalog;
            Transform Mount(Transform parent, string name, Vector3 world, Quaternion rotation) {
                var mount = Child(null, name, world, rotation);
                mount.SetParent(parent, true);
                return mount;
            }
            result.hat = Mount(head, "Headgear Mount", eyes + root.up * .15f - forward * .12f, facing);
            result.face = Mount(head, "Facewear Mount", eyes + forward * .063f, facing);
            result.body = Mount(trunk, "Chest Mount", eyes - root.up * .38f + forward * .12f, facing);
            result.back = Mount(trunk, "Back Mount", eyes - root.up * .4f - forward * .33f, facing);
            Transform Wrist(string side) {
                var hand = Bone(root, "Hand." + side);
                var along = Bone(root, "Index1." + side).position - hand.position;
                return Mount(hand, side + " Wrist Mount", hand.position, Quaternion.LookRotation(along, root.up));
            }
            result.leftHand = Wrist("L");
            result.rightHand = Wrist("R");
            return result;
        }

        internal static GameObject Avatar(Transform parent) {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerModel);
            if (!source) throw new InvalidOperationException("Missing original Mokra FBX.");
            var avatar = (GameObject)PrefabUtility.InstantiatePrefab(source, parent);
            return avatar;
        }

        internal static MokraRemoteRig BuildRemote(MokraCosmeticCatalog catalog) {
            var root = new GameObject("Mokra Network Avatar");
            var rig = root.AddComponent<MokraRemoteRig>();
            rig.head = Child(root.transform, "Head Target", new Vector3(0,1.6f,0));
            rig.leftHand = Child(root.transform, "Left Target", new Vector3(-.4f,1.05f,.38f));
            rig.rightHand = Child(root.transform, "Right Target", new Vector3(.4f,1.05f,.38f));
            rig.avatar = Avatar(root.transform);
            rig.outfit = CreateDisplay(rig.avatar, catalog);
            var tracking = rig.avatar.AddComponent<MokraAvatar>();
            tracking.head = rig.head;
            tracking.leftHand = rig.leftHand;
            tracking.rightHand = rig.rightHand;
            tracking.useLocalFingerInput = false;
            return Store(root, RemotePath).GetComponent<MokraRemoteRig>();
        }
    }
}
