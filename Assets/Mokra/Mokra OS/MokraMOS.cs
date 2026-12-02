using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace Mokra {
    public sealed partial class MokraWardrobe {
        bool mosFriends;string mosStatus="",mosIdentity="";JArray mosFriendList=new JArray();int mosFriendPage,mosStaffPage;float mosNextPresence;
        void TickMosFriends(){
            if(!mosFriends||screen!=MokraOS.Screen.Rooms)return;
            string id=Account&&Account.IsReady?Account.PlayFabId:"";
            if(id!=mosIdentity){mosIdentity=id;mosFriendList=new JArray();if(id.Length>0)LoadMosFriends();}
            if(rooms&&Time.unscaledTime>=mosNextPresence){mosNextPresence=Time.unscaledTime+10;rooms.RefreshFriendPresence(mosFriendList.Select(f=>(string)f["FriendPlayFabId"]).ToArray());Invalidate();}
        }
        void LoadMosFriends(){if(!Account||!Account.IsReady){mosStatus="Sign in to use friends.";return;}string id=Account.PlayFabId;mosIdentity=id;Account.ReadApplication("Friends","",(data,error)=>{if(!this||!Account||Account.PlayFabId!=id)return;mosFriendList=data?["Friends"] as JArray??new JArray();mosStatus=error??"Friends updated";mosNextPresence=0;Invalidate();});}
        void DrawMos(){
            ui.Clear();ui.ContentLayout(false);ui.Fill(new Rect(0,0,1200,900),Color.black);
            ui.Label(new Rect(42,35,900,65),"M.O.S",48,bold:true);
            ui.Label(new Rect(44,112,1000,34),Account&&Account.IsReady?Account.DisplayName:"Offline",23,color:MokraPanel.Muted);
            ui.Fill(new Rect(42,164,1116,2),MokraPanel.Muted*.4f);
            var pages=services&&services.IsStaff?new[]{MokraOS.Screen.Rooms,MokraOS.Screen.Customization,MokraOS.Screen.Settings,MokraOS.Screen.Staff}:new[]{MokraOS.Screen.Rooms,MokraOS.Screen.Customization,MokraOS.Screen.Settings};
            foreach(var pair in pages.Select((page,i)=>(page,i))){var page=pair.page;ui.Button(new Rect(42,230+pair.i*68,225,52),page==MokraOS.Screen.Rooms?"ROOM":page==MokraOS.Screen.Customization?"COLOR":page.ToString().ToUpperInvariant(),()=>OpenScreen(page),screen==page);}
            if(portable)ui.Button(new Rect(1101,40,60,45),"X",MokraOSMenu.Dismiss);
            ui.Fill(new Rect(282,220,2,490),MokraPanel.Muted*.4f);
            ui.Label(new Rect(315,782,820,55),mosStatus.Length>0?mosStatus:rooms?rooms.Status:"Offline",20,color:MokraPanel.Muted);
            ui.ContentLayout(true);
            if(screen==MokraOS.Screen.Customization)CustomizationPage();
            else if(screen==MokraOS.Screen.Settings)MokraOS.Draw(ui,this,MokraOS.Screen.Settings);
            else if(screen==MokraOS.Screen.Staff)DrawMosStaff();
            else if(screen==MokraOS.Screen.TextEntry||screen==MokraOS.Screen.CodeEntry)DrawKeyboard();
            else DrawMosRoom();
            DrawConfirmation();ui.ContentLayout(false);ui.Finish();
        }
        void DrawMosRoom(){
            ui.Label(new Rect(48,128,750,65),"ROOM",40,bold:true);
            ui.Button(new Rect(770,130,375,52),mosFriends?"BACK TO ROOM":"FRIENDS",()=>{mosFriends=!mosFriends;if(mosFriends)LoadMosFriends();Invalidate();});
            if(mosFriends){DrawMosFriends();return;}
            ui.Label(new Rect(48,235,1095,80),rooms&&rooms.InRoom?rooms.RoomName:"Join a public room or enter a code.",28);
            bool ready=rooms&&rooms.Available&&!rooms.Busy&&!rooms.InRoom;
            ui.Button(new Rect(48,340,1095,64),"CODE / "+(RoomCode.Length>0?RoomCode:"ENTER CODE"),()=>OpenScreen(MokraOS.Screen.CodeEntry));
            ui.Button(new Rect(48,435,340,64),"JOIN",()=>rooms.Join(RoomCode),enabled:ready&&RoomCode.Length>=3);
            ui.Button(new Rect(425,435,340,64),"CREATE",()=>rooms.Create(RoomCode),enabled:ready&&RoomCode.Length>=3);
            ui.Button(new Rect(803,435,340,64),"PUBLIC",()=>rooms.QuickJoin(),enabled:ready);
            ui.Button(new Rect(48,540,1095,64),"LEAVE ROOM",()=>rooms.Leave(),enabled:rooms&&rooms.InRoom&&!rooms.Busy);
            ui.Label(new Rect(48,620,1095,45),rooms?rooms.Roster:"",20,color:MokraPanel.Muted);
        }
        void DrawMosFriends(){
            bool ready=Account&&Account.IsReady;
            ui.Button(new Rect(48,230,535,58),"ADD FRIEND",()=>BeginEntry("Exact username","",25,MokraOS.Screen.Rooms,name=>Account.ChangeMosFriend(name,false,(error)=>{mosStatus=error??"Friend added";LoadMosFriends();})),enabled:ready);
            ui.Button(new Rect(615,230,528,58),rooms&&rooms.InRoom?"LEAVE TO FIND FRIENDS":"REFRESH",()=>{if(rooms&&rooms.InRoom){rooms.Leave();mosNextPresence=0;}else LoadMosFriends();},enabled:ready&&(!rooms||!rooms.Busy));
            mosFriendPage=Mathf.Clamp(mosFriendPage,0,Mathf.Max(0,(mosFriendList.Count-1)/4));
            for(int i=0;i<4&&mosFriendPage*4+i<mosFriendList.Count;i++){
                var friend=mosFriendList[mosFriendPage*4+i];string id=(string)friend["FriendPlayFabId"],name=(string)friend["TitleDisplayName"]??"Unnamed player",room="";
                string presence=rooms?rooms.FriendPresence(id,out room):"OFFLINE";
                ui.Label(new Rect(48,320+i*66,580,58),name+" / "+presence,23);
                ui.Button(new Rect(650,320+i*66,230,55),"JOIN",()=>rooms.JoinSharedRoom(room),enabled:rooms&&!rooms.InRoom&&!rooms.Busy&&room.Length>0);
                ui.Button(new Rect(902,320+i*66,240,55),"REMOVE",()=>AskConfirmation("REMOVE "+name+"?",()=>Account.ChangeMosFriend(id,true,error=>{mosStatus=error??"Friend removed";LoadMosFriends();})),enabled:ready);
            }
            if(mosFriendList.Count==0)ui.Label(new Rect(48,335,1095,90),"No friends yet. Add a player by username.",25);
            ui.Button(new Rect(48,620,340,48),"PREVIOUS",()=>{mosFriendPage--;Invalidate();},enabled:mosFriendPage>0);
            ui.Button(new Rect(803,620,340,48),"NEXT",()=>{mosFriendPage++;Invalidate();},enabled:(mosFriendPage+1)*4<mosFriendList.Count);
        }
        void DrawMosStaff(){
            if(!services||!services.IsStaff)return;
            ui.Label(new Rect(48,128,1095,65),"STAFF",40,bold:true);
            ui.Label(new Rect(48,207,1095,70),"Staff reports apply a 24-hour ban. A reason is required.",24);
            var peers=rooms?rooms.Participants:Array.Empty<MokraRooms.Participant>();mosStaffPage=Mathf.Clamp(mosStaffPage,0,Mathf.Max(0,(peers.Length-1)/4));
            for(int i=0;i<4&&mosStaffPage*4+i<peers.Length;i++){
                var peer=peers[mosStaffPage*4+i];ui.Label(new Rect(48,310+i*68,670,58),peer.name,26);
                ui.Button(new Rect(760,310+i*68,383,55),"REPORT / BAN",()=>BeginEntry("Report reason","",140,MokraOS.Screen.Staff,reason=>AskConfirmation("BAN "+peer.name+" FOR 24 HOURS?",()=>Account.Cloud("MokraStaffReport",new JObject{["TargetPlayFabId"]=peer.id,["ExpectedName"]=peer.name,["Reason"]=reason},(data,error)=>{mosStatus=data!=null?"Staff report accepted; ban applied.":error??"Request rejected";Invalidate();}))),enabled:peer.verified&&Account&&Account.IsReady);
            }
            if(peers.Length==0)ui.Label(new Rect(48,320,1095,80),"No other players in this room.",26);
            ui.Button(new Rect(48,620,340,48),"PREVIOUS",()=>{mosStaffPage--;Invalidate();},enabled:mosStaffPage>0);
            ui.Button(new Rect(803,620,340,48),"NEXT",()=>{mosStaffPage++;Invalidate();},enabled:(mosStaffPage+1)*4<peers.Length);
        }
    }
}
