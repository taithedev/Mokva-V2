using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Prism.Locomotion.AYLYN;

namespace Mokra {
 [InitializeOnLoad]
 public static class MokraSceneLocomotionApply {
  static MokraSceneLocomotionApply(){EditorApplication.delayCall+=()=>{if(!File.Exists("Temp/MokraSceneApply.request")||EditorApplication.isPlayingOrWillChangePlaymode)return;File.Delete("Temp/MokraSceneApply.request");try{Apply();}catch(Exception e){File.WriteAllText("Logs/MokraSceneApply.txt",e.ToString());Debug.LogException(e);}};}
  [MenuItem("Mokra/Locomotion/Apply Existing Rig To Gameplay Scenes")]
  public static void Apply(){
            if(UnityEngine.Object.FindObjectOfType<GorillaLocomotion.Player>()){MokraGorillaMigration.Apply();return;}
   if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
   var report=new StringBuilder();var setup=EditorSceneManager.GetSceneManagerSetup();
   string backup="Logs/SceneLocomotionBackup-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");Directory.CreateDirectory(backup);
   var scenes=AssetDatabase.FindAssets("t:Scene",new[]{"Assets/Mokra","Assets/bluh"}).Select(AssetDatabase.GUIDToAssetPath).ToArray();
   string[] prefabs={"Assets/Mokra/Prefabs/Mokra Main Local Rig.prefab","Assets/Mokra/Prefabs/Mokra Local Player.prefab"};
   foreach(string p in scenes.Concat(prefabs)){string to=Path.Combine(backup,p);Directory.CreateDirectory(Path.GetDirectoryName(to));File.Copy(p,to,true);}
   EditorSceneManager.SaveOpenScenes();
   var template=AssetDatabase.LoadAssetAtPath<GameObject>(prefabs[1]);if(!template)throw new InvalidOperationException("Existing repaired player prefab missing.");
   try{
    foreach(string p in prefabs){var root=PrefabUtility.LoadPrefabContents(p);try{foreach(var a in root.GetComponentsInChildren<AYLYN>(true))Wire(a,template,report);PrefabUtility.SaveAsPrefabAsset(root,p);}finally{PrefabUtility.UnloadPrefabContents(root);}}
    foreach(string p in scenes){
     var scene=EditorSceneManager.OpenScene(p,OpenSceneMode.Single);var roots=scene.GetRootGameObjects();
     var active=roots.SelectMany(r=>r.GetComponentsInChildren<AYLYN>(true)).Where(a=>a.isActiveAndEnabled).ToArray();
     if(active.Length==0){
      var existingCamera=roots.SelectMany(r=>r.GetComponentsInChildren<Camera>(false)).FirstOrDefault();
      var instance=(GameObject)PrefabUtility.InstantiatePrefab(template,scene);
      var a=instance.GetComponentInChildren<AYLYN>(true);
      if(existingCamera){var head=a.headCollider.transform;instance.transform.position+=existingCamera.transform.position-head.position;}
      foreach(var camera in roots.SelectMany(r=>r.GetComponentsInChildren<Camera>(true)))camera.enabled=false;
      foreach(var listener in roots.SelectMany(r=>r.GetComponentsInChildren<AudioListener>(true)))listener.enabled=false;
      active=new[]{a};report.AppendLine(p+": added existing configured local player prefab.");
     }
     if(active.Length!=1)throw new InvalidOperationException(p+": multiple active Aylyn rigs; no automatic deletion performed.");
     Wire(active[0],template,report);
     foreach(var rooms in scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<MokraRooms>(false))){if(rooms.player!=active[0].GetComponent<MokraPlayer>()){rooms.player=active[0].GetComponent<MokraPlayer>();EditorUtility.SetDirty(rooms);}}
     EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
     report.AppendLine(p+": tracking, hand audio/haptics references and Photon player validated; serialized tuning retained.");
    }
    AssetDatabase.SaveAssets();
   }finally{EditorSceneManager.RestoreSceneManagerSetup(setup);}
   report.AppendLine("Backups: "+backup);report.AppendLine("No APK generated. No physical headset or live Photon test performed.");File.WriteAllText("Logs/MokraSceneApply.txt",report.ToString());Debug.Log("Mokra gameplay scene locomotion references applied. See Logs/MokraSceneApply.txt");
  }
  static void Wire(AYLYN a,GameObject template,StringBuilder report){
   if(!a.headCollider||!a.bodyCollider||!a.leftHandTransform||!a.rightHandTransform||!a.leftHandFollower||!a.rightHandFollower)throw new InvalidOperationException("Missing Aylyn references on "+a.name);
   string tuning=EditorJsonUtility.ToJson(a);
   var tracker=a.GetComponent<MokraXRTracking>()??a.gameObject.AddComponent<MokraXRTracking>();
   tracker.locomotion=a;tracker.head=a.headCollider.transform;tracker.leftController=a.leftHandTransform;tracker.rightController=a.rightHandTransform;
   if(!tracker.trackingSpace){var space=a.transform.Find("Mokra Tracking Space");if(!space){space=new GameObject("Mokra Tracking Space").transform;space.SetParent(a.transform,false);}tracker.trackingSpace=space;}
   foreach(var raw in new[]{tracker.head,tracker.leftController,tracker.rightController}){
    if(raw.parent!=tracker.trackingSpace)raw.SetParent(tracker.trackingSpace,true);
    GameObjectUtility.RemoveMonoBehavioursWithMissingScript(raw.gameObject);
    foreach(var b in raw.GetComponents<Behaviour>())if(b.GetType().FullName.Contains("TrackedPoseDriver"))b.enabled=false;
   }
   var player=a.GetComponent<MokraPlayer>();if(!player)throw new InvalidOperationException("Mokra gameplay proxy missing on "+a.name);
   player.externalTracking=true;player.head=tracker.head;player.leftHand=tracker.leftController;player.rightHand=tracker.rightController;
   var feedback=a.GetComponent<MokraHitFeedback>();if(!feedback)feedback=a.gameObject.AddComponent<MokraHitFeedback>();
   var defaults=template.GetComponentInChildren<MokraHitFeedback>(true);var so=new SerializedObject(feedback);var source=new SerializedObject(defaults);
   foreach(string name in new[]{"concrete","metal","wood","rock","dirt","other"}){var bank=so.FindProperty(name);if(bank.arraySize==0)so.CopyFromSerializedProperty(source.FindProperty(name));}so.ApplyModifiedPropertiesWithoutUndo();
   if(tuning!=EditorJsonUtility.ToJson(a))throw new InvalidOperationException("Locomotion tuning changed unexpectedly on "+a.name);
   if((a.locomotionEnabledLayers.value&(1<<a.bodyCollider.gameObject.layer))!=0)throw new InvalidOperationException("Body layer included in locomotion mask: "+a.name);
   foreach(var item in new Component[]{tracker,player,feedback}){EditorUtility.SetDirty(item);if(PrefabUtility.IsPartOfPrefabInstance(item))PrefabUtility.RecordPrefabInstancePropertyModifications(item);}
  }
 }
}
