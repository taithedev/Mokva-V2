using System;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Mokra {
    public sealed partial class MokraWardrobe {
        static readonly (string action, string label, bool owner)[] StaffActions = {
            ("ban","BAN PLAYER",false),("unban","UNBAN PLAYER",true),("credits","GRANT CREDITS",true)
        };
        string roomLabel = "", playMode = "Explore", target = "", reason = "", roomFilter = "", value = "";
        bool privateRoom = true, grant = true, permanent, confirm;
        int staffPage, safetyPage,serverPage;
        string staffAction = "status";
        string reportCategory = "harassment";
        int resultPage;
        MokraRooms.Participant selectedPeer;
        string observedPlayer = "";
        MokraRoomObservation observation;

        void RoomsPage() {
            Title("Servers", services && services.Restricted ? services.Bulletin : rooms ? rooms.Status : "Room service unavailable");
            if (!rooms) return;
            ui.Label(new Rect(48,628,1100,36),rooms.IdentityStatus,20,color:MokraPanel.Muted);
            string status = rooms.OnlineInRegion is int count ? count.ToString("N0") + " online in " + MokraData.Current.photonRegion.ToUpperInvariant() : "";
            ui.Label(new Rect(797,141,345,42), status, 22, TextAnchor.MiddleRight);
            if (rooms.InRoom) {
                ui.Label(new Rect(48,245,1080,60), rooms.RoomName + "   /   " + rooms.RoomMode, 34, bold:true);
                ui.Label(new Rect(48,302,1080,52), (rooms.IsPrivate ? "Private" : "Public") +
                    (string.IsNullOrEmpty(rooms.CurrentCode) ? "" : "   /   Code " + rooms.CurrentCode), 25, color:MokraPanel.Muted);
                ui.Label(new Rect(48,370,1080,100), rooms.Roster, 26, TextAnchor.UpperLeft);
                if (rooms.IsHost) ui.Button(new Rect(48,474,345,59),"START ROOM MODE",rooms.StartRoomMode,enabled:!rooms.Busy);
                ui.Button(new Rect(48,553,345,72), "LEAVE", rooms.Leave, enabled: !rooms.Busy);
                if (rooms.IsHost) ui.Button(new Rect(426,553,345,72), rooms.IsOpen ? "CLOSE ADMISSION" : "OPEN ADMISSION", rooms.ToggleOpen, enabled: !rooms.Busy);
                ui.Button(new Rect(803,553,345,72), "PLAYER SAFETY", () => OpenScreen(MokraOS.Screen.Safety));
                return;
            }
            bool available = rooms.Available && !rooms.Busy;
            ui.Button(new Rect(48,266,345,86), "QUICK JOIN", rooms.QuickJoin, enabled:available);
            ui.Button(new Rect(426,266,345,86), "CREATE A ROOM", () => OpenScreen(MokraOS.Screen.RoomSetup), enabled:available);
            ui.Button(new Rect(803,266,345,86), rooms.Busy ? "CANCEL" : "BROWSE SERVERS",
                rooms.Busy ? (Action)rooms.Cancel : rooms.Browse, enabled:rooms.Busy || available);
            ui.Button(new Rect(48,403,345,70), RoomCode.Length == 0 ? "ENTER ROOM CODE" : "CODE  /  " + RoomCode,
                () => OpenScreen(MokraOS.Screen.CodeEntry));
            ui.Button(new Rect(426,403,345,70), "JOIN CODE", () => rooms.Join(RoomCode), enabled: available && RoomCode.Length >= 3);
            int pages=Mathf.Max(1,(rooms.Servers.Length+2)/3);serverPage=Mathf.Clamp(serverPage,0,pages-1);
            ui.Button(new Rect(803,403,166,70),"PREVIOUS",()=>{serverPage--;Invalidate();},enabled:serverPage>0);
            ui.Button(new Rect(982,403,166,70),"NEXT "+(serverPage+1)+"/"+pages,()=>{serverPage++;Invalidate();},enabled:serverPage+1<pages);
            for(int i=0;i<Mathf.Min(3,rooms.Servers.Length-serverPage*3);i++){var server=rooms.Servers[serverPage*3+i];ui.Button(new Rect(48,489+i*43,1100,38),server.name+" / "+server.mode+" / "+server.players+" of "+server.capacity,()=>rooms.JoinServer(server.id),enabled:available);}

        }

        void RoomSetupPage() {
            Title("Create room", "Choose the name, visibility and activity.");
            ui.Button(new Rect(48,242,520,63), roomLabel.Length == 0 ? "ROOM NAME" : roomLabel,
                () => BeginEntry("Room name", roomLabel, 24, MokraOS.Screen.RoomSetup, text => roomLabel = text));
            ui.Button(new Rect(620,242,529,63), RoomCode.Length == 0 ? "ROOM CODE" : "CODE  /  " + RoomCode,
                () => BeginEntry("Room code", RoomCode, 12, MokraOS.Screen.RoomSetup, text => RoomCode = text.ToUpperInvariant()));
            ui.Button(new Rect(48,340,520,71), privateRoom ? "PRIVATE ROOM" : "PUBLIC ROOM",
                () => { privateRoom = !privateRoom; Invalidate(); });
            ui.Button(new Rect(620,340,529,71), "MODE  /  " + playMode.ToUpperInvariant(), () => {
                playMode = playMode == "Explore" ? "Scrap" : playMode == "Scrap" ? "Survival" : "Explore"; Invalidate();
            });
            ui.Button(new Rect(48,552,520,71), "BACK", () => OpenScreen(MokraOS.Screen.Rooms));
            ui.Button(new Rect(620,552,529,71), "CREATE", () => {
                rooms.Create(RoomCode, roomLabel, privateRoom, playMode);
                OpenScreen(MokraOS.Screen.Rooms);
            }, enabled:rooms && rooms.Available && !rooms.Busy && RoomCode.Length >= 3);
        }

        void SafetyPage() {
            Title("Player safety", services ? "Mute and block apply to this session. Staff review submitted reports." : "Safety service unavailable");
            var peers = rooms ? rooms.Participants : Array.Empty<MokraRooms.Participant>();
            if (selectedPeer != null) selectedPeer = peers.FirstOrDefault(peer => peer.id == selectedPeer.id);
            if (peers.Length == 0) { ui.Label(new Rect(48,263,700,65),"No other players in the room."); return; }
            int pages = Mathf.Max(1, (peers.Length + 4) / 5);
            safetyPage = Mathf.Clamp(safetyPage, 0, pages-1);
            for (int i = safetyPage*5; i < Mathf.Min(peers.Length, safetyPage*5 + 5); i++) {
                var peer = peers[i];
                ui.Button(new Rect(48,238+(i%5)* 60,476,50), peer.name, () => { selectedPeer = peer; Invalidate(); },
                    selectedPeer != null && selectedPeer.id == peer.id);
            }
            ui.Button(new Rect(48,557,200,60),"PREVIOUS", () => { safetyPage--; Invalidate(); }, enabled:safetyPage>0);
            ui.Button(new Rect(320,557,204,60),"NEXT", () => { safetyPage++; Invalidate(); }, enabled:safetyPage+1<pages);
            if (selectedPeer == null || !services) return;
            var id = selectedPeer.id;
            bool ready = !services.Busy;
            bool muted = services.IsMuted(id), blocked = services.IsBlocked(id);
            ui.Button(new Rect(567,236,579,58), muted ? "UNMUTE VOICE" : "MUTE VOICE",
                () => services.Social("muted",id,!muted), enabled:ready && !blocked);
            ui.Button(new Rect(567,309,579,58), blocked ? "UNBLOCK PLAYER" : "BLOCK PLAYER",
                () => services.Social("blocked",id,!blocked), enabled:ready);
            ui.Button(new Rect(567,382,579,58), "REPORT  /  " + reportCategory.ToUpperInvariant(), () => {
                reportCategory = reportCategory == "harassment" ? "cheating" : reportCategory == "cheating" ? "abuse" :
                    reportCategory == "abuse" ? "other" : "harassment"; Invalidate();
            });
            ui.Button(new Rect(567,469,579,64), "WRITE REPORT", () =>
                BeginEntry("Report " + selectedPeer.name, "", 140, MokraOS.Screen.Safety,
                    statement => Account.ResolvePlayerName(selectedPeer.name,(accountId,name,error)=>{if(error!=null){services.ReportFeedback("This username could not be verified. Include the visible name in a bug report.");return;}services.ControlAction("reports.submit",new JObject{["TargetPlayFabId"]=accountId,["ExpectedName"]=name,["Reason"]=reportCategory+": "+statement});})), enabled:services.ControlVersion>=6&&!services.Busy);
        }

        string resolvedTarget="",resolvedName="";float resolvedUntil;bool resolving;
        void StaffPage(){
            if(!services||!services.IsStaff)return;
            if(services.ControlVersion>=6){ControlPage();return;}
            Title(services.Role.ToUpperInvariant()+" CONSOLE",services.Feedback);
            ui.Label(new Rect(48,228,1100,82),"Choose an action and enter the player’s exact username. Staff protections apply to every request.",24,TextAnchor.UpperLeft);
            var actions=StaffActions.Where(action=>services.Permission(action.action=="ban"?"BanPlayers":action.action=="unban"?"UnbanPlayers":"GrantCredits")).ToArray();
            for(int i=0;i<actions.Length;i++){var action=actions[i];ui.Button(new Rect(48+i*370,314,350,55),action.label,()=>{staffAction=action.action;confirm=false;Invalidate();},staffAction==action.action);}
            if(!actions.Any(a=>a.action==staffAction)&&actions.Length>0)staffAction=actions[0].action;
            EntryButton(48,389,530,"PLAYER USERNAME",target,25,text=>{target=text;resolvedTarget="";confirm=false;});
            if(staffAction=="ban")EntryButton(606,389,540,"REASON",reason,140,text=>reason=text);
            if(staffAction=="ban"||staffAction=="credits")EntryButton(48,465,530,staffAction=="ban"?"DURATION IN HOURS":"CREDIT AMOUNT",value,8,text=>value=text);
            bool valid=target.Length>0&&!services.Busy&&(staffAction=="unban"||int.TryParse(value,out int amount)&&amount>0&&(staffAction!="ban"||reason.Trim().Length>0));
            ui.Button(new Rect(606,465,540,60),resolving?"VERIFYING USERNAME":confirm?"CONFIRM FOR "+resolvedName:"REVIEW REQUEST",()=>{
                if(confirm&&Time.unscaledTime<resolvedUntil){confirm=false;string username=target;target=resolvedTarget;SubmitStaff();target=username;resolvedTarget="";}
                else{resolving=true;Account.ResolvePlayerName(target,(id,name,error)=>{resolving=false;resolvedTarget=id??"";resolvedName=name??"";resolvedUntil=Time.unscaledTime+15;confirm=error==null;Invalidate();});}
            },enabled:valid&&actions.Length>0&&!resolving);

            ui.Label(new Rect(48,552,1100,95),"Only supported, authorized actions are available.",23,TextAnchor.UpperLeft,color:MokraPanel.Muted);
        }

        bool CanObserve => services && services.IsStaff && services.Gateway && rooms && rooms.InRoom && !rooms.IsPrivate;
        
        Transform ObservationTarget() {
#if PHOTON_UNITY_NETWORKING
            if (CanObserve && observedPlayer.Length > 0 && !services.IsBlocked(observedPlayer)) {
                var head = rooms.AvatarFor(observedPlayer);
                if (head && head.gameObject.activeInHierarchy) return head;
            }
#endif
            return null;
        }

        void ObserveRoom() {
            if (!CanObserve) {
                ui.Label(new Rect(382,240,766,120),"Join a public room from Live Rooms to watch a player.",26,TextAnchor.UpperLeft);
                return;
            }
            var targets = rooms.Participants.Where(peer => !services.IsBlocked(peer.id)).ToArray();
            if (targets.Length == 0) {
                observedPlayer = "";
                ui.Label(new Rect(382,241,766,96),"No other players are available to observe.",26,TextAnchor.UpperLeft);
                return;
            }
            int current = Array.FindIndex(targets,peer => peer.id == observedPlayer);
            if (current < 0) current = 0;
            observedPlayer = targets[current].id;
            observation ??= new MokraRoomObservation(viewCamera);
            ui.Picture(new Rect(382,220,766,342),observation.Source);
            ui.Label(new Rect(638,563,253,54),targets[current].name,23,TextAnchor.MiddleCenter);
            ui.Button(new Rect(382,563,245,54),"PREVIOUS PLAYER",() => Seek(-1),enabled:targets.Length>1);
            ui.Button(new Rect(903,563,245,54),"NEXT PLAYER",() => Seek(1),enabled:targets.Length>1);
            void Seek(int direction) {
                observedPlayer = targets[(current + direction + targets.Length) % targets.Length].id;
                Invalidate();
            }
        }

        void LateUpdate() {
            if (observation == null) return;
            bool visible = canvas && canvas.enabled && screen == MokraOS.Screen.Staff && staffAction == "observe";
            observation.Show(visible ? ObservationTarget() : null);
        }

        void ResultRows(int x, int y, int width, int height) {
            var data = services.StaffResult;
            if (data == null) return;
            if (staffAction == "profile") {
                ui.Label(new Rect(x,y,width,height), ((string)data["name"] ?? "Operator") + "\n" +
                    data["player"] + "   /   " + data["role"] + ((bool?)data["verified"] == true ? "   /   VERIFIED" : ""),27,TextAnchor.UpperLeft);
                return;
            }
            var list = (data[staffAction == "status" ? "rooms" : staffAction] as JArray)?.OfType<JObject>().ToArray() ?? Array.Empty<JObject>();
            if (staffAction == "status" && data["users"] is JArray staff)
                list = list.Concat(staff.OfType<JObject>()).ToArray();
            int pageSize = staffAction == "status" || staffAction == "reports" ? 4 : 3;
            int pages = Mathf.Max(1,(list.Length+pageSize-1)/pageSize);
            resultPage = Mathf.Clamp(resultPage,0,pages-1);
            if (staffAction == "status") ui.Label(new Rect(x,y,width,33), data["players"] + " players in tracked rooms",22);
            if (list.Length == 0) ui.Label(new Rect(x,y+40,width,52),"Nothing to display.",23);
            for (int i = resultPage*pageSize; i < Mathf.Min(list.Length,resultPage*pageSize+pageSize); i++) {
                var row = list[i];
                int at = y+38+i%pageSize*54;
                if (staffAction == "status") {
                    string room = (string)(row["room"] ?? row["id"]);
                    string title = row["actor"] != null ? row["role"] + " / " + row["actor"] : room + " / " + row["players"] + " players";
                    ui.Label(new Rect(x,at,width-175,49),title,19);
                    ui.Button(new Rect(x+width-164,at,164,49),"JOIN",() => rooms.JoinExact(room),
                        enabled:rooms && !rooms.InRoom && rooms.Available && !rooms.Busy);
                } else if (staffAction == "reports") {
                    int report = (int?)row["id"] ?? 0;
                    ui.Label(new Rect(x,at,width-174,51), "#" + report + "   " + row["category"] + "   " + row["reason"],18);
                    ui.Button(new Rect(x+width-166,at,166,48),"REVIEWED",() => services.Staff(new JObject {
                        ["action"]="resolve", ["report"]=report, ["reason"]="Reviewed report"
                    }),enabled:!services.Busy);
                } else ui.Label(new Rect(x,at,width,51),row["action"] + "   " + row["state"] + "   " + row["reason"],21);
            }
            if (pages > 1) {
                ui.Button(new Rect(x+width-310,y+height-42,150,42),"PREV",() => { resultPage--; Invalidate(); },enabled:resultPage>0);
                ui.Button(new Rect(x+width-150,y+height-42,150,42),"NEXT",() => { resultPage++; Invalidate(); },enabled:resultPage+1<pages);
            }
        }

        string RoomTarget() => !string.IsNullOrWhiteSpace(roomFilter) ? roomFilter : rooms?.RoomId ?? "";

        void SubmitStaff() {
            int.TryParse(value,NumberStyles.Integer,CultureInfo.InvariantCulture,out var number);
            services.Staff(new JObject {
                ["action"]=staffAction, ["target"]=target,["name"]=resolvedName, ["reason"]=reason, ["room"]=RoomTarget(),
                ["minutes"]=number, ["hours"]=number, ["amount"]=number, ["itemId"]=value, ["enabled"]=grant, ["permanent"]=permanent
            });
        }

        void EntryButton(int x, int y, int width, string label, string text, int length, Action<string> update) =>
            ui.Button(new Rect(x,y,width,58), string.IsNullOrEmpty(text) ? label : label + "  /  " + text,
                () => BeginEntry(label,text,length,MokraOS.Screen.Staff,value => { update(value); confirm = false; }));

        void Title(string title, string caption) {
            ui.Label(new Rect(46,126,1095,61),title,44,bold:true);
            ui.Label(new Rect(47,181,1094,40),caption,22,color:MokraPanel.Muted);
        }
    }
}
