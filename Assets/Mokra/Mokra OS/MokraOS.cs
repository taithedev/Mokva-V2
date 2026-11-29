using UnityEngine;

namespace Mokra {
    public static class MokraOS {
        public enum Screen { Home, Wardrobe, Account, Settings, Rooms, CodeEntry, NameEntry }

        internal static void Draw(MokraPanel ui, MokraWardrobe terminal, Screen screen) {
            var account = terminal.Account;
            var rooms = terminal.rooms;
            var comfort = terminal.Comfort;
            if (screen == Screen.Home) {
                Header(ui, "Facility console", account && account.IsReady ? "Signed in as " + Name(account) : "Local session");
                ui.Button(new Rect(48, 285, 344, 139), "ROOMS", () => terminal.OpenScreen(Screen.Rooms));
                ui.Button(new Rect(428, 285, 344, 139), "WARDROBE", () => terminal.OpenScreen(Screen.Wardrobe));
                ui.Button(new Rect(808, 285, 344, 139), "PLAYER PROFILE", () => terminal.OpenScreen(Screen.Account));
                if (terminal.round) ui.Label(new Rect(48, 451, 1104, 52), "Facility mode   /   " + terminal.round.mode, 27);
                var grid = MokraSectorGrid.Active;
                if (grid) ui.Label(new Rect(48, 620, 1104, 42), "Facility grid: " + grid.Location + "  |  100 sectors", 21, color: MokraPanel.Muted);
                string bulletin = account && !string.IsNullOrEmpty(account.Motd) ? account.Motd : "Point and pull the trigger, or touch a button with either hand.";
                ui.Label(new Rect(48, 520, 1104, 103), bulletin, 24, color: MokraPanel.Muted);
            } else if (screen == Screen.Rooms) {
                Header(ui, "Rooms", rooms ? rooms.Status : "Room service unavailable in this scene.");
                if (rooms && rooms.InRoom) {
                    ui.Label(new Rect(48, 250, 1104, 44), rooms.IsPrivate ? "Private code   /   " + rooms.CurrentCode : "Public exploration", 29, bold: true);
                    ui.Label(new Rect(48, 302, 1104, 170), rooms.Roster, 24, TextAnchor.UpperLeft);
                    ui.Button(new Rect(48, 549, 345, 70), "LEAVE ROOM", rooms.Leave, enabled: !rooms.Busy);
                    ui.Button(new Rect(433, 549, 345, 70), rooms.IsOpen ? "CLOSE ROOM" : "REOPEN ROOM",
                        rooms.ToggleOpen, enabled: rooms.IsHost && !rooms.Busy);
                } else {
                    bool open = rooms && rooms.Available && !rooms.Busy;
                    string code = terminal.RoomCode.Length == 0 ? "ENTER CODE" : "CODE  /  " + terminal.RoomCode;
                    ui.Button(new Rect(48, 270, 350, 83), "QUICK JOIN", () => rooms.QuickJoin(), enabled: open);
                    ui.Button(new Rect(48, 388, 350, 76), code, () => terminal.OpenScreen(Screen.CodeEntry));
                    ui.Button(new Rect(428, 388, 350, 76), "JOIN PRIVATE", () => rooms.Join(terminal.RoomCode),
                        enabled: open && terminal.RoomCode.Length >= 3);
                    ui.Button(new Rect(808, 388, 344, 76), "CREATE PRIVATE", () => rooms.Create(terminal.RoomCode),
                        enabled: open && terminal.RoomCode.Length >= 3);
                    ui.Label(new Rect(48, 490, 1100, 61), "Share your room code with the players you want to join.", color: MokraPanel.Muted);
                    if (rooms && rooms.Busy) ui.Button(new Rect(48, 566, 350, 60), "CANCEL", rooms.Cancel);
                }
            } else if (screen == Screen.Account) {
                bool ready = account && account.IsReady;
                Header(ui, ready ? Name(account) : "Player profile", account ? account.Status : "Offline");
                ui.Label(new Rect(48, 269, 1104, 49), "Balance   /   " +
                    (ready ? account.FormatBalance(account.currencyCode) : "Unavailable"), 28);
                ui.Label(new Rect(48, 333, 1104, 49), "Inventory   /   " +
                    (ready && account.InventoryAvailable ? account.OwnedItems().Length + " unique PlayFab items" : "Inventory unavailable"), 28);
                if (ready) {
                    string service = !account.InventoryAvailable ? account.InventoryStatus : !account.BalanceAvailable ? account.BalanceStatus : account.CatalogStatus;
                    ui.Label(new Rect(48, 460, 1104, 45), service, 22, color: MokraPanel.Muted);
                }
                if (terminal.round && terminal.round.progress) {
                    var progress = terminal.round.progress;
                    ui.Label(new Rect(48, 398, 1104, 49), "Facility progress   /   Level " + progress.level + "   ·   " + terminal.round.credits + " local credits", 28);
                }
                ui.Button(new Rect(48, 540, 340, 74), "REFRESH ACCOUNT", () => account.Refresh(),
                    enabled: account && !account.IsRefreshing && account.State != MokraPlayFab.AccountState.Banned);
                ui.Button(new Rect(428, 540, 340, 74), "CHANGE NAME", () => terminal.OpenScreen(Screen.NameEntry),
                    enabled: ready && !account.IsRefreshing);
                if (terminal.round) ui.Button(new Rect(808, 540, 344, 74), "CLAIM DAILY", terminal.ClaimDaily);
                if (terminal.RewardText.Length > 0) ui.Label(new Rect(808, 615, 344, 35), terminal.RewardText, 21, TextAnchor.MiddleCenter);
            } else {
                Header(ui, "Settings", "Comfort, audio, controls and display are saved on this device.");
                for (int i = 0; i < 3; i++) {
                    int mode = i;
                    ui.Button(new Rect(48 + 372 * i, 248, 340, 56), i == 0 ? "BOTH HANDS" : i == 1 ? "LEFT HAND" : "RIGHT HAND",
                        () => terminal.SetInputMode(mode), terminal.InputMode == i);
                }
                if (comfort) {
                    ui.Button(new Rect(48, 320, 340, 60), comfort.snapEnabled ? "SNAP TURN ON" : "SNAP TURN OFF",
                        () => { comfort.Configure(!comfort.snapEnabled, comfort.snapDegrees, comfort.hapticsEnabled); terminal.OpenScreen(Screen.Settings); },
                        comfort.snapEnabled);
                    ui.Button(new Rect(420, 320, 340, 60), "SNAP ANGLE  /  " + comfort.snapDegrees.ToString("0") + "°",
                        () => {
                            comfort.Configure(comfort.snapEnabled, comfort.snapDegrees >= 60 ? 15 : comfort.snapDegrees + 15, comfort.hapticsEnabled);
                            terminal.OpenScreen(Screen.Settings);
                        });
                    ui.Button(new Rect(792, 320, 340, 60), comfort.hapticsEnabled ? "HAPTICS ON" : "HAPTICS OFF",
                        () => { comfort.Configure(comfort.snapEnabled, comfort.snapDegrees, !comfort.hapticsEnabled); terminal.OpenScreen(Screen.Settings); },
                        comfort.hapticsEnabled);
                    string[] levels = { "LOW", "NORMAL", "HIGH" };
                    void Extra(int index, float x, float y, string label) =>
                        ui.Button(new Rect(x, y, 340, 60), label, () => {
                            comfort.ChangeExtra(index); terminal.OpenScreen(Screen.Settings);
                        });
                    Extra(0,48,392,"VOLUME / " + comfort.volume + "%");
                    Extra(1,420,392,comfort.contactFeedback ? "CONTACT HAPTICS ON" : "CONTACT HAPTICS OFF");
                    Extra(2,792,392,comfort.turnHand==0 ? "TURN HAND / LEFT" : "TURN HAND / RIGHT");
                    Extra(3,48,464,"LIGHT DETAIL / " + levels[comfort.detail]);
                    Extra(4,420,464,"MOUSE SPEED / " + levels[comfort.sensitivity]);
                }
                ui.Button(new Rect(48, 550, 340, 70), "RESTORE DEFAULTS", () => {
                    terminal.SetInputMode(0);
                    if (comfort) comfort.Restore();
                    terminal.OpenScreen(Screen.Settings);
                });
                ui.Button(new Rect(420,550,340,70), "RETURN TO HUB", () => terminal.ReturnToHub(),
                    enabled: terminal.player && terminal.round && terminal.round.mode == MokraRound.Mode.Explore && (!rooms || !rooms.InRoom));
                ui.Button(new Rect(792,550,340,70), "REFRESH SERVICES", () => account.Refresh(),
                    enabled: account && !account.IsRefreshing && account.State != MokraPlayFab.AccountState.Banned);
            }
        }

        static void Header(MokraPanel ui, string title, string caption) {
            ui.Label(new Rect(48, 128, 1104, 68), title, 48, bold: true);
            ui.Label(new Rect(48, 194, 1104, 52), caption, 25, color: MokraPanel.Muted);
        }

        static string Name(MokraPlayFab account) => string.IsNullOrWhiteSpace(account.DisplayName) ? "Guest operator" : account.DisplayName;
    }
}
