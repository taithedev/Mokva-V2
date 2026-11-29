using System;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Mokra {
    public sealed partial class MokraWardrobe {
        static readonly (string action, string label, bool owner)[] StaffActions = {
            ("status","LIVE ROOMS",false), ("observe","OBSERVE ROOM",false), ("profile","PLAYER PROFILE",false), ("history","HISTORY",false),
            ("reports","REPORT QUEUE",false), ("kick","KICK REQUEST",false), ("ban","BAN ACCOUNT",false),
            ("roomRestriction","ROOM RESTRICTION",false), ("announce","ANNOUNCEMENT",false),
            ("credits","ADJUST CREDITS",true), ("grant","GRANT ITEM",true), ("verify","VERIFICATION",true),
            ("moderator","MODERATOR ACCESS",true), ("gameRestriction","GAME RESTRICTION",true),
            ("maintenance","MAINTENANCE",true), ("restart","RESTART SESSION",true)
        };
        string roomLabel = "", playMode = "Explore", target = "", reason = "", roomFilter = "", value = "";
        bool privateRoom = true, grant = true, permanent, confirm;
        int staffPage, safetyPage;
        string staffAction = "status";
        string reportCategory = "harassment";
        int resultPage;
        MokraRooms.Participant selectedPeer;
        string observedPlayer = "";
        MokraRoomObservation observation;

        void RoomsPage() {
            Title("Rooms", services && services.Restricted ? services.Bulletin : rooms ? rooms.Status : "Room service unavailable");
            if (!rooms) return;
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
            ui.Button(new Rect(803,266,345,86), rooms.Busy ? "CANCEL" : "REFRESH ONLINE COUNT",
                rooms.Busy ? (Action)rooms.Cancel : rooms.ConnectForStatus, enabled:rooms.Busy || available);
            ui.Button(new Rect(48,403,345,70), RoomCode.Length == 0 ? "ENTER ROOM CODE" : "CODE  /  " + RoomCode,
                () => OpenScreen(MokraOS.Screen.CodeEntry));
            ui.Button(new Rect(426,403,345,70), "JOIN CODE", () => rooms.Join(RoomCode), enabled: available && RoomCode.Length >= 3);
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
            Title("Player safety", services && services.Gateway ? services.Feedback : "Online safety service unavailable");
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
            bool ready = services.Gateway && !services.Busy;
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
                    statement => services.Social("report",id,true,statement,reportCategory)), enabled:ready);
        }

        void StaffPage() {
            if (!services || !services.IsStaff) return;
            Title(services.Role == "owner" ? "Owner console" : "Moderation", services.Feedback);
            bool owner = services.Role == "owner";
            var actions = StaffActions.Where(action => !action.owner || owner).ToArray();
            int pages = (actions.Length + 5) / 6;
            staffPage = Mathf.Clamp(staffPage,0,pages-1);
            for (int i = staffPage*6; i < Mathf.Min(actions.Length, staffPage*6+6); i++) {
                var item = actions[i];
                ui.Button(new Rect(46,218+(i%6)*55,300,47), item.label, () => {
                    staffAction = item.action; confirm = false; resultPage = 0; services.ClearStaffResult();
                    if (item.action == "status" || item.action == "reports") SubmitStaff();
                    Invalidate();
                }, staffAction == item.action);
            }
            ui.Button(new Rect(46,559,144,52),"PREV", () => { staffPage--; Invalidate(); }, enabled:staffPage>0);
            ui.Button(new Rect(201,559,145,52),"NEXT", () => { staffPage++; Invalidate(); }, enabled:staffPage+1<pages);
            if (!services.Gateway) {
                ui.Label(new Rect(394,238,740,130),"The staff gateway is unavailable.",28,TextAnchor.UpperLeft);
                return;
            }
            if (staffAction == "observe") { ObserveRoom(); return; }
            bool view = staffAction == "status" || staffAction == "reports" || staffAction == "history" || staffAction == "profile";
            if (staffAction == "status" || staffAction == "reports") {
                ResultRows(382,229,766,333);
                ui.Button(new Rect(382,557,230,58),"REFRESH",SubmitStaff,enabled:!services.Busy);
                return;
            }
            bool targetNeeded = staffAction != "maintenance" && staffAction != "restart" && staffAction != "announce";
            bool roomNeeded = staffAction == "kick" || staffAction == "roomRestriction" || staffAction == "announce";
            bool number = staffAction == "credits" || staffAction == "ban" && !permanent || staffAction == "roomRestriction" ||
                staffAction == "gameRestriction" || staffAction == "maintenance";
            if (targetNeeded) EntryButton(382,220,370,"PLAYER ID",target,32,text => target = text);
            if (roomNeeded) EntryButton(774,220,374,"ROOM ID",RoomTarget(),64,text => roomFilter = text);
            if (!view) {
                EntryButton(382,286,766,"REASON / MESSAGE",reason,140,text => reason = text);
                if (number || staffAction == "grant") EntryButton(382,352,370,staffAction == "grant" ? "CATALOG ITEM" :
                    staffAction == "credits" ? "CREDIT DELTA" : staffAction == "ban" ? "HOURS" : "MINUTES",
                    value,staffAction == "grant" ? 100 : 8,text => value = text);
                if (staffAction == "ban" && owner) ui.Button(new Rect(774,352,374,58), permanent ? "PERMANENT" : "TEMPORARY",
                    () => { permanent = !permanent; Invalidate(); });
                if (staffAction == "moderator" || staffAction == "verify")
                    ui.Button(new Rect(774,352,374,58), grant ? "GRANT" : "REMOVE", () => { grant = !grant; Invalidate(); });
            }
            if (view) {
                ResultRows(382,288,766,258);
            }
            bool enabled = !services.Busy && (!targetNeeded || target.Length > 0) && (view || reason.Trim().Length >= 3) &&
                (!number || int.TryParse(value,NumberStyles.Integer,CultureInfo.InvariantCulture,out _)) && (staffAction != "grant" || value.Length > 0);
            ui.Button(new Rect(382,557,366,60), view ? "LOOK UP" : confirm ? "CONFIRM REQUEST" : "REVIEW REQUEST", () => {
                if (view || confirm) { confirm = false; SubmitStaff(); }
                else { confirm = true; Invalidate(); }
            },enabled:enabled);
            if (confirm) ui.Button(new Rect(774,557,374,60),"CANCEL",() => { confirm = false; Invalidate(); });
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
                ["action"]=staffAction, ["target"]=target, ["reason"]=reason, ["room"]=RoomTarget(),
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
