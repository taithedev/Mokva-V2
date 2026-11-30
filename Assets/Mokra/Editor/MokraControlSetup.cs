using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace Mokra {
    public static class MokraControlSetup {
        #region Installation
        [MenuItem("Mokra/Player/Install Control Upgrade")]
        public static void Install(){
            if(EditorApplication.isPlaying)return;
            AssetDatabase.ImportAsset("Assets/Mokra/Mokra OS/Audio/Notice.wav",ImportAssetOptions.ForceUpdate);
            const string path="Assets/Mokra/Resources/MokraSpawnRegistry.asset";
            var registry=AssetDatabase.LoadAssetAtPath<MokraSpawnRegistry>(path);if(!registry){registry=ScriptableObject.CreateInstance<MokraSpawnRegistry>();AssetDatabase.CreateAsset(registry,path);}
            registry.entries=AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/Mokra/Environment/Props/Prefabs"}).Select(g=>new{guid=g,prefab=AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g))}).Where(p=>p.prefab&&!p.prefab.GetComponentInChildren<MonoBehaviour>(true)&&!p.prefab.GetComponentInChildren<Camera>(true)&&!p.prefab.GetComponentInChildren<Rigidbody>(true)&&p.prefab.GetComponent<MeshFilter>()).Select(p=>new MokraSpawnRegistry.Entry{id=p.guid,label=p.prefab.name,category=p.prefab.name.Contains("Pipe")||p.prefab.name.Contains("Valve")||p.prefab.name.Contains("Duct")?"Utilities":p.prefab.name.Contains("Crate")||p.prefab.name.Contains("Pallet")||p.prefab.name.Contains("Shelf")?"Storage":"Equipment",prefab=p.prefab}).OrderBy(e=>e.category).ThenBy(e=>e.label).ToArray();EditorUtility.SetDirty(registry);
            File.WriteAllText("CloudScript/PrefabRegistry.json",Newtonsoft.Json.JsonConvert.SerializeObject(registry.entries.Select(e=>new{e.id,e.label,e.category}),Newtonsoft.Json.Formatting.Indented));
            var services=Object.FindObjectOfType<MokraServices>();services.registry=registry;var notices=services.GetComponent<MokraNotices>()??services.gameObject.AddComponent<MokraNotices>();notices.services=services;notices.notification=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Mokra/Mokra OS/Audio/Notice.wav");EditorUtility.SetDirty(services);EditorUtility.SetDirty(notices);
            MokraIndustrialTerminal.Install();AssetDatabase.SaveAssets();File.WriteAllText("Logs/MokraControlSetup.txt",registry.entries.Length+" approved spawn prefabs; FC keyboard and physical terminal saved. Advanced tools require Legacy revision 6 and the authenticated control service.");
        }
        #endregion
    }
}
