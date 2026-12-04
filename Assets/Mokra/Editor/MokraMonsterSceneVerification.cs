using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Mokra {
    [InitializeOnLoad]
    public static class MokraMonsterSceneVerification {
        const string Pending="Mokra.Monster.SceneSmoke";
        static readonly List<string> errors=new List<string>();
        static double start,connectedAt;
        static bool requested;
        static int movementStage;
        static double movementAt;
        static Vector3 beforeMove;
        static bool movementWorks;
        static bool teleportWorks, visualAligned;
        static MokraRooms rooms;
        static MokraPlayer player;
        static MokraMonsterGame game;
        static MokraMonsterSceneVerification(){EditorApplication.update+=Tick;Application.logMessageReceived+=Log;}
        public static void Begin(){
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Already playing");
            errors.Clear();start=connectedAt=0;requested=false;movementStage=0;movementWorks=teleportWorks=visualAligned=false;
            EditorSceneManager.SaveOpenScenes();SessionState.SetBool(Pending,true);EditorApplication.EnterPlaymode();
        }
        static void Log(string message,string trace,LogType type){if(SessionState.GetBool(Pending,false)&&(type==LogType.Exception||type==LogType.Error))errors.Add(message);}
        static void Tick(){
            if(!SessionState.GetBool(Pending,false)||!EditorApplication.isPlaying)return;
            if(start==0){start=EditorApplication.timeSinceStartup;return;}
            double elapsed=EditorApplication.timeSinceStartup-start;
            if(elapsed<4)return;
            rooms=UnityEngine.Object.FindObjectOfType<MokraRooms>();player=UnityEngine.Object.FindObjectOfType<MokraPlayer>();game=UnityEngine.Object.FindObjectOfType<MokraMonsterGame>();
            if(!rooms||!player||!game){SessionState.SetBool(Pending,false);File.WriteAllText("Logs/BecomeMonster/PlayMode.error","Player, rooms or game service missing");EditorApplication.ExitPlaymode();return;}
            if(movementStage==0&&player&&game&&!rooms.InRoom){
                try{teleportWorks=CheckChosenDestinations(game,player);}catch(Exception error){errors.Add(error.ToString());}
            }
            if(movementStage==0&&player&&UnityEngine.InputSystem.Keyboard.current!=null){
                beforeMove=player.transform.position;movementAt=EditorApplication.timeSinceStartup;movementStage=1;
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Keyboard.current,new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.W));
            }
            if(movementStage==1&&EditorApplication.timeSinceStartup-movementAt>.5){
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Keyboard.current,new UnityEngine.InputSystem.LowLevel.KeyboardState());
                movementWorks=player&&Vector3.Distance(beforeMove,player.transform.position)>.25f;movementStage=2;
            }
            if(!requested&&rooms&&rooms.Available&&!rooms.Busy){requested=true;rooms.QuickJoin();}
            if(rooms&&rooms.InRoom&&connectedAt==0)connectedAt=EditorApplication.timeSinceStartup;
            if(elapsed<55&&(connectedAt==0||EditorApplication.timeSinceStartup-connectedAt<3))return;
            try{
                var binding=player?player.GetComponent<MokraTrackedAvatarBinding>():null;
                var body=binding&&binding.locomotion?binding.locomotion.bodyCollider:null;
                bool floor=player&&Physics.Raycast(player.head.position,Vector3.down,out _,2.2f,1,QueryTriggerInteraction.Ignore);
                bool height=player&&player.head.position.y>1.3f&&player.head.position.y<2.1f;
                bool joined=rooms&&rooms.InRoom&&rooms.RoomMode=="BecomeMonster";
                var visual=UnityEngine.Object.FindObjectsOfType<MokraMonsterRigAlignment>().FirstOrDefault(item=>item.avatar&&item.trackedHead==player.head);
                if(visual){visual.Align();visualAligned=Vector3.Distance((visual.avatar.eyeL.position+visual.avatar.eyeR.position)*.5f,player.head.position)<.02f;}
                MokraMonsterSceneSetup.Capture();
                File.WriteAllText("Logs/BecomeMonster/PlayMode.json",JsonConvert.SerializeObject(new{
                    passed=errors.Count==0&&height&&floor&&joined&&movementWorks&&teleportWorks&&visualAligned,joined,movementWorks,teleportWorks,visualAligned,queue=rooms?rooms.matchmakingMode:"missing",mode=rooms?rooms.RoomMode:"",status=rooms?rooms.Status:"missing",identityVerified=rooms&&rooms.PlayFabNetworkAuthenticated,
                    playerFits=height&&floor,head=player?V(player.head.position):null,rig=player?V(player.transform.position):null,body=body?new{center=V(body.bounds.center),size=V(body.bounds.size)}:null,
                    phase=game?game.Current.phase.ToString():"missing",maps=game?game.PlayableMaps().Count:0,errors=errors.Distinct().ToArray()
                },Formatting.Indented));
            }catch(Exception e){File.WriteAllText("Logs/BecomeMonster/PlayMode.error",e.ToString());}
            SessionState.SetBool(Pending,false);if(rooms){if(rooms.InRoom&&!rooms.Busy)rooms.Leave();else if(rooms.Busy&&!rooms.InRoom)rooms.Cancel();}EditorApplication.ExitPlaymode();
        }
        static bool CheckChosenDestinations(MokraMonsterGame controller,MokraPlayer local){
            var oldCatalog=controller.catalog;var oldDestinations=controller.mapDestinations;
            var temp=new GameObject("Temporary teleport verification");var catalog=ScriptableObject.CreateInstance<MokraMonsterCatalog>();
            void Require(bool value,string message){if(!value)throw new InvalidOperationException(message);}
            Transform Point(string name,Vector3 position,float yaw){var point=new GameObject(name).transform;point.SetParent(temp.transform);point.SetPositionAndRotation(position,Quaternion.Euler(0,yaw,0));return point;}
            void Apply()=>typeof(MokraMonsterGame).GetMethod("ApplyLocalState",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(controller,null);
            try{
                var a=Point("Map A chosen point",new Vector3(20,.08f,0),40);var b=Point("Map B chosen point",new Vector3(40,.08f,0),80);var monster=Point("Map B monster point",new Vector3(42,.08f,0),100);
                catalog.maps=new[]{new MokraMonsterCatalog.Map{id="verify_a",title="A"},new MokraMonsterCatalog.Map{id="verify_b",title="B"},new MokraMonsterCatalog.Map{id="verify_lobby",title="Lobby"}};
                controller.catalog=catalog;controller.mapDestinations=new[]{new MokraMonsterDestination{mapId="verify_a",playerTeleportPoint=a},new MokraMonsterDestination{mapId="verify_b",playerTeleportPoint=b,monsterTeleportPoint=monster},new MokraMonsterDestination{mapId="verify_lobby",playerTeleportPoint=controller.lobbySpawn}};
                Require(controller.PlayableMaps().Count==2&&!controller.CanPlayMap("verify_lobby"),"Lobby must not become a round map");
                controller.Current.phase=MokraMonsterGame.Phase.Round;controller.Current.map="verify_a";controller.Current.round++;controller.Current.participants=new[]{controller.LocalActor};controller.Current.caught=Array.Empty<int>();controller.Current.monster=999;
                Apply();Require(Vector3.Distance(local.transform.position,a.position)<.01f,"Map A must use the user's exact point");Require(Quaternion.Angle(local.transform.rotation,a.rotation)<.1f,"Chosen arrival rotation must be used");
                Require(controller.LoadedMap.GetComponentsInChildren<Renderer>().Length==0,"Map geometry must not be cloned");
                controller.Current.map="verify_b";Apply();Require(Vector3.Distance(local.transform.position,b.position)<.01f,"Map B must use its independent point");
                controller.Current.monster=controller.LocalActor;controller.Current.round++;Apply();Require(Vector3.Distance(local.transform.position,monster.position)<.01f,"Optional monster arrival point must be used");
                controller.Current.phase=MokraMonsterGame.Phase.Results;Apply();Require(Vector3.Distance(local.transform.position,controller.lobbySpawn.position)<.01f,"Results must return the player to the lobby");
                Require(a.gameObject.activeSelf&&b.gameObject.activeSelf&&a.position.x==20&&b.position.x==40,"Original chosen points must remain active and unmoved");
                return true;
            }finally{
                controller.Current.phase=MokraMonsterGame.Phase.Waiting;controller.Current.map="";controller.Current.monster=0;controller.Current.participants=controller.Current.caught=Array.Empty<int>();controller.Current.deadline=0;
                Apply();controller.catalog=oldCatalog;controller.mapDestinations=oldDestinations;
                local.Teleport(controller.lobbySpawn.position,controller.lobbySpawn.rotation);temp.SetActive(false);UnityEngine.Object.Destroy(temp);UnityEngine.Object.Destroy(catalog);
            }
        }
        static float[] V(Vector3 value)=>new[]{value.x,value.y,value.z};
    }
}
