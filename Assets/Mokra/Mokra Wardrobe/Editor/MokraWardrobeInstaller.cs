using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Mokra {
    internal static class MokraWardrobeInstaller {
        const string PrefabFolder="Assets/Mokra/Mokra Wardrobe/Prefabs";
        [MenuItem("Mokra/Wardrobe/Create OS Terminal")]
        static void Create(){
            var go=new GameObject("Mokra OS Terminal");
            Undo.RegisterCreatedObjectUndo(go,"Create Mokra OS Terminal");
            var t=Undo.AddComponent<MokraWardrobe>(go);
            t.account=UnityEngine.Object.FindObjectOfType<MokraPlayFab>();
            t.viewCamera=Camera.main;
            var view=SceneView.lastActiveSceneView;
            if(view && view.camera){
                var cam=view.camera.transform;
                go.transform.position=cam.position+cam.forward*2f;
                go.transform.rotation=Quaternion.LookRotation(cam.forward,Vector3.up);
            }
            Selection.activeGameObject=go;
        }
        [MenuItem("Mokra/Wardrobe/Generate Terminal Prefab")]
        static void Prefab(){
            if(!AssetDatabase.IsValidFolder(PrefabFolder))AssetDatabase.CreateFolder("Assets/Mokra/Mokra Wardrobe","Prefabs");
            var go=new GameObject("Mokra OS Terminal");
            try {
                go.AddComponent<MokraWardrobe>();
                var path=PrefabFolder+"/Mokra OS Terminal.prefab";
                if(AssetDatabase.LoadAssetAtPath<GameObject>(path))path=AssetDatabase.GenerateUniqueAssetPath(path);
                var prefab=PrefabUtility.SaveAsPrefabAsset(go,path);
                Selection.activeObject=prefab;
            }finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [MenuItem("Mokra/Wardrobe/Audit Selected Terminal")]
        static void Audit(){
            var t=Selection.activeGameObject?Selection.activeGameObject.GetComponent<MokraWardrobe>():null;
            if(!t){Debug.LogWarning("Select a Mokra OS Terminal.");return;}
            var entries=t.cosmetics??Array.Empty<MokraWardrobe.Cosmetic>();
            int errors=0;
            foreach(var c in entries){
                if(c==null||string.IsNullOrWhiteSpace(c.itemId)||!c.wornObject||t.transform.IsChildOf(c.wornObject.transform))errors++;
            }
            errors+=entries.Where(c=>c!=null&&!string.IsNullOrWhiteSpace(c.itemId)).GroupBy(c=>c.itemId,StringComparer.Ordinal).Count(g=>g.Count()>1);
            Debug.Log("Wardrobe audit: "+entries.Length+" entries, "+errors+" catalog issues. Confirm account and tracked hand references before testing.",t);
        }
    }
}
