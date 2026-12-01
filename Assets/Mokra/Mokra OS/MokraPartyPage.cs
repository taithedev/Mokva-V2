using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace Mokra {
    public sealed partial class MokraWardrobe {
        #region Party
        string partyUser="";
        void PartyPage(){
            Title("PARTY",services&&services.ControlVersion>=7?services.Feedback:"Party service requires the facility update.");
            if(!services||services.ControlVersion<7)return;
            var social=services.ControlState["social"] as JObject;var party=social?["party"] as JObject;
            if(party!=null){
                ui.Label(new Rect(48,230,1080,42),"PARTY MEMBERS",28,color:MokraPanel.Green);
                var members=party["members"] as JArray??new JArray();int row=0;foreach(var item in members.Take(10))ui.Label(new Rect(48,281+row++*30,1080,30),((string)item["actor"]==(string)party["leader"]?"> ":"  ")+(string)item["name"]+" / "+((bool?)item["online"]==true?"ONLINE":"OFFLINE"),23);
                ui.Button(new Rect(48,610,320,48),"LEAVE PARTY",()=>AskConfirmation("LEAVE PARTY?",()=>services.ControlAction("party.leave",new JObject())));
                string room=(string)party["room"]??"";ui.Button(new Rect(400,610,350,48),"JOIN PARTY ROOM",()=>rooms.JoinSharedRoom(room),enabled:room.Length>0&&rooms&&rooms.Available&&!rooms.InRoom&&!rooms.Busy);
                if((string)party["leader"]==Account.PlayFabId)ui.Button(new Rect(780,610,365,48),"SHARE CURRENT ROOM",()=>services.ControlAction("party.room",new JObject()),enabled:rooms&&rooms.InRoom&&!services.Busy);
            }else ui.Label(new Rect(48,236,1080,60),"NOT IN A PARTY",30,color:MokraPanel.Green);
            ui.Button(new Rect(48,171,735,45),"INVITE / "+partyUser,()=>BeginEntry("Invite exact username",partyUser,25,MokraOS.Screen.Party,value=>partyUser=value));
            ui.Button(new Rect(810,171,335,45),"SEND INVITE",()=>Account.ResolvePlayerName(partyUser,(id,name,error)=>{if(error!=null){services.ReportFeedback("Username could not be verified");return;}services.ControlAction("party.invite",new JObject{["TargetPlayFabId"]=id,["ExpectedName"]=name});}),enabled:partyUser.Length>=3&&!services.Busy&&(party==null||(string)party["leader"]==Account.PlayFabId));
            var invites=(social?["invites"] as JArray)?.OfType<JObject>().ToArray()??Array.Empty<JObject>();
            if(party==null)for(int i=0;i<Mathf.Min(invites.Length,4);i++){var invite=invites[i];ui.Label(new Rect(48,320+i*65,540,50),"INVITE FROM "+invite["name"],24);ui.Button(new Rect(620,320+i*65,235,50),"ACCEPT",()=>services.ControlAction("party.accept",new JObject{["InviteId"]=(string)invite["id"]}));ui.Button(new Rect(880,320+i*65,265,50),"DECLINE",()=>services.ControlAction("party.decline",new JObject{["InviteId"]=(string)invite["id"]}));}
        }
        #endregion
    }
}
