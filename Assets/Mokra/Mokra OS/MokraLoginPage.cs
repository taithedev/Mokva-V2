using UnityEngine;
namespace Mokra {
    public sealed partial class MokraWardrobe {
        bool entrySecret,lowercase;
        #region Automatic Account Status
        internal void DrawLogin(){
            ui.Label(new Rect(48,260,1090,130),Account?Account.Status:"Account service unavailable",28,TextAnchor.UpperLeft);
            ui.Label(new Rect(48,400,1090,100),"Your account connects automatically on this device. Account details appear after sign-in is confirmed.",25,TextAnchor.UpperLeft,color:MokraPanel.Muted);
            ui.Button(new Rect(48,550,420,70),"RETRY CONNECTION",()=>Account.Refresh(),enabled:Account&&!Account.IsRefreshing&&Account.State!=MokraPlayFab.AccountState.Banned);
        }
        #endregion
    }
}
