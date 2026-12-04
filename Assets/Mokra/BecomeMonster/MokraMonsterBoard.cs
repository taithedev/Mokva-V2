using System;
using System.Linq;
using UnityEngine;

namespace Mokra {
    [DisallowMultipleComponent, DefaultExecutionOrder(300)]
    public sealed class MokraMonsterBoard : MonoBehaviour {
        public enum Display { RoundClock, MapVote, MonsterChance, Staff }
        public Display display;
        public MokraMonsterGame game;
        public Canvas canvas;
        public Camera viewCamera;
        public LayerMask obstruction = 1;
        [Min(1)] public float reach = 5;
        readonly MokraMonsterInput input = new MokraMonsterInput();
        MokraMonsterPanel ui;
        float nextDraw;
        int page, tab, duration = 120, voting = 25, hiding = 10, minimum = 2;
        string selectedMap = "", selectedMonster = "";
        bool editing;
        public void ClearPreview() {
            if (!canvas) return;
            for (int i = canvas.transform.childCount - 1; i >= 0; i--) {
                var child = canvas.transform.GetChild(i).gameObject;
                if (Application.isPlaying) { child.SetActive(false); Destroy(child); } else DestroyImmediate(child);
            }
        }
        void Awake() {
            if (!game) game = FindObjectOfType<MokraMonsterGame>();
            if (!canvas) canvas = GetComponentInChildren<Canvas>(true);
            if (!viewCamera) viewCamera = Camera.main;
            ClearPreview();
            if (canvas) ui = new MokraMonsterPanel((RectTransform)canvas.transform);
        }
        void OnDisable() { if (canvas) canvas.enabled = false; }
        void Update() {
            if (!canvas || !game || ui == null) return;
            if (!viewCamera) viewCamera = Camera.main;
            canvas.worldCamera = viewCamera;
            bool permitted = display != Display.Staff || game.StaffAllowed;
            bool nearby = !viewCamera || (viewCamera.transform.position - canvas.transform.position).sqrMagnitude < (reach + 10) * (reach + 10);
            canvas.enabled = permitted && nearby;
            if (!canvas.enabled) return;
            if (Time.unscaledTime >= nextDraw) { nextDraw = Time.unscaledTime + .2f; Draw(); }
            input.Read(ui, viewCamera, reach, obstruction);
        }
        // Baked into each prefab so it is also visible and editable before Play.
        public void RenderPreview() {
            ClearPreview();
            ui = new MokraMonsterPanel((RectTransform)canvas.transform);
            Draw(); ui = null;
        }
        void Frame(string title, string subtitle) {
            ui.Clear(); ui.Fill(new Rect(0, 0, 1200, 680), MokraMonsterPanel.Ink);
            ui.Fill(new Rect(8, 8, 1184, 664), MokraMonsterPanel.Border);
            ui.Fill(new Rect(10, 10, 1180, 660), MokraMonsterPanel.Ink);
            ui.Label(new Rect(36, 22, 1128, 50), title, 34, bold: true);
            ui.Label(new Rect(36, 78, 1128, 34), subtitle, 21, color: MokraMonsterPanel.Muted);
            ui.Fill(new Rect(36, 126, 1128, 2), MokraMonsterPanel.Paper);
        }
        void Draw() {
            switch (display) {
                case Display.RoundClock: Clock(); break;
                case Display.MapVote: Maps(); break;
                case Display.MonsterChance: Chance(); break;
                case Display.Staff: Staff(); break;
            }
            ui.Finish();
        }
        void Clock() {
            var state = game ? game.Current : null;
            var phase = state?.phase ?? MokraMonsterGame.Phase.Waiting;
            Frame("BECOME THE MONSTER", state != null && state.paused ? "SERVER PAUSED" : phase switch {
                MokraMonsterGame.Phase.Voting => "CHOOSE WHERE THE NEXT ROUND TAKES PLACE",
                MokraMonsterGame.Phase.Hiding => "RUNNERS HIDE / MONSTER RELEASES IN",
                MokraMonsterGame.Phase.Round => "THE MONSTER IS LOOSE / ROUND TIME LEFT",
                MokraMonsterGame.Phase.Results => "ROUND COMPLETE / RETURNING TO VOTING",
                _ => "WAITING FOR THE NEXT ROUND"
            });
            string time = game && phase != MokraMonsterGame.Phase.Waiting ? MokraMonsterRules.TimeLeft(game.Remaining) : "--:--";
            ui.Label(new Rect(60, 142, 1080, 250), time, 170, TextAnchor.MiddleCenter, true);
            string title = game && game.catalog ? game.catalog.Find(state.map)?.title : null;
            string detail = phase == MokraMonsterGame.Phase.Round || phase == MokraMonsterGame.Phase.Hiding ? (title ?? "MAP") + "  /  MONSTER: " + game.MonsterName : game ? game.Status : "ROUND CLOCK / SYNCHRONIZED WITH THE SERVER";
            ui.Label(new Rect(40, 420, 1120, 68), detail, 28, TextAnchor.MiddleCenter, true);
            if (state != null && (phase == MokraMonsterGame.Phase.Round || phase == MokraMonsterGame.Phase.Hiding)) {
                int alive = state.participants.Count(actor => actor != state.monster && !state.caught.Contains(actor) && game.Roster().Any(member => member.actor == actor));
                ui.Label(new Rect(40, 506, 1120, 55), alive + " RUNNERS LEFT  /  ROUND " + state.round, 26, TextAnchor.MiddleCenter);
            }
            ui.Label(new Rect(40, 597, 1120, 44), "MOKRA / FACILITY GAME CONTROL", 19, TextAnchor.MiddleCenter, color: MokraMonsterPanel.Muted);
        }
        void Maps() {
            bool votingNow = game && game.Current.phase == MokraMonsterGame.Phase.Voting;
            Frame("MAP SELECTION", votingNow ? "VOTING CLOSES IN " + MokraMonsterRules.TimeLeft(game.Remaining) + "  /  ONE VOTE EACH / TAP AGAIN TO CHANGE" : "VOTE FOR THE NEXT ROUND WHEN VOTING OPENS");
            var maps = game && game.catalog ? game.catalog.maps.Where(map => map != null && map.enabled).ToArray() : Array.Empty<MokraMonsterCatalog.Map>();
            int pages = Math.Max(1, (maps.Length + 3) / 4); page = Mathf.Clamp(page, 0, pages - 1);
            var votes = game ? game.Votes() : null;
            for (int i = 0; i < 4; i++) {
                int index = page * 4 + i; var map = index < maps.Length ? maps[index] : null;
                float x = 36 + i * 285;
                ui.Card(new Rect(x, 154, 271, 365));
                string name = map?.title ?? "MAP " + (index + 1).ToString("00");
                ui.Label(new Rect(x + 14, 166, 243, 48), name, 24, bold: true);
                if (map?.thumbnail) ui.Texture(new Rect(x + 12, 226, 247, 134), map.thumbnail);
                else {
                    ui.Fill(new Rect(x + 12, 226, 247, 134), new Color(.065f, .068f, .07f));
                    ui.Label(new Rect(x + 20, 236, 231, 114), game && map != null && game.CanPlayMap(map.id) ? name : "AWAITING\nMAP", 25, TextAnchor.MiddleCenter, true, MokraMonsterPanel.Muted);
                }
                ui.Label(new Rect(x + 14, 370, 243, 58), map?.description ?? "A new area is being prepared", 19);
                string id = map?.id ?? "";
                bool playing = game && !string.IsNullOrEmpty(id) && game.Current.map == id;
                int count = votes != null && votes.TryGetValue(id, out int value) ? value : 0;
                ui.Button(new Rect(x + 12, 444, 247, 58), playing ? "PLAYING NOW" : votingNow && game && map != null && game.CanPlayMap(map.id) ? (game.LocalVote == id ? "VOTED / " : "VOTE / ") + count : game && map != null && game.CanPlayMap(map.id) ? "READY" : "UNAVAILABLE",
                    () => { game.Vote(id); nextDraw = 0; }, selected: votingNow && game.LocalVote == id, enabled: votingNow && !game.Current.paused && game && map != null && game.CanPlayMap(map.id));
            }
            ui.Button(new Rect(36, 552, 140, 65), "PREV", () => { page--; nextDraw = 0; }, enabled: page > 0);
            ui.Label(new Rect(196, 552, 808, 65), "PAGE " + (page + 1) + " / " + pages + "  /  TIES ARE PICKED AT RANDOM", 22, TextAnchor.MiddleCenter, color: MokraMonsterPanel.Muted);
            ui.Button(new Rect(1024, 552, 140, 65), "NEXT", () => { page++; nextDraw = 0; }, enabled: page + 1 < pages);
        }
        void Chance() {
            Frame("MONSTER CHANCE", "YOUR CHANCE IN THE NEXT DRAW");
            ui.Label(new Rect(40, 152, 1120, 230), game ? game.LocalChance.ToString("0.0") + "%" : "--%", 142, TextAnchor.MiddleCenter, true);
            bool playing = game && (game.Current.phase == MokraMonsterGame.Phase.Round || game.Current.phase == MokraMonsterGame.Phase.Hiding);
            string role = !playing ? "WAITING FOR ASSIGNMENT" : game.IsLocalMonster ? "YOU ARE THE MONSTER" : !game.Current.participants.Contains(game.LocalActor) ? "JOINING NEXT ROUND" : game.Current.caught.Contains(game.LocalActor) ? "CAUGHT / WAITING IN THE LOBBY" : "YOU ARE A RUNNER";
            ui.Label(new Rect(40, 403, 1120, 85), role, 34, TextAnchor.MiddleCenter, true);
            ui.Label(new Rect(65, 512, 1070, 116), "Your weight rises each round you are not picked.\nSelecting the monster resets their weight.\nStaff selections override the next draw.", 25, TextAnchor.MiddleCenter, color: MokraMonsterPanel.Muted);
        }
        void Staff() {
            Frame("SERVER PANEL / STAFF", "CURRENT SERVER ONLY / VERIFIED STAFF CONTROLS");
            var commands = game ? game.GetComponent<MokraMonsterStaff>() : null;
            bool allowed = !Application.isPlaying || (game && game.StaffAllowed && commands && !commands.Busy);
            if (!editing && game) {
                duration = game.Current.roundSeconds; voting = game.Current.voteSeconds; hiding = game.Current.hideSeconds; minimum = game.Current.minimumPlayers;
                selectedMap = game.Current.nextMap; selectedMonster = game.Current.nextMonster;
            }
            ui.Button(new Rect(36, 145, 545, 56), "NEXT ROUND SETTINGS", () => { tab = 0; nextDraw = 0; }, tab == 0);
            ui.Button(new Rect(600, 145, 564, 56), "LIVE ROUND CONTROLS", () => { tab = 1; nextDraw = 0; }, tab == 1);
            if (tab == 0) {
                Stepper(222, "ROUND LENGTH", duration + " SEC", () => duration = Math.Max(30, duration - 30), () => duration = Math.Min(900, duration + 30), allowed);
                Stepper(286, "VOTING TIME", voting + " SEC", () => voting = Math.Max(5, voting - 5), () => voting = Math.Min(120, voting + 5), allowed);
                Stepper(350, "HIDING TIME", hiding + " SEC", () => hiding = Math.Max(0, hiding - 5), () => hiding = Math.Min(60, hiding + 5), allowed);
                Stepper(414, "MINIMUM PLAYERS", minimum.ToString(), () => minimum = Math.Max(2, minimum - 1), () => minimum = Math.Min(10, minimum + 1), allowed);
                var maps = game ? game.PlayableMaps() : new System.Collections.Generic.List<MokraMonsterCatalog.Map>();
                string mapName = maps.FirstOrDefault(map => map.id == selectedMap)?.title ?? "VOTE WINNER";
                ui.Button(new Rect(36, 486, 545, 58), "MAP: " + mapName, () => {
                    int index = maps.FindIndex(map => map.id == selectedMap) + 1; selectedMap = index < maps.Count ? maps[index].id : ""; editing = true; nextDraw = 0;
                }, enabled: allowed);
                var roster = game ? game.Roster() : new System.Collections.Generic.List<MokraMonsterGame.Member>();
                string monsterName = roster.FirstOrDefault(member => member.id == selectedMonster)?.name ?? "WEIGHTED DRAW";
                ui.Button(new Rect(600, 486, 564, 58), "MONSTER: " + monsterName, () => {
                    int index = roster.FindIndex(member => member.id == selectedMonster) + 1; selectedMonster = index < roster.Count ? roster[index].id : ""; editing = true; nextDraw = 0;
                }, enabled: allowed);
                ui.Button(new Rect(36, 560, 1128, 58), "APPLY NEXT ROUND SETTINGS", () => {
                    commands.Send("configure", duration, voting, hiding, minimum, selectedMap, selectedMonster); editing = false; nextDraw = 0;
                }, enabled: allowed, primary: true);
            } else {
                var phase = game ? game.Current.phase : MokraMonsterGame.Phase.Waiting;
                ui.Label(new Rect(36, 213, 1128, 64), "PHASE: " + phase.ToString().ToUpperInvariant() + (game && game.Current.paused ? " / PAUSED" : ""), 28, bold: true);
                ui.Button(new Rect(36, 296, 545, 80), "OPEN NEW MAP VOTE", () => commands.Send("vote"), enabled: allowed && (phase == MokraMonsterGame.Phase.Waiting || phase == MokraMonsterGame.Phase.Results || phase == MokraMonsterGame.Phase.Voting));
                ui.Button(new Rect(600, 296, 564, 80), "CLOSE VOTE / START ROUND", () => commands.Send("start"), enabled: allowed && phase == MokraMonsterGame.Phase.Voting);
                bool paused = game && game.Current.paused;
                ui.Button(new Rect(36, 402, 545, 80), paused ? "RESUME ROUND" : "PAUSE ROUND", () => commands.Send(paused ? "resume" : "pause"), enabled: allowed && phase != MokraMonsterGame.Phase.Waiting);
                ui.Button(new Rect(600, 402, 564, 80), "END CURRENT ROUND", () => commands.Send("end"), enabled: allowed && (phase == MokraMonsterGame.Phase.Round || phase == MokraMonsterGame.Phase.Hiding), danger: true);
                ui.Label(new Rect(36, 510, 1128, 106), "Map and monster overrides are used once.\nRound length, vote time and hiding time persist in this server.", 25, TextAnchor.MiddleCenter, color: MokraMonsterPanel.Muted);
            }
            ui.Label(new Rect(36, 632, 1128, 30), commands ? commands.Status : "Staff authorization required", 20, color: MokraMonsterPanel.Muted);
        }
        void Stepper(float y, string label, string value, Action less, Action more, bool allowed) {
            ui.Label(new Rect(36, y, 610, 52), label, 25);
            ui.Button(new Rect(710, y, 65, 52), "-", () => { less(); editing = true; nextDraw = 0; }, enabled: allowed);
            ui.Label(new Rect(790, y, 280, 52), value, 25, TextAnchor.MiddleCenter, true);
            ui.Button(new Rect(1099, y, 65, 52), "+", () => { more(); editing = true; nextDraw = 0; }, enabled: allowed);
        }
    }
}
