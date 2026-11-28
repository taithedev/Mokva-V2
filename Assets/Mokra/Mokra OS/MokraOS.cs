using UnityEngine;
using UnityEngine.UI;

namespace Mokra {
    public static class MokraOS {
        public enum Screen { Home, Wardrobe, Account, Settings }
        internal static void Draw(MokraPanel ui, MokraWardrobe terminal, Screen screen) {
            var account = terminal.account;
            ui.Label(new Rect(48,118,1104,64),screen==Screen.Home?"Welcome to Mokra OS":screen==Screen.Account?"Account":"Terminal settings",42,TextAnchor.MiddleLeft,true);
            if(screen==Screen.Home) {
                ui.Label(new Rect(48,188,1104,54),account && account.IsReady ? "Signed in as "+(string.IsNullOrEmpty(account.DisplayName)?"Guest":account.DisplayName) : "Connect your PlayFab account to access cosmetics.",25);
                ui.Button(new Rect(48,280,342,190),"WARDROBE",()=>terminal.OpenScreen(Screen.Wardrobe));
                ui.Button(new Rect(429,280,342,190),"ACCOUNT",()=>terminal.OpenScreen(Screen.Account));
                ui.Button(new Rect(810,280,342,190),"SETTINGS",()=>terminal.OpenScreen(Screen.Settings));
                ui.Label(new Rect(48,500,1104,108),account && account.IsReady && !string.IsNullOrEmpty(account.Motd)?account.Motd:"No announcements available.",24);
            } else if(screen==Screen.Account) {
                bool ready = account && account.IsReady;
                ui.Label(new Rect(48,205,1104,58),"Status: "+(account ? account.Status ?? "Offline" : "No account component"),28);
                ui.Label(new Rect(48,275,1104,58),"Name: "+(ready?(string.IsNullOrEmpty(account.DisplayName)?"Guest":account.DisplayName):"Unavailable"),28);
                ui.Label(new Rect(48,345,1104,58),"Balance: "+(ready && account.BalanceAvailable?account.Balance+" "+account.currencyCode:"Unavailable"),28);
                ui.Label(new Rect(48,415,1104,58),"Inventory: "+(ready?account.OwnedItems().Length+" unique item IDs":"Unavailable"),28);
                ui.Button(new Rect(48,540,320,70),"REFRESH ACCOUNT",()=>{if(account)account.Refresh();},false,account && !account.IsRefreshing && account.State!=MokraPlayFab.AccountState.Banned);
            } else {
                ui.Label(new Rect(48,210,1104,52),"Controller input",28);
                ui.Button(new Rect(48,280,340,64),"BOTH HANDS",()=>terminal.SetInputMode(0),terminal.InputMode==0);
                ui.Button(new Rect(430,280,340,64),"LEFT ONLY",()=>terminal.SetInputMode(1),terminal.InputMode==1);
                ui.Button(new Rect(812,280,340,64),"RIGHT ONLY",()=>terminal.SetInputMode(2),terminal.InputMode==2);
                ui.Label(new Rect(48,380,1104,92),"Point a tracked controller at a button and press trigger. Desktop: click with the mouse.",25);
                ui.Button(new Rect(48,540,320,70),"RESET INPUT",()=>terminal.SetInputMode(0));
            }
        }
    }
}
