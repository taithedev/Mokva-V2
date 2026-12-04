using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mokra.Rift
{
    internal static class MokraRiftCreator
    {
        private const string MaterialGuid = "aa0ca59812924ad79dfe41f999527a4c";
        [MenuItem("GameObject/Mokra/Become The Monster Portal", false, 10)]
        private static void Create(MenuCommand command)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(MaterialGuid));
            if (!material) { Debug.LogError("Mokra Rift material is missing. Reimport the portal package."); return; }
            var root = new GameObject("Mokra - Become The Monster Portal");
            GameObjectUtility.SetParentAndAlign(root, command.context as GameObject);
            var trigger = root.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(1.65f, 2.5f, 0.6f);
            var rigidbody = root.AddComponent<Rigidbody>();
            rigidbody.isKinematic = true;
            rigidbody.useGravity = false;
            var surface = GameObject.CreatePrimitive(PrimitiveType.Quad);
            surface.name = "Animated Rift Surface";
            surface.transform.SetParent(root.transform, false);
            surface.transform.localScale = new Vector3(2.4f, 3.2f, 1f);
            Object.DestroyImmediate(surface.GetComponent<Collider>());
            var renderer = surface.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            var portal = root.AddComponent<MokraRiftPortal>();
            var serialized = new SerializedObject(portal);
            serialized.FindProperty("portalSurface").objectReferenceValue = renderer;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Undo.RegisterCreatedObjectUndo(root, "Create Mokra Rift Portal");
            Selection.activeGameObject = root;
        }
    }
}
