using UnityEngine;

namespace Mokra {
    public sealed partial class MokraWardrobe {
        int draftR=9,draftG=9,draftB=9,colorChannel;
        bool resetColorPending;
        void ReadDraftColor(){int code=services?services.ColorCodes:0x999;draftR=(code>>8)&15;draftG=(code>>4)&15;draftB=code&15;Invalidate();}
        #region Customization and Announcements
        bool EditingColor=>screen==MokraOS.Screen.Customization||screen==MokraOS.Screen.Wardrobe&&wardrobeColors;
        void ColorDigit(int value){
            if(value<0||value>9||!services||!services.Verified||!services.ColorsEnabled||!services.ColorLoaded)return;
            if(colorChannel==0)draftR=value;else if(colorChannel==1)draftG=value;else draftB=value;
            services.SaveColor(draftR,draftG,draftB);Invalidate();
        }
        void CustomizationPage(){
            Title("COLOR CODES","Select R, G or B. Type a digit from 0 to 9.");
            string[] names={"R","G","B"};int[] values={draftR,draftG,draftB};Color[] ink={new Color(1,.4f,.25f),new Color(.35f,1,.4f),new Color(.4f,.65f,1)};
            for(int i=0;i<3;i++){int channel=i;ui.Button(new Rect(105,262+i*82,480,67),(colorChannel==i?"> ":"  ")+names[i]+":  "+values[i],()=>{colorChannel=channel;Invalidate();},colorChannel==i);}
            DrawPortrait(new Rect(790,242,340,340));
            bool screenKeys=portable||WardrobeOnly;
            if(screenKeys){for(int digit=0;digit<10;digit++){int value=digit;ui.Button(new Rect(80+(digit%5)*126,520+(digit/5)*59,112,50),digit.ToString(),()=>ColorDigit(value));}}
            ui.Label(new Rect(80,screenKeys?650:548,650,screenKeys?40:70),screenKeys?"SELECT A CHANNEL AND A DIGIT":"[OPTION 1/2/3] channel\n[0-9] set value   [ENTER] next channel",23,color:MokraPanel.Orange);
            ui.Label(new Rect(80,screenKeys?698:624,1010,35),services?services.ColorStatus:"Account unavailable",22,color:MokraPanel.Green);
        }
        int bulletinPage;
        void AnnouncementsPage(){
            Title("ANNOUNCEMENTS",services?services.AccessStatus:"Connecting");
            string message=(services?services.Announcement:"")+"\n\n"+(services?services.Bulletin:Account?Account.Motd:"");int pages=Mathf.Max(1,(message.Length+359)/360);bulletinPage=Mathf.Clamp(bulletinPage,0,pages-1);int start=bulletinPage*360;
            ui.Label(new Rect(48,255,1090,330),message.Substring(start,Mathf.Min(360,message.Length-start)),24,TextAnchor.UpperLeft);
            ui.Button(new Rect(48,600,340,50),"PREVIOUS",()=>{bulletinPage--;Invalidate();},enabled:bulletinPage>0);
            ui.Button(new Rect(426,600,340,50),"NEXT",()=>{bulletinPage++;Invalidate();},enabled:bulletinPage+1<pages);
            ui.Button(new Rect(803,600,340,50),"REFRESH",()=>services.Refresh(),enabled:services&&Account&&Account.IsReady);
        }
        #endregion
    }
}
