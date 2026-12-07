#if PHOTON_UNITY_NETWORKING
using System;
using System.Collections.Generic;
using System.Linq;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using RoomPlayer = Photon.Realtime.Player;
using Hashtable = ExitGames.Client.Photon.Hashtable;

namespace Mokra {
    public sealed partial class MokraRooms {
        const string OutfitKey = "mokra-outfit-1";
        const byte PoseEvent = 71;
        const byte FaceEvent = 73; readonly byte[] facePacket = new byte[24]; readonly float[] fingerPacket = new float[6];
        const byte ModeEvent = 72;
        int startedAt;
        float nextMode;
        MokraRound gameplay;
        const string RoomPrefix = "mokra-";
        bool reconnecting;
        float nextStats;
        readonly Dictionary<int, string> peerOutfits = new();
        readonly Dictionary<int, MokraRemoteRig> peers = new();
        internal bool IsPeerNear(int actorNumber, Vector3 center, float radiusSquared) =>
            peers.TryGetValue(actorNumber, out var rig) && rig && rig.HasRecentHeadPose(center, radiusSquared);
        string[] published;
        float nextPose,nextFace; readonly float[] posePacket=new float[27]; readonly byte[] sentFace=new byte[24]; float faceHeartbeat;
        bool cancelling;
        string AppId => (MokraData.Current.photonRealtimeId ?? "").Trim();

        public override void OnEnable() {
            base.OnEnable();
            if (loadout) loadout.Changed += Publish;
        }

        public override void OnDisable() {
            if (loadout) loadout.Changed -= Publish;
            if (services){ services.Changed -= ApplySafety; services.Changed -= Publish; }
            ClearPeers();
            if (PhotonNetwork.IsConnected || Busy) PhotonNetwork.Disconnect();
            base.OnDisable();
        }

        partial void StartPhoton() {
            if (services){ services.Changed += ApplySafety; services.Changed += Publish; }
            gameplay = FindObjectOfType<MokraRound>();
        }

        int connectionAttempt;
        MokraPhotonAuthentication connectionMode;
        partial void BeginPhoton() {
            cancelling=false; int attempt=++connectionAttempt;
            if(PhotonNetwork.IsConnectedAndReady){if(connectionMode!=MokraData.Current.photonAuthentication){Fail("Disconnect before changing authentication mode");return;}OnConnectedToMaster();return;}
            if(PhotonNetwork.IsConnected){Fail("A Photon connection is already in progress");return;}
            if(!PhotonNetwork.PhotonServerSettings){Fail("Photon settings missing");return;}
            connectionMode=MokraData.Current.photonAuthentication;
            if(connectionMode==MokraPhotonAuthentication.Unconfigured){Fail("Select an explicit authentication mode in Mokra Data");return;}
            var account=loadout.account;string identity=account.PlayFabId;
            var settings=PhotonNetwork.PhotonServerSettings.AppSettings.CopyTo(new AppSettings());
            settings.AppIdRealtime=AppId;settings.AppIdVoice=MokraData.Current.photonVoiceId.Trim();settings.FixedRegion=MokraData.Current.photonRegion;settings.AppVersion=MokraData.Current.photonAppVersion;
            if(!Guid.TryParse(settings.AppIdVoice,out var voiceApp)||voiceApp==Guid.Empty){Fail("Voice App ID is invalid");return;}
            bool Current()=>this&&isActiveAndEnabled&&Busy&&attempt==connectionAttempt&&identity==account.PlayFabId&&account.IsReady&&services&&!services.Restricted&&connectionMode==MokraData.Current.photonAuthentication;
            void Connect(){if(!Current())return;UpdateNickname();if(!PhotonNetwork.ConnectUsingSettings(settings))Fail("Could not start Photon connection");}
#if PUN_2_OR_NEWER
            var voice=GetComponent<MokraVoiceLink>();
            if(voice){voice.enabled=false;voice.AutoConnectAndJoin=false;voice.UsePunAuthValues=false;}
#endif
            PlayFabNetworkAuthenticated=false;
            if(connectionMode==MokraPhotonAuthentication.PermittedUnverified){
                string sessionIdentity="unverified-"+Guid.NewGuid().ToString("N");
                PhotonNetwork.AuthValues=new AuthenticationValues(sessionIdentity){AuthType=CustomAuthenticationType.None};
#if PUN_2_OR_NEWER
                if(voice){voice.Settings=settings.CopyTo(new AppSettings());voice.Client.AuthValues=new AuthenticationValues(sessionIdentity){AuthType=CustomAuthenticationType.None};voice.AutoConnectAndJoin=true;voice.enabled=true;}
#endif
                Connect();return;
            }
            account.PhotonToken(AppId,(token,error)=>{
                if(!Current())return;
                if(string.IsNullOrEmpty(token)){Fail("PlayFab Custom Auth required: "+error);return;}
                PhotonNetwork.AuthValues=new AuthenticationValues(identity){AuthType=CustomAuthenticationType.Custom};
                PhotonNetwork.AuthValues.AddAuthParameter("username",identity);PhotonNetwork.AuthValues.AddAuthParameter("token",token);
#if PUN_2_OR_NEWER
                if(voice&&Guid.TryParse(settings.AppIdVoice,out _)){
                    account.PhotonToken(settings.AppIdVoice,(voiceToken,fault)=>{
                        if(!Current())return;
                        if(string.IsNullOrEmpty(voiceToken)){Fail("Voice Custom Auth required: "+fault);return;}
                        voice.Settings=settings.CopyTo(new AppSettings());voice.Client.AuthValues=new AuthenticationValues(identity){AuthType=CustomAuthenticationType.Custom};
                        voice.Client.AuthValues.AddAuthParameter("username",identity);voice.Client.AuthValues.AddAuthParameter("token",voiceToken);
                        voice.AutoConnectAndJoin=true;voice.enabled=true;Connect();
                    });return;
                }
#endif
                Connect();
            });
        }

        partial void LeavePhoton() {
            if (!PhotonNetwork.LeaveRoom(false)) Fail("Could not leave the room.");
        }

        partial void CancelPhoton() {
            cancelling = true; connectionAttempt++;
            PhotonNetwork.Disconnect();
        }

        partial void SetPhotonOpen(bool open) {
            PhotonNetwork.CurrentRoom.IsOpen = open;
            UpdateRoom();
        }

        public override void OnConnectedToMaster() {
            if (pending == Operation.None) return;
            if(pending==Operation.Browse){if(PhotonNetwork.InLobby){pending=Operation.None;Busy=false;Changed?.Invoke();}else if(!PhotonNetwork.JoinLobby())Fail("Could not join server browser");return;}
            if (pending == Operation.Connect) { SetStats(); Fail(IdleStatus()); return; }
            bool sent = pending == Operation.QuickJoin
                ? PhotonNetwork.JoinRandomRoom(new Hashtable { ["facility"] = 2, ["mode"] = matchmakingMode }, Capacity)
                : pending == Operation.Exact ? PhotonNetwork.JoinRoom(requestedCode)
                : pending == Operation.Join ? PhotonNetwork.JoinRoom(RoomPrefix + requestedCode)
                : PhotonNetwork.CreateRoom(RoomPrefix + requestedCode, BuildOptions(false));
            if (!sent) Fail("The room service is busy. Try again.");
        }

        readonly Dictionary<string,ServerListing> serverList = new();
        public override void OnJoinedLobby(){pending=Operation.None;Busy=false;Report("Select a server or create a room");}
        public override void OnRoomListUpdate(List<RoomInfo> updates){
            foreach(var room in updates){
                if(matchmakingMode=="BecomeMonster"&&(room.CustomProperties["mode"] as string)!="BecomeMonster"){serverList.Remove(room.Name);continue;}
                if(room.RemovedFromList||!room.IsOpen||!room.IsVisible||!(room.CustomProperties["facility"] is int facility)||facility!=2){serverList.Remove(room.Name);continue;}
                serverList[room.Name]=new ServerListing{id=room.Name,name=room.CustomProperties["name"] as string??"Facility room",mode=room.CustomProperties["mode"] as string??"Explore",players=room.PlayerCount,capacity=room.MaxPlayers};
            }
            Servers=serverList.Values.OrderBy(server=>server.name,StringComparer.Ordinal).Take(100).ToArray();Changed?.Invoke();
        }
        RoomOptions BuildOptions(bool quick) {
            return new RoomOptions {
                MaxPlayers = Capacity, IsVisible = quick || !requestedPrivate, IsOpen = true,
                PlayerTtl = 30000, EmptyRoomTtl = 10000, CleanupCacheOnLeave = true, PublishUserId = true,
                CustomRoomProperties = new Hashtable {
                    ["facility"] = 2,
                    ["name"] = quick ? (matchmakingMode == "BecomeMonster" ? "Become the Monster" : "Open expedition") : string.IsNullOrWhiteSpace(requestedName) ? "Facility room" : requestedName,
                    ["mode"] = quick ? matchmakingMode : requestedMode ?? matchmakingMode,
                    ["private"] = !quick && requestedPrivate
                },
                CustomRoomPropertiesForLobby = new[] { "facility", "name", "mode" }
            };
        }

        public override void OnJoinedRoom() {
            reconnecting = false;
            if(matchmakingMode=="BecomeMonster"&&(PhotonNetwork.CurrentRoom.CustomProperties["mode"] as string)!="BecomeMonster"){
                pending=Operation.None;Busy=true;PhotonNetwork.LeaveRoom(false);Report("Choose a Become the Monster server for this scene.");return;
            }
            PlayFabNetworkAuthenticated=connectionMode==MokraPhotonAuthentication.PlayFabCustom;
            pending = Operation.None;
            Busy = false;
            published = null;
            Publish();
            foreach (var peer in PhotonNetwork.PlayerListOthers) UpdatePeer(peer);
            UpdateRoom();
        }

        public override void OnJoinRoomFailed(short code, string message) =>
            Fail(code == ErrorCode.GameDoesNotExist ? "Private room not found." :
                 code == ErrorCode.GameFull ? "Room is full." :
                 code == ErrorCode.GameClosed ? "Room is closed." : "Could not join room (" + code + ").");

        public override void OnCreateRoomFailed(short code, string message) =>
            Fail(code == ErrorCode.GameIdAlreadyExists ? "That private code is already in use." : "Could not create room (" + code + ").");

        public override void OnJoinRandomFailed(short code, string message) {
            if (pending == Operation.QuickJoin && code == ErrorCode.NoRandomMatchFound) {
                string roomCode = Guid.NewGuid().ToString("N").Substring(0, 10).ToUpperInvariant();
                if (PhotonNetwork.CreateRoom(RoomPrefix + roomCode, BuildOptions(true))) return;
            }
            Fail("Public matchmaking failed (" + code + ").");
        }

        public override void OnLeftRoom() {
            Busy = false;
            published = null; startedAt = 0;
            ClearPeers();
            UpdateRoom();
        }

        public override void OnDisconnected(DisconnectCause cause) {
            connectionAttempt++; PlayFabNetworkAuthenticated=false;serverList.Clear();Servers=Array.Empty<ServerListing>();
            ClearPeers();
            bool wasInRoom = InRoom;
            InRoom = IsHost = IsOpen = IsPrivate = false;
            CurrentCode = Roster = RoomId = RoomName = RoomMode = "";
            Participants = Array.Empty<Participant>();
            OnlineInRegion = null;
            if (!cancelling && !reconnecting && wasInRoom && cause != DisconnectCause.DisconnectByClientLogic &&
                (!services || !services.Restricted) && PhotonNetwork.ReconnectAndRejoin()) {
                reconnecting = Busy = true;
                Report("Reconnecting to your room.");
                return;
            }
            reconnecting = false;
            published = null;
            Fail(cancelling || cause == DisconnectCause.DisconnectByClientLogic ? IdleStatus() : "Disconnected from Photon (" + cause + ").");
            cancelling = false;
        }

        public override void OnPlayerEnteredRoom(RoomPlayer newPlayer) {
            UpdatePeer(newPlayer); UpdateRoom();
            if (PhotonNetwork.IsMasterClient && startedAt != 0)
                PhotonNetwork.RaiseEvent(ModeEvent, new object[]{ RoomMode, startedAt },
                    new RaiseEventOptions { TargetActors = new[]{newPlayer.ActorNumber} }, SendOptions.SendReliable);
        }

        public override void OnPlayerLeftRoom(RoomPlayer oldPlayer) {
            if (peers.TryGetValue(oldPlayer.ActorNumber, out var remote)) Destroy(remote.gameObject);
            peers.Remove(oldPlayer.ActorNumber);
            peerOutfits.Remove(oldPlayer.ActorNumber);
            UpdateRoom();
        }

        public override void OnMasterClientSwitched(RoomPlayer newMasterClient) => UpdateRoom();
        public override void OnRoomPropertiesUpdate(Hashtable changed) => UpdateRoom();
        public override void OnPlayerPropertiesUpdate(RoomPlayer target, Hashtable changed) {
            if (!target.IsLocal && (changed.ContainsKey(OutfitKey)||changed.ContainsKey("mokra-color")||changed.ContainsKey("mokra-rgb9"))) UpdatePeer(target);
            if (!changed.ContainsKey(OutfitKey)) UpdateRoom();
        }

        void UpdateNickname() {
            string name = loadout && loadout.account ? loadout.account.DisplayName : null;
            PhotonNetwork.NickName = string.IsNullOrWhiteSpace(name) ? MokraStarterName.For(loadout&&loadout.account?loadout.account.PlayFabId:null) : name;
        }

        void Publish() {
            if (loadout && loadout.account && loadout.account.State == MokraPlayFab.AccountState.Banned) {
                if (PhotonNetwork.IsConnected) PhotonNetwork.Disconnect();
                else Report(IdleStatus());
                return;
            }
            if (!PhotonNetwork.InRoom || !loadout) return;
            UpdateNickname();
            var ids = loadout.Snapshot();
            int codes=services?services.ColorCodes:0x999;
            int color=services?services.PackedColor:4095;
            if(!(PhotonNetwork.LocalPlayer.CustomProperties["mokra-color"] is int oldColor)||oldColor!=color||
               !(PhotonNetwork.LocalPlayer.CustomProperties["mokra-rgb9"] is int priorCodes)||priorCodes!=codes)
                PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable{["mokra-color"]=color,["mokra-rgb9"]=codes});
            if (published == null || !published.SequenceEqual(ids)) {
                if (PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { [OutfitKey] = ids })) published = ids;
            }
        }

        void UpdateRoom() {
            InRoom = PhotonNetwork.InRoom;
            if (!InRoom) { IsHost = IsOpen = IsPrivate = false; CurrentCode = Roster = RoomId = RoomName = RoomMode = ""; Participants = Array.Empty<Participant>(); Report(IdleStatus()); return; }
            var room = PhotonNetwork.CurrentRoom;
            IsOpen = room.IsOpen;
            IsHost = PhotonNetwork.IsMasterClient;
            IsPrivate = !room.IsVisible;
            RoomId = room.Name;
            RoomName = room.CustomProperties["name"] as string ?? "Facility room";
            RoomMode = room.CustomProperties["mode"] as string ?? "Explore";
            CurrentCode = room.Name.StartsWith(RoomPrefix, StringComparison.Ordinal) ? room.Name.Substring(RoomPrefix.Length) : "";
            Participants = PhotonNetwork.PlayerListOthers.Where(peer => !peer.IsInactive && !string.IsNullOrEmpty(peer.UserId))
                .Select(peer => new Participant { id = peer.UserId, name = peer.NickName ?? "Operator", verified = PlayFabNetworkAuthenticated }).ToArray();
            Roster = string.Join("   ·   ", PhotonNetwork.PlayerList.Select(peer => {
                string name = peer.NickName ?? "Operator";
                name = new string(name.Where(ch => !char.IsControl(ch)).Take(25).ToArray());
                return name + (peer.IsLocal ? " (you)" : "");
            }));
            Report(room.PlayerCount + " / " + room.MaxPlayers + " connected   ·   " + (IsOpen ? "Open" : "Closed"));
        }

        void UpdatePeer(RoomPlayer peer) {
            if (!remoteRig) return;
            if (!peers.TryGetValue(peer.ActorNumber, out var remote)) {
                remote = Instantiate(remoteRig);
                peers.Add(peer.ActorNumber, remote);
            }
            remote.ActorNumber=peer.ActorNumber;remote.UserId=peer.UserId;
            var avatarColor=remote.avatar?remote.avatar.GetComponent<MokraAvatarColor>():null;
            if(avatarColor){
                if(peer.CustomProperties["mokra-rgb9"] is int digits&&digits>=0&&digits<=0x999&&((digits>>8)&15)<=9&&((digits>>4)&15)<=9&&(digits&15)<=9)
                    avatarColor.Apply(MokraServices.DecodeDigits(digits));
                else if(peer.CustomProperties["mokra-color"] is int tint&&tint>=0&&tint<=4095)avatarColor.ApplyPacked(tint);
            }
            var id = peer.UserId;
            remote.gameObject.SetActive(!services || !services.IsBlocked(id));
            var ids = peer.CustomProperties[OutfitKey] as string[];
            if (ids != null && ids.Length != MokraLoadout.SlotCount) return;
            string signal = ids != null ? string.Join("|", ids.Select(value => value != null && value.Length <= 100 ? value : "")) : "";
            if (peerOutfits.TryGetValue(peer.ActorNumber, out var oldSignal) && oldSignal == signal) return;
            peerOutfits[peer.ActorNumber] = signal;
            remote.Apply(ids);

        }

        public Transform AvatarFor(string id,bool requireTracked=true) {
            var owner = PhotonNetwork.PlayerListOthers.FirstOrDefault(peer => peer.UserId == id);
            return owner != null && peers.TryGetValue(owner.ActorNumber, out var rig) && rig && (!requireTracked||rig.HasTrackedPose) ? rig.head : null;
        }

        void ApplySafety() {
            if (!services) return;
            if(services.Restricted){if(Busy&&!InRoom)Cancel();if(PhotonNetwork.InRoom&&!Busy)Leave();return;}
            if(!PhotonNetwork.InRoom)return;
            foreach (var peer in PhotonNetwork.PlayerListOthers) {
                if (peers.TryGetValue(peer.ActorNumber, out var remote) && remote)
                    remote.gameObject.SetActive(!services.IsBlocked(peer.UserId));
            }
        }

        void SetStats() {
            if (!PhotonNetwork.IsConnectedAndReady) return;
            int value = PhotonNetwork.CountOfPlayers;
            if (value <= 0 || OnlineInRegion == value) return;
            OnlineInRegion = value;
            Changed?.Invoke();
        }

        void ClearPeers() {
            receivedHits.Clear();sampledHands=false;publishedFriends="";
            foreach (var remote in peers.Values) if (remote) Destroy(remote.gameObject);
            peers.Clear();
            peerOutfits.Clear();
        }

        void Fail(string text) {
            pending = Operation.None;
            Busy = false;
            Report(text);
        }

        void LateUpdate() {
            if(PhotonNetwork.InRoom){UpdateNickname();UpdatePlayFight();}
            if(Busy&&pending!=Operation.None&&(Time.unscaledTime>requestDeadline||connectionMode!=MokraData.Current.photonAuthentication)){Cancel();Report("Connection cancelled: timeout or authentication settings changed");return;}
            if (Time.unscaledTime >= nextStats) { nextStats = Time.unscaledTime + 5f; SetStats();if(PhotonNetwork.InRoom)PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable{["mokra-ping"]=Mathf.Clamp(PhotonNetwork.GetPing(),0,999)}); }
            if (!PhotonNetwork.InRoom || !player || (UnityEngine.XR.XRSettings.isDeviceActive && !player.TrackingReady) || !player.head || !player.leftHand || !player.rightHand || Time.unscaledTime < nextPose) return;
            nextPose = Time.unscaledTime + .0667f;
            var body = posePacket;
            WritePose(body, 0, player.head);
            WritePose(body, 7, player.leftHand,player.LeftContact);
            WritePose(body, 14, player.rightHand,player.RightContact);
            MokraAvatar.SampleFingers(fingerPacket); for(int i=0;i<6;i++)body[21+i]=fingerPacket[i];
            if(localFace&&Time.unscaledTime>=nextFace){
                nextFace=Time.unscaledTime+.1f;bool changed=Time.unscaledTime>=faceHeartbeat;
                for(int i=0;i<24;i++){facePacket[i]=(byte)Mathf.RoundToInt(Mathf.Clamp01(localFace.Weights[i])*255);changed|=Mathf.Abs(facePacket[i]-sentFace[i])>=3;}
                if(changed){Array.Copy(facePacket,sentFace,24);faceHeartbeat=Time.unscaledTime+.5f;PhotonNetwork.RaiseEvent(FaceEvent,facePacket,RaiseEventOptions.Default,SendOptions.SendUnreliable);}
            }
            PhotonNetwork.RaiseEvent(PoseEvent, body, RaiseEventOptions.Default, SendOptions.SendUnreliable);
        }

        static void WritePose(float[] values, int i, Transform pose,Transform positionTarget=null) {
            Vector3 position = positionTarget?positionTarget.position:pose.position;
            Quaternion rotation = pose.rotation;
            values[i] = position.x; values[i + 1] = position.y; values[i + 2] = position.z;
            values[i + 3] = rotation.x; values[i + 4] = rotation.y; values[i + 5] = rotation.z; values[i + 6] = rotation.w;
        }

        partial void BeginRoomMode() {
            if (!gameplay || !PhotonNetwork.IsMasterClient || Time.unscaledTime < nextMode) return;
            nextMode = Time.unscaledTime + 7f;
            string mode = RoomMode ?? "Explore";
            int stamp = PhotonNetwork.ServerTimestamp;
            if (PhotonNetwork.RaiseEvent(ModeEvent, new object[]{mode,stamp}, RaiseEventOptions.Default,SendOptions.SendReliable))
                ApplyMode(mode,stamp);
        }

        void ApplyMode(string mode,int stamp) {
            if (!gameplay || stamp == startedAt || unchecked(PhotonNetwork.ServerTimestamp - stamp) > 420_000) return;
            startedAt = stamp;
            var selected = mode == "Scrap" ? MokraRound.Mode.Scrap : mode == "Survival" ? MokraRound.Mode.DontSplash : MokraRound.Mode.Explore;
            gameplay.Begin(selected);
        }

        public void OnEvent(EventData data) {
            ReceiveImpact(data);
            ReceivePlayFight(data);
            if(data.Code==FaceEvent && data.CustomData is byte[] face && face.Length==24 && peers.TryGetValue(data.Sender,out var facialPeer)){var animator=facialPeer.avatar.GetComponent<MokraFacialAnimation>();if(animator)animator.Receive(face);}
            if (data.Code == ModeEvent && PhotonNetwork.MasterClient != null && data.Sender == PhotonNetwork.MasterClient.ActorNumber &&
                data.CustomData is object[] mode && mode.Length == 2 && mode[0] is string kind && mode[1] is int stamp)
                ApplyMode(kind,stamp);
            if (data.Code == PoseEvent && data.CustomData is float[] pose && peers.TryGetValue(data.Sender, out var remote))
                remote.Receive(pose);
        }
    }
}
#endif
