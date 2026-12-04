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
        const string MainPath="Assets/Mokra/Generated/Main.unity";
        static MokraWardrobe MainComputer(Scene scene)=>scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MokraWardrobe>(true)).First(board=>!board.portable&&board.name=="Mokra Spawn Screen");
        public static void InspectMainComputer(){
            var preview=EditorSceneManager.OpenScene(MainPath,OpenSceneMode.Additive);
            try {
                var computer=MainComputer(preview);
                File.WriteAllText("Logs/BecomeMonster/MainComputer.json",JsonConvert.SerializeObject(new{
                    name=computer.name,position=V(computer.transform.position),scale=V(computer.transform.lossyScale),rotation=V(computer.transform.eulerAngles),
                    objects=computer.GetComponentsInChildren<Transform>(true).Select(t=>new{path=PathOf(t),position=V(t.position),rotation=V(t.eulerAngles),local=V(t.localPosition),scale=V(t.localScale),active=t.gameObject.activeSelf,components=t.GetComponents<Component>().Where(c=>c).Select(c=>c.GetType().Name),bounds=BoundsOf(t)}),
                    desks=preview.GetRootGameObjects().Where(go=>go.name=="Cube (4)").Select(go=>new{name=go.name,bounds=BoundsOf(go.transform),scale=V(go.transform.lossyScale)}),
                    lights=computer.GetComponentsInChildren<Light>(true).Select(light=>light.name)
                },Formatting.Indented));
            }finally{EditorSceneManager.CloseScene(preview,true);}
        }
        public static void CorrectLobby(){
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play Mode before changing the lobby.");
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=ScenePath)throw new InvalidOperationException("Open BecomeThemonster.");
            EditorSceneManager.SaveScene(scene);
            const string backup="Logs/BecomeMonster/BecomeThemonster-before-compact.unity";
            if(!File.Exists(backup))File.Copy(ScenePath,backup);
            var lobby=scene.GetRootGameObjects().Single(root=>root.name=="Lobby");
            var mesh=lobby.GetComponent<MeshFilter>().sharedMesh;
            Undo.RecordObject(lobby.transform,"Correct lobby scale");float scale=6f/mesh.bounds.size.x;
            lobby.transform.localScale=Vector3.one*scale;lobby.transform.position=new Vector3(-mesh.bounds.center.x*scale,-mesh.bounds.min.y*scale,-mesh.bounds.center.z*scale);
            float height=mesh.bounds.size.y*scale;
            var collisions=scene.GetRootGameObjects().Single(root=>root.name=="Lobby solid floor and walls");
            foreach(Transform child in collisions.transform)Object.DestroyImmediate(child.gameObject);
            CompactCollisions(collisions.transform,height);
            var player=Object.FindObjectOfType<MokraPlayer>();var rooms=Object.FindObjectOfType<MokraRooms>();var services=Object.FindObjectOfType<MokraServices>();var game=Object.FindObjectOfType<MokraMonsterGame>();
            var camera=player.head.GetComponent<Camera>();var loadout=rooms.loadout;
            player.transform.SetPositionAndRotation(new Vector3(0,.08f,-1.7f),Quaternion.identity);
            game.transform.SetPositionAndRotation(new Vector3(0,1.5f,2.8f),Quaternion.identity);game.transform.localScale=Vector3.one*.52f;
            game.lobbySpawn.SetPositionAndRotation(new Vector3(0,.08f,-1.7f),Quaternion.identity);
            var recovery=player.GetComponent<MokraRecovery>();if(recovery)recovery.facilityHalfExtents=new Vector2(4,4);
            var queue=Object.FindObjectOfType<MokraMonsterQueueBoard>();queue.transform.SetPositionAndRotation(new Vector3(-2.8f,1.5f,-1.5f),Quaternion.Euler(0,-90,0));queue.transform.localScale=Vector3.one*.72f;
            foreach(var light in scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<Light>(true)).Where(light=>light.type!=LightType.Directional).ToArray())RemoveLight(light);
            var extra=GameObject.Find("Lobby ceiling light");if(extra)Object.DestroyImmediate(extra);
            CopyMainComputer(scene,player,rooms,services,loadout,camera);
            foreach(var board in Object.FindObjectsOfType<MokraMonsterBoard>()){board.RenderPreview();Dirty(board);}
            queue.Preview();
            foreach(var component in new Component[]{player,rooms,game,recovery})if(component)Dirty(component);
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);Physics.SyncTransforms();
            if(SceneView.lastActiveSceneView)SceneView.lastActiveSceneView.LookAt(new Vector3(0,1.5f,1),Quaternion.identity,2);
            File.WriteAllText("Logs/BecomeMonster/Correction.json",JsonConvert.SerializeObject(new{room=V(lobby.GetComponent<Renderer>().bounds.size),nonDirectionalLights=Object.FindObjectsOfType<Light>().Count(light=>light.type!=LightType.Directional),computerSource=MainPath,playerScale=V(player.transform.lossyScale),mapScale=V(lobby.transform.localScale)},Formatting.Indented));
            Capture();
        }
        static void CopyMainComputer(Scene destination,MokraPlayer player,MokraRooms rooms,MokraServices services,MokraLoadout loadout,Camera camera){
            var preview=EditorSceneManager.OpenScene(MainPath,OpenSceneMode.Additive);
            try{
                var source=MainComputer(preview);
                SceneManager.SetActiveScene(destination);
                var old=destination.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MokraWardrobe>(true)).Where(board=>!board.portable).ToArray();
                foreach(var board in old)Object.DestroyImmediate(board.gameObject);
                foreach(var oldDesk in destination.GetRootGameObjects().Where(go=>go.name=="Main game computer desk").ToArray())Object.DestroyImmediate(oldDesk);
                var clone=Object.Instantiate(source.gameObject);SceneManager.MoveGameObjectToScene(clone,destination);clone.name=source.name;
                PreserveSceneMeshes(clone);
                var terminal=clone.GetComponent<MokraWardrobe>();terminal.player=player;terminal.rooms=rooms;terminal.services=services;terminal.loadout=loadout;terminal.round=null;terminal.viewCamera=camera;
                if(terminal.canvas)terminal.canvas.worldCamera=camera;
                foreach(var anchor in clone.GetComponentsInChildren<MokraSpawnScreenAnchor>(true))anchor.enabled=false;
                foreach(var keyboard in clone.GetComponentsInChildren<MokraTerminalKeyboard>(true))keyboard.screen=terminal;
                foreach(var indicator in clone.GetComponentsInChildren<MokraTerminalIndicator>(true)){indicator.services=services;indicator.rooms=rooms;}
                foreach(var light in clone.GetComponentsInChildren<Light>(true))RemoveLight(light);
                clone.transform.SetPositionAndRotation(new Vector3(-2.35f,1.12f,1.25f),Quaternion.Euler(0,-90,0));
                var menu=player.GetComponent<MokraOSMenu>();if(menu){menu.template=terminal;Dirty(menu);}
                var desk=preview.GetRootGameObjects().FirstOrDefault(root=>root.name=="Cube (4)");
                if(desk){
                    var copy=Object.Instantiate(desk);SceneManager.MoveGameObjectToScene(copy,destination);copy.name="Main game computer desk";
                    PreserveSceneMeshes(copy);
                    copy.transform.SetPositionAndRotation(clone.transform.TransformPoint(source.transform.InverseTransformPoint(desk.transform.position)),clone.transform.rotation*Quaternion.Inverse(source.transform.rotation)*desk.transform.rotation);
                }
                Dirty(terminal);
            }finally{EditorSceneManager.CloseScene(preview,true);}
        }
        static void RemoveLight(Light light){var extra=light.GetComponent("UniversalAdditionalLightData");if(extra)Object.DestroyImmediate(extra);Object.DestroyImmediate(light);}
        static void PreserveSceneMeshes(GameObject root){
            const string folder=Base+"/Main Computer";Directory.CreateDirectory(folder);AssetDatabase.Refresh();
            foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true)){
                var mesh=filter.sharedMesh;if(!mesh)continue;string asset=AssetDatabase.GetAssetPath(mesh);
                if(!string.IsNullOrEmpty(asset)&&!asset.EndsWith(".unity",StringComparison.OrdinalIgnoreCase))continue;
                var saved=Object.Instantiate(mesh);saved.name=mesh.name;string safe=string.Concat(filter.name.Select(ch=>char.IsLetterOrDigit(ch)||ch==' '||ch=='_'?ch:'_'));
                AssetDatabase.CreateAsset(saved,AssetDatabase.GenerateUniqueAssetPath(folder+"/"+safe+".asset"));filter.sharedMesh=saved;
                var collider=filter.GetComponent<MeshCollider>();if(collider&&collider.sharedMesh==mesh)collider.sharedMesh=saved;
            }
        }
        static void CompactCollisions(Transform root,float height){
            Box(root,"Floor",new Vector3(0,-.12f,0),new Vector3(6.4f,.24f,6.4f));Box(root,"Ceiling",new Vector3(0,height+.12f,0),new Vector3(6.4f,.24f,6.4f));
            Box(root,"West wall",new Vector3(-3.12f,height/2,0),new Vector3(.24f,height,6.4f));Box(root,"East wall",new Vector3(3.12f,height/2,0),new Vector3(.24f,height,6.4f));
            Box(root,"North wall",new Vector3(0,height/2,3.12f),new Vector3(6.4f,height,.24f));Box(root,"South wall",new Vector3(0,height/2,-3.12f),new Vector3(6.4f,height,.24f));
        }
    }
}
