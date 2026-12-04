using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;
#if PHOTON_UNITY_NETWORKING
using Photon.Pun;
using Photon.Realtime;
using Hashtable = ExitGames.Client.Photon.Hashtable;
#endif

namespace Mokra {
    [DisallowMultipleComponent, DefaultExecutionOrder(200)]
    public sealed partial class MokraMonsterGame :
#if PHOTON_UNITY_NETWORKING
        MonoBehaviourPunCallbacks {
#else
        MonoBehaviour {
#endif
        public enum Phase { Waiting, Voting, Hiding, Round, Results }
        [Serializable] public sealed class Member {
            public int actor;
            public string id, name;
            public int misses;
        }
        [Serializable] public sealed class State {
            public string session = "", ballot = "", map = "", nextMap = "", nextMonster = "", message = "";
            public int revision, round, monster, roundSeconds = 120, voteSeconds = 25, hideSeconds = 10, minimumPlayers = 2;
            public Phase phase;
            public double deadline, pausedRemaining;
            public bool paused;
            public int[] participants = Array.Empty<int>(), caught = Array.Empty<int>();
            public Member[] members = Array.Empty<Member>();
            public string[] consumed = Array.Empty<string>();
        }
        public MokraMonsterCatalog catalog;
        public MokraPlayer player;
        public MokraRooms rooms;
        public MokraServices services;
        public MokraPlayFab account;
        public Transform lobbySpawn;
        [Header("Chosen map teleport points")]
        [Tooltip("Assign the point you want players to arrive at for EACH voting card. The lobby is never a round map.")]
        public MokraMonsterDestination[] mapDestinations = Array.Empty<MokraMonsterDestination>();
        [Tooltip("Lobby geometry is excluded from map choices.")]
        public Renderer lobbyGeometry;
        [HideInInspector]
        public Vector3 mapOrigin = new Vector3(500, 0, 500);
        [Range(2, 10)] public int minimumPlayers = 2;
        [Range(30, 900)] public int roundSeconds = 120;
        [Range(5, 120)] public int voteSeconds = 25;
        [Range(0, 60)] public int hideSeconds = 10;
        [Range(.3f, 2)] public float tagDistance = 1.2f;
        [Tooltip("Colliders blocking a tag; defaults to world geometry.")]
        public LayerMask tagObstruction = 1;
        [Tooltip("Enable only for local setup checks. Never grants staff access.")]
        public bool offlinePreview = true;
        [Tooltip("Optional cosmetic effect attached to the monster's head on each client. No gameplay colliders.")]
        public GameObject monsterEffect;
        public UnityEngine.Events.UnityEvent<bool> localMonsterChanged = new UnityEngine.Events.UnityEvent<bool>();
        public event Action Changed;
        public State Current { get; private set; } = new State();
        public MokraMonsterMap LoadedMap { get; private set; }
        public string Status { get; private set; } = "Waiting for players";
        public bool StaffAllowed => services && services.IsStaff && Online && rooms && rooms.PlayFabNetworkAuthenticated;
        public bool IsLocalMonster => (Current.phase == Phase.Hiding || Current.phase == Phase.Round) && Current.monster == LocalActor;
        public int LocalActor {
            get {
#if PHOTON_UNITY_NETWORKING
                if (Online) return PhotonNetwork.LocalPlayer.ActorNumber;
#endif
                return 1;
            }
        }
        public bool Online {
            get {
#if PHOTON_UNITY_NETWORKING
                return PhotonNetwork.InRoom;
#else
                return false;
#endif
            }
        }
        public bool Authority {
            get {
#if PHOTON_UNITY_NETWORKING
                if (Online) return PhotonNetwork.IsMasterClient;
#endif
                return offlinePreview;
            }
        }
        public double Now {
            get {
#if PHOTON_UNITY_NETWORKING
                if (Online) return PhotonNetwork.Time;
#endif
                return Time.realtimeSinceStartupAsDouble;
            }
        }
        public double Remaining => Current.paused ? Current.pausedRemaining : Math.Max(0, Current.deadline - Now);
        public string LocalVote { get; private set; } = "";
        public float LocalChance {
            get {
                var roster = Roster();
                var local = roster.FirstOrDefault(member => member.actor == LocalActor);
                if (!string.IsNullOrEmpty(Current.nextMonster) && roster.Any(member => member.id == Current.nextMonster))
                    return local != null && local.id == Current.nextMonster ? 100 : 0;
                return local == null ? 0 : MokraMonsterRules.Chance(local.misses, roster.Select(member => member.misses));
            }
        }
        public string MonsterName => Current.members.FirstOrDefault(member => member.actor == Current.monster)?.name ?? "Unknown";
        public MokraMonsterDestination Destination(string id) => Array.Find(mapDestinations, entry => entry != null && entry.mapId == id && entry.Ready);
        public bool CanPlayMap(string id) {
            var map = catalog ? catalog.Find(id) : null;
            var destination = Destination(id);
            return map != null && map.enabled && !string.IsNullOrWhiteSpace(id) && destination != null &&
                (!lobbyGeometry || !lobbyGeometry.bounds.Contains(destination.playerTeleportPoint.position + Vector3.up * .1f));
        }
        public List<MokraMonsterCatalog.Map> PlayableMaps() => catalog ? catalog.maps.Where(map => map != null && CanPlayMap(map.id)).GroupBy(map => map.id).Select(group => group.First()).ToList() : new List<MokraMonsterCatalog.Map>();
        const string StateKey = "mokra-monster-v1", VoteKey = "mokra-monster-vote-v1";
        bool wasOnline, initialized, localInMap;
        string loadedId = "", localBallot = "", appliedRound = "";
        float nextTick, tagGrace;
        Vector3 fallbackLobby;
        Quaternion fallbackRotation;
        GameObject activeMonsterEffect;
        Transform effectParent;
        bool lastLocalMonster;
        MokraRound legacyRound;
        bool legacyEnabled, recoveryEnabled;
        MokraRecovery recovery;

        void Awake() {
            if (!player) player = FindObjectOfType<MokraPlayer>();
            if (!rooms) rooms = FindObjectOfType<MokraRooms>();
            if (!services) services = FindObjectOfType<MokraServices>();
            if (!account) account = FindObjectOfType<MokraPlayFab>();
            if (player) { fallbackLobby = player.transform.position; fallbackRotation = player.transform.rotation; recovery = player.GetComponent<MokraRecovery>(); }
            legacyRound = FindObjectOfType<MokraRound>();
            var commands = GetComponent<MokraMonsterStaff>();
            if (!commands) commands = gameObject.AddComponent<MokraMonsterStaff>();
            commands.game = this;
        }
        void Start() {
            // Take ownership of round timing without replacing locomotion or account services.
            if (legacyRound) { legacyEnabled = legacyRound.enabled; legacyRound.enabled = false; }
            if (recovery) recoveryEnabled = recovery.enabled;
            ResetState();
        }
        void OnDestroy() {
            ReturnToLobby();
            if (LoadedMap) Destroy(LoadedMap.gameObject);
            if (activeMonsterEffect) Destroy(activeMonsterEffect);
            if (legacyRound) legacyRound.enabled = legacyEnabled;
            if (recovery) recovery.enabled = recoveryEnabled;
        }
        void ResetState() {
            Current = new State { session = Guid.NewGuid().ToString("N"),
                minimumPlayers = Mathf.Clamp(minimumPlayers, 2, 10), roundSeconds = Mathf.Clamp(roundSeconds, 30, 900),
                voteSeconds = Mathf.Clamp(voteSeconds, 5, 120), hideSeconds = Mathf.Clamp(hideSeconds, 0, 60) };
            initialized = true; localBallot = LocalVote = "";
            ApplyLocalState();
        }
        public List<Member> Roster() {
            var result = new List<Member>();
#if PHOTON_UNITY_NETWORKING
            if (Online) {
                foreach (var peer in PhotonNetwork.PlayerList.OrderBy(peer => peer.ActorNumber)) if (!peer.IsInactive) {
                    var old = Current.members.FirstOrDefault(member => member.id == peer.UserId);
                    result.Add(new Member { actor = peer.ActorNumber, id = peer.UserId ?? "", name = CleanName(peer.NickName), misses = old?.misses ?? 0 });
                }
                return result;
            }
#endif
            if (offlinePreview) result.Add(new Member { actor = 1, id = "offline", name = "YOU / LOCAL PREVIEW", misses = 0 });
            return result;
        }
        static string CleanName(string name) => new string((name ?? "Operator").Where(ch => !char.IsControl(ch) && ch != '<' && ch != '>').Take(25).ToArray());
        void Update() {
            if (!initialized) return;
            if (wasOnline != Online) {
                wasOnline = Online;
                ReturnToLobby(); ResetState();
#if PHOTON_UNITY_NETWORKING
                if (Online && PhotonNetwork.CurrentRoom.CustomProperties[StateKey] is string json) ReadState(json);
#endif
            }
            ApplyLocalState();
            if (!Authority || Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + .1f;
            var roster = Roster();
            if (Current.members.Length != roster.Count || Current.members.Where((m, i) => i >= roster.Count || m.actor != roster[i].actor || m.name != roster[i].name).Any()) {
                Current.members = roster.ToArray(); Commit();
            }
            if (Current.paused) return;
            var maps = PlayableMaps();
            if (Current.phase == Phase.Waiting) {
                Status = maps.Count == 0 ? "No maps available" : roster.Count < Current.minimumPlayers ? "Waiting for players / " + roster.Count + " of " + Current.minimumPlayers : "Ready";
                if (roster.Count >= Current.minimumPlayers && maps.Count > 0) BeginVote();
                return;
            }
            if (Current.phase == Phase.Voting && roster.Count < Current.minimumPlayers) { Wait("Not enough players"); return; }
            if (Current.phase == Phase.Hiding || Current.phase == Phase.Round) {
                if (!roster.Any(member => member.actor == Current.monster)) { Finish("MONSTER LEFT / RUNNERS WIN"); return; }
                if (AliveRunners(roster).Count == 0) { Finish("MONSTER WINS / ALL RUNNERS CAUGHT"); return; }
            }
            if (Remaining <= 0) {
                switch (Current.phase) {
                    case Phase.Voting: BeginRound(); break;
                    case Phase.Hiding: Current.phase = Phase.Round; Current.deadline = Now + Current.roundSeconds; Current.message = "THE MONSTER IS LOOSE"; Commit(); tagGrace = Time.unscaledTime + 1; break;
                    case Phase.Round: Finish("TIME UP / RUNNERS WIN"); break;
                    case Phase.Results: Wait(""); break;
                }
            }
            if (Current.phase == Phase.Round && Time.unscaledTime >= tagGrace) CheckTags(roster);
        }
        public void Vote(string mapId) {
            if (Current.phase != Phase.Voting || Current.paused || !CanPlayMap(mapId)) return;
            LocalVote = mapId; localBallot = Current.ballot;
#if PHOTON_UNITY_NETWORKING
            if (Online) PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { [VoteKey] = Current.ballot + "/" + mapId });
#endif
            Changed?.Invoke();
        }
        public Dictionary<string, int> Votes() {
            var votes = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var map in PlayableMaps()) votes[map.id] = 0;
            if (Current.phase != Phase.Voting) return votes;
#if PHOTON_UNITY_NETWORKING
            if (Online) {
                foreach (var peer in PhotonNetwork.PlayerList) {
                    if (peer.IsInactive || !(peer.CustomProperties[VoteKey] is string ballot)) continue;
                    string prefix = Current.ballot + "/";
                    if (ballot.StartsWith(prefix, StringComparison.Ordinal) && votes.ContainsKey(ballot.Substring(prefix.Length))) votes[ballot.Substring(prefix.Length)]++;
                }
                return votes;
            }
#endif
            if (localBallot == Current.ballot && votes.ContainsKey(LocalVote)) votes[LocalVote]++;
            return votes;
        }
        void BeginVote() {
            Current.phase = Phase.Voting; Current.ballot = Guid.NewGuid().ToString("N");
            Current.deadline = Now + Current.voteSeconds; Current.message = "PICK THE NEXT MAP";
            Current.map = ""; Current.monster = 0; Current.participants = Current.caught = Array.Empty<int>(); Commit();
        }
        void BeginRound() {
            var roster = Roster();
            var maps = PlayableMaps();
            if (roster.Count < Current.minimumPlayers || maps.Count == 0) { Wait("Waiting for players or maps"); return; }
            Current.map = maps.Any(map => map.id == Current.nextMap) ? Current.nextMap : MokraMonsterRules.PickMap(maps.Select(map => map.id).ToArray(), Votes(), UnityEngine.Random.value);
            int selected = roster.FindIndex(member => member.id == Current.nextMonster);
            if (selected < 0) selected = MokraMonsterRules.PickWeighted(roster.Select(member => member.misses).ToArray(), UnityEngine.Random.value);
            Current.monster = roster[selected].actor;
            Current.participants = roster.Select(member => member.actor).ToArray(); Current.caught = Array.Empty<int>();
            for (int i = 0; i < roster.Count; i++) roster[i].misses = i == selected ? 0 : Math.Min(20, roster[i].misses + 1);
            Current.members = roster.ToArray(); Current.nextMonster = Current.nextMap = "";
            Current.round++; Current.phase = Current.hideSeconds > 0 ? Phase.Hiding : Phase.Round;
            Current.deadline = Now + (Current.phase == Phase.Hiding ? Current.hideSeconds : Current.roundSeconds);
            Current.message = Current.phase == Phase.Hiding ? "RUNNERS / FIND A HIDING PLACE" : "THE MONSTER IS LOOSE";
            tagGrace = Time.unscaledTime + 2; Commit();
        }
        void Finish(string message) {
            Current.phase = Phase.Results; Current.paused = false; Current.deadline = Now + 8; Current.message = message; Commit();
        }
        void Wait(string message) {
            Current.phase = Phase.Waiting; Current.paused = false; Current.deadline = 0; Current.map = "";
            Current.monster = 0; Current.participants = Current.caught = Array.Empty<int>(); Current.message = message; Commit();
        }
        List<Member> AliveRunners(List<Member> roster) => roster.Where(member => member.actor != Current.monster && Current.participants.Contains(member.actor) && !Current.caught.Contains(member.actor)).ToList();
        Transform HeadFor(Member member) {
            if (member.actor == LocalActor) return player ? player.head : null;
#if PHOTON_UNITY_NETWORKING
            var target = rooms ? rooms.AvatarFor(member.id) : null;
            var rig = target ? target.GetComponentInParent<MokraRemoteRig>() : null;
            return rig && rig.HasFreshPose ? target : null;
#else
            return null;
#endif
        }
        void CheckTags(List<Member> roster) {
            var monster = roster.FirstOrDefault(member => member.actor == Current.monster);
            Transform source = monster == null ? null : HeadFor(monster);
            if (!source) return;
            foreach (var runner in AliveRunners(roster)) {
                var target = HeadFor(runner);
                if (!target || Vector3.Distance(source.position, target.position) > tagDistance || Physics.Linecast(source.position, target.position, tagObstruction, QueryTriggerInteraction.Ignore)) continue;
                Current.caught = Current.caught.Concat(new[] { runner.actor }).ToArray();
                Current.message = runner.name + " WAS CAUGHT"; Commit();
            }
        }
        void Commit() {
            if (!Authority) return;
            Current.revision++;
#if PHOTON_UNITY_NETWORKING
            if (Online) PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { [StateKey] = JsonConvert.SerializeObject(Current) });
#endif
            ApplyLocalState(); Changed?.Invoke();
        }
        void ApplyLocalState() {
            bool playing = Current.phase == Phase.Hiding || Current.phase == Phase.Round;
            bool participating = playing && Current.participants.Contains(LocalActor) && !Current.caught.Contains(LocalActor);
            bool localRole = participating && IsLocalMonster;
            if (lastLocalMonster != localRole) { lastLocalMonster = localRole; localMonsterChanged.Invoke(localRole); }
            if (monsterEffect) {
                var owner = playing ? Current.members.FirstOrDefault(member => member.actor == Current.monster) : null;
                Transform target = owner == null ? null : HeadFor(owner);
                if (effectParent != target) {
                    if (activeMonsterEffect) Destroy(activeMonsterEffect);
                    activeMonsterEffect = target ? Instantiate(monsterEffect, target, false) : null; effectParent = target;
                }
            }
            if (Current.map != loadedId) {
                ReturnToLobby();
                if (LoadedMap) { LoadedMap.gameObject.SetActive(false); Destroy(LoadedMap.gameObject); }
                LoadedMap = null; loadedId = Current.map; appliedRound = "";
                var destination = Destination(Current.map);
                if (CanPlayMap(Current.map) && destination != null) {
                    // This object holds marker references only. The actual map
                    // and the user's chosen transforms remain untouched.
                    LoadedMap = new GameObject("Round destination / " + Current.map).AddComponent<MokraMonsterMap>();
                    LoadedMap.runnerSpawns = new[] { destination.playerTeleportPoint }.Concat(destination.extraRunnerPoints.Where(point => point)).ToArray();
                    LoadedMap.monsterSpawn = destination.MonsterPoint;
                }
            }
            string token = Current.session + "/" + Current.round;
            if (participating && LoadedMap && player) {
                if (appliedRound != token || !localInMap) {
                    var spawn = SpawnForLocal();
                    if (recovery) recovery.enabled = false;
                    player.ResetPlayer(IsLocalMonster); player.Teleport(spawn.position, spawn.rotation);
                    appliedRound = token; localInMap = true;
                    if (Current.paused) CapturePause();
                }
                // The monster stays at its spawn during the head start. A paused round holds everyone.
                if (Current.paused || (IsLocalMonster && Current.phase == Phase.Hiding)) {
                    var spawn = SpawnForLocal();
                    // Remember the pause pose instead of sending runners back to spawn.
                    if (Current.paused) player.Teleport(pausePosition, pauseRotation);
                    else player.Teleport(spawn.position, spawn.rotation);
                }
                float lowestSpawn = Mathf.Min(LoadedMap.monsterSpawn.position.y, LoadedMap.runnerSpawns.Min(point => point.position.y));
                if (player.transform.position.y < lowestSpawn - LoadedMap.fallDepth) {
                    var spawn = SpawnForLocal(); player.Teleport(spawn.position, spawn.rotation);
                }
            } else if (localInMap) ReturnToLobby();
            Status = Current.phase == Phase.Waiting ? Status : Current.message;
        }
        Vector3 pausePosition;
        Quaternion pauseRotation = Quaternion.identity;
        Transform SpawnForLocal() {
            if (IsLocalMonster) return LoadedMap.monsterSpawn;
            var runners = Current.participants.Where(actor => actor != Current.monster).ToArray();
            return LoadedMap.runnerSpawns[Math.Max(0, Array.IndexOf(runners, LocalActor)) % LoadedMap.runnerSpawns.Length];
        }
        void ReturnToLobby() {
            if (!player || !localInMap) return;
            player.ResetPlayer(false);
            player.Teleport(lobbySpawn ? lobbySpawn.position : fallbackLobby, lobbySpawn ? lobbySpawn.rotation : fallbackRotation);
            if (recovery) recovery.enabled = recoveryEnabled;
            localInMap = false;
        }

        // Only MokraMonsterStaff calls this with a freshly verified CloudScript decision.
        internal void ApplyStaffDecision(Newtonsoft.Json.Linq.JObject command) {
            if (!Authority || command == null || (string)command["session"] != Current.session) return;
            string id = (string)command["requestId"];
            if (string.IsNullOrEmpty(id) || Current.consumed.Contains(id)) return;
            Current.consumed = Current.consumed.Concat(new[] { id }).TakeLast(256).ToArray();
            string action = (string)command["action"];
            switch (action) {
                case "configure":
                    Current.roundSeconds = Mathf.Clamp((int?)command["roundSeconds"] ?? Current.roundSeconds, 30, 900);
                    Current.voteSeconds = Mathf.Clamp((int?)command["voteSeconds"] ?? Current.voteSeconds, 5, 120);
                    Current.hideSeconds = Mathf.Clamp((int?)command["hideSeconds"] ?? Current.hideSeconds, 0, 60);
                    Current.minimumPlayers = Mathf.Clamp((int?)command["minimumPlayers"] ?? Current.minimumPlayers, 2, 10);
                    var map = (string)command["map"] ?? "";
                    Current.nextMap = CanPlayMap(map) ? map : "";
                    string target = (string)command["monster"] ?? "";
                    Current.nextMonster = Roster().Any(member => member.id == target) ? target : "";
                    Current.message = "STAFF / NEXT ROUND SETTINGS SAVED"; Commit(); break;
                case "end": if (Current.phase == Phase.Round || Current.phase == Phase.Hiding) Finish("ROUND ENDED BY STAFF"); else Commit(); break;
                case "vote": Current.paused = false; BeginVote(); break;
                case "start": if (Current.phase == Phase.Voting) { Current.paused = false; BeginRound(); } else Commit(); break;
                case "pause":
                    if (!Current.paused && Current.phase != Phase.Waiting) { CapturePause(); Current.pausedRemaining = Remaining; Current.paused = true; }
                    Commit(); break;
                case "resume": if (Current.paused) { Current.deadline = Now + Current.pausedRemaining; Current.paused = false; } Commit(); break;
                default: Commit(); break;
            }
        }
        void CapturePause() { if (player) { pausePosition = player.transform.position; pauseRotation = player.transform.rotation; } }

#if PHOTON_UNITY_NETWORKING
        public override void OnRoomPropertiesUpdate(Hashtable changed) {
            if (changed[StateKey] is string json) ReadState(json);
        }
        public override void OnMasterClientSwitched(Player newMasterClient) {
            if (PhotonNetwork.CurrentRoom.CustomProperties[StateKey] is string json) ReadState(json);
            if (Authority) { Current.members = Roster().ToArray(); Commit(); }
        }
        public override void OnPlayerPropertiesUpdate(Player targetPlayer, Hashtable changed) { if (changed.ContainsKey(VoteKey)) Changed?.Invoke(); }
        void ReadState(string json) {
            try {
                if (json.Length > 32768) return;
                var next = JsonConvert.DeserializeObject<State>(json);
                if (next == null || !Enum.IsDefined(typeof(Phase), next.phase) || next.members == null || next.participants == null || next.caught == null || next.consumed == null ||
                    next.members.Length > 10 || next.participants.Length > 10 || next.caught.Length > 10 || next.consumed.Length > 256 ||
                    next.members.Any(member => member == null || member.misses < 0 || member.misses > 20) || string.IsNullOrEmpty(next.session) || next.session.Length != 32 ||
                    next.roundSeconds < 30 || next.roundSeconds > 900 || next.voteSeconds < 5 || next.voteSeconds > 120 || next.hideSeconds < 0 || next.hideSeconds > 60 ||
                    next.minimumPlayers < 2 || next.minimumPlayers > 10 || double.IsNaN(next.deadline) || double.IsInfinity(next.deadline) ||
                    double.IsNaN(next.pausedRemaining) || double.IsInfinity(next.pausedRemaining) || next.pausedRemaining < 0 || next.pausedRemaining > 900) return;
                if (next.session == Current.session && next.revision < Current.revision) return;
                if (next.paused && !Current.paused) CapturePause();
                Current = next;
                if (localBallot != Current.ballot) LocalVote = "";
                ApplyLocalState(); Changed?.Invoke();
            } catch (JsonException) { Status = "Round state unavailable"; }
        }
#endif
    }
}
