using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Mokra {
    public static class MokraCompleteSetup {
        #region Installation
        [MenuItem("Mokra/Player/Install Integrated Mokra OS")]
        public static void Install(){
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode before installation");
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();EditorSceneManager.SaveOpenScenes();
            if(File.Exists("Logs/MokraRepairFailure.txt"))File.Delete("Logs/MokraRepairFailure.txt");
            var binding=UnityEngine.Object.FindObjectOfType<MokraTrackedAvatarBinding>();if(!binding)throw new InvalidOperationException("Tracked model binding is missing");
            var player=binding.proxy;player.externalTracking=true;player.enabled=true;var rooms=UnityEngine.Object.FindObjectOfType<MokraRooms>();rooms.enabled=true;var services=rooms.services;var loadout=rooms.loadout;
            var config=MokraData.Current;string realtime=config.photonRealtimeId,voiceId=config.photonVoiceId;
            config.playFabTitleId="183FAE";config.currencyCode="CR";config.catalogVersion="DLC";config.motdKey="MOTD";config.gameVersion="2.0.0";config.photonAppVersion="MokraFacility-2";config.photonRegion="us";config.refreshSeconds=60;config.useCloudScript=true;
            if(config.photonAuthentication==MokraPhotonAuthentication.Unconfigured)config.photonAuthentication=MokraPhotonAuthentication.PermittedUnverified;
            var importer=AssetImporter.GetAtPath(MokraWorkshopAssets.PlayerModel) as ModelImporter;if(importer&&(importer.importCameras||importer.importLights||importer.importTangents!=ModelImporterTangents.CalculateMikk)){importer.importCameras=false;importer.importLights=false;importer.importTangents=ModelImporterTangents.CalculateMikk;importer.SaveAndReimport();}
            if(!binding.avatar){var restored=MokraWorkshopAssets.Avatar(binding.transform.root);restored.name="Mokra Local Visual";binding.avatar=restored.AddComponent<MokraAvatar>();}
            if(!binding.leftTarget)binding.leftTarget=MokraWorkshopAssets.Child(binding.transform,"Left IK Target",binding.locomotion.leftHandFollower.localPosition);
            if(!binding.rightTarget)binding.rightTarget=MokraWorkshopAssets.Child(binding.transform,"Right IK Target",binding.locomotion.rightHandFollower.localPosition);
            binding.avatar.head=player.head;binding.avatar.leftHand=binding.leftTarget;binding.avatar.rightHand=binding.rightTarget;binding.avatar.Bind();
            if(!binding.face)binding.face=binding.avatar.GetComponent<MokraFacialAnimation>()??binding.avatar.gameObject.AddComponent<MokraFacialAnimation>();
            binding.face.meshes=binding.avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true);binding.face.remote=false;rooms.localFace=binding.face;
            if(!binding.outfit)binding.outfit=binding.avatar.GetComponent<MokraCosmeticDisplay>()??MokraWorkshopAssets.CreateDisplay(binding.avatar.gameObject,loadout.catalog);
            binding.loadout=loadout;
            foreach(var renderer in binding.locomotion.GetComponentsInChildren<Renderer>(true))renderer.enabled=false;
            var tint=binding.avatar.GetComponent<MokraAvatarColor>()??binding.avatar.gameObject.AddComponent<MokraAvatarColor>();tint.Configure(binding.avatar.GetComponentsInChildren<Renderer>(true));tint.followLocalPreferences=true;tint.services=services;
            var remote=PrefabUtility.LoadPrefabContents(MokraWorkshopAssets.RemotePath);
            try {
                var rig=remote.GetComponent<MokraRemoteRig>();var color=rig.avatar.GetComponent<MokraAvatarColor>()??rig.avatar.AddComponent<MokraAvatarColor>();color.Configure(rig.avatar.GetComponentsInChildren<Renderer>(true));color.followLocalPreferences=false;
                foreach(var camera in remote.GetComponentsInChildren<Camera>(true))UnityEngine.Object.DestroyImmediate(camera);
                foreach(var listener in remote.GetComponentsInChildren<AudioListener>(true))UnityEngine.Object.DestroyImmediate(listener);
                foreach(var body in remote.GetComponentsInChildren<Rigidbody>(true))UnityEngine.Object.DestroyImmediate(body);
                foreach(var collider in remote.GetComponentsInChildren<Collider>(true))UnityEngine.Object.DestroyImmediate(collider);
                PrefabUtility.SaveAsPrefabAsset(remote,MokraWorkshopAssets.RemotePath);
            } finally {PrefabUtility.UnloadPrefabContents(remote);}
            var old=scene.GetRootGameObjects().FirstOrDefault(root=>root.name=="Mokra Spawn Screen");if(old)UnityEngine.Object.DestroyImmediate(old);
            var root=new GameObject("Mokra Spawn Screen");var terminal=root.AddComponent<MokraWardrobe>();
            terminal.player=player;terminal.viewCamera=player.head.GetComponent<Camera>();terminal.rooms=rooms;terminal.loadout=loadout;terminal.services=services;terminal.obstruction=1;terminal.reach=4;
            var canvasObject=new GameObject("Screen",typeof(RectTransform),typeof(Canvas));canvasObject.layer=5;
            var rect=(RectTransform)canvasObject.transform;rect.SetParent(root.transform,false);rect.sizeDelta=MokraWardrobe.ScreenPixels;rect.localScale=Vector3.one*.00135f;
            terminal.canvas=canvasObject.GetComponent<Canvas>();terminal.canvas.renderMode=RenderMode.WorldSpace;terminal.canvas.worldCamera=terminal.viewCamera;
            var previewHolder=MokraWorkshopAssets.Child(root.transform,"Preview source",Vector3.zero);var model=MokraWorkshopAssets.Avatar(previewHolder);terminal.display=MokraWorkshopAssets.CreateDisplay(model,loadout.catalog);
            var previewColor=model.AddComponent<MokraAvatarColor>();previewColor.Configure(model.GetComponentsInChildren<Renderer>(true));previewHolder.gameObject.SetActive(false);
            var anchor=root.AddComponent<MokraSpawnScreenAnchor>();anchor.player=player;
            Vector3 heading=Vector3.ProjectOnPlane(player.head.forward,Vector3.up).normalized;if(heading.sqrMagnitude<.1f)heading=Vector3.forward;
            root.transform.SetPositionAndRotation(player.head.position+heading*2-Vector3.up*.08f,Quaternion.LookRotation(heading));
            MokraWorkshopAssets.Ensure("Assets/Mokra/Mokra OS/Prefabs");PrefabUtility.SaveAsPrefabAsset(root,"Assets/Mokra/Mokra OS/Prefabs/Mokra Spawn Screen.prefab");
            var menu=player.GetComponent<MokraOSMenu>()??player.gameObject.AddComponent<MokraOSMenu>();menu.player=player;menu.template=terminal;menu.portableScreen=null;menu.services=services;
            var voice=services.GetComponent<MokraVoiceLink>();if(voice)voice.ApplyDontDestroyOnLoad=false;
            var comfort=player.GetComponent<MokraComfort>()??player.gameObject.AddComponent<MokraComfort>();
            foreach(var component in new Component[]{binding,binding.avatar,binding.face,tint,rooms,services,loadout,terminal,menu,comfort}){EditorUtility.SetDirty(component);if(PrefabUtility.IsPartOfPrefabInstance(component))PrefabUtility.RecordPrefabInstancePropertyModifications(component);}
            var missing=binding.transform.root.GetComponentsInChildren<Transform>(true).Where(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)>0).ToArray();
            foreach(var item in missing)GameObjectUtility.RemoveMonoBehavioursWithMissingScript(item.gameObject);
            if(!PrefabUtility.SaveAsPrefabAsset(binding.transform.root.gameObject,"Assets/Mokra/Prefabs/Mokra Main Local Rig.prefab"))throw new InvalidOperationException("Local rig prefab could not be saved");
            SaveLocalPlayer(binding,services,terminal);
            if(realtime!=config.photonRealtimeId||voiceId!=config.photonVoiceId)throw new InvalidOperationException("Photon IDs changed");
            EditorUtility.SetDirty(config);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            Directory.CreateDirectory("Logs");File.WriteAllText("Logs/MokraIntegratedSetup.txt","Installed floating spawn terminal, official model preview, local RGB and remote color bindings. Photon App IDs preserved. Authentication mode: "+config.photonAuthentication+". Legacy CloudScript v5 authoritative.");
        }
        internal static void SaveLocalPlayer(MokraTrackedAvatarBinding binding,MokraServices services,MokraWardrobe terminal){
            var root=new GameObject("Mokra Local Player");root.SetActive(false);root.transform.position=binding.transform.root.position;
            try{
                var rig=UnityEngine.Object.Instantiate(binding.transform.root.gameObject,root.transform,true);rig.name="Rig";
                var systems=UnityEngine.Object.Instantiate(services.gameObject,root.transform,true);systems.name="Mokra Live Services";
                var screen=UnityEngine.Object.Instantiate(terminal.gameObject,root.transform,true);screen.name="Mokra Spawn Screen";
                var tracking=rig.GetComponentInChildren<MokraTrackedAvatarBinding>(true);var player=tracking.proxy;
                var account=systems.GetComponent<MokraPlayFab>();var loadout=systems.GetComponent<MokraLoadout>();var rooms=systems.GetComponent<MokraRooms>();var service=systems.GetComponent<MokraServices>();var os=screen.GetComponent<MokraWardrobe>();
                loadout.account=account;loadout.player=player;loadout.services=service;rooms.player=player;rooms.loadout=loadout;rooms.services=service;rooms.localFace=tracking.face;service.account=account;service.rooms=rooms;
                tracking.loadout=loadout;tracking.avatar.GetComponent<MokraAvatarColor>().services=service;
                os.player=player;os.rooms=rooms;os.loadout=loadout;os.services=service;os.viewCamera=player.head.GetComponent<Camera>();os.canvas.worldCamera=os.viewCamera;os.round=null;if(screen.GetComponent<MokraSpawnScreenAnchor>())screen.GetComponent<MokraSpawnScreenAnchor>().player=player;
                foreach(var indicator in screen.GetComponentsInChildren<MokraTerminalIndicator>(true)){indicator.services=service;indicator.rooms=rooms;}
                var testing=rig.GetComponentInChildren<MokraStaffTesting>(true);if(testing){testing.services=service;testing.locomotion=tracking.locomotion;testing.player=player;}
                var menu=player.GetComponent<MokraOSMenu>();menu.player=player;menu.services=service;menu.template=os;menu.portableScreen=null;
                foreach(var mod in systems.GetComponents<ModMenus.MokraModMenu>()){mod.services=service;mod.player=player;mod.rig=player.transform;mod.head=player.head;mod.leftHand=player.leftHand;mod.rightHand=player.rightHand;mod.body=player.GetComponent<Rigidbody>();mod.menu=menu;}
                root.SetActive(true);if(!PrefabUtility.SaveAsPrefabAsset(root,"Assets/Mokra/Prefabs/Mokra Local Player.prefab"))throw new InvalidOperationException("Configured local player prefab could not be saved");
            }finally{UnityEngine.Object.DestroyImmediate(root);}
        }
        #endregion
    }
}

