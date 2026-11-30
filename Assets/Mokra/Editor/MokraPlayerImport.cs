using UnityEditor;
using UnityEngine;

namespace Mokra {
    // Imports the Mokra player FBX as a Generic rig and maps its materials onto the
    // editable URP materials in Art/Player/Materials (change colours there).
    class MokraPlayerImport : AssetPostprocessor {
        const string Folder = "Assets/Mokra/Art/Player/";

        void OnPreprocessModel() {
            if (!assetPath.StartsWith(Folder)) return;
            var mi = (ModelImporter)assetImporter;
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.importAnimation = false;
            mi.importBlendShapes = true; mi.importCameras=false; mi.importLights=false;
            mi.importBlendShapeNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            var map = mi.GetExternalObjectMap();
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { Folder + "Materials" })) {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (!mat) continue; // first import race: Reimport the FBX once if materials show as default
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), mat.name);
                if (!map.TryGetValue(id, out var cur) || cur != mat) mi.AddRemap(id, mat);
            }
        }
    }
}
