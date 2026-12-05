using System;
using System.Collections.Generic;
using UnityEngine;
#if PHOTON_UNITY_NETWORKING
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
#endif
namespace Mokra {
    public sealed partial class MokraRooms {
        [Header("VR friend interactions")]
        public bool friendPlayFight=true;
        [Range(1,5)]public float minimumHitSpeed=2;
        [Range(.3f,2)]public float hitCooldown=.8f;
#if PHOTON_UNITY_NETWORKING
        const byte HitRequest=75,Knockdown=76;
        const string PlayFightKey="mokra-playfight";
        readonly HashSet<string> playFriends=new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<int,float> receivedHits=new Dictionary<int,float>();
        string friendAccount,publishedFriends="";float nextFriends,nextConsent,nextStrike,nextDown;
        readonly Vector3[] previousHands=new Vector3[2];bool sampledHands;
        public bool CanPlayFight(MokraRemoteRig peer){
            if(!friendPlayFight||!PlayFabNetworkAuthenticated||!peer||!peer.HasFreshPose||string.IsNullOrEmpty(peer.UserId)||!playFriends.Contains(peer.UserId)||!PhotonNetwork.InRoom)return false;
            if(services&&services.IsBlocked(peer.UserId))return false;
            var owner=PhotonNetwork.CurrentRoom.GetPlayer(peer.ActorNumber);
            var consenting=owner?.CustomProperties[PlayFightKey] as string[];
            return consenting!=null&&Array.IndexOf(consenting,PhotonNetwork.LocalPlayer.UserId)>=0;
        }
        void UpdatePlayFight(){
            var account=loadout?loadout.account:null;string id=account&&account.IsReady?account.PlayFabId:null;
            if(friendAccount!=id){friendAccount=id;playFriends.Clear();receivedHits.Clear();publishedFriends="";nextFriends=0;sampledHands=false;}
            if(id!=null&&PlayFabNetworkAuthenticated&&Time.unscaledTime>=nextFriends){
                nextFriends=Time.unscaledTime+30;string request=id;playFriends.Clear();
                account.ReadApplication("Friends","",(data,error)=>{
                    if(!this||friendAccount!=request)return;playFriends.Clear();
                    if(error==null&&data?["Friends"] is Newtonsoft.Json.Linq.JArray list)
                        foreach(var item in list){string friend=(string)item["FriendPlayFabId"];if(!string.IsNullOrEmpty(friend))playFriends.Add(friend);}
                    nextConsent=0;
                });
            }
            if(Time.unscaledTime>=nextConsent){
                nextConsent=Time.unscaledTime+1;
                var allowed=new List<string>();
                if(friendPlayFight&&PlayFabNetworkAuthenticated)foreach(var peer in PhotonNetwork.PlayerListOthers)if(!string.IsNullOrEmpty(peer.UserId)&&playFriends.Contains(peer.UserId)&&(!services||!services.IsBlocked(peer.UserId)))allowed.Add(peer.UserId);
                allowed.Sort(StringComparer.Ordinal);string key=string.Join("|",allowed);
                if(key!=publishedFriends||!(PhotonNetwork.LocalPlayer.CustomProperties[PlayFightKey] is string[])){
                    PhotonNetwork.LocalPlayer.SetCustomProperties(new ExitGames.Client.Photon.Hashtable{[PlayFightKey]=allowed.ToArray()});publishedFriends=key;
                }
            }
            if(!player||!player.TrackingReady||!Application.isFocused||Time.deltaTime<=0||Time.deltaTime>.12f){sampledHands=false;return;}
            for(int hand=0;hand<2;hand++){
                var raw=hand==0?player.leftHand:player.rightHand;Vector3 local=raw.localPosition;
                Vector3 velocity=sampledHands?raw.parent.TransformVector(local-previousHands[hand])/Time.deltaTime:Vector3.zero;
                previousHands[hand]=local;
                if(!sampledHands||velocity.magnitude<minimumHitSpeed||velocity.magnitude>15||Time.unscaledTime<nextStrike||player.GetHeld(hand==0))continue;
                foreach(var peer in peers.Values){
                    if(!CanPlayFight(peer)||!peer.TryGrabPoint(raw.position,.08f,true,out var target,out var point))continue;
                    if(Vector3.Dot(velocity,point-raw.position)<-.05f||Physics.Linecast(player.head.position,point,player.handSurfaces,QueryTriggerInteraction.Ignore))continue;
                    nextStrike=Time.unscaledTime+hitCooldown;
                    PhotonNetwork.RaiseEvent(HitRequest,new object[]{(byte)hand,point,Vector3.ClampMagnitude(velocity,4)},new RaiseEventOptions{TargetActors=new[]{peer.ActorNumber}},SendOptions.SendReliable);
                    MokraHaptics.Pulse(hand==0,.3f,.045f);break;
                }
            }
            sampledHands=true;
        }
        MokraAvatarRagdoll LocalRagdoll(){var binding=player?player.GetComponent<MokraTrackedAvatarBinding>():null;return binding&&binding.avatar?binding.avatar.GetComponent<MokraAvatarRagdoll>():null;}
        void ReceivePlayFight(EventData data){
            if(data.Code!=HitRequest&&data.Code!=Knockdown)return;
            if(!PhotonNetwork.InRoom||data.Sender==PhotonNetwork.LocalPlayer.ActorNumber||!peers.TryGetValue(data.Sender,out var sender)||!sender||!sender.HasFreshPose)return;
            if(data.Code==Knockdown){
                if(!(data.CustomData is Vector3 push)||!FiniteImpact(push)||push.magnitude>4)return;
                int key=-data.Sender;if(receivedHits.TryGetValue(key,out float next)&&Time.unscaledTime<next)return;receivedHits[key]=Time.unscaledTime+2;
                var rag=sender.avatar?sender.avatar.GetComponent<MokraAvatarRagdoll>():null;if(rag)rag.KnockDown(push);return;
            }
            if(!CanPlayFight(sender)||!player||!player.TrackingReady||Time.unscaledTime<nextDown||!(data.CustomData is object[] packet)||packet.Length!=3||!(packet[0] is byte hand)||hand>1||!(packet[1] is Vector3 point)||!FiniteImpact(point)||!(packet[2] is Vector3 impulse)||!FiniteImpact(impulse)||impulse.magnitude>4||impulse.magnitude<minimumHitSpeed)return;
            if(receivedHits.TryGetValue(data.Sender,out float after)&&Time.unscaledTime<after)return;
            var source=hand==0?sender.leftHand:sender.rightHand;
            if(!source||(source.position-point).sqrMagnitude>.25f)return;
            Vector3 torso=player.head.position-Vector3.up*.35f;
            bool close=(point-player.head.position).sqrMagnitude<.2f||(point-torso).sqrMagnitude<.3f||(point-player.leftHand.position).sqrMagnitude<.09f||(point-player.rightHand.position).sqrMagnitude<.09f;
            if(!close||Physics.Linecast(source.position,point,player.handSurfaces,QueryTriggerInteraction.Ignore))return;
            var local=LocalRagdoll();if(!local||!local.KnockDown(impulse.normalized*2))return;
            receivedHits[data.Sender]=Time.unscaledTime+hitCooldown;nextDown=Time.unscaledTime+3;
            PhotonNetwork.RaiseEvent(Knockdown,impulse.normalized*2,new RaiseEventOptions{Receivers=ReceiverGroup.Others},SendOptions.SendReliable);
        }
#else
        public bool CanPlayFight(MokraRemoteRig peer)=>false;
#endif
    }
}
