using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace Mokra {
    public static partial class MokraMonsterSceneSetup {
        public const string UpdatedPlayerScene="Assets/Mokra/Maps/MainUPDATED.unity";
        public static void InspectUpdatedPlayer(){
            var destination=SceneManager.GetActiveScene();var source=EditorSceneManager.OpenScene(UpdatedPlayerScene,OpenSceneMode.Additive);
            try{
                SceneManager.SetActiveScene(destination);
                var nodes=source.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<Transform>(true)).ToArray();
                File.WriteAllText("Logs/BecomeMonster/MainUPDATED-Player.json",JsonConvert.SerializeObject(new{
                    players=nodes.Select(t=>t.GetComponent<MokraPlayer>()).Where(player=>player).Select(player=>new{
                        path=PathOf(player.transform),root=player.transform.root.name,position=V(player.transform.position),scale=V(player.transform.lossyScale),head=V(player.head.position),headLocal=V(player.head.localPosition),
                        components=player.GetComponents<Component>().Where(c=>c).Select(c=>c.GetType().Name),
                        binding=player.GetComponent<MokraTrackedAvatarBinding>() is MokraTrackedAvatarBinding b&&b?new{avatar=PathOf(b.avatar.transform),avatarRoot=b.avatar.transform.root.name,avatarPosition=V(b.avatar.transform.position),avatarScale=V(b.avatar.transform.lossyScale),eyeHeight=b.desktopEyeHeight,bodyParent=PathOf(b.locomotion.bodyCollider.transform.parent),bodyPosition=V(b.locomotion.bodyCollider.transform.position),bodyHeight=b.locomotion.bodyCollider.height}:null
                    }),
                    roots=source.GetRootGameObjects().Where(go=>go.GetComponentInChildren<MokraPlayer>(true)||go.GetComponentInChildren<MokraAvatar>(true)).Select(go=>new{go.name,position=V(go.transform.position),scale=V(go.transform.lossyScale)})
                },Formatting.Indented));
            }finally{EditorSceneManager.CloseScene(source,true);}
        }
        public static void RepairLobbyServices(){
            SessionState.SetBool("Mokra.Monster.SceneSmoke",false);
            var scene=SceneManager.GetActiveScene();var player=Object.FindObjectOfType<MokraPlayer>();var game=Object.FindObjectOfType<MokraMonsterGame>();
            if(EditorApplication.isPlaying||!player||!game)throw new InvalidOperationException("Keep the configured lobby open in Edit Mode.");
            var services=Object.FindObjectOfType<MokraServices>();
            if(!services){
                var contents=PrefabUtility.LoadPrefabContents("Assets/Mokra/Prefabs/Mokra Local Player.prefab");
                try{
                    var source=contents.GetComponentInChildren<MokraServices>(true);var clone=Object.Instantiate(source.gameObject);SceneManager.MoveGameObjectToScene(clone,scene);clone.name="Mokra Live Services";services=clone.GetComponent<MokraServices>();
                }finally{PrefabUtility.UnloadPrefabContents(contents);}
            }
            var rooms=services.GetComponent<MokraRooms>();var account=services.GetComponent<MokraPlayFab>();var loadout=services.GetComponent<MokraLoadout>();
            var terminal=Object.FindObjectsOfType<MokraWardrobe>().First(board=>!board.portable);var binding=player.GetComponent<MokraTrackedAvatarBinding>();var camera=player.head.GetComponent<Camera>();
            foreach(var component in scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<MonoBehaviour>(true)).Where(item=>item)){
                var serialized=new SerializedObject(component);var property=serialized.GetIterator();
                while(property.Next(true))if(property.propertyType==SerializedPropertyType.ObjectReference){
                    string type=property.type;
                    if(type.Contains("MokraServices"))property.objectReferenceValue=services;
                    else if(type.Contains("MokraRooms"))property.objectReferenceValue=rooms;
                    else if(type.Contains("MokraLoadout"))property.objectReferenceValue=loadout;
                    else if(type.Contains("MokraPlayFab"))property.objectReferenceValue=account;
                    else if(type.Contains("MokraPlayer>"))property.objectReferenceValue=player;
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();Dirty(component);
            }
            rooms.player=player;rooms.services=services;rooms.loadout=loadout;rooms.localFace=binding.face;rooms.matchmakingMode="BecomeMonster";
            var remote=AssetDatabase.LoadAssetAtPath<GameObject>(Base+"/Prefabs/Mokra MainUPDATED Network Avatar.prefab");if(remote)rooms.remoteRig=remote.GetComponent<MokraRemoteRig>();
            account.enabled=rooms.enabled=services.enabled=loadout.enabled=true;services.gameObject.SetActive(true);
            services.account=account;services.rooms=rooms;loadout.account=account;loadout.player=player;loadout.services=services;binding.loadout=loadout;
            game.player=player;game.rooms=rooms;game.services=services;game.account=account;
            terminal.player=player;terminal.rooms=rooms;terminal.services=services;terminal.loadout=loadout;terminal.viewCamera=camera;terminal.canvas.worldCamera=camera;
            var menu=player.GetComponent<MokraOSMenu>();if(menu){menu.player=player;menu.services=services;menu.template=terminal;menu.portableScreen=null;Dirty(menu);}
            foreach(var board in Object.FindObjectsOfType<MokraMonsterBoard>()){board.viewCamera=camera;Dirty(board);}
            foreach(var queue in Object.FindObjectsOfType<MokraMonsterQueueBoard>()){queue.rooms=rooms;queue.viewCamera=camera;Dirty(queue);}
            foreach(var component in new Component[]{rooms,services,account,loadout,game,terminal,binding})Dirty(component);
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);Validate();
            File.WriteAllText("Logs/BecomeMonster/Services.json",JsonConvert.SerializeObject(new{wired=true,players=Object.FindObjectsOfType<MokraPlayer>().Length,rooms=Object.FindObjectsOfType<MokraRooms>().Length,services=Object.FindObjectsOfType<MokraServices>().Length,queue=rooms.matchmakingMode},Formatting.Indented));
        }
        public static void InstallLobbyDestinations(){
            var destination=SceneManager.GetActiveScene();
            if(destination.path!=ScenePath||EditorApplication.isPlaying)throw new InvalidOperationException("Open the Become the Monster lobby in Edit Mode.");
            EditorSceneManager.SaveScene(destination);
            const string backup="Logs/BecomeMonster/BecomeThemonster-before-MainUPDATED-player.unity";
            if(!File.Exists(backup))File.Copy(ScenePath,backup);
            var game=Object.FindObjectOfType<MokraMonsterGame>();var rooms=Object.FindObjectOfType<MokraRooms>();var services=Object.FindObjectOfType<MokraServices>();
            var account=services.account;var loadout=rooms.loadout;
            var terminal=Object.FindObjectsOfType<MokraWardrobe>().First(board=>!board.portable);
            var oldPlayer=rooms.player;var oldRoot=oldPlayer.transform.root.gameObject;
            if(PrefabUtility.IsPartOfPrefabInstance(oldRoot))PrefabUtility.UnpackPrefabInstance(oldRoot,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            services.transform.SetParent(null,true);
            var source=EditorSceneManager.OpenScene(UpdatedPlayerScene,OpenSceneMode.Additive);
            string copiedSource="";MokraPlayer player=null;MokraTrackedAvatarBinding binding=null;
            try{
                SceneManager.SetActiveScene(destination);
                var original=source.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MokraTrackedAvatarBinding>(true)).First(item=>item.proxy&&item.locomotion);
                copiedSource=PathOf(original.transform);
                var root=Object.Instantiate(original.transform.root.gameObject);SceneManager.MoveGameObjectToScene(root,destination);root.name="MainUPDATED Player";
                binding=root.GetComponentInChildren<MokraTrackedAvatarBinding>(true);player=binding.proxy;
                root.transform.position+=new Vector3(0,.08f,-1.7f)-player.transform.position;
                // Place the copied tracking rig at the lobby's floor origin.
                // The initial head pose matches floor-based XR and desktop calibration.
                player.head.localPosition=new Vector3(0,binding.desktopEyeHeight,0);
                binding.loadout=loadout;
                foreach(var component in root.GetComponentsInChildren<MonoBehaviour>(true))if(component){
                    var serialized=new SerializedObject(component);var property=serialized.GetIterator();
                    while(property.Next(true))if(property.propertyType==SerializedPropertyType.ObjectReference){
                        var value=property.objectReferenceValue;
                        if(value is MokraServices)property.objectReferenceValue=services;
                        else if(value is MokraRooms)property.objectReferenceValue=rooms;
                        else if(value is MokraLoadout)property.objectReferenceValue=loadout;
                        else if(value is MokraPlayFab)property.objectReferenceValue=account;
                        else if(value is MokraWardrobe)property.objectReferenceValue=terminal;
                    }
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                var menu=player.GetComponent<MokraOSMenu>();if(menu){menu.player=player;menu.services=services;menu.template=terminal;menu.portableScreen=null;}
                var alignment=root.AddComponent<MokraMonsterRigAlignment>();alignment.trackedHead=player.head;alignment.avatar=binding.avatar;
                if(binding.avatar){binding.avatar.head=player.head;binding.avatar.Bind();binding.avatar.followBodyPosition=false;alignment.Align();}
                foreach(var light in root.GetComponentsInChildren<Light>(true))RemoveLight(light);
                PreserveSceneMeshes(root);
                rooms.player=player;rooms.localFace=binding.face;loadout.player=player;
                game.player=player;game.rooms=rooms;game.services=services;game.account=account;
                terminal.player=player;terminal.viewCamera=player.head.GetComponent<Camera>();terminal.canvas.worldCamera=terminal.viewCamera;
                foreach(var board in Object.FindObjectsOfType<MokraMonsterBoard>())board.viewCamera=terminal.viewCamera;
                foreach(var queue in Object.FindObjectsOfType<MokraMonsterQueueBoard>())queue.viewCamera=terminal.viewCamera;
                var recovery=player.GetComponent<MokraRecovery>()??player.gameObject.AddComponent<MokraRecovery>();recovery.minimumY=-3;recovery.facilityHalfExtents=new Vector2(4,4);
                var originalRooms=source.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<MokraRooms>(true)).FirstOrDefault(item=>item.player==original.proxy&&item.remoteRig);
                if(originalRooms){
                    string prefabPath=AssetDatabase.GetAssetPath(originalRooms.remoteRig);
                    var remoteRoot=PrefabUtility.LoadPrefabContents(prefabPath);
                    try{
                        var remote=remoteRoot.GetComponent<MokraRemoteRig>();var avatar=remote.avatar.GetComponent<MokraAvatar>();
                        if(avatar){avatar.Bind();avatar.followBodyPosition=false;var follow=remoteRoot.GetComponent<MokraMonsterRigAlignment>()??remoteRoot.AddComponent<MokraMonsterRigAlignment>();follow.avatar=avatar;follow.trackedHead=remote.head;follow.Align();}
                        var saved=PrefabUtility.SaveAsPrefabAsset(remoteRoot,Base+"/Prefabs/Mokra MainUPDATED Network Avatar.prefab");rooms.remoteRig=saved.GetComponent<MokraRemoteRig>();
                    }finally{PrefabUtility.UnloadPrefabContents(remoteRoot);}
                }
                foreach(var component in new Component[]{player,binding,rooms,loadout,game,terminal,recovery})Dirty(component);
            }finally{EditorSceneManager.CloseScene(source,true);}
            if(oldRoot!=services.gameObject)Object.DestroyImmediate(oldRoot);
            var camera=player.head.GetComponent<Camera>();camera.enabled=true;camera.tag="MainCamera";
            foreach(var other in Object.FindObjectsOfType<Camera>(true))if(other!=camera&&other.targetTexture==null){other.enabled=false;Dirty(other);}
            foreach(var listener in Object.FindObjectsOfType<AudioListener>(true))listener.enabled=listener.gameObject==camera.gameObject;
            if(!camera.GetComponent<AudioListener>())camera.gameObject.AddComponent<AudioListener>();
            game.catalog.maps=game.catalog.maps.Where(map=>map!=null&&map.id!="facility").ToArray();
            if(game.catalog.maps.Length==0)game.catalog.maps=Enumerable.Range(1,4).Select(index=>new MokraMonsterCatalog.Map{id="map_"+index.ToString("00"),title="MAP "+index.ToString("00"),description="A new area is being prepared",enabled=true}).ToArray();
            foreach(var map in game.catalog.maps)map.prefab=null;
            game.mapDestinations=game.catalog.maps.Select(map=>new MokraMonsterDestination{mapId=map.id}).ToArray();
            game.lobbyGeometry=destination.GetRootGameObjects().Single(root=>root.name=="Lobby").GetComponent<Renderer>();
            foreach(var board in Object.FindObjectsOfType<MokraMonsterBoard>()){board.RenderPreview();Dirty(board);}
            EditorUtility.SetDirty(game.catalog);Dirty(game);AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(destination);EditorSceneManager.SaveScene(destination);
            File.WriteAllText("Logs/BecomeMonster/LobbyDestinations.json",JsonConvert.SerializeObject(new{
                scene=destination.path,lobbyOnly=true,sourceScene=UpdatedPlayerScene,sourcePlayer=copiedSource,playerScale=V(player.transform.lossyScale),avatarScale=V(binding.avatar.transform.lossyScale),
                playerPosition=V(player.transform.position),headPosition=V(player.head.position),visualEyes=V((binding.avatar.eyeL.position+binding.avatar.eyeR.position)*.5f),
                destinations=game.mapDestinations.Select(entry=>entry.mapId),configuredDestinations=game.PlayableMaps().Count,
                lights=Object.FindObjectsOfType<Light>().Count(light=>light.type!=LightType.Directional),players=Object.FindObjectsOfType<MokraPlayer>().Length
            },Formatting.Indented));
            Selection.activeGameObject=game.gameObject;
            if(SceneView.lastActiveSceneView)SceneView.lastActiveSceneView.LookAt(new Vector3(0,1.4f,1),Quaternion.identity,2);
        }
    }
}
