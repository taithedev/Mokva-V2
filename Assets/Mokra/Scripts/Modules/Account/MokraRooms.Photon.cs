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
        const string RoomPrefix = "facility-";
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
            ClearPeers();
            if (PhotonNetwork.InRoom || Busy) PhotonNetwork.Disconnect();
            base.OnDisable();
        }

        partial void BeginPhoton() {
            cancelling = false;
            if (PhotonNetwork.IsConnectedAndReady) { OnConnectedToMaster(); return; }
            if (!PhotonNetwork.PhotonServerSettings) { Fail("Photon server settings are missing."); return; }
            var settings = PhotonNetwork.PhotonServerSettings.AppSettings.CopyTo(new AppSettings());
            settings.AppIdRealtime = AppId;
            settings.AppIdVoice = (MokraData.Current.photonVoiceId ?? "").Trim();
            settings.FixedRegion = (MokraData.Current.photonRegion ?? "").Trim();
            settings.AppVersion = MokraData.Current.photonAppVersion;
            UpdateNickname();
            if (!PhotonNetwork.ConnectUsingSettings(settings)) Fail("Photon could not start a connection.");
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
            var options = new RoomOptions {
                MaxPlayers = 8, IsVisible = pending == Operation.QuickJoin, IsOpen = true,
                CleanupCacheOnLeave = true, PublishUserId = false,
                CustomRoomProperties = new Hashtable { ["facility"] = 1 },
                CustomRoomPropertiesForLobby = new[] { "facility" }
            };
            bool sent = pending == Operation.QuickJoin
                ? PhotonNetwork.JoinRandomOrCreateRoom(new Hashtable { ["facility"] = 1 }, 8, roomOptions: options)
                : pending == Operation.Join ? PhotonNetwork.JoinRoom(RoomPrefix + requestedCode)
                : PhotonNetwork.CreateRoom(RoomPrefix + requestedCode, options);
            if (!sent) Fail("The room service is busy. Try again.");
        }

        public override void OnJoinedRoom() {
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

        public override void OnJoinRandomFailed(short code, string message) => Fail("Public matchmaking failed (" + code + ").");

        public override void OnLeftRoom() {
            Busy = false;
            published = null;
            ClearPeers();
            UpdateRoom();
        }

        public override void OnDisconnected(DisconnectCause cause) {
            ClearPeers();
            InRoom = IsHost = IsOpen = IsPrivate = false;
            CurrentCode = Roster = "";
            published = null;
            Fail(cancelling || cause == DisconnectCause.DisconnectByClientLogic ? IdleStatus() : "Disconnected from Photon (" + cause + ").");
            cancelling = false;
        }

        public override void OnPlayerEnteredRoom(RoomPlayer newPlayer) { UpdatePeer(newPlayer); UpdateRoom(); }

        public override void OnPlayerLeftRoom(RoomPlayer oldPlayer) {
            if (peers.TryGetValue(oldPlayer.ActorNumber, out var remote)) Destroy(remote.gameObject);
            peers.Remove(oldPlayer.ActorNumber);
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
            if (!InRoom) { IsHost = IsOpen = IsPrivate = false; CurrentCode = Roster = ""; Report(IdleStatus()); return; }
            var room = PhotonNetwork.CurrentRoom;
            IsOpen = room.IsOpen;
            IsHost = PhotonNetwork.IsMasterClient;
            IsPrivate = room.Name.StartsWith(RoomPrefix, StringComparison.Ordinal);
            CurrentCode = IsPrivate ? room.Name.Substring(RoomPrefix.Length) : "";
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
            var ids = peer.CustomProperties[OutfitKey] as string[];
            remote.Apply(ids?.Length == MokraLoadout.SlotCount ? ids : null);
        }

        void ClearPeers() {
            foreach (var remote in peers.Values) if (remote) Destroy(remote.gameObject);
            peers.Clear();
        }

        void Fail(string text) {
            pending = Operation.None;
            Busy = false;
            Report(text);
        }

        void LateUpdate() {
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

        public void OnEvent(EventData data) {
            if (data.Code == PoseEvent && data.CustomData is float[] pose && peers.TryGetValue(data.Sender, out var remote))
                remote.Receive(pose);
        }
    }
}
#endif
