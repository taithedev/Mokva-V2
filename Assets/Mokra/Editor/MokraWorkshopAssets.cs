using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Mokra {
    internal static class MokraWorkshopAssets {
        internal const string Root = "Assets/Mokra";
        internal const string Wardrobe = Root + "/Mokra Wardrobe";
        internal const string Os = Root + "/Mokra OS";
        internal const string Maps = Root + "/Maps";
        internal const string Parts = Root + "/Prefabs";
        internal const string Materials = Root + "/Materials";
        internal const string PlayerModel = Root + "/Art/Player/MokraV2_Playerblendshapes.fbx";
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
            var catalog = AssetDatabase.LoadAssetAtPath<MokraCosmeticCatalog>(CatalogPath);
            if (!catalog) {
                catalog = ScriptableObject.CreateInstance<MokraCosmeticCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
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
            var trunk = Bone(root, "Chest");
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

