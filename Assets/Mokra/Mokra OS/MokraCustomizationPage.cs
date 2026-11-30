using UnityEngine;

namespace Mokra {
    public sealed partial class MokraWardrobe {
        int draftR=15,draftG=15,draftB=15;bool resetColorPending;
        void ReadDraftColor(){int tint=services?services.PackedColor:4095;draftR=tint>>8;draftG=(tint>>4)&15;draftB=tint&15;Invalidate();}
        #region Customization and Announcements
        void CustomizationPage(){
            Title("Player color","RGB 0-15 / 4,096 combinations. Apply saves your choice to your account.");
            void Slider(int row,string label,int value,System.Action<int> set)=>ui.Slider(new Rect(48,248+row*72,700,54),label,value,next=>{set(next);Invalidate();});
            Slider(0,"RED",draftR,value=>draftR=value);Slider(1,"GREEN",draftG,value=>draftG=value);Slider(2,"BLUE",draftB,value=>draftB=value);
            int[] presets={0xFFF,0x888,0x753,0x369,0x396};string[] names={"WHITE","GRAY","EARTH","BLUE","GREEN"};
            for(int i=0;i<presets.Length;i++){int color=presets[i];ui.Button(new Rect(48+i*143,478,133,52),names[i],()=>{draftR=color>>8;draftG=(color>>4)&15;draftB=color&15;Invalidate();});}
            bool ready=services&&services.ConfigLoaded&&services.ColorsEnabled&&!services.Busy&&Account&&Account.IsReady;
            ui.Button(new Rect(48,556,220,60),"APPLY",()=>services.SaveColor(draftR,draftG,draftB),enabled:ready);
            ui.Button(new Rect(289,556,220,60),"RESET",()=>{resetColorPending=true;services.ResetColor();},enabled:ready);
            ui.Button(new Rect(530,556,220,60),"REVERT",ReadDraftColor);
            DrawPortrait(new Rect(810,241,335,335));
            ui.Label(new Rect(48,627,1100,38),services?(services.Busy?"Saving…":services.Feedback.Length>0?services.Feedback:services.ColorStatus):"Services unavailable",20,color:MokraPanel.Muted);
        }
        void AnnouncementsPage(){
            Title("Announcements",services?services.AccessStatus:"Connecting");
            ui.Label(new Rect(48,249,1090,100),services?services.Announcement:"",32,TextAnchor.UpperLeft,true);
            ui.Label(new Rect(48,362,1090,205),services?services.Bulletin:Account?Account.Motd:"",27,TextAnchor.UpperLeft);
            ui.Button(new Rect(48,577,340,60),"REFRESH",()=>services.Refresh(),enabled:services&&Account&&Account.IsReady);
        }
        #endregion
    }
}
