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
        public bool IsStaff=>Verified&&ConfigLoaded&&(Permission("ModeratorMenu")||Permission("AdminMenu")||Permission("OwnerMenu")||Permission("DeveloperMenu")||Permission("TestingMenu"));
        public string Bulletin {get;private set;}="Loading server configuration";
        public string Announcement {get;private set;}="";
        public string AccessStatus {get;private set;}="Loading";
        public bool Busy {get;private set;}
        public string Feedback {get;private set;}="";
        public JObject StaffResult {get;private set;}
        public int Credits {get;private set;}
        public bool CreditsAvailable {get;private set;}
        public int PackedColor {get;private set;}=4095;
        public bool ColorsEnabled {get;private set;}
        public string ColorStatus {get;private set;}="Saved on this device";
        public string ModerationLimitations=>"Kicking requires an authoritative Photon service. The deployed Legacy script has no kick handler. Photon identities in permitted mode are unverified.";
        readonly HashSet<string> muted=new(StringComparer.Ordinal),blocked=new(StringComparer.Ordinal);
        JObject permissions=new JObject();string profile;bool polling;int generation;int colorRevision;float nextPoll;
        public bool Permission(string name)=>(bool?)permissions[name]==true;
        public Color PlayerColor=>DecodeColor(PackedColor);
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
            profile=id;generation++;polling=false;controlPolling=false;ControlVersion=0;ControlState=new JObject();ControlPanel=new JObject();notices.Clear();noticeOrder.Clear();ClearObjects();nextPoll=0;ConfigLoaded=CanPlay=CreditsAvailable=false;permissions=new JObject();Role="player";AccessStatus=id==null?"SignInRequired":"Loading";Bulletin=id==null?(account?account.Status:"Sign in to PlayFab"):"Loading server configuration";
            PackedColor=Mathf.Clamp(PlayerPrefs.GetInt(ColorKey,4095),0,4095);
            if(id!=null){account.ReadPreferences((data,error)=>{var text=(string)data?["Data"]?["MokraOutfit"]?["Value"];if(profile!=id||string.IsNullOrEmpty(text))return;try{var ids=JArray.Parse(text).Values<string>().ToArray();if(ids.Length==5)OutfitLoaded?.Invoke(ids);}catch(Newtonsoft.Json.JsonException){}});}
            Changed?.Invoke();
        }
        string ColorKey=>"Mokra.Color."+MokraData.Current.playFabTitleId+"."+(profile??"Local");
        void Update(){PollControl();if(!rooms||!rooms.InRoom){if(spawned.Count>0)ClearObjects();}if(account&&account.IsReady&&!polling&&Time.unscaledTime>=nextPoll)Refresh();}
        public void Refresh(){
            if(!account||!account.IsReady||polling)return;
            polling=true;int request=++generation;nextPoll=Time.unscaledTime+Mathf.Max(30,MokraData.Current.refreshSeconds);
            var args=new JObject{["GameVersion"]=MokraData.Current.gameVersion,["PhotonVersion"]=MokraData.Current.photonAppVersion};
            account.Cloud("GetMokraConfig",args,(data,error)=>{
                if(request!=generation)return;polling=false;
                if(data==null){ConfigLoaded=CanPlay=false;Role="player";permissions=new JObject();AccessStatus="ConfigurationUnavailable";Bulletin=error??"Configuration unavailable";Changed?.Invoke();return;}
                ControlVersion=(int?)data["ControlVersion"]??0;
                ConfigLoaded=true;Role=((string)data["Role"]??"Player").ToLowerInvariant();permissions=data["Permissions"] as JObject??new JObject();
                CanPlay=(bool?)data["CanPlay"]==true;AccessStatus=(string)data["AccessStatus"]??"Unknown";
                ColorsEnabled=(bool?)data["EnablePlayerColors"]==true;Announcement=(string)data["Announcement"]??"";
                Bulletin=CanPlay?((string)data["MOTD"]??Announcement):"Access: "+AccessStatus;
                if(!CanPlay&&rooms&&rooms.InRoom)rooms.Leave();Changed?.Invoke();
                Read("GetMokraRole",new JObject(),request,role=>{Role=((string)role["Role"]??"Player").ToLowerInvariant();permissions=role["Permissions"] as JObject??new JObject();});
                Read("CheckVersion",args,request,version=>{CanPlay=(bool?)version["CanPlay"]==true;AccessStatus=(string)version["AccessStatus"]??"Unknown";if(!CanPlay&&rooms&&rooms.InRoom)rooms.Leave();});
                Read("GetMOTD",new JObject(),request,motd=>{if(CanPlay)Bulletin=(string)motd["MOTD"]??Bulletin;});
                Read("GetCredits",new JObject(),request,credits=>{CreditsAvailable=credits["Balance"]?.Type==JTokenType.Integer;Credits=CreditsAvailable?(int)Math.Max(0,Math.Min(int.MaxValue,(long)credits["Balance"])):0;});
                int readColorRevision=colorRevision;Read("GetPlayerColor",new JObject(),request,color=>{if(readColorRevision!=colorRevision)return;if(TryColor(color["Color"],out var packed)){PackedColor=packed;PlayerPrefs.SetInt(ColorKey,packed);PlayerPrefs.Save();ColorStatus="Synced with PlayFab";}});
            });
        }
        void Read(string function,JObject args,int request,Action<JObject> apply){account.Cloud(function,args,(data,error)=>{if(request!=generation)return;if(data!=null)apply(data);else Feedback=function+": "+error;Changed?.Invoke();});}
        #endregion
        #region Customization and Wardrobe
        public void SaveColor(int r,int g,int b){if(r<0||r>15||g<0||g>15||b<0||b>15)return;ColorMutation("SavePlayerColor",new JObject{["R"]=r,["G"]=g,["B"]=b});}
        public void ResetColor()=>ColorMutation("ResetPlayerColor",new JObject());
        void ColorMutation(string function,JObject args){
            if(!ColorsEnabled){Feedback="Player colors are disabled by the server";Changed?.Invoke();return;}
            colorRevision++;Send(function,args,data=>{if(TryColor(data["Color"],out int value)){PackedColor=value;PlayerPrefs.SetInt(ColorKey,value);PlayerPrefs.Save();ColorStatus="Synced with PlayFab";}});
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
