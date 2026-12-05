using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace Mokra {
    [InitializeOnLoad]public static class MokraInteractionsSetup {
        static MokraInteractionsSetup(){EditorApplication.delayCall+=()=>{if(!File.Exists("Temp/MokraInteractions.request")||EditorApplication.isPlayingOrWillChangePlaymode)return;File.Delete("Temp/MokraInteractions.request");try{Apply();}catch(Exception e){File.WriteAllText("Logs/MokraInteractionsSetup.txt",e.ToString());Debug.LogException(e);}};}
        static void Wire(GameObject root){foreach(var avatar in root.GetComponentsInChildren<MokraAvatar>(true)){if(!avatar.GetComponent<MokraAvatarRagdoll>())avatar.gameObject.AddComponent<MokraAvatarRagdoll>();EditorUtility.SetDirty(avatar);}}
        [MenuItem("Mokra/Player/Apply VR Interaction Setup")]
        public static void Apply(){
            var setup=EditorSceneManager.GetSceneManagerSetup();EditorSceneManager.SaveOpenScenes();
            var scenes=AssetDatabase.FindAssets("t:Scene",new[]{"Assets/Mokra","Assets/bluh"}).Select(AssetDatabase.GUIDToAssetPath).ToArray();
            string[] prefabs={"Assets/Mokra/Prefabs/Mokra Main Local Rig.prefab","Assets/Mokra/Prefabs/Mokra Local Player.prefab","Assets/Mokra/Prefabs/Mokra Network Avatar.prefab"};
            string backup="Logs/VRInteractionsBackup-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");
            foreach(string path in scenes.Concat(prefabs)){string to=Path.Combine(backup,path);Directory.CreateDirectory(Path.GetDirectoryName(to));File.Copy(path,to,true);}
            var report=new StringBuilder();
            try{
                foreach(var path in prefabs){var root=PrefabUtility.LoadPrefabContents(path);try{Wire(root);PrefabUtility.SaveAsPrefabAsset(root,path);report.AppendLine("Configured avatar secondary motion / ragdoll: "+path);}finally{PrefabUtility.UnloadPrefabContents(root);}}
                foreach(var path in scenes){var scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Single);foreach(var root in scene.GetRootGameObjects())Wire(root);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);report.AppendLine("Configured scene: "+path);}
                AssetDatabase.SaveAssets();
            }finally{EditorSceneManager.RestoreSceneManagerSetup(setup);}
            report.AppendLine("Backup: "+backup);report.AppendLine("No APK generated. Live friendship, name persistence and VR/Photon tests still required.");File.WriteAllText("Logs/MokraInteractionsSetup.txt",report.ToString());
        }
    }
}
