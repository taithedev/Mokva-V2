using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Mokra {
    public static class MokraCurrentScenePlayer {
        #region Installation
        [MenuItem("Mokra/Player/Repair Current Scene Player")]
        public static void Install(){
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode before repairing scene references.");
            if(UnityEngine.Object.FindObjectOfType<MokraTrackedAvatarBinding>()){MokraCompleteSetup.Install();return;}
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var all=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToArray();
            var aylyn=all.Select(t=>t.GetComponent<Prism.Locomotion.AYLYN.AYLYN>()).FirstOrDefault(c=>c&&c.gameObject.activeInHierarchy);
            if(!aylyn||!aylyn.headCollider||!aylyn.leftHandTransform||!aylyn.rightHandTransform)throw new InvalidOperationException("Aylyn tracking references are missing.");
            var player=aylyn.GetComponent<MokraPlayer>()??aylyn.gameObject.AddComponent<MokraPlayer>();
            player.enabled=false;player.externalTracking=true;player.head=aylyn.headCollider.transform;player.leftHand=aylyn.leftHandTransform;player.rightHand=aylyn.rightHandTransform;
            var extra=player.GetComponent<CapsuleCollider>();if(extra!=aylyn.bodyCollider)extra.enabled=false;
            aylyn.velocityHistorySize=Mathf.Clamp(aylyn.velocityHistorySize,4,32);
            var rb=aylyn.GetComponent<Rigidbody>();rb.interpolation=RigidbodyInterpolation.Interpolate;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            var model=all.FirstOrDefault(t=>t.name.Contains("Playerblendshapes")&&t.parent==null);
            if(!model)throw new InvalidOperationException("The finished model is absent from the current scene.");
            var avatar=model.GetComponent<MokraAvatar>()??model.gameObject.AddComponent<MokraAvatar>();avatar.head=player.head;avatar.leftHand=player.leftHand;avatar.rightHand=player.rightHand;avatar.Bind();
            var face=model.GetComponent<MokraFacialAnimation>()??model.gameObject.AddComponent<MokraFacialAnimation>();face.meshes=model.GetComponentsInChildren<SkinnedMeshRenderer>(true);face.remote=false;
            var sourceRooms=all.Select(t=>t.GetComponent<MokraRooms>()).FirstOrDefault(c=>c);
            var systems=GameObject.Find("Mokra Live Services")??new GameObject("Mokra Live Services");
            T Clone<T>(T source) where T:Component{var result=systems.GetComponent<T>()??systems.AddComponent<T>();if(source&&source!=result)EditorUtility.CopySerialized(source,result);return result;}
            var account=Clone(sourceRooms&&sourceRooms.loadout?sourceRooms.loadout.account:all.Select(t=>t.GetComponent<MokraPlayFab>()).FirstOrDefault(c=>c));
            var loadout=Clone(sourceRooms?sourceRooms.loadout:null);loadout.account=account;loadout.player=player;
            var rooms=Clone(sourceRooms);rooms.player=player;rooms.loadout=loadout;rooms.localFace=face;
            var services=Clone(sourceRooms?sourceRooms.services:null);services.account=account;services.rooms=rooms;rooms.services=services;loadout.services=services; if(sourceRooms&&sourceRooms!=rooms){sourceRooms.enabled=false;EditorUtility.SetDirty(sourceRooms);}
            var catalog=loadout.catalog?loadout.catalog:AssetDatabase.LoadAssetAtPath<MokraCosmeticCatalog>(MokraWorkshopAssets.CatalogPath);loadout.catalog=catalog;
            rooms.remoteRig=MokraWorkshopAssets.BuildRemote(catalog);
            var remoteRoot=PrefabUtility.LoadPrefabContents(MokraWorkshopAssets.RemotePath);
            var remote=remoteRoot.GetComponent<MokraRemoteRig>();var remoteFace=remote.avatar.AddComponent<MokraFacialAnimation>();remoteFace.meshes=remote.avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true);remoteFace.remote=true;
            foreach(var cam in remoteRoot.GetComponentsInChildren<Camera>(true))UnityEngine.Object.DestroyImmediate(cam);
            foreach(var listener in remoteRoot.GetComponentsInChildren<AudioListener>(true))UnityEngine.Object.DestroyImmediate(listener);
            PrefabUtility.SaveAsPrefabAsset(remoteRoot,MokraWorkshopAssets.RemotePath);PrefabUtility.UnloadPrefabContents(remoteRoot);
            var display=model.GetComponent<MokraCosmeticDisplay>();if(!display)display=MokraWorkshopAssets.CreateDisplay(model.gameObject,catalog);
            var binding=aylyn.GetComponent<MokraTrackedAvatarBinding>()??aylyn.gameObject.AddComponent<MokraTrackedAvatarBinding>();binding.locomotion=aylyn;binding.proxy=player;binding.avatar=avatar;binding.face=face;binding.loadout=loadout;binding.outfit=display;
            var template=all.Select(t=>t.GetComponent<MokraWardrobe>()).FirstOrDefault(c=>c);if(template){template.player=player;template.rooms=rooms;template.loadout=loadout;template.services=services;template.viewCamera=player.head.GetComponent<Camera>();EditorUtility.SetDirty(template);}
            var menu=aylyn.GetComponent<MokraOSMenu>()??aylyn.gameObject.AddComponent<MokraOSMenu>();menu.player=player;menu.template=template;menu.services=services;
#if PUN_2_OR_NEWER
            var voice=systems.GetComponent<MokraVoiceLink>()??systems.AddComponent<MokraVoiceLink>();voice.UsePunAuthValues=false;voice.enabled=false;
#endif
            var camera=player.head.GetComponent<Camera>();camera.enabled=true;camera.tag="MainCamera";camera.nearClipPlane=.18f;
            foreach(var cam in all.Select(t=>t.GetComponent<Camera>()).Where(c=>c&&c!=camera)) {cam.enabled=false;EditorUtility.SetDirty(cam);}
            foreach(var listener in all.Select(t=>t.GetComponent<AudioListener>()).Where(c=>c)) {listener.enabled=listener.gameObject==camera.gameObject;EditorUtility.SetDirty(listener);}
            foreach(var component in new Component[]{player,aylyn,avatar,face,loadout,rooms,services,account,binding,menu}){EditorUtility.SetDirty(component);if(PrefabUtility.IsPartOfPrefabInstance(component))PrefabUtility.RecordPrefabInstancePropertyModifications(component);}
            MokraWorkshopAssets.Ensure("Assets/Mokra/Prefabs");PrefabUtility.SaveAsPrefabAsset(aylyn.transform.root.gameObject,"Assets/Mokra/Prefabs/Mokra Main Local Rig.prefab");
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            Directory.CreateDirectory("Logs");File.WriteAllText("Logs/MokraCurrentSceneRepair.txt","Repaired "+scene.path+". Aylyn Input System adapter; tracked local model; Photon proxy and authenticated services; remote model and facial weights. Live two-client and headset testing remain required.");
        }
        #endregion
    }
}


