using System;
using System.Text.RegularExpressions;
using UnityEngine;
#if PHOTON_UNITY_NETWORKING
using Photon.Pun;
#endif

namespace Mokra {
#if PHOTON_UNITY_NETWORKING
    public sealed partial class MokraRooms : MonoBehaviourPunCallbacks, Photon.Realtime.IOnEventCallback {
#else
    public sealed partial class MokraRooms : MonoBehaviour {
#endif
        public MokraPlayer player;
        public MokraLoadout loadout;
        public MokraRemoteRig remoteRig;
        public MokraServices services;
        public event Action Changed;
        static readonly Regex Code = new Regex("^[A-Z0-9]{3,12}$");
        public const byte Capacity = 10;

        public string Status { get; private set; }
        public string CurrentCode { get; private set; }
        public string Roster { get; private set; }
        public string RoomId { get; private set; }
        public string RoomName { get; private set; }
        public string RoomMode { get; private set; }
        public int? OnlineInRegion { get; private set; }
        public bool IsPrivate { get; private set; }
        public bool IsHost { get; private set; }
        public bool IsOpen { get; private set; }
        public bool InRoom { get; private set; }
        public bool Busy { get; private set; }

        public sealed class Participant {
            public string id, name;
        }

        public Participant[] Participants { get; private set; } = Array.Empty<Participant>();

        public bool Available {
            get {
#if PHOTON_UNITY_NETWORKING
                return Guid.TryParse(AppId, out var app) && app != Guid.Empty && loadout && loadout.account && loadout.account.IsReady &&
                    (!services || !services.Restricted);
#else
                return false;
#endif
            }
        }

        enum Operation { None, QuickJoin, Join, Create, Exact, Connect }
        Operation pending;
        string requestedCode, requestedName, requestedMode;
        bool requestedPrivate;

        void Awake() {
            if (!player) player = FindObjectOfType<MokraPlayer>();
            if (!loadout) loadout = FindObjectOfType<MokraLoadout>();
            Status = IdleStatus();
        }

        void Start() {
            if (!services) services = FindObjectOfType<MokraServices>();
            StartPhoton();
        }

        public void QuickJoin() => Request(Operation.QuickJoin, "");
        public void Join(string code) => Request(Operation.Join, code);
        public void Create(string code) => Create(code, "", true, "Explore");
        public void ConnectForStatus() => Request(Operation.Connect, "");

        public void Create(string code, string name, bool privateRoom, string mode) {
            name = (name ?? "").Trim();
            if (name.Length > 24) return;
            requestedName = name;
            requestedPrivate = privateRoom;
            requestedMode = mode == "Scrap" || mode == "Survival" ? mode : "Explore";
            Request(Operation.Create, code);
        }

        public void JoinExact(string room) {
            if (string.IsNullOrEmpty(room) || room.Length > 64 || !services || !services.IsStaff) return;
            Request(Operation.Exact, room);
        }

        void Request(Operation operation, string code) {
            if (!Available || Busy || InRoom) { Report(IdleStatus()); return; }
            code = (code ?? "").Trim();
            if (operation == Operation.Join || operation == Operation.Create) {
                code = code.ToUpperInvariant();
                if (!Code.IsMatch(code)) { Report("Enter a room code of 3–12 letters or digits."); return; }
            }
            requestedCode = code;
            pending = operation;
            Busy = true;
            Report("Connecting to room service.");
            BeginPhoton();
        }

        public void Leave() {
            if (!InRoom || Busy) return;
            Busy = true;
            Report("Leaving room.");
            LeavePhoton();
        }

        public void StartRoomMode() { if (InRoom && IsHost) BeginRoomMode(); }

        partial void BeginRoomMode();

        public void ToggleOpen() {
            if (InRoom && IsHost && !Busy) SetPhotonOpen(!IsOpen);
        }

        public void Cancel() {
            if (!Busy || InRoom) return;
            pending = Operation.None;
            Busy = false;
            CancelPhoton();
            Report(IdleStatus());
        }

        void Report(string text) {
            Status = text;
            Changed?.Invoke();
        }

        string IdleStatus() {
#if PHOTON_UNITY_NETWORKING
            if (services && services.Restricted) return services.Bulletin ?? "Room access is restricted.";
            if (!Guid.TryParse(AppId, out var app) || app == Guid.Empty) return "Photon App ID has not been configured.";
            return loadout && loadout.account && loadout.account.IsReady
                ? "Join a public room or enter a room code." : "Sign in to PlayFab to use online rooms.";
#else
            return "Photon PUN 2 is unavailable.";
#endif
        }

        partial void StartPhoton();
        partial void BeginPhoton();
        partial void LeavePhoton();
        partial void CancelPhoton();
        partial void SetPhotonOpen(bool open);
    }
}
