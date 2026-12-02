using UnityEngine;
namespace Mokra {
    public sealed partial class MokraWardrobe {
        void DrawMiniHome(){
            ui.Label(new Rect(48,128,1095,66),"MENU",40,bold:true);
            var pages=new[]{MokraOS.Screen.Rooms,MokraOS.Screen.Customization,MokraOS.Screen.Wardrobe,MokraOS.Screen.Account,MokraOS.Screen.Settings,MokraOS.Screen.Party};
            string[] names={"ROOM","COLOR","WARDROBE","PROFILE","SETTINGS","PARTY"};
            for(int i=0;i<pages.Length;i++){
                var page=pages[i];ui.Button(new Rect(48+(i%2)*558,230+(i/2)*116,528,92),names[i],()=>OpenScreen(page));
            }
        }
    }
}
