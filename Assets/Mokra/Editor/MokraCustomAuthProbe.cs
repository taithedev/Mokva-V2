using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Photon.Realtime;
using UnityEditor;
using UnityEngine;
namespace Mokra {
    [InitializeOnLoad] public static class MokraCustomAuthProbe {
        static readonly List<Probe> clients=new List<Probe>();static double started;static bool requested;static string identity;
        static MokraCustomAuthProbe(){EditorApplication.update+=Tick;}
        public static void Begin(){if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode first");SessionState.SetBool("MokraCustomProbe",true);EditorApplication.isPlaying=true;}
        static void Tick(){if(!SessionState.GetBool("MokraCustomProbe",false)||!EditorApplication.isPlaying)return;if(started==0)started=EditorApplication.timeSinceStartup;
            foreach(var client in clients)client.client.Service();
            var account=UnityEngine.Object.FindObjectOfType<MokraPlayFab>();
            if(!requested&&account&&account.IsReady){requested=true;identity=account.PlayFabId;foreach(bool voice in new[]{false,true}){var probe=new Probe(voice);clients.Add(probe);string app=voice?MokraData.Current.photonVoiceId:MokraData.Current.photonRealtimeId;typeof(MokraPlayFab).GetMethod("PhotonToken",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(account,new object[]{app,(Action<string,string>)((token,error)=>{if(string.IsNullOrEmpty(token)){probe.error=error??"TokenUnavailable";return;}probe.client.AuthValues=new AuthenticationValues(identity){AuthType=CustomAuthenticationType.Custom};probe.client.AuthValues.AddAuthParameter("username",identity);probe.client.AuthValues.AddAuthParameter("token",token);probe.client.ConnectUsingSettings(new AppSettings{AppIdRealtime=voice?null:app,AppIdVoice=voice?app:null,AppVersion=MokraData.Current.photonAppVersion,FixedRegion=MokraData.Current.photonRegion});})});}}
            if(clients.Count==2&&clients.All(c=>c.ready||c.error!=null)||EditorApplication.timeSinceStartup-started>35){SessionState.SetBool("MokraCustomProbe",false);File.WriteAllText("Logs/MokraCustomAuthProbe.json",Newtonsoft.Json.JsonConvert.SerializeObject(clients.Select(c=>new{application=c.voice?"Voice":"Realtime",connected=c.ready,identityMatched=c.client.UserId==identity,error=c.error}),Newtonsoft.Json.Formatting.Indented));foreach(var c in clients)c.client.Disconnect();EditorApplication.isPlaying=false;}
        }
        sealed class Probe:IConnectionCallbacks {
            public LoadBalancingClient client=new LoadBalancingClient();public bool voice,ready;public string error;
            public Probe(bool isVoice){voice=isVoice;client.ClientType=voice?ClientAppType.Voice:ClientAppType.Realtime;client.AddCallbackTarget(this);}
            public void OnConnectedToMaster(){ready=true;}public void OnConnected(){}public void OnDisconnected(DisconnectCause cause){if(!ready&&cause!=DisconnectCause.DisconnectByClientLogic)error=cause.ToString();}public void OnRegionListReceived(RegionHandler handler){}public void OnCustomAuthenticationResponse(Dictionary<string,object> data){}public void OnCustomAuthenticationFailed(string message){error="CustomAuthenticationFailed";}
        }
    }
}
