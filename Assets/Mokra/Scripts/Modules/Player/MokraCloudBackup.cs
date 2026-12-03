using System;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace Mokra {
 [DisallowMultipleComponent]
 public sealed class MokraCloudBackup:MonoBehaviour {
  static readonly string[] ints={"Mokra.XP","Mokra.LocalCredits","Mokra.RoundsWon","Mokra.DailyScrap","Mokra.DailyWins","Mokra.ScrapClaimed","Mokra.WinsClaimed","Mokra.Volume","Mokra.Haptics","Mokra.SnapEnabled","Mokra.ContactFeedback","Mokra.TurnHand","Mokra.Detail","Mokra.Sensitivity"};
  MokraPlayFab account; string identity="",observed=""; bool loaded,busy,dirty; float next;
  public string Status{get;private set;}="Saved on this device";
  string Key=>"Mokra.Backup."+MokraData.Current.playFabTitleId+"."+identity;
  void Start(){var rooms=FindObjectOfType<MokraRooms>();account=rooms&&rooms.loadout?rooms.loadout.account:FindObjectOfType<MokraPlayFab>();}
  JObject Snapshot(){var values=new JObject();foreach(var key in ints)values[key]=PlayerPrefs.GetInt(key,key=="Mokra.Volume"?100:key=="Mokra.Haptics"||key=="Mokra.SnapEnabled"||key=="Mokra.ContactFeedback"?1:0);values["Mokra.SnapDegrees"]=PlayerPrefs.GetFloat("Mokra.SnapDegrees",30);return new JObject{["version"]=1,["values"]=values,["day"]=PlayerPrefs.GetString("Mokra.QuestDay","")};}
  void Apply(JObject save){if(save?["values"] is not JObject values)return;foreach(var key in ints)if(values[key]?.Type==JTokenType.Integer)PlayerPrefs.SetInt(key,(int)values[key]);if(values["Mokra.SnapDegrees"]!=null)PlayerPrefs.SetFloat("Mokra.SnapDegrees",(float)values["Mokra.SnapDegrees"]);PlayerPrefs.SetString("Mokra.QuestDay",(string)save["day"]??"");PlayerPrefs.Save();var comfort=GetComponent<MokraComfort>();if(comfort)comfort.ReloadSaved();foreach(var p in FindObjectsOfType<MokraProgress>())p.ReloadSaved();foreach(var round in FindObjectsOfType<MokraRound>())round.ReloadSaved();}
  void Queue(){string current=Snapshot().ToString(Newtonsoft.Json.Formatting.None);if(current==observed)return;observed=current;dirty=true;PlayerPrefs.SetString(Key,current);PlayerPrefs.SetInt(Key+".Pending",1);PlayerPrefs.Save();Status="Saved locally; cloud save pending";}
  void Update(){
   if(!account||!account.IsReady||busy||Time.unscaledTime<next)return;next=Time.unscaledTime+2;
   if(identity!=account.PlayFabId){identity=account.PlayFabId;loaded=false;dirty=PlayerPrefs.GetInt(Key+".Pending",0)!=0;string cache=PlayerPrefs.GetString(Key,"");if(cache.Length>0){try{Apply(JObject.Parse(cache));}catch(Exception){dirty=false;}}observed=Snapshot().ToString(Newtonsoft.Json.Formatting.None);}
   string started=identity;
   if(!loaded){busy=true;account.Cloud("GetMokraDeviceState",new JObject(),(body,error)=>{if(!this||identity!=started)return;busy=false;if(error!=null){Status="Cloud restore unavailable: "+error;next=Time.unscaledTime+30;return;}loaded=true;if(!dirty&&body["save"] is JObject cloud)Apply(cloud);observed=Snapshot().ToString(Newtonsoft.Json.Formatting.None);if(!dirty){PlayerPrefs.SetString(Key,observed);PlayerPrefs.Save();}if(body["save"]==null||body["save"].Type==JTokenType.Null){dirty=true;PlayerPrefs.SetString(Key,observed);PlayerPrefs.SetInt(Key+".Pending",1);PlayerPrefs.Save();}Status=dirty?"Cloud save pending":"Progress and settings synced";});return;}
   Queue();if(!dirty)return;busy=true;string sending=observed;
   account.Cloud("SaveMokraDeviceState",new JObject{["save"]=JObject.Parse(sending)},(body,error)=>{if(!this||identity!=started)return;busy=false;if(error!=null){Status="Saved locally; cloud retry pending";next=Time.unscaledTime+30;return;}if(Snapshot().ToString(Newtonsoft.Json.Formatting.None)==sending){dirty=false;PlayerPrefs.SetInt(Key+".Pending",0);PlayerPrefs.Save();}Status=dirty?"Cloud save pending":"Progress and settings synced";});
  }
  void OnApplicationPause(bool paused){if(paused&&identity.Length>0&&loaded)Queue();}
  void OnApplicationQuit(){if(identity.Length>0&&loaded)Queue();}
  void OnDisable(){busy=false;loaded=false;}
 }
}

