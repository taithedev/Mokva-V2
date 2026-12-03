using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace Mokra {
 [InitializeOnLoad] public static class MokraVRSceneUpgrade {
  static MokraVRSceneUpgrade(){EditorApplication.update+=Tick;}
  static void Tick(){
   const string path="Temp/MokraVRUpgrade.request";
   if(!File.Exists(path)||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlaying)return;
   File.Delete(path);
   try{
    var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
    var services=UnityEngine.Object.FindObjectOfType<MokraServices>();
    var rooms=services?services.rooms:UnityEngine.Object.FindObjectOfType<MokraRooms>();
    if(!rooms||!rooms.player)throw new InvalidOperationException("The current scene has no wired player.");
    var player=rooms.player;
    if(!player.GetComponent<MokraHitFeedback>())Undo.AddComponent<MokraHitFeedback>(player.gameObject);
    if(!player.GetComponent<MokraPlayerGrab>())Undo.AddComponent<MokraPlayerGrab>(player.gameObject);
    if(!player.GetComponent<MokraCloudBackup>())Undo.AddComponent<MokraCloudBackup>(player.gameObject);
    var data=MokraData.Current;data.playFabTitleId="183FAE";data.photonRealtimeId="a6463ef1-d690-4f23-bc8d-c5fa7880481b";data.photonVoiceId="737d4939-a12e-40e1-ae69-52906518f861";data.photonAuthentication=MokraPhotonAuthentication.PlayFabCustom;
    EditorUtility.SetDirty(data);EditorUtility.SetDirty(player);PrefabUtility.RecordPrefabInstancePropertyModifications(player);
    EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
    File.WriteAllText("Logs/MokraVRSceneUpgrade.json",JsonConvert.SerializeObject(new{scene=scene.path,player=player.name,title=data.playFabTitleId,pun=data.photonRealtimeId,voice=data.photonVoiceId,feedback=(bool)player.GetComponent<MokraHitFeedback>(),grabbing=(bool)player.GetComponent<MokraPlayerGrab>(),backup=(bool)player.GetComponent<MokraCloudBackup>(),missing=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject))},Formatting.Indented));
   }catch(Exception e){File.WriteAllText("Logs/MokraVRSceneUpgrade-error.txt",e.ToString());Debug.LogException(e);}
  }
 }
}

