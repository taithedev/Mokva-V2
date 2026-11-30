using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using UnityEditor;
using UnityEngine;
using Hashtable=ExitGames.Client.Photon.Hashtable;

namespace Mokra {
    [InitializeOnLoad]
    public static class MokraIntegrationVerification {
        static readonly List<string> errors=new List<string>();
        static readonly List<string> checks=new List<string>();
        static double started,phaseStarted;static int phase;static bool joined,voiceJoined,remoteSeen,peerPoseReceived,captured;static string detail="";
        static LoadBalancingClient peer;static PeerCallbacks callbacks;
        static MokraWardrobe terminal;static int menuPhase;static double menuAt;
        static MokraIntegrationVerification(){EditorApplication.update+=Tick;Application.logMessageReceived+=Log;}
        [MenuItem("Mokra/Player/Verify Integrated Player and OS")]
        public static void Begin(){
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode first");
            errors.Clear();VerifyData();File.WriteAllText("Logs/MokraDataTests.txt",string.Join("\n",checks));
            SessionState.SetBool("MokraFullVerification",true);EditorApplication.isPlaying=true;
        }
        static void Require(bool condition,string name){if(!condition)throw new InvalidOperationException(name);checks.Add(name);}
        static void VerifyData(){
            checks.Clear();
            Require(MokraData.Current.photonRealtimeId=="a6463ef1-d690-4f23-bc8d-c5fa7880481b"&&MokraData.Current.photonVoiceId=="737d4939-a12e-40e1-ae69-52906518f861","Original Photon IDs preserved");
            Require(MokraData.Current.photonAuthentication==MokraPhotonAuthentication.PermittedUnverified,"Explicit permitted authentication mode");
            Require(MokraPlayFab.TryCloudResult(new Newtonsoft.Json.Linq.JObject{["Success"]=true,["Role"]="Owner"},out var role,out _)&&(string)role["Role"]=="Owner","Actual uppercase Success response parses");
            Require(!MokraPlayFab.TryCloudResult(new Newtonsoft.Json.Linq.JObject{["ok"]=true},out _,out _),"Outdated CloudScript response rejected");
            for(int r=0;r<16;r++)for(int g=0;g<16;g++)for(int b=0;b<16;b++){
                var color=new Newtonsoft.Json.Linq.JObject{["R"]=r,["G"]=g,["B"]=b};if(!MokraServices.TryColor(color,out int packed)||packed!=((r<<8)|(g<<4)|b))throw new InvalidOperationException("RGB round trip");
            }
            checks.Add("4096 RGB round trips");
            Require(!MokraServices.TryColor(new Newtonsoft.Json.Linq.JObject{["R"]=16,["G"]=0,["B"]=0},out _),"Invalid incoming color rejected");
            var nested=new Newtonsoft.Json.Linq.JObject{["Notice"]=new Newtonsoft.Json.Linq.JObject{["title"]="SDK contract",["sound"]=true},["Pose"]=new Newtonsoft.Json.Linq.JArray(1,2,3,0,0,0,1)};
            var serializer=PlayFab.PluginManager.GetPlugin<PlayFab.ISerializerPlugin>(PlayFab.PluginContract.PlayFab_Serializer);
            var request=new PlayFab.ClientModels.ExecuteCloudScriptRequest{FunctionName="MokraControlAction",FunctionParameter=MokraPlayFab.PrepareCloudArguments(nested)};
            var serialized=Newtonsoft.Json.Linq.JObject.Parse(serializer.SerializeObject(request));
            Require((string)serialized["FunctionParameter"]?["Notice"]?["title"]=="SDK contract"&&(bool?)serialized["FunctionParameter"]?["Notice"]?["sound"]==true&&serialized["FunctionParameter"]?["Pose"] is Newtonsoft.Json.Linq.JArray pose&&pose.Count==7,"Installed Legacy SDK preserves nested announcement objects, booleans and pose arrays");
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();var roots=scene.GetRootGameObjects();
            Require(roots.SelectMany(r=>r.GetComponentsInChildren<MokraWardrobe>(true)).Any(t=>t.name=="Mokra Spawn Screen"&&t.canvas&&t.services&&t.loadout&&t.rooms&&t.display),"Physical terminal fully wired");
            var remote=AssetDatabase.LoadAssetAtPath<GameObject>(MokraWorkshopAssets.RemotePath);
            Require(remote&&!remote.GetComponentInChildren<Camera>(true)&&!remote.GetComponentInChildren<AudioListener>(true)&&!remote.GetComponentInChildren<Rigidbody>(true),"Remote prefab has no local cameras or physics");
        }
        static void Log(string text,string trace,LogType type){if(SessionState.GetBool("MokraFullVerification",false)&&(type==LogType.Error||type==LogType.Exception))errors.Add(text);}
        static void Tick(){
            if(!SessionState.GetBool("MokraFullVerification",false)||!EditorApplication.isPlaying)return;
            if(started==0){started=phaseStarted=EditorApplication.timeSinceStartup;}
            try {
                peer?.Service();
                var rooms=UnityEngine.Object.FindObjectOfType<MokraRooms>();var services=UnityEngine.Object.FindObjectOfType<MokraServices>();var account=services?services.account:null;
                if(rooms&&rooms.InRoom){var link=rooms.GetComponent<MokraVoiceLink>();voiceJoined=link&&link.Client.InRoom;}
                if(!terminal)terminal=UnityEngine.Object.FindObjectsOfType<MokraWardrobe>().FirstOrDefault(t=>!t.portable);
                if(phase==0&&services&&services.ConfigLoaded){
                    checks.Add("Existing account color read without mutation: "+services.PackedColor);checks.Add("Live Legacy GetMokraConfig: "+services.AccessStatus+", role "+services.Role);
                    terminal=UnityEngine.Object.FindObjectsOfType<MokraWardrobe>().FirstOrDefault(t=>!t.portable);phase=1;phaseStarted=EditorApplication.timeSinceStartup;
                    if(services.CanPlay)rooms.Create("VFY"+UnityEngine.Random.Range(100000,999999),"Integration verification",true,"Explore");
                }
                if(phase==1&&rooms&&rooms.InRoom){
                    joined=true;checks.Add("Live private PUN room joined with unverified session identity");
                    peer=new LoadBalancingClient();callbacks=new PeerCallbacks(peer,rooms.RoomId);peer.AddCallbackTarget(callbacks);peer.AuthValues=new AuthenticationValues("verification-"+Guid.NewGuid().ToString("N")){AuthType=CustomAuthenticationType.None};
                    peer.ConnectUsingSettings(new AppSettings{AppIdRealtime=MokraData.Current.photonRealtimeId,AppVersion=PhotonNetwork.AppVersion,FixedRegion=MokraData.Current.photonRegion});
                    phase=2;phaseStarted=EditorApplication.timeSinceStartup;
                }
                if(phase==2&&peer!=null&&peer.InRoom){
                    var player=rooms.player;var packet=new float[27];Write(packet,0,player.head,Vector3.right);Write(packet,7,player.leftHand,Vector3.right);Write(packet,14,player.rightHand,Vector3.right);
                    peer.OpRaiseEvent(71,packet,RaiseEventOptions.Default,SendOptions.SendUnreliable);
                    var remote=rooms.AvatarFor(peer.LocalPlayer.UserId);remoteSeen=remote;
                    var voice=rooms.GetComponent<MokraVoiceLink>();voiceJoined=voice&&voice.Client.InRoom;
                    peerPoseReceived=callbacks.poses>0;
                    if(remoteSeen&&peerPoseReceived&&EditorApplication.timeSinceStartup-phaseStarted>4){
                        checks.Add("Second live Photon client joined as late joiner and exchanged poses");
                        checks.Add("Remote visual tracking received by main client");
                        phase=3;phaseStarted=EditorApplication.timeSinceStartup;
                    }
                }
                if(!captured&&terminal&&EditorApplication.timeSinceStartup-started>5){CapturePages(terminal);captured=true;}
                if(captured&&menuPhase==0){UnityEngine.Object.FindObjectOfType<MokraOSMenu>().Close();UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Keyboard.current,new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Escape));menuPhase=1;menuAt=EditorApplication.timeSinceStartup;}
                if(menuPhase==1&&EditorApplication.timeSinceStartup-menuAt>.4){if(!MokraOSMenu.IsOpen)errors.Add("Escape input action did not open menu");else checks.Add("Input System Escape opened portable menu");UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Keyboard.current,new UnityEngine.InputSystem.LowLevel.KeyboardState());menuPhase=2;menuAt=EditorApplication.timeSinceStartup;}
                if(menuPhase==2&&EditorApplication.timeSinceStartup-menuAt>.4){UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Keyboard.current,new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Escape));menuPhase=3;menuAt=EditorApplication.timeSinceStartup;}
                if(menuPhase==3&&EditorApplication.timeSinceStartup-menuAt>.4){if(MokraOSMenu.IsOpen)errors.Add("Escape input action did not close menu");else checks.Add("Input System Escape closed portable menu");UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Keyboard.current,new UnityEngine.InputSystem.LowLevel.KeyboardState());menuPhase=4;}
                if(menuPhase==4&&(phase==3&&(voiceJoined||EditorApplication.timeSinceStartup-phaseStarted>8)||account&&account.State==MokraPlayFab.AccountState.Failed&&captured)){Finish(rooms,services,account);return;}
                if(EditorApplication.timeSinceStartup-started>70){detail=rooms?rooms.Status:account?account.Status:"No active services";Finish(rooms,services,account);}
            } catch(Exception error){errors.Add(error.ToString());Finish(UnityEngine.Object.FindObjectOfType<MokraRooms>(),UnityEngine.Object.FindObjectOfType<MokraServices>(),UnityEngine.Object.FindObjectOfType<MokraPlayFab>());}
        }
        static void Write(float[] packet,int i,Transform target,Vector3 offset){Vector3 p=target.position+offset;Quaternion q=target.rotation;packet[i]=p.x;packet[i+1]=p.y;packet[i+2]=p.z;packet[i+3]=q.x;packet[i+4]=q.y;packet[i+5]=q.z;packet[i+6]=q.w;}
        static void CapturePages(MokraWardrobe screen){
            MokraTerminalVerification.CheckKeyboard(screen,checks);
            var canvas=screen.canvas;var camera=new GameObject("UI verification camera").AddComponent<Camera>();camera.enabled=false;camera.stereoTargetEye=StereoTargetEyeMask.None;
            camera.transform.SetPositionAndRotation(canvas.transform.position-canvas.transform.forward*2,canvas.transform.rotation);camera.orthographic=true;camera.orthographicSize=canvas.GetComponent<RectTransform>().rect.height*canvas.transform.lossyScale.y*.5f;
            camera.cullingMask=1<<5;camera.clearFlags=CameraClearFlags.SolidColor;camera.nearClipPlane=.01f;camera.farClipPlane=4;
            var target=new RenderTexture(1200,680,24);target.Create();camera.targetTexture=target;var original=screen.viewCamera;screen.viewCamera=camera;
            foreach(var page in new[]{MokraOS.Screen.Home,MokraOS.Screen.Customization,MokraOS.Screen.Account,MokraOS.Screen.Announcements,MokraOS.Screen.Rooms}){
                screen.OpenScreen(page);screen.SendMessage("Update");screen.SendMessage("LateUpdate",SendMessageOptions.DontRequireReceiver);Canvas.ForceUpdateCanvases();
                var portrait=typeof(MokraWardrobe).GetField("portrait",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(screen);
                if(portrait!=null){var portraitCamera=(Camera)portrait.GetType().GetField("camera",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(portrait);portraitCamera.Render();}
                camera.Render();
                var previous=RenderTexture.active;RenderTexture.active=target;var image=new Texture2D(1200,680,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1200,680),0,0);image.Apply();File.WriteAllBytes("Logs/MokraOS-"+page+".png",image.EncodeToPNG());RenderTexture.active=previous;UnityEngine.Object.Destroy(image);
            }
            MokraTerminalVerification.CaptureControl(screen,camera,target,checks);
            screen.viewCamera=original;MokraTerminalVerification.CaptureTerminal(screen);screen.OpenScreen(MokraOS.Screen.Home);camera.targetTexture=null;target.Release();UnityEngine.Object.Destroy(target);UnityEngine.Object.Destroy(camera.gameObject);
        }
        static void Finish(MokraRooms rooms,MokraServices services,MokraPlayFab account){
            SessionState.SetBool("MokraFullVerification",false);
            var binding=UnityEngine.Object.FindObjectOfType<MokraTrackedAvatarBinding>();
            if(binding){checks.Add("Official model: "+binding.face.meshes.Length+" skinned meshes; "+binding.face.meshes.Where(m=>m&&m.sharedMesh).Sum(m=>m.sharedMesh.blendShapeCount)+" preserved blend shapes");checks.Add("Desktop head position: "+binding.proxy.head.position+"; collider: "+binding.locomotion.bodyCollider.bounds);}
            if(binding){
                float eyeError=Vector3.Distance(binding.proxy.head.position,(binding.avatar.eyeL.position+binding.avatar.eyeR.position)*.5f);
                float leftError=Vector3.Distance(binding.avatar.leftArm.tip.position,binding.leftTarget.position),rightError=Vector3.Distance(binding.avatar.rightArm.tip.position,binding.rightTarget.position);
                checks.Add("Eye alignment error: "+eyeError+"m; left/right wrist errors: "+leftError+"/"+rightError+"m");
                if(eyeError>.03f||leftError>.25f||rightError>.25f||Vector3.Dot(binding.avatar.transform.up,Vector3.up)<.95f)errors.Add("Tracked model alignment failed");
                if(binding.proxy.Locomotion)errors.Add("Conflicting Gorilla locomotion component on Aylyn proxy");
            }
            var report=new {errors=errors.Distinct().ToArray(),checks=checks.ToArray(),joined,voiceJoined,remoteSeen,peerPoseReceived,accountDataWriteTest="Not performed to preserve player data",detail,accountStatus=account?account.Status:"",cloudStatus=services?services.AccessStatus:"",role=services?services.Role:"",feedback=services?services.Feedback:"",cameras=UnityEngine.Object.FindObjectsOfType<Camera>().Count(c=>c.enabled&&c.targetTexture==null),listeners=UnityEngine.Object.FindObjectsOfType<AudioListener>().Count(c=>c.enabled)};
            File.WriteAllText("Logs/MokraIntegrationVerification.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));
            peer?.Disconnect();if(rooms&&rooms.InRoom)rooms.Leave();EditorApplication.isPlaying=false;
        }
        sealed class PeerCallbacks : IConnectionCallbacks,IMatchmakingCallbacks,IOnEventCallback {
            readonly LoadBalancingClient client;readonly string room;public int poses;
            public PeerCallbacks(LoadBalancingClient client,string room){this.client=client;this.room=room;}
            public void OnConnectedToMaster()=>client.OpJoinRoom(new EnterRoomParams{RoomName=room});
            public void OnJoinedRoom()=>client.LocalPlayer.SetCustomProperties(new Hashtable{["mokra-color"]=0x369,["mokra-outfit-1"]=new[]{"","","","",""}});
            public void OnEvent(EventData data){if(data.Code==71)poses++;}
            public void OnConnected(){} public void OnDisconnected(DisconnectCause cause){} public void OnRegionListReceived(RegionHandler handler){} public void OnCustomAuthenticationResponse(Dictionary<string,object> data){} public void OnCustomAuthenticationFailed(string message){errors.Add("Second client auth: "+message);}
            public void OnFriendListUpdate(List<FriendInfo> friends){} public void OnCreatedRoom(){} public void OnCreateRoomFailed(short code,string message){errors.Add(message);} public void OnJoinRoomFailed(short code,string message){errors.Add(message);} public void OnJoinRandomFailed(short code,string message){errors.Add(message);} public void OnLeftRoom(){}
        }
    }
}


