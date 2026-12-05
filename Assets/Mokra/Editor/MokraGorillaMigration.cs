using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;
using Gorilla=GorillaLocomotion.Player;
using Aylyn=Prism.Locomotion.AYLYN.AYLYN;
namespace Mokra {
 [InitializeOnLoad]public static class MokraGorillaMigration {
  const string Source="Assets/Resources/GorillaPrefabs/Gorilla Rig.prefab";
  static MokraGorillaMigration(){EditorApplication.delayCall+=()=>{const string marker="Temp/MokraGorillaMigration.request";if(!File.Exists(marker)||EditorApplication.isPlayingOrWillChangePlaymode)return;string action=File.ReadAllText(marker).Trim();File.Delete(marker);try{if(action=="verify")Verify();else Apply();}catch(Exception e){Directory.CreateDirectory("Logs");File.WriteAllText("Logs/MokraGorillaMigration.failure.txt",e.ToString());Debug.LogException(e);}};}
  [MenuItem("Mokra/Locomotion/Migrate Existing Player to Gorilla Rig")]
  public static void Apply(){
   if(EditorApplication.isPlaying||Lightmapping.isRunning)throw new InvalidOperationException("Stop Play Mode / bake first.");
   string backup="Logs/GorillaMigration-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");Directory.CreateDirectory(backup);
   var setup=EditorSceneManager.GetSceneManagerSetup();
   // Preserve unsaved scene edits before importing or migrating anything in that scene.
   foreach(var entry in setup){if(string.IsNullOrEmpty(entry.path))continue;var scene=SceneManager.GetSceneByPath(entry.path);if(scene.IsValid()&&scene.isLoaded)EditorSceneManager.SaveScene(scene,Path.Combine(backup,Path.GetFileName(entry.path)),true);}
   EditorSceneManager.SaveOpenScenes();
   var paths=AssetDatabase.FindAssets("t:Scene",new[]{"Assets/Mokra","Assets/bluh"}).Select(AssetDatabase.GUIDToAssetPath).Concat(setup.Select(s=>s.path)).Where(p=>!string.IsNullOrEmpty(p)).Distinct().ToArray();
   string[] prefabs={"Assets/Mokra/Prefabs/Mokra Main Local Rig.prefab","Assets/Mokra/Prefabs/Mokra Local Player.prefab"};
   foreach(string p in paths.Concat(prefabs).Concat(new[]{Source})){if(!File.Exists(p))continue;string dest=Path.Combine(backup,p);Directory.CreateDirectory(Path.GetDirectoryName(dest));File.Copy(p,dest,true);}
   var report=new StringBuilder();
   // Repair only the imported Gorilla asset's obsolete tracking components.
   var source=PrefabUtility.LoadPrefabContents(Source);
   try{foreach(var t in source.GetComponentsInChildren<Transform>(true))GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);if(!source.GetComponentInChildren<Gorilla>(true))throw new InvalidOperationException("Imported Gorilla locomotion script is still unresolved.");PrefabUtility.SaveAsPrefabAsset(source,Source);}finally{PrefabUtility.UnloadPrefabContents(source);}
   try{
    foreach(string path in prefabs){if(!AssetDatabase.LoadAssetAtPath<GameObject>(path))continue;var root=PrefabUtility.LoadPrefabContents(path);try{Migrate(new[]{root},root.transform,report);RepairConsumers(new[]{root});PrefabUtility.SaveAsPrefabAsset(root,path);Validate(new[]{root},path,report);}finally{PrefabUtility.UnloadPrefabContents(root);}}
    foreach(string path in paths){var scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Single);var roots=scene.GetRootGameObjects();Migrate(roots,null,report);RepairConsumers(scene.GetRootGameObjects());EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);Validate(scene.GetRootGameObjects(),path,report);}
    AssetDatabase.SaveAssets();
   }finally{EditorSceneManager.RestoreSceneManagerSetup(setup);}
   report.AppendLine("Backups: "+backup);report.AppendLine("No APK built. Physical headset/PCVR, haptics and two-client Photon testing remain required.");File.WriteAllText("Logs/MokraGorillaMigration.txt",report.ToString());Verify();Debug.Log("Gorilla rig migration saved and validated. See Logs/MokraGorillaMigration.txt");
  }
  static void Migrate(GameObject[] roots,Transform prefabParent,StringBuilder report){
   foreach(var root in roots){var instance=PrefabUtility.GetOutermostPrefabInstanceRoot(root);if(instance==root)PrefabUtility.UnpackPrefabInstance(instance,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);}
   var old=roots.SelectMany(r=>r.GetComponentsInChildren<Aylyn>(true)).Where(a=>a.GetComponent<MokraTrackedAvatarBinding>()).OrderByDescending(a=>a.gameObject.activeInHierarchy).FirstOrDefault();
   var current=roots.SelectMany(r=>r.GetComponentsInChildren<Gorilla>(true)).Where(g=>g.gameObject.name=="GorillaPlayer").ToArray();
   if(current.Length==1&&current[0].GetComponent<MokraXRTracking>()&&current[0].GetComponent<MokraXRTracking>().gorilla==current[0]&&current[0].GetComponent<MokraTrackedAvatarBinding>()&&(!old||!old.gameObject.activeInHierarchy)){report.AppendLine("Already migrated: "+current[0].name);return;}
   if(!old){if(current.Length==1&&current[0].GetComponent<MokraPlayer>()){report.AppendLine("Already migrated: "+current[0].name);return;}throw new InvalidOperationException("No active old Mokra rig available to migrate.");}
   if(current.Length>1)throw new InvalidOperationException("Multiple imported Gorilla rigs found; migration stopped.");
   var prior=old.GetComponent<MokraPlayer>();var priorBinding=old.GetComponent<MokraTrackedAvatarBinding>();if(!prior||!priorBinding)throw new InvalidOperationException("Old rig's Mokra player / avatar binding missing.");
   Gorilla g;
   if(current.Length==1)g=current[0];else{var instance=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Source),prefabParent?prefabParent.gameObject.scene:old.gameObject.scene);if(prefabParent)instance.transform.SetParent(prefabParent,false);g=instance.GetComponentInChildren<Gorilla>(true);}
   var instanceRoot=g?PrefabUtility.GetOutermostPrefabInstanceRoot(g.gameObject):null;
   if(instanceRoot)PrefabUtility.UnpackPrefabInstance(instanceRoot,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
   if(!g||!g.headCollider||!g.bodyCollider||!g.leftHandTransform||!g.rightHandTransform||!g.leftHandFollower||!g.rightHandFollower)throw new InvalidOperationException("Incomplete Gorilla rig references.");
   var rigRoot=g.transform.parent?g.transform.parent:g.transform;
   rigRoot.gameObject.SetActive(true);g.gameObject.SetActive(true);
   rigRoot.position+=old.transform.position-g.transform.position;rigRoot.rotation=old.transform.rotation;
   g.enabled=true;g.externallyTracked=true;g.trackingReady=g.headTrackingReady=false;
   var space=g.transform.Find("Mokra Tracking Space");if(!space){space=new GameObject("Mokra Tracking Space").transform;space.SetParent(g.transform,false);}
   if(g.bodyCollider.transform!=g.transform)g.bodyCollider.transform.SetParent(g.transform,true);
   foreach(var raw in new[]{g.headCollider.transform,g.leftHandTransform,g.rightHandTransform}){GameObjectUtility.RemoveMonoBehavioursWithMissingScript(raw.gameObject);foreach(var b in raw.GetComponents<Behaviour>())if(b.GetType().FullName.Contains("TrackedPoseDriver"))b.enabled=false;raw.SetParent(space,true);}
   g.headCollider.transform.localPosition=old.headCollider.transform.localPosition;g.headCollider.transform.localRotation=old.headCollider.transform.localRotation;
   g.leftHandTransform.localPosition=old.leftHandTransform.localPosition;g.leftHandTransform.localRotation=old.leftHandTransform.localRotation;
   g.rightHandTransform.localPosition=old.rightHandTransform.localPosition;g.rightHandTransform.localRotation=old.rightHandTransform.localRotation;
   g.leftHandFollower.SetParent(g.transform,true);g.rightHandFollower.SetParent(g.transform,true);
   foreach(var b in rigRoot.GetComponentsInChildren<MonoBehaviour>(true).Where(b=>b&&b.GetType().FullName.Contains("XROrigin")))b.enabled=false;
   int layer=LayerMask.NameToLayer("Mokra Player");if(layer<0)throw new InvalidOperationException("Mokra Player physics layer missing.");
   g.gameObject.layer=layer;foreach(var c in rigRoot.GetComponentsInChildren<Collider>(true)){c.gameObject.layer=layer;if(c!=g.bodyCollider)c.isTrigger=true;}g.bodyCollider.enabled=true;
   g.locomotionEnabledLayers=g.locomotionEnabledLayers.value&~(1<<layer)&~(1<<2)&~(1<<5)&~(1<<30);
   if(g.locomotionEnabledLayers.value==0)g.locomotionEnabledLayers=old.locomotionEnabledLayers;
   var rb=g.GetComponent<Rigidbody>();rb.isKinematic=false;rb.useGravity=true;rb.constraints=RigidbodyConstraints.FreezeRotation;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;rb.interpolation=RigidbodyInterpolation.Interpolate;rb.solverIterations=8;rb.solverVelocityIterations=3;
   var map=new Dictionary<Object,Object>{{prior,g.gameObject.GetComponent<MokraPlayer>()??g.gameObject.AddComponent<MokraPlayer>()},{old.gameObject,g.gameObject},{old.transform,g.transform},{old.headCollider.transform,g.headCollider.transform},{old.headCollider,g.headCollider},{old.bodyCollider,g.bodyCollider},{old.leftHandTransform,g.leftHandTransform},{old.rightHandTransform,g.rightHandTransform},{old.leftHandFollower,g.leftHandFollower},{old.rightHandFollower,g.rightHandFollower}};
   foreach(Type type in new[]{typeof(MokraXRTracking),typeof(MokraTrackedAvatarBinding),typeof(MokraHitFeedback),typeof(MokraComfort),typeof(MokraOSMenu),typeof(MokraStaffTesting)}){
    var src=old.GetComponent(type);if(!src)continue;var dst=g.GetComponent(type)??g.gameObject.AddComponent(type);EditorUtility.CopySerialized(src,dst);map[src]=dst;
   }
   var player=(MokraPlayer)map[prior];EditorUtility.CopySerialized(prior,player);player.enabled=true;player.externalTracking=true;player.head=g.headCollider.transform;player.leftHand=g.leftHandTransform;player.rightHand=g.rightHandTransform;player.handSurfaces=g.locomotionEnabledLayers;player.handRadius=g.minimumRaycastDistance;
   foreach(var capsule in g.GetComponents<CapsuleCollider>())if(capsule!=g.bodyCollider)capsule.enabled=false;
   var tracking=g.GetComponent<MokraXRTracking>();tracking.enabled=true;tracking.locomotion=null;tracking.gorilla=g;tracking.trackingSpace=space;tracking.head=player.head;tracking.leftController=player.leftHand;tracking.rightController=player.rightHand;
   var binding=g.GetComponent<MokraTrackedAvatarBinding>();binding.enabled=true;binding.locomotion=null;binding.gorilla=g;binding.proxy=player;
   foreach(var target in new[]{binding.leftTarget,binding.rightTarget})if(target)target.SetParent(g.transform,true);
   if(binding.avatar){binding.avatar.transform.SetParent(g.transform,true);binding.avatar.head=player.head;binding.avatar.leftHand=binding.leftTarget;binding.avatar.rightHand=binding.rightTarget;binding.avatar.useLocalFingerInput=true;foreach(var c in binding.avatar.GetComponentsInChildren<Collider>(true))c.gameObject.layer=layer;}
   var testing=g.GetComponent<MokraStaffTesting>();if(testing){testing.locomotion=null;testing.gorilla=g;testing.player=player;}
   var desktop=g.GetComponent<MokraDesktopView>()??g.gameObject.AddComponent<MokraDesktopView>();desktop.enabled=true;
   var oldCamera=old.headCollider.GetComponent<Camera>();var camera=g.headCollider.GetComponent<Camera>();if(oldCamera&&camera)map[oldCamera]=camera;
   foreach(var canvas in roots.SelectMany(r=>r.GetComponentsInChildren<Canvas>(true)))if(canvas.worldCamera==oldCamera)canvas.worldCamera=camera;
   var oldRb=old.GetComponent<Rigidbody>();if(oldRb)map[oldRb]=rb;
   // Remap serialized links in services, menus, avatar/fingers, gameplay and boards.
   var all=roots.Concat(new[]{rigRoot.gameObject}).Distinct().SelectMany(r=>r.GetComponentsInChildren<Component>(true)).Where(c=>c&&(c is MonoBehaviour||c is Canvas)).Distinct().ToArray();
   foreach(var component in all){if(component.transform.IsChildOf(old.transform))continue;var serialized=new SerializedObject(component);var property=serialized.GetIterator();bool changed=false;while(property.Next(true)){if(property.propertyPath.StartsWith("m_")||property.propertyType!=SerializedPropertyType.ObjectReference||!property.objectReferenceValue)continue;if(map.TryGetValue(property.objectReferenceValue,out var replacement)){property.objectReferenceValue=replacement;changed=true;}}if(changed){serialized.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(component);}}
   foreach(var renderer in rigRoot.GetComponentsInChildren<Renderer>(true))if(!binding.avatar||!renderer.transform.IsChildOf(binding.avatar.transform))renderer.enabled=false;
   if(camera){camera.enabled=true;camera.tag="MainCamera";camera.nearClipPlane=oldCamera?oldCamera.nearClipPlane:.1f;}
   var listener=camera?camera.GetComponent<AudioListener>():null;if(camera&&!listener)listener=camera.gameObject.AddComponent<AudioListener>();if(listener)listener.enabled=true;
   foreach(var c in old.GetComponentsInChildren<Collider>(true))c.enabled=false;foreach(var c in old.GetComponentsInChildren<Camera>(true))c.enabled=false;foreach(var c in old.GetComponentsInChildren<AudioListener>(true))c.enabled=false;
   old.enabled=false;prior.enabled=false;priorBinding.enabled=false;if(oldRb){oldRb.isKinematic=true;oldRb.useGravity=false;}old.gameObject.SetActive(false);
   foreach(var component in g.GetComponents<Component>().Where(c=>c)){EditorUtility.SetDirty(component);if(PrefabUtility.IsPartOfPrefabInstance(component))PrefabUtility.RecordPrefabInstancePropertyModifications(component);}
   report.AppendLine("Migrated "+old.name+" -> "+g.name+". Existing Gorilla movement settings and Mokra appearance/audio/menu settings retained; old body archived inactive.");
  }
  static void RepairConsumers(GameObject[] roots){
   var g=roots.SelectMany(r=>r.GetComponentsInChildren<Gorilla>(true)).Single(s=>s.isActiveAndEnabled);var player=g.GetComponent<MokraPlayer>();var camera=player.head.GetComponent<Camera>();
   foreach(var c in roots.SelectMany(r=>r.GetComponentsInChildren<MonoBehaviour>(true)).Where(c=>c)){
    var owner=c.GetComponentInParent<MokraPlayer>();if(owner&&owner!=player)continue;
    var so=new SerializedObject(c);var prop=so.GetIterator();bool changed=false;
    while(prop.Next(true)){if(prop.propertyPath.StartsWith("m_")||prop.propertyType!=SerializedPropertyType.ObjectReference)continue;
     if(prop.objectReferenceValue is MokraPlayer old&&old!=player){prop.objectReferenceValue=player;changed=true;}
    }
    if(changed){so.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(c);}
   }
   foreach(var screen in roots.SelectMany(r=>r.GetComponentsInChildren<MokraWardrobe>(false))){screen.player=player;screen.viewCamera=camera;if(screen.canvas)screen.canvas.worldCamera=camera;EditorUtility.SetDirty(screen);}
   foreach(var board in roots.SelectMany(r=>r.GetComponentsInChildren<MokraWallBoard>(false))){board.player=player;board.view=camera;var canvas=board.GetComponent<Canvas>();if(canvas)canvas.worldCamera=camera;EditorUtility.SetDirty(board);}
  }
  static void Validate(GameObject[] roots,string label,StringBuilder report){
   var gorillas=roots.SelectMany(r=>r.GetComponentsInChildren<Gorilla>(true)).Where(g=>g.enabled&&g.gameObject.activeInHierarchy).Distinct().ToArray();
   if(gorillas.Length!=1)throw new InvalidOperationException(label+": expected exactly one active Gorilla solver.");
   if(roots.SelectMany(r=>r.GetComponentsInChildren<Aylyn>(true)).Any(a=>a.isActiveAndEnabled))throw new InvalidOperationException(label+": Aylyn is still active.");
   var g=gorillas[0];var p=g.GetComponent<MokraPlayer>();var tracker=g.GetComponent<MokraXRTracking>();var binding=g.GetComponent<MokraTrackedAvatarBinding>();
   if(!p||!tracker||!binding||!binding.avatar||tracker.gorilla!=g||binding.gorilla!=g||binding.proxy!=p||p.head!=g.headCollider.transform||p.leftHand!=g.leftHandTransform||p.rightHand!=g.rightHandTransform)throw new InvalidOperationException(label+": broken local tracking/avatar references.");
   if(!g.GetComponent<MokraHitFeedback>()||!g.GetComponent<MokraComfort>())throw new InvalidOperationException(label+": hand feedback or comfort missing.");
   foreach(var t in g.transform.parent.GetComponentsInChildren<Transform>(true))if(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)>0)throw new InvalidOperationException(label+": missing script on "+t.name);
   foreach(var room in roots.SelectMany(r=>r.GetComponentsInChildren<MokraRooms>(false)))if(room.player!=p)throw new InvalidOperationException(label+": Photon points to the old rig.");
   foreach(var screen in roots.SelectMany(r=>r.GetComponentsInChildren<MokraWardrobe>(false)))if(screen.player&&screen.player!=p)throw new InvalidOperationException(label+": terminal points to the old rig.");
   if((g.locomotionEnabledLayers.value&(1<<g.bodyCollider.gameObject.layer))!=0)throw new InvalidOperationException(label+": self collision layer included.");
   report.AppendLine("PASS "+label+": single Gorilla, no active Aylyn, tracking/IK/audio/comfort/Photon/OS links, no missing rig scripts and self layer excluded.");
  }
  [MenuItem("Mokra/Locomotion/Verify Gorilla Migration")]
  public static void Verify(){var report=new StringBuilder();Validate(SceneManager.GetActiveScene().GetRootGameObjects(),"Current scene",report);File.WriteAllText("Logs/MokraGorillaChecks.txt",report.ToString());Debug.Log(report.ToString());}
 }
}
