using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Mokra {
 public sealed partial class MokraWallBoard {
  int extraPage,extraIndex;float nextExtraRefresh;
  static string Plain(string value,int limit=12000)=>new string((value??"").Where(c=>!char.IsControl(c)||c=='\n').Take(limit).ToArray());
  string[] NewsEntries(){
   var entries=new List<string>();
   void Add(string title,string text){if(string.IsNullOrWhiteSpace(text))return;text=Plain(text);for(int start=0;start<text.Length;start+=700)entries.Add(title+"\n\n"+text.Substring(start,Math.Min(700,text.Length-start)));}
   Add("SERVER NEWS",services?services.Bulletin:null);Add("MESSAGE OF THE DAY",account?account.Motd:null);
   var notices=services?services.GetComponent<MokraNotices>():null;if(notices)foreach(string notice in notices.Inbox.Reverse().Take(20))Add("RECENT NOTICE",notice);
   return entries.Count>0?entries.ToArray():new[]{"NEWS\n\nNo news has been published or loaded. Sign in and refresh to load server announcements."};
  }
  int ExtraCount()=>extraPage==1?NewsEntries().Length:extraPage==2?2:2;
  void OpenExtra(int section){generation++;busy=false;extraPage=section;extraIndex=0;dirty=true;}
  void DrawPageNavigation(){
   ui.Button(new Rect(665,42,115,50),"PLAYERS",()=>Tab(false),extraPage==0);
   ui.Button(new Rect(790,42,115,50),"NEWS",()=>OpenExtra(1),extraPage==1);
   ui.Button(new Rect(915,42,115,50),"VR HELP",()=>OpenExtra(2),extraPage==2);
   ui.Button(new Rect(1040,42,115,50),"STAFF",()=>OpenExtra(3),extraPage==3);
  }
  MokraWardrobe Terminal()=>FindObjectsOfType<MokraWardrobe>().FirstOrDefault(s=>!s.portable&&s.player==player);
  void DrawExtraPage(){
   extraIndex=Mathf.Clamp(extraIndex,0,ExtraCount()-1);
   string title=extraPage==1?"NEWS & ANNOUNCEMENTS":extraPage==2?"VR MOVEMENT & TRACKING":"STAFF STATUS & TOOLS";
   ui.Label(new Rect(45,125,1110,65),title,34,bold:true);
   if(extraPage==1)ui.Label(new Rect(55,215,1090,460),NewsEntries()[extraIndex],25);
   if(extraPage==2){
    var tracking=player?player.GetComponent<MokraXRTracking>():null;
    if(extraIndex==0)ui.Label(new Rect(55,215,1090,420),"PHYSICAL HAND MOVEMENT\n\nPush solid floors and walls to move your body. Crouch to reach the floor; release contact to carry momentum. Stronger strokes produce faster movement within the configured speed limit.\n\nYour headset controls your physical height. Keep your real play area clear. Use the full M.O.S keyboard for text; the mini menu remains touch-based.",25);
    else{
     ui.Label(new Rect(55,215,1090,280),tracking?"TRACKING / "+tracking.Status+"\nHEAD / "+tracking.HeadTracked+"    LEFT / "+tracking.LeftTracked+"    RIGHT / "+tracking.RightTracked+"\nHEIGHT ADJUSTMENT / "+tracking.heightAdjustment.ToString("F2")+" m\n\nIf a controller stops tracking, check its connection. Recenter only while in a clear, comfortable standing position.":"Tracking diagnostics unavailable. A local player is required.",25);
     ui.Button(new Rect(55,535,520,65),"RECENTER TRACKING",()=>{status=tracking&&tracking.RecenterTracking()?"Recenter accepted by the XR runtime.":"Recenter unavailable or declined by the XR runtime.";dirty=true;},enabled:tracking&&tracking.VRActive);
     ui.Button(new Rect(600,535,520,65),"RESET HEIGHT OFFSET",()=>{if(tracking)tracking.heightAdjustment=0;dirty=true;},enabled:tracking);
    }
   }
   if(extraPage==3){
    bool staff=services&&services.IsStaff;
    if(extraIndex==0){
     ui.Label(new Rect(55,215,1090,115),services?"ROLE / "+Plain(services.RankLabel,40)+"    RANK / "+services.Rank+"\n"+(staff?"Server-verified staff access":"Staff tools require server-issued permissions."):"Staff service unavailable.",27);
     string[] permissions={"ViewReports","ReviewReports","Announcements","SpawnObjects","TestingPowers","ViewHistory"};
     for(int i=0;i<permissions.Length;i++)ui.Label(new Rect(55,350+i*43,1090,40),permissions[i]+" / "+(staff&&services.Permission(permissions[i])?"AVAILABLE":"NOT GRANTED"),22);
    }else{
     ui.Label(new Rect(55,215,1090,85),"Open a permitted tool on the full M.O.S terminal. Server validation, confirmation and audit rules still apply.",25);
     string[] tools={"reports","announcements","objects","testing","history","moderation"};string[] permission={"ViewReports","Announcements","SpawnObjects","TestingMenu","ViewHistory","BanPlayers"};
     for(int i=0;i<tools.Length;i++){string tool=tools[i];ui.Button(new Rect(55+(i%2)*550,330+(i/2)*95,520,70),tool.ToUpperInvariant(),()=>{var terminal=Terminal();status=terminal&&terminal.OpenStaffTool(tool)?"Opened "+tool+" at M.O.S.":"Full M.O.S terminal unavailable or access denied.";dirty=true;},enabled:staff&&services.Permission(permission[i]));}
    }
   }
   ui.Button(new Rect(45,723,310,58),"PREVIOUS",()=>ChangePage(-1),enabled:extraIndex>0);
   ui.Label(new Rect(390,723,420,58),"PAGE "+(extraIndex+1)+" / "+ExtraCount(),23,TextAnchor.MiddleCenter);
   ui.Button(new Rect(845,723,310,58),"NEXT",()=>ChangePage(1),enabled:extraIndex+1<ExtraCount());
   ui.Label(new Rect(45,821,850,48),Plain(status,140),19,color:MokraPanel.Muted);
   ui.Button(new Rect(925,821,230,48),"REFRESH",()=>{if(services)services.Refresh();dirty=true;});
  }
 }
 public sealed partial class MokraWardrobe {
  public bool OpenStaffTool(string tool){
   if(!services||!services.IsStaff)return false;
   string permission=tool=="reports"?"ViewReports":tool=="announcements"?"Announcements":tool=="objects"?"SpawnObjects":tool=="testing"?"TestingMenu":tool=="history"?"ViewHistory":tool=="moderation"?"BanPlayers":null;
   if(permission==null||!services.Permission(permission))return false;
   staffCategory=tool=="reports"||tool=="moderation"?"Moderation":tool=="objects"||tool=="testing"?"Development":"Administration";
   controlTab=tool;controlPage=0;controlReviewed=false;services.RefreshControlPanel();OpenScreen(MokraOS.Screen.Staff);return true;
  }
 }
}
