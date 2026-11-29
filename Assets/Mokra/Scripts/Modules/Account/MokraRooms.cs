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
        public string photonAppId;
        public event Action Changed;
        static readonly Regex Code = new Regex("^[A-Z0-9]{3,12}$");

        public string Status { get; private set; }
        public string CurrentCode { get; private set; }
        public string Roster { get; private set; }
        public bool IsPrivate { get; private set; }
        public bool IsHost { get; private set; }
        public bool IsOpen { get; private set; }
        public bool InRoom { get; private set; }
        public bool Busy { get; private set; }

        public bool Available {
            get {
#if PHOTON_UNITY_NETWORKING
                return Guid.TryParse(AppId, out _) && (!loadout || !loadout.account || loadout.account.State != MokraPlayFab.AccountState.Banned);
#else
                return false;
#endif
            }
        }

        enum Operation { None, QuickJoin, Join, Create }
        Operation pending;
        string requestedCode;

        void Awake() {
            if (!player) player = FindObjectOfType<MokraPlayer>();
            if (!loadout) loadout = FindObjectOfType<MokraLoadout>();
            Status = IdleStatus();
        }

        public void QuickJoin() => Request(Operation.QuickJoin, "");
        public void Join(string code) => Request(Operation.Join, code);
        public void Create(string code) => Request(Operation.Create, code);

        void Request(Operation operation, string code) {
            if (!Available || Busy || InRoom) return;
            code = (code ?? "").Trim().ToUpperInvariant();
            if (operation != Operation.QuickJoin && !Code.IsMatch(code)) return;
            requestedCode = code;
            pending = operation;
            Busy = true;
            Report("Connecting to room service…");
            BeginPhoton();
        }

        public void Leave() {
            if (!InRoom || Busy) return;
            Busy = true;
            Report("Leaving room…");
            LeavePhoton();
        }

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
            if (loadout && loadout.account && loadout.account.State == MokraPlayFab.AccountState.Banned)
                return "Room access is unavailable for this account.";
            return Available ? "Join public exploration or enter a private code." : "Photon App ID has not been configured.";
#else
            return "Install Photon PUN 2 to enable online rooms.";
#endif
        }

        partial void BeginPhoton();
        partial void LeavePhoton();
        partial void CancelPhoton();
        partial void SetPhotonOpen(bool open);
    }
}
