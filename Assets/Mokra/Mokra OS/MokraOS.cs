using UnityEngine;



namespace Mokra {

    public static class MokraOS {

        public enum Screen { Home, Wardrobe, Account, Settings, Rooms, CodeEntry, NameEntry, RoomSetup, Staff, Safety, TextEntry, Customization, Announcements, Party, Applications, Mods }



        internal static void Draw(MokraPanel ui, MokraWardrobe terminal, Screen screen) {

            var account = terminal.Account;

            var rooms = terminal.rooms;

            var comfort = terminal.Comfort;

            if (screen == Screen.Home) {

                Header(ui, "Facility console", account && account.IsReady ? "Signed in as " + Name(account) : "Connecting account");

                var pages=new[]{Screen.Rooms,Screen.Wardrobe,Screen.Account,Screen.Party,Screen.Announcements};
                string[] labels={"ROOM CONNECTION","WARDROBE / COLOR CODES","PLAYER PROFILE","PARTY","FACILITY ANNOUNCEMENTS"};
                for(int i=0;i<pages.Length;i++){var page=pages[i];ui.Button(new Rect(80,260+i*66,1010,54),labels[i],()=>terminal.OpenScreen(page));}
                var grid = MokraSectorGrid.Active;

                if (grid) ui.Label(new Rect(80,665,1010,30), "Facility grid: " + grid.Location + "  |  100 sectors", 21, color: MokraPanel.Muted);

                string bulletin = terminal.services && !string.IsNullOrEmpty(terminal.services.Bulletin) ? terminal.services.Bulletin : account && !string.IsNullOrEmpty(account.Motd) ? account.Motd : "Use a controller trigger or touch the screen.";

                if(bulletin.Length>80)bulletin=bulletin.Substring(0,77)+"...";
                ui.Label(new Rect(80,601,1010,64), bulletin, 24, color: MokraPanel.Muted);

            } else if (screen == Screen.Account) {

                bool ready = account && account.IsReady;

                Header(ui, ready ? Name(account) : "Player profile", account ? account.Status : "Offline");
                if(!ready){terminal.DrawLogin();return;}

                terminal.DrawPortrait(new Rect(866,229,282,282));

                if (terminal.services && terminal.services.Verified) ui.Label(new Rect(807,141,338,40),"VERIFIED OPERATOR",25,TextAnchor.MiddleRight,true);

                ui.Label(new Rect(48, 260, 790, 49), "Balance   /   " +

                    (ready ? terminal.services && terminal.services.CreditsAvailable ? terminal.services.Credits.ToString("N0")+" "+account.currencyCode : account.FormatBalance(account.currencyCode) : "Unavailable"), 28);

                ui.Label(new Rect(48, 324, 790, 49), "Inventory   /   " +

                    (ready && account.InventoryAvailable ? account.OwnedItems().Length + " owned items" : "Inventory unavailable"), 28);

                if (ready) {

                    string service = !account.InventoryAvailable ? account.InventoryStatus : !account.BalanceAvailable ? account.BalanceStatus : account.CatalogStatus;

                    ui.Label(new Rect(48, 452, 790, 45), service, 22, color: MokraPanel.Muted);

                }

                if(terminal.services)ui.Label(new Rect(48,389,790,49),"Role / "+terminal.services.Role.ToUpperInvariant()+"   ·   "+(rooms?rooms.IdentityStatus:"Offline"),23);

                ui.Button(new Rect(48, 540, 340, 74), "REFRESH ACCOUNT", () => account.Refresh(),

                    enabled: account && !account.IsRefreshing && account.State != MokraPlayFab.AccountState.Banned);

                ui.Button(new Rect(428, 540, 340, 74), "CHANGE NAME", () => terminal.OpenScreen(Screen.NameEntry),

                    enabled: ready && !account.IsRefreshing);

                ui.Button(new Rect(808,540,344,74),"SIGN OUT",()=>terminal.AskConfirmation("SIGN OUT OF THIS SESSION?",account.SignOut));
                terminal.DrawAccountStatistics();terminal.DrawConsentRequests();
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

                    ui.Button(new Rect(420, 320, 340, 60), "SNAP ANGLE  /  " + comfort.snapDegrees.ToString("0") + "Â°",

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

#if PHOTON_UNITY_NETWORKING && PUN_2_OR_NEWER

                    ui.Button(new Rect(792,464,340,60),MokraVoiceLink.MicEnabled ? "MIC ON" : "MIC OFF",() => {

                        var voice = rooms ? rooms.GetComponent<MokraVoiceLink>() : null;

                        if (voice) voice.SetOptIn(!MokraVoiceLink.MicEnabled);

                        terminal.OpenScreen(Screen.Settings);

                    },enabled:rooms && rooms.GetComponent<MokraVoiceLink>());

#endif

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



        static string Name(MokraPlayFab account) => string.IsNullOrWhiteSpace(account.DisplayName) ? "Unnamed player" : account.DisplayName;

    }

}
