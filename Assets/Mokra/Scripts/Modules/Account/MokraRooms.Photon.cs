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
        const byte ModeEvent = 72;
        int startedAt;
        float nextMode;
        MokraRound gameplay;
        const string RoomPrefix = "mokra-";
        bool reconnecting;
        float nextStats;
        readonly Dictionary<int, string> peerOutfits = new();
        readonly Dictionary<int, MokraRemoteRig> peers = new();
        string[] published;
        float nextPose;
        bool cancelling;
        string AppId => (MokraData.Current.photonRealtimeId ?? "").Trim();

        public override void OnEnable() {
            base.OnEnable();
            if (loadout) loadout.Changed += Publish;
        }

        public override void OnDisable() {
            if (loadout) loadout.Changed -= Publish;
            if (services) services.Changed -= ApplySafety;
            ClearPeers();
            if (PhotonNetwork.IsConnected || Busy) PhotonNetwork.Disconnect();
            base.OnDisable();
        }

        partial void StartPhoton() {
            if (services) services.Changed += ApplySafety;
            gameplay = FindObjectOfType<MokraRound>();
        }

        partial void BeginPhoton() {
            cancelling = false;
            if (PhotonNetwork.IsConnectedAndReady) { OnConnectedToMaster(); return; }
            if (!PhotonNetwork.PhotonServerSettings) { Fail("Photon server settings are missing."); return; }
            var account = loadout.account;
            var operation = pending;
            string user = account.PlayFabId;
            account.PhotonToken(AppId, (token,error) => {
                if (!Busy || pending != operation || !this) return;
                if (token == null || user != account.PlayFabId) { Fail(error ?? "PlayFab session changed."); return; }
                var settings = PhotonNetwork.PhotonServerSettings.AppSettings.CopyTo(new AppSettings());
                settings.AppIdRealtime = AppId;
                settings.AppIdVoice = (MokraData.Current.photonVoiceId ?? "").Trim();
                settings.FixedRegion = (MokraData.Current.photonRegion ?? "").Trim();
                settings.AppVersion = MokraData.Current.photonAppVersion;
                PhotonNetwork.AuthValues = new AuthenticationValues(user) { AuthType = CustomAuthenticationType.Custom };
                PhotonNetwork.AuthValues.AddAuthParameter("username", user);
                PhotonNetwork.AuthValues.AddAuthParameter("token", token);
                UpdateNickname();
                void Connect() {
                    if (!Busy || pending != operation || !this) return;
                    if (!PhotonNetwork.ConnectUsingSettings(settings)) Fail("Photon could not start a connection.");
                }
#if PUN_2_OR_NEWER
                var voice = GetComponent<MokraVoiceLink>();
                var voiceId = settings.AppIdVoice;
                if (voice && Guid.TryParse(voiceId, out _)) {
                    account.PhotonToken(voiceId, (voiceToken, fault) => {
                        if (!Busy || pending != operation || !this) return;
                        if (voiceToken != null) {
                            voice.Client.AuthValues = new AuthenticationValues(user) { AuthType = CustomAuthenticationType.Custom };
                            voice.Client.AuthValues.AddAuthParameter("username", user);
                            voice.Client.AuthValues.AddAuthParameter("token", voiceToken);
                            voice.UsePunAuthValues = false;
                            voice.enabled = true;
                        } else voice.enabled = false;
                        Connect();
                    });
                    return;
                }
#endif
                Connect();
            });
        }

        partial void LeavePhoton() {
            if (!PhotonNetwork.LeaveRoom(false)) Fail("Could not leave the room.");
        }

        partial void CancelPhoton() {
            cancelling = true;
            PhotonNetwork.Disconnect();
        }

        partial void SetPhotonOpen(bool open) {
            PhotonNetwork.CurrentRoom.IsOpen = open;
            UpdateRoom();
        }

        public override void OnConnectedToMaster() {
            if (pending == Operation.None) return;
            if (pending == Operation.Connect) { SetStats(); Fail(IdleStatus()); return; }
            bool sent = pending == Operation.QuickJoin
                ? PhotonNetwork.JoinRandomRoom(new Hashtable { ["facility"] = 2, ["mode"] = "Explore" }, Capacity)
                : pending == Operation.Exact ? PhotonNetwork.JoinRoom(requestedCode)
                : pending == Operation.Join ? PhotonNetwork.JoinRoom(RoomPrefix + requestedCode)
                : PhotonNetwork.CreateRoom(RoomPrefix + requestedCode, BuildOptions(false));
            if (!sent) Fail("The room service is busy. Try again.");
        }

        RoomOptions BuildOptions(bool quick) {
            return new RoomOptions {
                MaxPlayers = Capacity, IsVisible = quick || !requestedPrivate, IsOpen = true,
                PlayerTtl = 30000, EmptyRoomTtl = 10000, CleanupCacheOnLeave = true, PublishUserId = true,
                CustomRoomProperties = new Hashtable {
                    ["facility"] = 2,
                    ["name"] = quick ? "Open expedition" : string.IsNullOrWhiteSpace(requestedName) ? "Facility room" : requestedName,
                    ["mode"] = quick ? "Explore" : requestedMode ?? "Explore",
                    ["private"] = !quick && requestedPrivate
                },
                CustomRoomPropertiesForLobby = new[] { "facility", "name", "mode" }
            };
        }

        public override void OnJoinedRoom() {
            reconnecting = false;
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
            if (!target.IsLocal && changed.ContainsKey(OutfitKey)) UpdatePeer(target);
            if (!changed.ContainsKey(OutfitKey)) UpdateRoom();
        }

        void UpdateNickname() {
            string name = loadout && loadout.account ? loadout.account.DisplayName : null;
            PhotonNetwork.NickName = string.IsNullOrWhiteSpace(name) ? "Operator" : name;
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
                .Select(peer => new Participant { id = peer.UserId, name = peer.NickName ?? "Operator" }).ToArray();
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
            var id = peer.UserId;
            remote.gameObject.SetActive(!services || !services.IsBlocked(id));
            var ids = peer.CustomProperties[OutfitKey] as string[];
            if (ids != null && ids.Length != MokraLoadout.SlotCount) return;
            string signal = ids != null ? string.Join("|", ids.Select(value => value != null && value.Length <= 100 ? value : "")) : "";
            if (peerOutfits.TryGetValue(peer.ActorNumber, out var oldSignal) && oldSignal == signal) return;
            peerOutfits[peer.ActorNumber] = signal;
            if (services && !string.IsNullOrEmpty(id)) {
                services.ReadOutfit(id, loaded => {
                    if (remote && peerOutfits.TryGetValue(peer.ActorNumber, out var current) && current == signal)
                        remote.Apply(loaded);
                });
            } else {
                remote.Apply(null);
            }
        }

        public Transform AvatarFor(string id) {
            var owner = PhotonNetwork.PlayerListOthers.FirstOrDefault(peer => peer.UserId == id);
            return owner != null && peers.TryGetValue(owner.ActorNumber, out var rig) && rig && rig.HasTrackedPose ? rig.head : null;
        }

        void ApplySafety() {
            if (!services || !PhotonNetwork.InRoom) return;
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
            if (Time.unscaledTime >= nextStats) { nextStats = Time.unscaledTime + 5f; SetStats(); }
            if (!PhotonNetwork.InRoom || !player || !player.head || !player.leftHand || !player.rightHand || Time.unscaledTime < nextPose) return;
            nextPose = Time.unscaledTime + .0667f;
            var body = new float[21];
            WritePose(body, 0, player.head);
            WritePose(body, 7, player.LeftContact ? player.LeftContact : player.leftHand);
            WritePose(body, 14, player.RightContact ? player.RightContact : player.rightHand);
            PhotonNetwork.RaiseEvent(PoseEvent, body, RaiseEventOptions.Default, SendOptions.SendUnreliable);
        }

        static void WritePose(float[] values, int i, Transform pose) {
            Vector3 position = pose.position;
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
            if (data.Code == ModeEvent && PhotonNetwork.MasterClient != null && data.Sender == PhotonNetwork.MasterClient.ActorNumber &&
                data.CustomData is object[] mode && mode.Length == 2 && mode[0] is string kind && mode[1] is int stamp)
                ApplyMode(kind,stamp);
            if (data.Code == PoseEvent && data.CustomData is float[] pose && peers.TryGetValue(data.Sender, out var remote))
                remote.Receive(pose);
        }
    }
}
#endif
