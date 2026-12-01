using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Mokra {
    [DisallowMultipleComponent]
    public sealed partial class MokraServices : MonoBehaviour {
        public MokraPlayFab account;
        public MokraRooms rooms;
        public event Action Changed;
        public event Action<string[]> OutfitLoaded;
        public string Role {get;private set;}="player";
        public bool Verified=>account&&account.IsReady;
        public bool Gateway=>ConfigLoaded;
        public bool ConfigLoaded {get;private set;}
        public bool CanPlay {get;private set;}
        public bool Restricted=>!ConfigLoaded||!CanPlay;
        public bool IsStaff=>Verified&&ConfigLoaded&&(Permission("StaffMenu")||Permission("ModeratorMenu")||Permission("AdminMenu")||Permission("OwnerMenu")||Permission("DeveloperMenu")||Permission("TestingMenu"));
        public string Bulletin {get;private set;}="Loading server configuration";
        public string Announcement {get;private set;}="";
        public string AccessStatus {get;private set;}="Loading";
        public bool Busy {get;private set;}
        public string Feedback {get;private set;}="";
        public JObject StaffResult {get;private set;}
        public int Credits {get;private set;}
        public bool CreditsAvailable {get;private set;}
        public int PackedColor {get;private set;}=4095;
        public int ColorMax {get;private set;}=15;
        public int StaffHierarchy {get;private set;}
        public int ColorCodes=>PackDigits(Mathf.RoundToInt(((PackedColor>>8)&15)*.6f),Mathf.RoundToInt(((PackedColor>>4)&15)*.6f),Mathf.RoundToInt((PackedColor&15)*.6f));
        public static int PackDigits(int r,int g,int b)=>(r<<8)|(g<<4)|b;
        public static int DigitsToLegacy(int r,int g,int b)=>PackDigits(Mathf.RoundToInt(r*15f/9),Mathf.RoundToInt(g*15f/9),Mathf.RoundToInt(b*15f/9));
        public bool ColorsEnabled {get;private set;}
        public bool ColorLoaded {get;private set;}
        public string ColorStatus {get;private set;}="Saved on this device";
        public string ModerationLimitations=>"Kicking requires an authoritative Photon service. The deployed Legacy script has no kick handler. Photon identities in permitted mode are unverified.";
        readonly HashSet<string> muted=new(StringComparer.Ordinal),blocked=new(StringComparer.Ordinal);
        JObject permissions=new JObject();string profile;bool polling;int generation;int colorRevision;float nextPoll;
        public int Rank {get;private set;}
        public string RankLabel=>Role=="betatester"?"Beta Tester":System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(Role);
        public static bool ServerPermission(JObject source,string name){
            if(source==null)return false;if(source[name]?.Type==JTokenType.Boolean)return (bool)source[name];
            string alias=name switch{"TestingMenu"=>"BetaMenu","TestCosmetics"=>"BetaMenu","PlayerInspect"=>"ViewPlayers","PermanentBans"=>"PermanentBan","GrantCosmetics"=>"ManageCosmetics","WarnPlayers"=>"ModerateWarnings","PolicyManagement"=>"ManageGameSettings","Announcements"=>"GlobalAnnouncements",_=>null};
            return alias!=null&&source[alias]?.Type==JTokenType.Boolean&&(bool)source[alias];
        }
        public bool Permission(string name)=>ServerPermission(permissions,name);
        void ApplyServerProfile(JObject data){
            Role=((string)data["Role"]??"Player").Replace(" ","").ToLowerInvariant();
            Rank=Role switch{"owner"=>5,"developer"=>4,"admin"=>3,"moderator"=>2,"betatester"=>1,_=>0};
            permissions=data["Permissions"] as JObject??new JObject();
        }
        public Color PlayerColor=>DecodeDigits(ColorCodes);
        public static Color DecodeDigits(int packed)=>new Color(((packed>>8)&15)/9f,((packed>>4)&15)/9f,(packed&15)/9f,1);
        public static Color DecodeColor(int packed)=>new Color(((packed>>8)&15)/15f,((packed>>4)&15)/15f,(packed&15)/15f,1);
        public static bool TryColor(JToken token,out int packed){
            packed=4095;
            if(!(token is JObject color))return false;
            int[] channels=new int[3];string[] keys={"R","G","B"};
            for(int i=0;i<3;i++){if(color[keys[i]]?.Type!=JTokenType.Integer)return false;long n=(long)color[keys[i]];if(n<0||n>15)return false;channels[i]=(int)n;}
            packed=(channels[0]<<8)|(channels[1]<<4)|channels[2];return true;
        }
        #region Lifecycle and Configuration
        void Awake(){if(!account)account=FindObjectOfType<MokraPlayFab>();if(!rooms)rooms=FindObjectOfType<MokraRooms>();}
        void OnEnable(){if(account)account.onChanged.AddListener(AccountChanged);AccountChanged();}
        void OnDisable(){if(account)account.onChanged.RemoveListener(AccountChanged);generation++;polling=false;ClearObjects();}
        void AccountChanged(){
            bool revoked=account&&(account.State==MokraPlayFab.AccountState.Banned||account.State==MokraPlayFab.AccountState.Failed||account.State==MokraPlayFab.AccountState.Offline||string.IsNullOrEmpty(account.PlayFabId));
            if(revoked&&rooms){if(rooms.Busy)rooms.Cancel();if(rooms.InRoom)rooms.Leave();}
            string id=account&&account.IsReady?account.PlayFabId:null;if(profile==id){if(id==null){Bulletin=account?account.Status:"Sign in to PlayFab";AccessStatus="SignInRequired";Changed?.Invoke();}return;}
            profile=id;OSAvailable=false;OSApplications=new JObject();ColorLoaded=false;ColorStatus="Loading color";colorPending=false;colorSaving=false;colorRevision++;generation++;polling=false;controlPolling=false;ControlVersion=0;ControlState=new JObject();ControlPanel=new JObject();notices.Clear();noticeOrder.Clear();ClearObjects();nextPoll=0;ConfigLoaded=CanPlay=CreditsAvailable=false;permissions=new JObject();Role="player";Rank=0;AccessStatus=id==null?"SignInRequired":"Loading";Bulletin=id==null?(account?account.Status:"Sign in to PlayFab"):"Loading server configuration";
            PackedColor=Mathf.Clamp(PlayerPrefs.GetInt(ColorKey,4095),0,4095);
            if(id!=null){account.ReadPreferences((data,error)=>{var text=(string)data?["Data"]?["MokraOutfit"]?["Value"];if(profile!=id||string.IsNullOrEmpty(text))return;try{var ids=JArray.Parse(text).Values<string>().ToArray();if(ids.Length==5)OutfitLoaded?.Invoke(ids);}catch(Newtonsoft.Json.JsonException){}});}
            Changed?.Invoke();
        }
        string ColorKey=>"Mokra.Color."+MokraData.Current.playFabTitleId+"."+(profile??"Local");
        void Update(){FlushColor();PollControl();if(!rooms||!rooms.InRoom){if(spawned.Count>0)ClearObjects();}if(account&&account.IsReady&&!polling&&Time.unscaledTime>=nextPoll)Refresh();}
        public void Refresh(){
            if(!account||!account.IsReady||polling)return;
            polling=true;int request=++generation;nextPoll=Time.unscaledTime+Mathf.Max(30,MokraData.Current.refreshSeconds);
            var args=new JObject{["GameVersion"]=MokraData.Current.gameVersion,["PhotonVersion"]=MokraData.Current.photonAppVersion};
            account.Cloud("GetMokraConfig",args,(data,error)=>{
                if(request!=generation)return;polling=false;
                if(data==null){ConfigLoaded=CanPlay=false;Role="player";Rank=0;permissions=new JObject();AccessStatus="ConfigurationUnavailable";Bulletin=error??"Configuration unavailable";Changed?.Invoke();return;}
                ControlVersion=(int?)data["ControlVersion"]??0;
                ColorMax=(int?)data["ColorMax"]==9?9:15;StaffHierarchy=(int?)data["StaffHierarchy"]??0;
                ConfigLoaded=true;ApplyServerProfile(data);
                CanPlay=(bool?)data["CanPlay"]==true;AccessStatus=(string)data["AccessStatus"]??"Unknown";
                ColorsEnabled=(bool?)data["EnablePlayerColors"]==true;Announcement=(string)data["Announcement"]??"";
                Bulletin=CanPlay?((string)data["MOTD"]??Announcement):"Access: "+AccessStatus;
                if(!CanPlay&&rooms&&rooms.InRoom)rooms.Leave();Changed?.Invoke();
                Read("GetMokraRole",new JObject(),request,role=>ApplyServerProfile(role));
                Read("CheckVersion",args,request,version=>{CanPlay=(bool?)version["CanPlay"]==true;AccessStatus=(string)version["AccessStatus"]??"Unknown";if(!CanPlay&&rooms&&rooms.InRoom)rooms.Leave();});
                Read("GetMOTD",new JObject(),request,motd=>{if(CanPlay)Bulletin=(string)motd["MOTD"]??Bulletin;});
                Read("GetCredits",new JObject(),request,credits=>{CreditsAvailable=credits["Balance"]?.Type==JTokenType.Integer;Credits=CreditsAvailable?(int)Math.Max(0,Math.Min(int.MaxValue,(long)credits["Balance"])):0;});
                int readColorRevision=colorRevision;Read("GetPlayerColor",new JObject(),request,color=>{if(readColorRevision!=colorRevision)return;if(TryServerColor(color,out var packed)){ColorLoaded=true;PackedColor=packed;PlayerPrefs.SetInt(ColorKey,packed);PlayerPrefs.Save();ColorStatus="Synced with PlayFab";}});
            });
        }
        void Read(string function,JObject args,int request,Action<JObject> apply){account.Cloud(function,args,(data,error)=>{if(request!=generation)return;if(data!=null)apply(data);else Feedback=function+": "+error;Changed?.Invoke();});}
        #endregion
        #region Customization and Wardrobe
        public void SaveColor(int r,int g,int b){
            if(r<0||r>9||g<0||g>9||b<0||b>9||!ColorsEnabled||!ColorLoaded||!Verified)return;
            PackedColor=DigitsToLegacy(r,g,b);colorRevision++;queuedColor=ColorCodes;colorPending=true;colorDue=Time.unscaledTime+.3f;colorRetries=0;ColorStatus="Saving color";Changed?.Invoke();
        }
        public void ResetColor()=>SaveColor(9,9,9);
        bool colorPending,colorSaving;int queuedColor,colorRetries;float colorDue;
        static bool TryServerColor(JObject response,out int packed){
            packed=4095;if(!TryColor(response?["Color"],out int value))return false;
            int max=(int?)response["ColorMax"]==9?9:15;int r=(value>>8)&15,g=(value>>4)&15,b=value&15;
            if(max==9&&(r>9||g>9||b>9))return false;
            packed=max==9?DigitsToLegacy(r,g,b):value;return true;
        }
        void FlushColor(){
            if(!colorPending||colorSaving||!Verified||!ColorsEnabled||!ColorLoaded||Time.unscaledTime<colorDue)return;
            int code=queuedColor,revision=colorRevision;string identity=profile;int r=(code>>8)&15,g=(code>>4)&15,b=code&15;
            if(ColorMax==15){int wire=DigitsToLegacy(r,g,b);r=(wire>>8)&15;g=(wire>>4)&15;b=wire&15;}
            colorSaving=true;colorPending=false;
            account.Cloud("SavePlayerColor",new JObject{["R"]=r,["G"]=g,["B"]=b,["ColorVersion"]=2},(data,error)=>{
                colorSaving=false;if(identity!=profile||revision!=colorRevision)return;
                if(data!=null&&TryServerColor(data,out int saved)){PackedColor=saved;PlayerPrefs.SetInt(ColorKey,saved);PlayerPrefs.Save();ColorStatus="Color saved";colorRetries=0;}
                else{ColorStatus="Color not saved. Retrying connection";if(colorRetries++<3){colorPending=true;colorDue=Time.unscaledTime+2*colorRetries;}else ColorStatus="Color not saved. Change a digit to retry.";Debug.LogWarning("Mokra color save: "+error);}
                Changed?.Invoke();
            });
        }
        public void ReadOutfit(string id,Action<string[]> ready){ready(null);}
        public void SaveOutfit(string[] items,Action<string[]> done){
            if(!account||!account.IsReady||items==null||items.Length!=5){done(null);return;}
            account.SavePreferences(items,(data,error)=>{Feedback=error??"Wardrobe preferences saved";done(error==null?items:null);Changed?.Invoke();});
        }
        #endregion
        #region Safety and Moderation
        public bool IsMuted(string id)=>muted.Contains(id)||blocked.Contains(id);
        public bool IsBlocked(string id)=>blocked.Contains(id);
        public void Social(string action,string target,bool enabled,string reason="",string kind=""){
            if(string.IsNullOrEmpty(target))return;
            if(action!="muted"&&action!="blocked"){Feedback="Reporting is not supported by the deployed CloudScript";Changed?.Invoke();return;}
            var list=action=="muted"?muted:blocked;if(enabled)list.Add(target);else list.Remove(target);
            Feedback="Saved for this session";Changed?.Invoke();
        }
        public void ClearStaffResult(){StaffResult=null;}
        public void Staff(JObject args){
            string action=(string)args["action"];string function=action=="ban"?"BanPlayer":action=="unban"?"UnbanPlayer":action=="credits"?"GrantCredits":null;
            string permission=action=="ban"?"BanPlayers":action=="unban"?"UnbanPlayers":"GrantCredits";
            if(function==null||!Permission(permission)){Feedback="Action unavailable or not authorized";Changed?.Invoke();return;}
            var request=new JObject{["TargetPlayFabId"]=(string)args["target"]??"",["ExpectedName"]=(string)args["name"]??"",["Reason"]=(string)args["reason"]??"Staff request"};
            if(action=="ban"){request["Reason"]=(string)args["reason"]??"";request["DurationInHours"]=(int?)args["hours"]??0;}
            if(action=="credits")request["Amount"]=(int?)args["amount"]??0;
            if(ControlVersion>=6){ControlAction(action,request);return;}
            Send(function,request,data=>StaffResult=data);
        }
        void Send(string function,JObject args,Action<JObject> success){
            if(!account||!account.IsReady||Busy)return;Busy=true;Feedback="Sending request";string id=profile;Changed?.Invoke();
            account.Cloud(function,args,(data,error)=>{Busy=false;if(id!=profile)return;Feedback=data==null?error??"Request failed":"Request complete";if(data!=null)success(data);Changed?.Invoke();});
        }
        #endregion
    }
}
