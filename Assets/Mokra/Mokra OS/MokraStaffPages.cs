using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace Mokra {
    public sealed partial class MokraWardrobe {
        #region Lobby Inspection
        string inspectSearch="",inspectId="",globalFoundName="",globalFoundId="";bool inspectGlobal,testingFlight;float testingSpeed=1,nextTestingRenew;bool renewTesting;
        void ControlPlayers(){
            ControlEntry(0,"SEARCH USERNAME",inspectSearch,v=>{inspectSearch=v;controlPage=0;},25);
            if(services.Permission("OwnerMenu")){
                ui.Button(new Rect(258,181,420,35),inspectGlobal?"GLOBAL DIRECTORY":"CURRENT LOBBY",()=>{inspectGlobal=!inspectGlobal;controlPage=0;Invalidate();});
                ui.Button(new Rect(713,181,430,35),"FIND EXACT ACCOUNT",()=>Account.ResolvePlayerName(inspectSearch,(id,name,error)=>{globalFoundName=error==null?name:"Account could not be verified";globalFoundId=error==null?id:"";Invalidate();}),enabled:inspectSearch.Length>=3);
            }
            if(inspectGlobal){
                var rows=(services.ControlPanel["players"] as JArray)?.OfType<JObject>().Where(p=>((string)p["name"]??"").IndexOf(inspectSearch,StringComparison.OrdinalIgnoreCase)>=0).ToArray()??Array.Empty<JObject>();controlPage=Mathf.Clamp(controlPage,0,Mathf.Max(0,(rows.Length-1)/5));
                for(int i=0;i<5&&controlPage*5+i<rows.Length;i++){var row=rows[controlPage*5+i];ui.Label(new Rect(258,310+i*48,885,42),(string)row["name"]+" / "+(string)row["role"]+" / ONLINE",23);}
                ui.Label(new Rect(258,558,885,90),globalFoundName+(globalFoundId.Length>0?"\nPRIVATE ACCOUNT / "+globalFoundId:""),20);
            }else{
                var peers=rooms?rooms.Participants.Where(p=>p.name.IndexOf(inspectSearch,StringComparison.OrdinalIgnoreCase)>=0).ToArray():Array.Empty<MokraRooms.Participant>();controlPage=Mathf.Clamp(controlPage,0,Mathf.Max(0,(peers.Length-1)/5));
                for(int i=0;i<5&&controlPage*5+i<peers.Length;i++){var peer=peers[controlPage*5+i];ui.Button(new Rect(258,310+i*48,380,42),peer.name,()=>{inspectId=peer.id;controlUser=peer.name;Invalidate();},inspectId==peer.id);}
                var selected=peers.FirstOrDefault(p=>p.id==inspectId);
                if(selected!=null){
                    ui.Label(new Rect(665,310,478,125),selected.name+" / CONNECTED\n"+(selected.verified?"PRIVATE VERIFIED ID / "+selected.id:"UNVERIFIED CONNECTION")+"\n"+rooms.AppearanceFor(selected.id),20,TextAnchor.UpperLeft);
                    ui.Button(new Rect(665,448,220,45),staffAction=="observe"?"STOP VIEW":"SPECTATE",()=>{staffAction=staffAction=="observe"?"status":"observe";observedPlayer=selected.id;Invalidate();},enabled:services.Permission("Spectate"));
                    ui.Button(new Rect(905,448,238,45),"VISIT REQUEST",()=>ResolveControl("teleport.request",new JObject{["Mode"]="visit",["Reason"]="Moderation visit with consent"}),enabled:services.ControlVersion>=7&&(bool?)services.ControlState["teleportReady"]==true);
                    if(staffAction=="observe"){observation??=new MokraRoomObservation(viewCamera);ui.Picture(new Rect(665,501,478,145),observation.Source);}
                }else ui.Label(new Rect(665,310,478,110),peers.Length==0?"No other lobby players.":"Select a player to inspect.",24);
            }
            ui.Button(new Rect(258,615,180,38),"PREVIOUS",()=>{controlPage=Mathf.Max(0,controlPage-1);Invalidate();},enabled:controlPage>0);
            ui.Button(new Rect(455,615,180,38),"NEXT",()=>{controlPage++;Invalidate();});
        }
        #endregion
        #region Testing Abilities and Consent
        void ControlPowers(){
            bool testing=(bool?)services.ControlState["testingAccess"]==true&&services.ControlVersion>=7;
            ui.Label(new Rect(258,237,885,75),testing?"VERIFIED TESTING ENVIRONMENT":"Enter an authorized, verified testing room to use movement powers.",24,TextAnchor.UpperLeft,color:MokraPanel.Orange);
            ui.Button(new Rect(258,330,420,50),testingFlight?"FLIGHT REQUEST / ON":"FLIGHT REQUEST / OFF",()=>{testingFlight=!testingFlight;GrantTesting();},testingFlight,testing);
            ui.Button(new Rect(713,330,430,50),"SPEED / "+testingSpeed.ToString("F1"),()=>{testingSpeed=testingSpeed>=2?1:testingSpeed+.25f;GrantTesting();},enabled:testing);
            ui.Button(new Rect(258,400,420,50),"TEMPORARY PLATFORM",()=>services.ControlAction("platform",new JObject{["Pose"]=ControlPose(player.transform.position+Vector3.ProjectOnPlane(player.head.forward,Vector3.up).normalized*.8f+Vector3.up*.05f,Quaternion.identity),["Quantity"]=1}),enabled:testing&&!services.Busy);
            ui.Button(new Rect(713,400,430,50),"CLEAR TEST ROOM",()=>AskConfirmation("REMOVE TEST ROOM OBJECTS?",()=>services.ControlAction("cleanup",new JObject{["Reason"]="Authorized testing cleanup"})),enabled:testing&&!services.Busy);
            ControlEntry(4,"CONSENTING PLAYER",controlUser,v=>controlUser=v,25);
            ui.Button(new Rect(258,552,420,50),"REQUEST PLAYER VISIT",()=>ResolveControl("teleport.request",new JObject{["Mode"]="bring",["Reason"]="Consensual staff testing"}),enabled:(bool?)services.ControlState["teleportReady"]==true&&!services.Busy);
            ui.Button(new Rect(713,552,430,50),"STOP TEST LEASE",()=>{renewTesting=false;testingFlight=false;testingSpeed=1;GrantTesting();renewTesting=false;},enabled:testing);
            ui.Label(new Rect(258,620,885,35),"FLIGHT / STICK OR WASD, BUTTONS OR SPACE/CTRL",18);
            ui.Button(new Rect(258,665,885,35),"TELEPORT / OP / PUNCH",()=>{controlTab="mods";controlPage=0;Invalidate();});
        }
        void GrantTesting(){renewTesting=testingFlight||testingSpeed>1;nextTestingRenew=Time.unscaledTime+20;services.ControlAction("test.grant",new JObject{["Flight"]=testingFlight,["Speed"]=testingSpeed});}
        void RenewTesting(){if(renewTesting&&Time.unscaledTime>=nextTestingRenew){if(!services||!services.Permission("TestingPowers")||(bool?)services.ControlState["testingAccess"]!=true){renewTesting=false;return;}if(!services.Busy)GrantTesting();}}
        internal void DrawConsentRequests(){
            var consent=(services?.ControlState["consents"] as JArray)?.OfType<JObject>().FirstOrDefault();if(consent==null)return;
            ui.Button(new Rect(48,628,1100,42),"TELEPORT REQUEST FROM "+(string)consent["name"],()=>AskConfirmation(((string)consent["mode"]=="bring"?"ALLOW YOUR PLAYER TO MOVE TO ":"ALLOW A VISIT FROM ")+(string)consent["name"]+"?",()=>services.ControlAction("teleport.reply",new JObject{["ConsentId"]=(string)consent["id"],["Accepted"]=true})));
            ui.Button(new Rect(48,675,1100,35),"DECLINE REQUEST",()=>services.ControlAction("teleport.reply",new JObject{["ConsentId"]=(string)consent["id"],["Accepted"]=false}));
        }
        #endregion
    }
}
