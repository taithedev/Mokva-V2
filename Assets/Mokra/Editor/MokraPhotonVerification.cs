using System;
using System.Collections.Generic;
using System.IO;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using UnityEditor;
using UnityEngine;
using Hashtable=ExitGames.Client.Photon.Hashtable;

namespace Mokra {
    [InitializeOnLoad]
    public static class MokraPhotonVerification {
        static Client first,second,voice;static double start;static bool running,secondStarted,voiceStarted;static string room;static readonly List<string> faults=new List<string>();
        static MokraPhotonVerification(){EditorApplication.update+=Tick;}
        #region Verification
        [MenuItem("Mokra/Player/Verify Photon Applications Without PlayFab")]
        public static void Begin(){
            if(running)return;faults.Clear();room="mokra-VFY"+Guid.NewGuid().ToString("N").Substring(0,10);start=EditorApplication.timeSinceStartup;secondStarted=voiceStarted=false;running=true;
            first=new Client(false,false);first.Connect(MokraData.Current.photonRealtimeId);second=new Client(true,false);voice=new Client(false,true);
        }
        static void Tick(){
            if(!running)return;first.client.Service();second.client.Service();voice.client.Service();
            if(first.joined&&!secondStarted){secondStarted=true;second.Connect(MokraData.Current.photonRealtimeId);}
            if(first.joined&&!voiceStarted){voiceStarted=true;voice.Connect(MokraData.Current.photonVoiceId);}
            if(first.joined&&second.joined){first.client.OpRaiseEvent(71,new float[]{0,1.6f,0,0,0,0,1,-.3f,1.2f,.4f,0,0,0,1,.3f,1.2f,.4f,0,0,0,1,0,0,0,0,0,0},RaiseEventOptions.Default,SendOptions.SendUnreliable);second.client.OpRaiseEvent(73,new byte[24],RaiseEventOptions.Default,SendOptions.SendReliable);}
            if(first.faces>0&&second.poses>0&&voice.joined||faults.Count>0||EditorApplication.timeSinceStartup-start>35){
                running=false;var report=new{realtimeFirstJoined=first.joined,realtimeLateJoiner=second.joined,poseReceived=second.poses>0,faceReceived=first.faces>0,colorReceived=second.color,voiceAppJoined=voice.joined,faults=faults.ToArray(),authentication="Explicit unverified transport test only. Game session still requires PlayFab access."};
                File.WriteAllText("Logs/MokraPhotonVerification.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));first.client.Disconnect();second.client.Disconnect();voice.client.Disconnect();
            }
        }
        sealed class Client:IConnectionCallbacks,IMatchmakingCallbacks,IOnEventCallback,IInRoomCallbacks {
            public readonly LoadBalancingClient client=new LoadBalancingClient();readonly bool joining,isVoice;public bool joined,color;public int poses,faces;
            public Client(bool join,bool voice){joining=join;isVoice=voice;client.ClientType=voice?ClientAppType.Voice:ClientAppType.Realtime;client.AddCallbackTarget(this);}
            public void Connect(string app){client.AuthValues=new AuthenticationValues("unverified-test-"+Guid.NewGuid().ToString("N")){AuthType=CustomAuthenticationType.None};if(!client.ConnectUsingSettings(new AppSettings{AppIdRealtime=isVoice?null:app,AppIdVoice=isVoice?app:null,AppVersion=MokraData.Current.photonAppVersion+"_"+PhotonNetwork.PunVersion,FixedRegion=MokraData.Current.photonRegion}))faults.Add("Connection start failed");}
            public void OnConnectedToMaster(){if(joining)client.OpJoinRoom(new EnterRoomParams{RoomName=room});else client.OpCreateRoom(new EnterRoomParams{RoomName=room,RoomOptions=new RoomOptions{IsVisible=false,MaxPlayers=3,EmptyRoomTtl=0,PublishUserId=true}});}
            public void OnJoinedRoom(){joined=true;if(!joining)client.LocalPlayer.SetCustomProperties(new Hashtable{["mokra-color"]=0x369});else foreach(var peer in client.CurrentRoom.Players.Values)if(!peer.IsLocal&&peer.CustomProperties["mokra-color"] is int value&&value==0x369)color=true;}
            public void OnPlayerPropertiesUpdate(Player peer,Hashtable changed){if(!peer.IsLocal&&peer.CustomProperties["mokra-color"] is int value&&value==0x369)color=true;}
            public void OnEvent(EventData e){if(e.Code==71&&e.CustomData is float[] pose&&pose.Length==27)poses++;if(e.Code==73&&e.CustomData is byte[] face&&face.Length==24)faces++;}
            public void OnConnected(){} public void OnDisconnected(DisconnectCause cause){if(running&&cause!=DisconnectCause.DisconnectByClientLogic)faults.Add((isVoice?"Voice":"Realtime")+": "+cause);} public void OnRegionListReceived(RegionHandler region){} public void OnCustomAuthenticationResponse(Dictionary<string,object> data){} public void OnCustomAuthenticationFailed(string message){faults.Add("Photon authentication: "+message);}
            public void OnFriendListUpdate(List<FriendInfo> friends){}public void OnCreatedRoom(){}public void OnCreateRoomFailed(short code,string message){faults.Add(code+": "+message);}public void OnJoinRoomFailed(short code,string message){faults.Add(code+": "+message);}public void OnJoinRandomFailed(short code,string message){faults.Add(code+": "+message);}public void OnLeftRoom(){}public void OnPlayerEnteredRoom(Player player){}public void OnPlayerLeftRoom(Player player){}public void OnRoomPropertiesUpdate(Hashtable changes){}public void OnMasterClientSwitched(Player player){}
        }
        #endregion
    }
}
