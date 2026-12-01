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
            MokraPrefabIndex.Build(registry);
            var services=Object.FindObjectOfType<MokraServices>();services.registry=registry;var notices=services.GetComponent<MokraNotices>()??services.gameObject.AddComponent<MokraNotices>();notices.services=services;notices.notification=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Mokra/Mokra OS/Audio/Notice.wav");EditorUtility.SetDirty(services);EditorUtility.SetDirty(notices);
            var binding=Object.FindObjectOfType<MokraTrackedAvatarBinding>();var testing=binding.GetComponent<MokraStaffTesting>()??binding.gameObject.AddComponent<MokraStaffTesting>();testing.services=services;testing.locomotion=binding.locomotion;testing.player=binding.proxy;EditorUtility.SetDirty(testing);
            MokraIndustrialTerminal.Install();AssetDatabase.SaveAssets();File.WriteAllText("Logs/MokraControlSetup.txt",registry.entries.Length+" approved spawn prefabs; FC keyboard and physical terminal saved. Advanced tools require Legacy revision 7 and the authenticated control service.");
        }
        #endregion
    }
}
