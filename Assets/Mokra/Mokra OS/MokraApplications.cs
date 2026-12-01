using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace Mokra {
    public sealed partial class MokraWardrobe {
        #region Application State
        JArray profileStatistics;string statisticsIdentity;
        string applicationIdentity;string application="News",applicationSearch="",statisticName="",applicationStatus="";JObject applicationData=new JObject();bool applicationBusy;int applicationGeneration,applicationPage,applicationMenuPage;float nextFriendPresence;
        readonly string[] applications={"News","Friends","Inbox","Rankings","Statistics","Achievements","Events","History","Support","Display","Rewards","Recent Players"};
        string ApplicationKey=>"Mokra.Apps."+(Account?Account.PlayFabId:"Local")+".";
        void LoadProfileStatistics(){if(!Account||!Account.IsReady)return;string id=Account.PlayFabId;profileStatistics=null;statisticsIdentity=id;Account.ReadApplication("Statistics","",(data,error)=>{if(!this||!Account||Account.PlayFabId!=id)return;profileStatistics=data?["Statistics"] as JArray;Invalidate();});}
        internal void DrawAccountStatistics(){var time=statisticsIdentity==(Account?Account.PlayFabId:null)?profileStatistics?.FirstOrDefault(t=>(string)t["StatisticName"]=="PlaytimeSeconds"):null;string value=time?["Value"]?.Type==JTokenType.Integer?System.TimeSpan.FromSeconds(Math.Max(0,(long)time["Value"])).TotalHours.ToString("0.0")+"H":"NOT RECORDED";ui.Label(new Rect(428,497,710,34),"SERVER PLAYTIME / "+value,20);ui.Button(new Rect(48,497,340,34),"VIEW STATISTICS",()=>{application="Statistics";OpenScreen(MokraOS.Screen.Applications);});}
        void LoadApplication(){
            applicationIdentity=Account&&Account.IsReady?Account.PlayFabId:"";
            services?.RefreshOSApplications();
            int generation=++applicationGeneration;applicationPage=0;applicationData=new JObject();
            if(new[]{"History","Support","Display","Rewards","Inbox"}.Contains(application)){applicationStatus="";applicationBusy=false;Invalidate();return;}
            if(!Account||!Account.IsReady){applicationStatus="Sign in to load account information.";return;}
            applicationBusy=true;applicationStatus="Loading";string expected=application;string identity=Account.PlayFabId;
            Account.ReadApplication(application,statisticName,(data,error)=>{if(!this||generation!=applicationGeneration||application!=expected||!Account||Account.PlayFabId!=identity)return;applicationBusy=false;applicationData=data??new JObject();applicationStatus=error??"Updated";if(application=="Friends"&&rooms)rooms.RefreshFriendPresence((applicationData["Friends"] as JArray??new JArray()).Select(f=>(string)f["FriendPlayFabId"]).ToArray());Invalidate();});
        }
        void ApplicationsPage(){
            if(applicationIdentity!=(Account&&Account.IsReady?Account.PlayFabId:""))LoadApplication();
            Title(application,applicationBusy?"":applicationStatus);
            for(int i=0;i<applications.Length;i++){string app=applications[i];ui.Button(new Rect(40,232+i*34,185,30),app.ToUpperInvariant(),()=>{application=app;LoadApplication();},application==app);}
            ui.Button(new Rect(40,575,88,35),"PREV",()=>{applicationMenuPage--;Invalidate();},enabled:applicationMenuPage>0);ui.Button(new Rect(137,575,88,35),"NEXT",()=>{applicationMenuPage++;Invalidate();},enabled:(applicationMenuPage+1)*6<applications.Length);
            ui.Button(new Rect(40,625,185,40),"REFRESH",LoadApplication,enabled:!applicationBusy);
            if(application=="Recent Players"){try{DrawApplicationRows(JArray.Parse(PlayerPrefs.GetString(ApplicationKey+"RecentPlayers","[]")).Values<string>().Select(n=>"RECENT PEER / "+n).DefaultIfEmpty("No recent peers recorded on this device.").ToArray());}catch(Newtonsoft.Json.JsonException){DrawApplicationRows(new[]{"No recent peers recorded on this device."});}return;}
            if(application=="Display"){DrawDisplayPreferences();return;}
            if(application=="Support"){DrawSupportApplication();return;}
            if(application=="History"){DrawHistoryApplication();return;}
            if(application=="Rewards"){
                bool enabled=services&&services.OSAvailable&&(bool?)services.OSApplications["DailyEnabled"]==true;var daily=services?.OSApplications["State"]?["daily"];
                ui.Label(new Rect(258,237,885,100),!enabled?"Daily rewards are not enabled for this release.":daily!=null&&daily.Type!=JTokenType.Null?"Today's reward: "+((string)daily["state"]=="applied"?"CLAIMED":"PENDING REVIEW"):"Your daily reward is ready.",25);
                ui.Button(new Rect(258,365,885,60),"CLAIM DAILY REWARD",()=>AskConfirmation("CLAIM TODAY'S REWARD?",()=>services.OSApplicationAction("daily",new JObject())),enabled:enabled&&(daily==null||daily.Type==JTokenType.Null)&&!services.Busy);return;
            }
            if(application=="Inbox"){
                var requests=services?.OSApplications["State"]?["requests"] as JArray??new JArray();if(requests.Count>0){for(int i=0;i<Mathf.Min(4,requests.Count);i++){var invite=requests[i];ui.Label(new Rect(258,237+i*75,450,60),"FRIEND REQUEST / "+(string)invite["name"],23);ui.Button(new Rect(720,237+i*75,200,55),"ACCEPT",()=>AskConfirmation("ACCEPT FRIEND REQUEST?",()=>services.OSApplicationAction("friend.reply",new JObject{["InviteId"]=(string)invite["id"],["Accept"]=true})));ui.Button(new Rect(935,237+i*75,200,55),"DECLINE",()=>services.OSApplicationAction("friend.reply",new JObject{["InviteId"]=(string)invite["id"],["Accept"]=false}));}return;}
var notices=services?services.GetComponent<MokraNotices>():null;string[] inbox=notices?notices.Inbox:Array.Empty<string>();DrawApplicationRows(inbox.Length>0?inbox:new[]{"No notices received this session."});return;}
            if(application=="Friends"){
                ui.Button(new Rect(258,237,885,45),"SEARCH / "+applicationSearch,()=>BeginEntry("Search friends",applicationSearch,25,MokraOS.Screen.Applications,s=>{applicationSearch=s;Invalidate();}));
                ui.Button(new Rect(258,550,430,50),"SEND FRIEND REQUEST",()=>BeginEntry("Exact username","",25,MokraOS.Screen.Applications,s=>Account.ResolvePlayerName(s,(id,name,error)=>{if(error!=null){applicationStatus="Username could not be verified.";Invalidate();return;}AskConfirmation("INVITE "+name+" AS A FRIEND?",()=>services.OSApplicationAction("friend.request",new JObject{["TargetPlayFabId"]=id,["ExpectedName"]=name}));})),enabled:services&&services.OSAvailable&&!services.Busy);
                ui.Button(new Rect(708,550,435,50),"FRIEND REQUEST PRIVACY",()=>{bool allow=(bool?)services.OSApplications["State"]?["allowRequests"]!=false;AskConfirmation(allow?"DISABLE FRIEND REQUESTS?":"ALLOW FRIEND REQUESTS?",()=>services.OSApplicationAction("privacy",new JObject{["Enabled"]=!allow}));},enabled:services&&services.OSAvailable);
                var friends=applicationData["Friends"] as JArray??new JArray();var matches=friends.OfType<JObject>().Where(f=>((string)f["TitleDisplayName"]??"").IndexOf(applicationSearch,StringComparison.OrdinalIgnoreCase)>=0).OrderByDescending(f=>PlayerPrefs.GetInt(ApplicationKey+"Favorite."+(string)f["FriendPlayFabId"],0)).ToArray();applicationPage=Mathf.Clamp(applicationPage,0,Mathf.Max(0,(matches.Length-1)/4));for(int i=0;i<4&&applicationPage*4+i<matches.Length;i++){var friend=matches[applicationPage*4+i];string id=(string)friend["FriendPlayFabId"];bool favorite=PlayerPrefs.GetInt(ApplicationKey+"Favorite."+id,0)>0;string friendRoom="";string presence=rooms?rooms.FriendPresence(id,out friendRoom):"STATUS UNAVAILABLE";ui.Label(new Rect(258,300+i*53,505,48),((string)friend["TitleDisplayName"]??"Unnamed player")+" / "+presence,19);ui.Button(new Rect(770,300+i*53,145,45),"JOIN",()=>AskConfirmation("JOIN FRIEND?",()=>rooms.JoinSharedRoom(friendRoom)),enabled:rooms&&!string.IsNullOrEmpty(friendRoom)&&!rooms.Busy);ui.Button(new Rect(930,300+i*53,210,45),favorite?"FAVORITE":"SAVE FAVORITE",()=>{PlayerPrefs.SetInt(ApplicationKey+"Favorite."+id,favorite?0:1);PlayerPrefs.Save();Invalidate();},favorite);}if(matches.Length==0)ui.Label(new Rect(258,310,885,85),"No matching friends returned by your account.",24);ui.Button(new Rect(258,610,270,45),"PREVIOUS",()=>{applicationPage--;Invalidate();},enabled:applicationPage>0);ui.Button(new Rect(548,610,270,45),"NEXT",()=>{applicationPage++;Invalidate();},enabled:(applicationPage+1)*4<matches.Length);return;
            }
            if(application=="Rankings"){
                ui.Button(new Rect(258,237,885,45),"STATISTIC / "+statisticName,()=>BeginEntry("Statistic name",statisticName,40,MokraOS.Screen.Applications,s=>{statisticName=s;LoadApplication();}));
                var rows=applicationData["Leaderboard"] as JArray??new JArray();DrawApplicationRows(rows.Select(r=>((int?)r["Position"]+1)+" / "+((string)r["DisplayName"]??"Unnamed player")+" / "+r["StatValue"]).DefaultIfEmpty("No rankings returned for this statistic.").ToArray(),300);return;
            }
            if(application=="Statistics"||application=="Achievements"){
                var stats=applicationData["Statistics"] as JArray??new JArray();
                if(application=="Achievements"){try{var definitions=JArray.Parse((string)applicationData["Definitions"]??"[]");DrawApplicationRows(definitions.OfType<JObject>().Where(d=>d["threshold"]?.Type==JTokenType.Integer).Select(d=>{int value=(int?)stats.FirstOrDefault(t=>(string)t["StatisticName"]==(string)d["statistic"])?["Value"]??0;int threshold=(int)d["threshold"];return (string)d["title"]+" / "+(value>=threshold?"COMPLETE":value+" / "+threshold);}).DefaultIfEmpty("No achievement definitions published.").ToArray());}catch(Newtonsoft.Json.JsonException){DrawApplicationRows(new[]{"Achievement information is unavailable."});}return;}
                DrawApplicationRows(stats.Select(s=>(string)s["StatisticName"]+" / "+s["Value"]).DefaultIfEmpty("No server statistics returned for this account.").ToArray());return;
            }
            string key=application=="Events"?"MokraEvents":"MokraChangelog";string text=(string)applicationData["Data"]?[key];
            if(string.IsNullOrWhiteSpace(text)){DrawApplicationRows(new[]{application=="Events"?"No events published.":"No updates published."});return;}
            if(application=="Events")try{var events=JArray.Parse(text);DrawApplicationRows(events.Select(e=>{DateTimeOffset start;if(!DateTimeOffset.TryParse((string)e["startsUtc"],out start))return (string)e["title"];var left=start-DateTimeOffset.UtcNow;return (string)e["title"]+" / "+(left.TotalSeconds>0?Math.Ceiling(left.TotalHours)+"H REMAINING":"STARTED");}).ToArray());return;}catch(Newtonsoft.Json.JsonException){}
            DrawApplicationRows(text.Replace("\r","").Split('\n'));
        }
        void DrawApplicationRows(string[] lines,float top=237){
            int count=top>=300?4:6;applicationPage=Mathf.Clamp(applicationPage,0,Mathf.Max(0,(lines.Length-1)/count));
            for(int i=0;i<count&&applicationPage*count+i<lines.Length;i++)ui.Label(new Rect(258,top+i*46,885,42),lines[applicationPage*count+i],22);
            ui.Button(new Rect(258,610,270,45),"PREVIOUS",()=>{applicationPage--;Invalidate();},enabled:applicationPage>0);ui.Button(new Rect(548,610,270,45),"NEXT",()=>{applicationPage++;Invalidate();},enabled:(applicationPage+1)*count<lines.Length);
        }
        void DrawDisplayPreferences(){
            void Setting(int row,string label,string key,float fallback,float step,float min,float max){float value=PlayerPrefs.GetFloat(key,fallback);ui.Button(new Rect(258,237+row*65,885,52),label+" / "+Mathf.RoundToInt(value*100)+"%",()=>{float next=value+step;if(next>max+.001f)next=min;PlayerPrefs.SetFloat(key,next);PlayerPrefs.Save();Invalidate();});}
            Setting(0,"SCREEN BRIGHTNESS","Mokra.OS.Brightness",1,.1f,.4f,1);Setting(1,"TERMINAL VOLUME","Mokra.OS.Volume",.3f,.1f,0,1);
            ui.Button(new Rect(258,367,885,52),"REDUCED MOTION / "+(PlayerPrefs.GetInt("Mokra.Experimental.ReducedMotion",0)>0?"ON":"OFF"),()=>{PlayerPrefs.SetInt("Mokra.Experimental.ReducedMotion",1-PlayerPrefs.GetInt("Mokra.Experimental.ReducedMotion",0));PlayerPrefs.Save();Invalidate();});
            ui.Button(new Rect(258,432,885,52),"INTERFACE ACCENT / "+new[]{"AMBER","GREEN","WHITE","ICE"}[PlayerPrefs.GetInt("Mokra.OS.Accent",0)%4],()=>{PlayerPrefs.SetInt("Mokra.OS.Accent",(PlayerPrefs.GetInt("Mokra.OS.Accent",0)+1)%4);PlayerPrefs.Save();Invalidate();});
            ui.Label(new Rect(258,510,885,90),"Preferences are saved on this device.\nAccount statistics are read from the server.",23);
        }
        void DrawSupportApplication(){
            ui.Button(new Rect(258,237,885,55),"REPORT A PLAYER",()=>OpenScreen(MokraOS.Screen.Safety));
            ui.Button(new Rect(258,310,885,55),"BUG REPORT",()=>BeginEntry("Bug report", "",240,MokraOS.Screen.Applications,s=>{if(services)services.ControlAction("bug",new JObject{["Reason"]=s});}));
            ui.Button(new Rect(258,383,885,55),"GAMEPLAY FEEDBACK",()=>BeginEntry("Gameplay feedback","",240,MokraOS.Screen.Applications,s=>{if(services)services.ControlAction("feedback",new JObject{["Reason"]=s});}));
            ui.Label(new Rect(258,468,885,100),services?services.Feedback:"Sign in to submit a report.",23);
        }
        string lastHistoryRoom;float nextRecentPlayers;bool favoritesOnly;
        void RecordRoomHistory(){if(!rooms||!rooms.InRoom)return;if(Time.unscaledTime>=nextRecentPlayers){nextRecentPlayers=Time.unscaledTime+3;try{var previous=PlayerPrefs.GetString(ApplicationKey+"RecentPlayers","[]");var names=rooms.Participants.Select(p=>p.name).Where(n=>!string.IsNullOrEmpty(n)).Concat(JArray.Parse(previous).Values<string>()).Distinct().Take(20);string stored=new JArray(names).ToString(Newtonsoft.Json.Formatting.None);if(stored!=previous){PlayerPrefs.SetString(ApplicationKey+"RecentPlayers",stored);PlayerPrefs.Save();}}catch(Newtonsoft.Json.JsonException){}}if(rooms.RoomId==lastHistoryRoom)return;lastHistoryRoom=rooms.RoomId;string code=rooms.RoomId;if(string.IsNullOrEmpty(code))return;var entries=PlayerPrefs.GetString(ApplicationKey+"RoomHistory","").Split('|').Where(s=>s.Length>0&&s!=code).Prepend(code).Take(12);PlayerPrefs.SetString(ApplicationKey+"RoomHistory",string.Join("|",entries));PlayerPrefs.Save();}
        void DrawHistoryApplication(){var entries=PlayerPrefs.GetString(ApplicationKey+"RoomHistory","").Split('|').Where(s=>s.Length>0&&(!favoritesOnly||PlayerPrefs.GetInt(ApplicationKey+"RoomFavorite."+s,0)>0)).ToArray();ui.Button(new Rect(258,237,885,48),favoritesOnly?"FAVORITE ROOMS":"RECENT ROOMS",()=>{favoritesOnly=!favoritesOnly;applicationPage=0;Invalidate();});applicationPage=Mathf.Clamp(applicationPage,0,Mathf.Max(0,(entries.Length-1)/4));for(int i=0;i<4&&applicationPage*4+i<entries.Length;i++){string code=entries[applicationPage*4+i];bool favorite=PlayerPrefs.GetInt(ApplicationKey+"RoomFavorite."+code,0)>0;ui.Button(new Rect(258,300+i*57,620,48),"JOIN ROOM / "+code,()=>AskConfirmation("JOIN ROOM "+code+"?",()=>rooms.JoinSharedRoom(code)),enabled:rooms&&!rooms.Busy);ui.Button(new Rect(900,300+i*57,243,48),favorite?"FAVORITE":"SAVE FAVORITE",()=>{PlayerPrefs.SetInt(ApplicationKey+"RoomFavorite."+code,favorite?0:1);PlayerPrefs.Save();Invalidate();},favorite);}if(entries.Length==0)ui.Label(new Rect(258,310,885,100),"No rooms saved in this view.",24);ui.Button(new Rect(258,610,270,45),"PREVIOUS",()=>{applicationPage--;Invalidate();},enabled:applicationPage>0);ui.Button(new Rect(548,610,270,45),"NEXT",()=>{applicationPage++;Invalidate();},enabled:(applicationPage+1)*4<entries.Length);}
        #endregion
    }
}
