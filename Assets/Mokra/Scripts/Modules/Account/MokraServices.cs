using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Mokra {
    [DisallowMultipleComponent]
    public sealed class MokraServices : MonoBehaviour {
        public MokraPlayFab account;
        public MokraRooms rooms;
        public event Action Changed;
        public event Action<string[]> OutfitLoaded;
        public string Role { get; private set; } = "player";
        public bool Verified { get; private set; }
        public bool Gateway { get; private set; }
        public bool IsStaff => account && account.IsReady && (Role == "owner" || Role == "moderator");
        public string Bulletin { get; private set; }
        public bool Restricted { get; private set; }
        public bool Busy { get; private set; }
        public string Feedback { get; private set; } = "";
        public JObject StaffResult { get; private set; }
        readonly HashSet<string> blocked = new(StringComparer.Ordinal);
        readonly HashSet<string> muted = new(StringComparer.Ordinal);
        string profile;
        float nextPoll;
        bool polling;
        long revision;

        void Awake() {
            if (!account) account = FindObjectOfType<MokraPlayFab>();
            if (!rooms) rooms = FindObjectOfType<MokraRooms>();
        }

        void OnEnable() { if (account) account.onChanged.AddListener(AccountChanged); AccountChanged(); }
        void OnDisable() { if (account) account.onChanged.RemoveListener(AccountChanged); }

        void AccountChanged() {
            string id = account && account.IsReady ? account.PlayFabId : null;
            if (profile == id) return;
            profile = id;
            Role = "player"; Verified = Gateway = Restricted = false;
            StaffResult = null; Bulletin = null; revision = 0;
            blocked.Clear(); muted.Clear();
            nextPoll = 0;
            if (id != null && MokraData.Current.useCloudScript) account.Cloud("MokraReadOutfit", new JObject(), (data,error) => {
                if (profile == id && (bool?)data?["stored"] == true) OutfitLoaded?.Invoke(Strings(data["outfit"]));
            });
            Changed?.Invoke();
        }

        void Update() {
            if (!account || !account.IsReady || !MokraData.Current.useCloudScript || polling || Time.unscaledTime < nextPoll) return;
            string id = profile;
            polling = true;
            nextPoll = Time.unscaledTime + (rooms && rooms.InRoom ? 14f : 30f);
            account.Cloud("MokraSession", new JObject { ["room"] = rooms ? rooms.RoomId ?? "" : "" }, (data,error) => {
                polling = false;
                if (profile != id) return;
                if (data == null) {
                    if (Gateway || IsStaff) {
                        Role = "player"; Gateway = false; StaffResult = null;
                        Changed?.Invoke();
                    }
                    return;
                }
                string nextRole = (string)data["role"] ?? "player";
                if (Role != nextRole) StaffResult = null;
                Role = nextRole;
                Verified = (bool?)data["verified"] == true;
                Gateway = (bool?)data["gatewayAvailable"] == true;
                ApplySocial(data["social"] as JObject);
                var live = data["live"] as JObject;
                var maintenance = live?["maintenance"] as JObject;
                var deny = live?["restriction"] as JObject;
                long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                bool maintenanceActive = (long?)maintenance?["expires"] > now;
                long update = (long?)maintenance?["revision"] ?? 0;
                Restricted = deny != null || maintenanceActive;
                var announce = (live?["announcements"] as JArray)?.FirstOrDefault() as JObject;
                Bulletin = Restricted
                    ? (string)(maintenanceActive ? maintenance["message"] : deny["reason"])
                    : (string)announce?["message"];
                if (rooms && rooms.InRoom && (Restricted || (revision != 0 && update > revision)))
                    rooms.Leave();
                revision = update;
                Changed?.Invoke();
            });
        }

        public bool IsMuted(string id) => !string.IsNullOrEmpty(id) && (muted.Contains(id) || blocked.Contains(id));
        public bool IsBlocked(string id) => !string.IsNullOrEmpty(id) && blocked.Contains(id);

        void ApplySocial(JObject payload) {
            if (payload == null) return;
            muted.Clear(); blocked.Clear();
            foreach (var id in Strings(payload["muted"])) muted.Add(id);
            foreach (var id in Strings(payload["blocked"])) blocked.Add(id);
        }

        static string[] Strings(JToken array) => array is JArray values ? values.Values<string>().Where(v => v != null).ToArray() : Array.Empty<string>();

        public void ReadOutfit(string id, Action<string[]> ready) {
            if (!account || !account.IsReady || string.IsNullOrEmpty(id)) { ready(null); return; }
            account.Cloud("MokraReadOutfit", new JObject { ["target"] = id }, (data, error) => {
                var list = Strings(data?["outfit"]);
                ready(list.Length == MokraLoadout.SlotCount ? list : null);
            });
        }

        public void SaveOutfit(string[] items, Action<string[]> done) {
            Send("MokraSaveOutfit", new JObject { ["outfit"] = new JArray(items) }, data => done(Strings(data["outfit"])), () => done(null));
        }

        public void Social(string action, string target, bool enabled, string reason = "", string kind = "") {
            Send("MokraSafety", new JObject { ["action"] = action, ["target"] = target, ["enabled"] = enabled,
                ["reason"] = reason, ["kind"] = kind }, data => ApplySocial(data["social"] as JObject));
        }

        public void ClearStaffResult() { StaffResult = null; }

        public void Staff(JObject args) {
            if (!IsStaff) return;
            Send("MokraStaff", args, data => StaffResult = data);
        }

        void Send(string function, JObject args, Action<JObject> success, Action failure = null) {
            if (!account || !account.IsReady || !Gateway || Busy) { failure?.Invoke(); return; }
            string id = profile;
            Busy = true;
            Feedback = "Sending request";
            args["requestId"] = Guid.NewGuid().ToString("N");
            Changed?.Invoke();
            account.Cloud(function, args, (data,error) => {
                Busy = false;
                if (profile != id) { failure?.Invoke(); return; }
                Feedback = data == null ? error ?? "Request failed" : "Request complete";
                if (data != null) success?.Invoke(data);
                else failure?.Invoke();
                Changed?.Invoke();
            });
        }
    }
}
