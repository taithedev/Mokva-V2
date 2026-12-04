using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Mokra {
    public static partial class MokraMonsterSceneSetup {
        const string Base = "Assets/Mokra/BecomeMonster";
        [MenuItem("Mokra/Become the Monster/Set Up Current Lobby")]
        public static void Install() {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=ScenePath||EditorApplication.isPlaying)throw new InvalidOperationException("Open BecomeThemonster in Edit Mode.");
            if(Object.FindObjectOfType<MokraMonsterGame>())throw new InvalidOperationException("Lobby is already installed; use Validate Current Lobby.");
            Directory.CreateDirectory("Logs/BecomeMonster");
            EditorSceneManager.SaveScene(scene);
            string backup="Logs/BecomeMonster/BecomeThemonster-before-setup.unity";
            if(!File.Exists(backup))File.Copy(ScenePath,backup);
            var lobby=scene.GetRootGameObjects().Single(go=>go.name=="Lobby");
            var mesh=lobby.GetComponent<MeshFilter>();var renderer=lobby.GetComponent<MeshRenderer>();
            if(!mesh||!mesh.sharedMesh||!renderer)throw new InvalidOperationException("Lobby geometry missing.");
            Undo.RecordObject(lobby.transform,"Fit lobby to human scale");
            float scale=6f/mesh.sharedMesh.bounds.size.x;
            lobby.transform.localScale=Vector3.one*scale;lobby.transform.rotation=Quaternion.identity;
            Vector3 center=mesh.sharedMesh.bounds.center;
            lobby.transform.position=new Vector3(-center.x*scale,-mesh.sharedMesh.bounds.min.y*scale,-center.z*scale);
            float height=mesh.sharedMesh.bounds.size.y*scale;
            var collisionRoot=new GameObject("Lobby solid floor and walls");Undo.RegisterCreatedObjectUndo(collisionRoot,"Install lobby collision");
            AddCollision(collisionRoot.transform,height);
            var legacyCollision=lobby.GetComponent<MeshCollider>();if(legacyCollision){Undo.RecordObject(legacyCollision,"Use solid lobby collision");legacyCollision.enabled=false;}
            Physics.SyncTransforms();

            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Mokra/Prefabs/Mokra Local Player.prefab");
            if(!prefab)throw new InvalidOperationException("Production local player prefab missing.");
            var playerRoot=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);Undo.RegisterCreatedObjectUndo(playerRoot,"Install local player and services");
            playerRoot.name="Mokra Become the Monster Player";playerRoot.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            var player=playerRoot.GetComponentInChildren<MokraPlayer>(true);
            var binding=playerRoot.GetComponentInChildren<MokraTrackedAvatarBinding>(true);
            var rooms=playerRoot.GetComponentInChildren<MokraRooms>(true);
            var services=playerRoot.GetComponentInChildren<MokraServices>(true);
            var account=playerRoot.GetComponentInChildren<MokraPlayFab>(true);
            if(!player||!binding||!rooms||!services||!account)throw new InvalidOperationException("Production player services are incomplete.");
            player.transform.SetPositionAndRotation(new Vector3(0,.08f,-2.5f),Quaternion.identity);
            player.head.localPosition=new Vector3(0,1.6f,0);
            player.externalTracking=true;player.enabled=true;binding.desktopEyeHeight=1.6f;
            rooms.matchmakingMode="BecomeMonster";rooms.player=player;rooms.services=services;services.rooms=rooms;services.account=account;
            var recovery=player.GetComponent<MokraRecovery>()??player.gameObject.AddComponent<MokraRecovery>();recovery.minimumY=-3;recovery.facilityHalfExtents=new Vector2(8,8);
            foreach(var anchor in playerRoot.GetComponentsInChildren<MokraSpawnScreenAnchor>(true))anchor.enabled=false;
            var screen=playerRoot.GetComponentsInChildren<MokraWardrobe>(true).FirstOrDefault(board=>!board.portable);
            if(screen){screen.transform.SetPositionAndRotation(new Vector3(-5.72f,1.85f,1.7f),Quaternion.Euler(0,-90,0));screen.rooms=rooms;screen.services=services;screen.player=player;screen.viewCamera=player.head.GetComponent<Camera>();}
            var camera=player.head.GetComponent<Camera>();camera.enabled=true;camera.tag="MainCamera";camera.nearClipPlane=.07f;camera.farClipPlane=500;
            foreach(var cam in Object.FindObjectsOfType<Camera>(true))if(cam!=camera&&cam.targetTexture==null){Undo.RecordObject(cam,"Use player camera");cam.enabled=false;}
            foreach(var listener in Object.FindObjectsOfType<AudioListener>(true))listener.enabled=listener.gameObject==camera.gameObject;
            if(!camera.GetComponent<AudioListener>())camera.gameObject.AddComponent<AudioListener>();

            var catalog=AssetDatabase.LoadAssetAtPath<MokraMonsterCatalog>(MokraMonsterInstaller.Catalog);
            catalog.maps=Enumerable.Range(1,4).Select(i=>new MokraMonsterCatalog.Map{id="map_"+i.ToString("00"),title="MAP "+i.ToString("00"),description="A new area is being prepared",enabled=true}).ToArray();
            EditorUtility.SetDirty(catalog);
            MokraMonsterInstaller.BuildAndValidate();
            var assembly=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(MokraMonsterInstaller.Assembly),scene);
            Undo.RegisterCreatedObjectUndo(assembly,"Install round server and boards");assembly.transform.position=new Vector3(0,2.1f,5.72f);
            var game=assembly.GetComponent<MokraMonsterGame>();game.player=player;game.rooms=rooms;game.services=services;game.account=account;
            game.lobbySpawn.SetPositionAndRotation(new Vector3(0,.08f,-2.5f),Quaternion.identity);game.mapOrigin=new Vector3(100,0,0);
            foreach(var board in assembly.GetComponentsInChildren<MokraMonsterBoard>()){board.viewCamera=camera;board.reach=7;Dirty(board);}
            var queue=new GameObject("Become the Monster Queue");queue.transform.SetPositionAndRotation(new Vector3(-5.72f,1.65f,-1.7f),Quaternion.Euler(0,-90,0));
            var queueBoard=queue.AddComponent<MokraMonsterQueueBoard>();queueBoard.rooms=rooms;queueBoard.viewCamera=camera;
            var canvasRoot=new GameObject("Queue screen",typeof(RectTransform),typeof(Canvas));canvasRoot.layer=5;canvasRoot.transform.SetParent(queue.transform,false);
            var rect=(RectTransform)canvasRoot.transform;rect.sizeDelta=new Vector2(1200,680);rect.localScale=Vector3.one*.0024f;
            queueBoard.canvas=canvasRoot.GetComponent<Canvas>();queueBoard.canvas.renderMode=RenderMode.WorldSpace;queueBoard.canvas.worldCamera=camera;queueBoard.Preview();
            foreach(var component in new Component[]{player,binding,rooms,services,account,game,recovery,screen})if(component)Dirty(component);
            var builds=EditorBuildSettings.scenes.ToList();if(!builds.Any(entry=>entry.path==ScenePath))builds.Add(new EditorBuildSettingsScene(ScenePath,true));EditorBuildSettings.scenes=builds.ToArray();
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            Selection.activeGameObject=assembly;
            if(SceneView.lastActiveSceneView)SceneView.lastActiveSceneView.LookAt(new Vector3(0,2,1),Quaternion.Euler(8,0,0),9);
            SceneView.RepaintAll();CorrectLobby();InstallLobbyDestinations();Validate();Inspect();Capture();
            File.WriteAllText("Logs/BecomeMonster/Installed.txt","Become the Monster lobby only: 6 x 6 x "+height+" metres. MainUPDATED player, authenticated services, dedicated queue and chosen map teleport-point slots. Backup: "+backup);
        }
        static void Dirty(Component value){EditorUtility.SetDirty(value);if(PrefabUtility.IsPartOfPrefabInstance(value))PrefabUtility.RecordPrefabInstancePropertyModifications(value);}
        static void AddCollision(Transform root,float height){
            CompactCollisions(root,height);
        }
        static void Box(Transform parent,string name,Vector3 center,Vector3 size){var go=new GameObject(name);go.transform.SetParent(parent,false);var box=go.AddComponent<BoxCollider>();box.center=center;box.size=size;}
        static MokraMonsterMap CreateArena(GameObject lobby,GameObject collisions,float height){
            Directory.CreateDirectory(Base+"/Maps");AssetDatabase.Refresh();
            var source=lobby.GetComponent<MeshFilter>().sharedMesh;string meshPath=Base+"/Maps/Facility Room.asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);if(!mesh){mesh=Object.Instantiate(source);mesh.name="Facility Room";AssetDatabase.CreateAsset(mesh,meshPath);}
            var root=new GameObject("Facility Monster Map");
            var shape=new GameObject("Original resized room",typeof(MeshFilter),typeof(MeshRenderer));shape.transform.SetParent(root.transform,false);shape.transform.SetPositionAndRotation(lobby.transform.position,lobby.transform.rotation);shape.transform.localScale=lobby.transform.localScale;
            shape.GetComponent<MeshFilter>().sharedMesh=mesh;shape.GetComponent<MeshRenderer>().sharedMaterials=lobby.GetComponent<MeshRenderer>().sharedMaterials;
            AddCollision(root.transform,height);
            var map=root.AddComponent<MokraMonsterMap>();map.runnerSpawns=Enumerable.Range(0,9).Select(i=>Marker(root.transform,"Runner "+(i+1),new Vector3(-3+i%3*3,.08f,-3+i/3*2.5f))).ToArray();
            map.monsterSpawn=Marker(root.transform,"Monster",new Vector3(0,.08f,4.5f));
            var saved=PrefabUtility.SaveAsPrefabAsset(root,Base+"/Maps/The Facility.prefab");Object.DestroyImmediate(root);return saved.GetComponent<MokraMonsterMap>();
        }
        static Transform Marker(Transform root,string name,Vector3 position){var marker=new GameObject(name).transform;marker.SetParent(root,false);marker.localPosition=position;return marker;}
        [MenuItem("Mokra/Become the Monster/Validate Current Lobby")]
        public static void Validate(){
            int count=0;void Require(bool value,string text){if(!value)throw new InvalidOperationException(text);count++;}
            var game=Object.FindObjectOfType<MokraMonsterGame>();var rooms=Object.FindObjectOfType<MokraRooms>();var player=Object.FindObjectOfType<MokraPlayer>();
            Require(game&&rooms&&player,"One round server, rooms service and local player required");
            Require(Object.FindObjectsOfType<MokraPlayer>().Length==1&&Object.FindObjectsOfType<MokraRooms>().Length==1,"No duplicate players or network services");
            Require(rooms.matchmakingMode=="BecomeMonster","Dedicated BecomeMonster queue");
            Require(game.catalog&&game.mapDestinations!=null,"Map catalog and chosen-point slots available");
            Require(player.head&&player.leftHand&&player.rightHand&&player.externalTracking,"Production tracking references");
            Require(player.head.GetComponent<Camera>().enabled,"Player camera enabled");
            Require(Object.FindObjectsOfType<AudioListener>().Count(listener=>listener.enabled)==1,"One audio listener");
            var lobby=GameObject.Find("Lobby").GetComponent<Renderer>();Require(Mathf.Abs(lobby.bounds.size.x-6)<.01f&&Mathf.Abs(lobby.bounds.size.z-6)<.01f,"Lobby has 6 metre floor dimensions");
            Physics.SyncTransforms();Require(Physics.Raycast(new Vector3(0,1,-2.5f),Vector3.down,out var floor,2,1,QueryTriggerInteraction.Ignore)&&Mathf.Abs(floor.point.y)<.02f,"Spawn has solid floor");
            Require(!Physics.CheckCapsule(new Vector3(0,.3f,-2.5f),new Vector3(0,1.6f,-2.5f),.22f,1,QueryTriggerInteraction.Ignore),"Player fits with floor and head clearance");
            foreach(var board in Object.FindObjectsOfType<MokraMonsterBoard>())Require(board.game==game&&board.canvas,"Board bound to current game");
            File.WriteAllText("Logs/BecomeMonster/Validation.json",JsonConvert.SerializeObject(new{passed=true,checks=count,scene=ScenePath,queue=rooms.matchmakingMode,lobbySize=V(lobby.bounds.size),playerPosition=V(player.transform.position),headPosition=V(player.head.position),body=player.aylyn?new{position=V(player.aylyn.bodyCollider.transform.position),size=V(player.aylyn.bodyCollider.bounds.size),parent=player.aylyn.bodyCollider.transform.parent.name}:null},Formatting.Indented));
        }
        public static void Capture(){
            var player=Object.FindObjectOfType<MokraPlayer>();if(!player)return;
            var camera=player.head.GetComponent<Camera>();var target=RenderTexture.GetTemporary(1600,900,24);var old=RenderTexture.active;var image=new Texture2D(1600,900,TextureFormat.RGB24,false);
            try{camera.targetTexture=target;Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;image.ReadPixels(new Rect(0,0,1600,900),0,0);image.Apply();File.WriteAllBytes("Logs/BecomeMonster/Lobby.png",image.EncodeToPNG());}
            finally{camera.targetTexture=null;RenderTexture.active=old;RenderTexture.ReleaseTemporary(target);Object.DestroyImmediate(image);}
        }
        public static void Refresh(){
            foreach(var guid in AssetDatabase.FindAssets("t:Material",new[]{Base})){
                var material=AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if(material&&material.shader.name=="Standard") {var color=material.color;material.shader=Shader.Find("Universal Render Pipeline/Lit");material.color=color;EditorUtility.SetDirty(material);}
            }
            foreach(var board in Object.FindObjectsOfType<MokraMonsterBoard>())board.RenderPreview();
            foreach(var board in Object.FindObjectsOfType<MokraMonsterQueueBoard>())board.Preview();
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            if(File.Exists("Logs/MokraMonsterScene.error"))File.Delete("Logs/MokraMonsterScene.error");
            Validate();Capture();
        }
    }
}
