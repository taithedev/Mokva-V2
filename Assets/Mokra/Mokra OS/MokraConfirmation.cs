using System;
using UnityEngine;
namespace Mokra {
    public sealed partial class MokraWardrobe {
        #region Confirmation
        Action confirmation;string confirmationTitle;
        internal void AskConfirmation(string title,Action action){confirmation=action;confirmationTitle=title;ui?.ResetFocus();Invalidate();}
        void DrawConfirmation(){
            if(confirmation==null)return;
            ui.ContentLayout(false);ui.ModalBarrier();ui.Fill(new Rect(0,0,1200,900),new Color(0,0,0,.94f));
            ui.Fill(new Rect(196,298,808,304),Color.white);ui.Fill(new Rect(200,302,800,296),Color.black);
            ui.Label(new Rect(245,337,710,105),confirmationTitle,28,TextAnchor.MiddleCenter,color:MokraPanel.Orange);
            ui.Button(new Rect(260,490,300,65),"CANCEL",()=>{confirmation=null;Invalidate();});
            ui.Button(new Rect(640,490,300,65),"CONFIRM",()=>{var action=confirmation;confirmation=null;action?.Invoke();Invalidate();});
        }
        #endregion
    }
}
