using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
#if PHOTON_UNITY_NETWORKING
using Photon.Pun;
#endif
namespace Mokra {
    [DisallowMultipleComponent]
    public sealed class MokraMonsterStaff : MonoBehaviour {
        public MokraMonsterGame game;
        public bool Busy { get; private set; }
        public string Status { get; private set; } = "Settings apply to the next round";
        float nextPoll, pendingDeadline;
        bool polling;
        string pendingId, pendingSession;
        void Awake() { if (!game) game = GetComponent<MokraMonsterGame>(); }
        void OnDisable() { Busy = polling = false; pendingId = null; }
        JObject Context() {
#if PHOTON_UNITY_NETWORKING
            if (game && game.Online) return new JObject { ["room"] = PhotonNetwork.CurrentRoom.Name,
                ["region"] = PhotonNetwork.CloudRegion, ["version"] = MokraData.Current.photonAppVersion, ["session"] = game.Current.session };
#endif
            return null;
        }
        public void Send(string action, int round = 120, int vote = 25, int hide = 10, int minimum = 2, string map = "", string monster = "") {
            if (Busy || !game || !game.StaffAllowed || !game.account || !game.account.IsReady) return;
            var body = Context(); if (body == null) return;
            body["action"] = action; body["requestId"] = Guid.NewGuid().ToString("N");
            if (action == "configure") { body["roundSeconds"] = round; body["voteSeconds"] = vote; body["hideSeconds"] = hide; body["minimumPlayers"] = minimum; body["map"] = map ?? ""; body["monster"] = monster ?? ""; }
            Busy = true; Status = "Authorizing server command...";
            string identity = game.account.PlayFabId, session = game.Current.session;
            game.account.Cloud("SetMokraMonsterCommand", body, (data, error) => {
                if (!this || !game || game.Current.session != session || identity != game.account.PlayFabId) { if(this) { Busy = false; Status = "Lobby changed"; } return; }
                if (error != null || (bool?)data?["ok"] != true) { Busy = false; Status = error ?? (string)data?["error"] ?? "Command unavailable"; return; }
                pendingId = (string)body["requestId"]; pendingSession = session; pendingDeadline = Time.unscaledTime + 35;
                Status = "Approved / waiting for round host..."; nextPoll = 0;
            });
        }
        void Update() {
            if (!game) return;
            if (pendingId != null) {
                if (game.Current.session != pendingSession) { pendingId = null; Busy = false; Status = "Lobby changed"; }
                else if (game.Current.consumed.Contains(pendingId)) { pendingId = null; Busy = false; Status = "Server command applied"; }
                else if (Time.unscaledTime > pendingDeadline) { pendingId = null; Busy = false; Status = "Command expired / check server state"; }
            }
            if (!game.Authority || !game.Online || !game.account || !game.account.IsReady || polling || Time.unscaledTime < nextPoll) return;
            var body = Context(); if (body == null) return;
            nextPoll = Time.unscaledTime + 4; polling = true;
            string session = game.Current.session, identity = game.account.PlayFabId;
            body["players"] = new JArray(game.Roster().Select(member => member.id).Where(id => !string.IsNullOrEmpty(id)));
            game.account.Cloud("GetMokraMonsterCommands", body, (data, error) => {
                if (!this) return; polling = false;
                if (!game || !game.Authority || !game.Online || session != game.Current.session || identity != game.account.PlayFabId || error != null || (bool?)data?["ok"] != true) return;
                if (data["commands"] is JArray commands) foreach(var command in commands.OfType<JObject>()) game.ApplyStaffDecision(command);
            });
        }
    }
}
