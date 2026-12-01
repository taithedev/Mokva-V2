using UnityEngine;
namespace Mokra {
    public sealed partial class MokraWardrobe {
        int modPage;float nextModStatus;public void SelectModPage(int page){modPage=Mathf.Clamp(page,0,2);var mod=services?services.GetComponent<ModMenus.MokraModMenu>():null;if(mod)mod.page=(ModMenus.MokraModMenu.Page)modPage;Invalidate();}
        void DrawMods(){
            Title("AUTHORIZED TOOLS",services?services.RankLabel:"");var mod=services?services.GetComponent<ModMenus.MokraModMenu>():null;
            for(int i=0;i<3;i++){int at=i;ui.Button(new Rect(40,240+i*70,185,55),new[]{"TELEPORT","OP","PUNCH"}[i],()=>{modPage=at;if(mod)mod.page=(ModMenus.MokraModMenu.Page)at;Invalidate();},modPage==i);}
            if(!mod){ui.Label(new Rect(258,240,885,100),"Tools are unavailable in this scene.",25);return;}
            bool allowed=mod.Authorized;ui.Label(new Rect(258,237,885,90),allowed?"VERIFIED PRIVATE TEST SESSION":"A verified, authorized testing room is required.",25);
            if(modPage==1){ui.Button(new Rect(258,345,885,60),mod.fly?"FLIGHT / ON":"FLIGHT / OFF",mod.ToggleFly,mod.fly,allowed);ui.Button(new Rect(258,425,885,60),mod.platforms?"PLATFORM INPUT / ON":"PLATFORM INPUT / OFF",mod.TogglePlatforms,mod.platforms,allowed);ui.Button(new Rect(258,505,885,60),"PLACE PLATFORM",mod.Platform,enabled:allowed);}
            else{var peers=rooms?rooms.Participants:System.Array.Empty<MokraRooms.Participant>();for(int i=0;i<Mathf.Min(4,peers.Length);i++){var peer=peers[i];ui.Button(new Rect(258,345+i*53,885,45),peer.name,()=>{mod.targetId=peer.id;mod.targetName=peer.name;Invalidate();},mod.targetId==peer.id,allowed&&peer.verified);}if(modPage==0)ui.Button(new Rect(258,580,885,60),"REQUEST CONSENTED VISIT",()=>AskConfirmation("REQUEST A VISIT TO "+mod.targetName+"?",()=>mod.Visit(mod.targetId,mod.targetName)),enabled:allowed&&!string.IsNullOrEmpty(mod.targetId));else ui.Button(new Rect(258,580,885,60),mod.CooldownRemaining>0?"COOLDOWN / "+Mathf.CeilToInt(mod.CooldownRemaining)+"S":"REQUEST PUNCH TEST",()=>AskConfirmation("PUNCH OPT-IN TESTER "+mod.targetName+"?",mod.RequestPunch),enabled:allowed&&mod.CooldownRemaining<=0&&!string.IsNullOrEmpty(mod.targetId));}
            if(modPage==0)ui.Button(new Rect(258,650,885,40),"RETURN TO SPAWN",()=>AskConfirmation("RETURN TO THIS MAP'S SPAWN?",mod.ReturnToSpawn),enabled:allowed);
            if(modPage==2)ui.Button(new Rect(258,650,885,40),mod.punchConsent?"ALLOW PUNCH TESTS / ON":"ALLOW PUNCH TESTS / OFF",mod.TogglePunchConsent,mod.punchConsent,allowed);
            ui.Label(new Rect(258,705,885,25),services?services.Feedback:"",18);
        }
    }
}
