using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace Mokra {
    public static class MokraPrefabIndex {
        #region Eligible Prefabs Across Assets
        public static void Build(MokraSpawnRegistry registry){
            Platform();var eligible=new List<MokraSpawnRegistry.Entry>();var rejected=new Dictionary<string,int>();
            void Reject(string reason){rejected[reason]=rejected.TryGetValue(reason,out int count)?count+1:1;}
            foreach(string guid in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets"})){
                string path=AssetDatabase.GUIDToAssetPath(guid),lower=path.ToLowerInvariant();
                if(new[]{"/editor/","/photon/","/playfabsdk/","/oculus/","/meta/","/prism/","/demos/","/demo/","/samples/","/tests/","/mokraprefabs/","/mokra/prefabs/","/mokra/mokra os/"}.Any(lower.Contains)){Reject("System, sample or editor folder");continue;}
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(!prefab){Reject("Unavailable prefab");continue;}
                var transforms=prefab.GetComponentsInChildren<Transform>(true);var renderers=prefab.GetComponentsInChildren<Renderer>(true);
                if(transforms.Length>128||renderers.Length==0||renderers.Length>8||renderers.Any(r=>!(r is MeshRenderer))||prefab.GetComponentInChildren<MonoBehaviour>(true)||prefab.GetComponentInChildren<Camera>(true)||prefab.GetComponentInChildren<AudioListener>(true)||prefab.GetComponentInChildren<Rigidbody>(true)||prefab.GetComponentInChildren<Animator>(true)||prefab.GetComponentInChildren<Light>(true)||prefab.GetComponentInChildren<AudioSource>(true)||transforms.Any(t=>t.CompareTag("EditorOnly")||t.CompareTag("Player")||t.CompareTag("MainCamera"))){Reject("Runtime systems or hierarchy budget");continue;}
                if(!prefab.GetComponentInChildren<Collider>(true)){Reject("No collision");continue;}
                int triangles=0;foreach(var filter in prefab.GetComponentsInChildren<MeshFilter>(true))if(filter.sharedMesh)for(int sub=0;sub<filter.sharedMesh.subMeshCount;sub++)triangles+=(int)filter.sharedMesh.GetIndexCount(sub)/3;
                if(triangles<1||triangles>15000||renderers.Any(r=>r.sharedMaterials.Any(m=>!m||!m.shader||!m.shader.isSupported||!(m.shader.name.StartsWith("Universal Render Pipeline/")||m.shader.name.StartsWith("Mokra/")||m.shader.name.StartsWith("Unlit/"))))){Reject("Geometry or material budget");continue;}
                Bounds bounds=renderers[0].bounds;foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);if(bounds.size.magnitude>15){Reject("Oversized scene geometry");continue;}
                string category=prefab.name.IndexOf("pipe",StringComparison.OrdinalIgnoreCase)>=0||prefab.name.Contains("Valve")||prefab.name.Contains("Duct")?"UTILITIES":prefab.name.Contains("Crate")||prefab.name.Contains("Pallet")||prefab.name.Contains("Shelf")?"STORAGE":"EQUIPMENT";
                eligible.Add(new MokraSpawnRegistry.Entry{id=guid,label=prefab.name,category=category,path=path,triangles=triangles,testingOnly=lower.Contains("/mokra/environment/testing/"),prefab=prefab});
            }
            registry.entries=eligible.OrderByDescending(e=>e.path.StartsWith("Assets/Mokra/",StringComparison.Ordinal)).ThenBy(e=>e.category).ThenBy(e=>e.label).Take(Mathf.Clamp(registry.maximumEntries,32,512)).ToArray();EditorUtility.SetDirty(registry);
            File.WriteAllText("CloudScript/PrefabRegistry.json",Newtonsoft.Json.JsonConvert.SerializeObject(registry.entries.Select(e=>new{e.id,e.label,e.category,e.path,e.triangles,e.testingOnly}),Newtonsoft.Json.Formatting.Indented));
            File.WriteAllText("Logs/MokraPrefabIndex.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{eligible=eligible.Count,registered=registry.entries.Length,registry.maximumEntries,rejected},Newtonsoft.Json.Formatting.Indented));
        }
        static void Platform(){
            const string directory="Assets/Mokra/Environment/Testing";if(!AssetDatabase.IsValidFolder(directory))AssetDatabase.CreateFolder("Assets/Mokra/Environment","Testing");
            string path=directory+"/Mokra Testing Platform.prefab";if(AssetDatabase.LoadAssetAtPath<GameObject>(path))return;
            var material=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Testing platform steel",enableInstancing=true};material.SetColor("_BaseColor",new Color(.27f,.3f,.31f));AssetDatabase.CreateAsset(material,directory+"/Testing platform steel.mat");
            var root=GameObject.CreatePrimitive(PrimitiveType.Cube);root.name="Mokra Testing Platform";root.transform.localScale=new Vector3(.9f,.1f,.9f);root.GetComponent<MeshRenderer>().sharedMaterial=material;PrefabUtility.SaveAsPrefabAsset(root,path);UnityEngine.Object.DestroyImmediate(root);
        }
        #endregion
    }
}
