using UnityEditor;
using UnityEngine;

namespace Mokra {
    internal static class MokraWardrobeInstaller {
        [MenuItem("Mokra/Wardrobe/Configure Cosmetics")]
        static void Configure() {
            Selection.activeObject = MokraWorkshopAssets.BuildCatalog();
            EditorGUIUtility.PingObject(Selection.activeObject);
        }

        [MenuItem("Mokra/Wardrobe/Place Configured Wardrobe")]
        static void Place() {
            const string path = "Assets/Mokra/Mokra Wardrobe/Prefabs/Mokra Wardrobe.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab || !prefab.GetComponent<MokraWardrobe>().canvas) {
                Debug.LogError("The configured Mokra Wardrobe prefab is missing: " + path);
                return;
            }
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Undo.RegisterCreatedObjectUndo(instance, "Place Mokra Wardrobe");
            var view = SceneView.lastActiveSceneView;
            if (view && view.camera) {
                var cameraTransform = view.camera.transform;
                var direction = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up).normalized;
                if (direction.sqrMagnitude < .5f) direction = Vector3.forward;
                instance.transform.SetPositionAndRotation(cameraTransform.position + direction * 2.5f - Vector3.up * 1.45f,
                    Quaternion.LookRotation(direction, Vector3.up));
            }
            Selection.activeGameObject = instance;
        }
    }
}
