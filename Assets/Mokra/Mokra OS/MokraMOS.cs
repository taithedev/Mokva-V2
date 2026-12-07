using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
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
            ui.Clear();ui.ContentLayout(false);ui.Fill(new Rect(0,0,1200,900),MokraPanel.Ink);
            if(confirmation!=null){DrawConfirmation();ui.Finish();return;}
            if(screen==MokraOS.Screen.Staff){
                DrawMosStaff();
                ui.Finish();
                return;
            }
            if(screen==MokraOS.Screen.TextEntry&&entryBack==MokraOS.Screen.Staff){
                DrawKeyboard();
                ui.Finish();
                return;
            }
            ui.Fill(new Rect(0,0,1200,9),MokraPanel.Orange);
            ui.Label(new Rect(42,38,900,65),"M.O.S",51,bold:true);
            ui.Label(new Rect(44,111,1000,34),Account&&Account.IsReady?Account.DisplayName:"Offline",25,color:MokraPanel.Muted);
            ui.Fill(new Rect(42,164,1116,2),MokraPanel.Muted*.4f);
            if(portable)ui.Button(new Rect(1080,40,80,60),"X",MokraOSMenu.Dismiss);
            if(screen==MokraOS.Screen.Home){DrawComputerHome();ui.Finish();return;}
            var pages=new[]{MokraOS.Screen.Home,MokraOS.Screen.Rooms,MokraOS.Screen.Account,MokraOS.Screen.NameEntry,MokraOS.Screen.Party,MokraOS.Screen.Customization,MokraOS.Screen.Settings};
            for(int i=0;i<pages.Length;i++){
                var page=pages[i];
                string label=page==MokraOS.Screen.Rooms?"ROOMS":page==MokraOS.Screen.NameEntry?"NAME":page==MokraOS.Screen.Customization?"COLOR":page.ToString().ToUpperInvariant();
                ui.Button(new Rect(42,193+i*70,225,60),label,()=>OpenScreen(page),screen==page);
            }
            if(services&&services.IsStaff)ui.Button(new Rect(42,683,225,60),"STAFF",()=>OpenScreen(MokraOS.Screen.Staff));
            ui.Fill(new Rect(282,220,2,490),MokraPanel.Muted*.4f);
            ui.Label(new Rect(315,782,820,55),mosStatus.Length>0?mosStatus:rooms?rooms.Status:"Offline",20,color:MokraPanel.Muted);
            ui.ContentLayout(true);
            if(screen==MokraOS.Screen.Customization)CustomizationPage();
            else if(screen==MokraOS.Screen.Settings||screen==MokraOS.Screen.Account)MokraOS.Draw(ui,this,screen);
            else if(screen==MokraOS.Screen.Party)PartyPage();
            else if(screen==MokraOS.Screen.NameEntry||screen==MokraOS.Screen.TextEntry||screen==MokraOS.Screen.CodeEntry){
                DrawKeyboard();
                if(screen==MokraOS.Screen.NameEntry){
                    ui.Label(new Rect(50,650,1095,40),"3–25 letters, numbers, spaces, periods, hyphens or underscores.",20,color:MokraPanel.Muted);
                    ui.Label(new Rect(50,697,1095,54),Account?Account.Status:"Account unavailable",21,color:MokraPanel.Muted);
                }
            } else if(screen==MokraOS.Screen.Safety)SafetyPage();
            else DrawMosRoom();
            ui.ContentLayout(false);ui.Finish();
        }

        void DrawComputerHome(){
            ui.Label(new Rect(42,194,1116,53),"Tap the screen or point and pull the trigger.",25,color:MokraPanel.Muted);
            var pages=new[]{MokraOS.Screen.Rooms,MokraOS.Screen.Account,MokraOS.Screen.NameEntry,MokraOS.Screen.Customization,MokraOS.Screen.Party,MokraOS.Screen.Settings};
            var labels=new[]{"ROOMS","ACCOUNT","PLAYER NAME","FUR COLOR","PARTY","SETTINGS"};
            for(int i=0;i<pages.Length;i++){
                var page=pages[i];
                ui.Button(new Rect(42+i%3*379,274+i/3*139,358,109),labels[i],()=>OpenScreen(page));
            }
            bool inMonster=gameObject.scene.name=="BecomeThemonster";
            string destination=inMonster?"MainUPDATED":"BecomeThemonster";
            ui.Button(new Rect(42,573,1116,110),inMonster?"RETURN TO MAIN UPDATED":"BECOME THE MONSTER",
                ()=>SceneManager.LoadSceneAsync(destination),enabled:(!rooms||!rooms.InRoom&&!rooms.Busy)&&Application.CanStreamedLevelBeLoaded(destination));
            if(rooms&&(rooms.InRoom||rooms.Busy))
                ui.Label(new Rect(42,690,1116,58),"Leave the current room before switching maps.",23,color:MokraPanel.Muted);
            if(services&&services.IsStaff)ui.Button(new Rect(42,764,228,62),"STAFF",()=>OpenScreen(MokraOS.Screen.Staff));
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
            if(!services||!services.IsStaff){ui.Label(new Rect(48,207,1095,70),"Staff access requires server verification.",24);return;}
            ui.Label(new Rect(42,28,775,72),"M.O.S / STAFF",44,bold:true);
            ui.Label(new Rect(44,101,780,50),services.RankLabel,24,color:MokraPanel.Muted);
            ui.Button(new Rect(865,49,280,62),"BACK TO M.O.S",()=>OpenScreen(MokraOS.Screen.Rooms));
            ui.Fill(new Rect(42,157,1116,2),MokraPanel.Muted*.4f);
            ui.Fill(new Rect(232,180,2,540),MokraPanel.Muted*.4f);
            ControlPage();
        }
    }
}
