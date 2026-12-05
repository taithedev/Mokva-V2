using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
#if PHOTON_UNITY_NETWORKING
using Photon.Pun;
#endif
namespace Mokra {
 public sealed class MokraWallBoard:MonoBehaviour {
  public MokraServices services; public MokraPlayFab account; public MokraPlayer player; public Camera view;
  const int PageSize=5;
  const float RefreshSeconds=15, RequestTimeout=20;
  MokraPanel ui;
  bool pending;
  string actionId, actionName;
  bool friends,dirty=true,busy,leftHeld,rightHeld,leftTouch,rightTouch;
  int page,total,generation,failures;
  float next,nextRoster,requestStarted,lastUpdated=-1;
  string identity="",status="",rosterSignature="";
  JArray data=new JArray(); MokraLocalFinger[] fingers;

  void Awake(){EnsureUi();ResolveReferences();}
  void OnEnable(){RequestRefresh();}
  void OnDisable(){generation++;busy=false;leftHeld=rightHeld=leftTouch=rightTouch=false;}
  void ResolveReferences(){
   if(!services)services=FindObjectOfType<MokraServices>();
   if(!account&&services)account=services.account;
   if(!player)player=FindObjectOfType<MokraPlayer>();
   if(!view&&player&&player.head)view=player.head.GetComponent<Camera>();
   if(view && TryGetComponent<Canvas>(out var canvas) && canvas.worldCamera!=view){
    canvas.worldCamera=view;
    view.cullingMask |= 1 << MokraPanel.Layer;
   }
  }
  void EnsureUi(){
   if(ui!=null)return;
   var content=transform.Find("Board content") as RectTransform;
   if(!content){
    var children=transform.Cast<Transform>().Where(t=>t.name=="Panel"||t.name=="Label"||t.name=="Portrait").ToArray();
    content=new GameObject("Board content",typeof(RectTransform)).GetComponent<RectTransform>();
    content.SetParent(transform,false);content.anchorMin=Vector2.zero;content.anchorMax=Vector2.one;content.sizeDelta=Vector2.zero;content.gameObject.layer=5;
    foreach(var child in children)child.SetParent(content,false);
   }
   ui=new MokraPanel(content,true);
  }
  public void Refresh(){EnsureUi();Draw();dirty=false;}
  public void RequestRefresh(){generation++;busy=false;next=0;dirty=true;}
  void Update(){
   ResolveReferences();
   string current=account&&account.IsReady?account.PlayFabId:"";
   if(current!=identity){identity=current;data=new JArray();total=page=failures=0;lastUpdated=-1;status="";RequestRefresh();}
   if(pending&&services){services.RefreshOSApplications();}
   if(Time.unscaledTime>=nextRoster){
    if(pending)dirty=true;
    nextRoster=Time.unscaledTime+.5f;var lobby=Lobby();
    string signature=lobby.ToString(Newtonsoft.Json.Formatting.None);
    if(actionId!=null)dirty=true;
    if(signature!=rosterSignature){rosterSignature=signature;if(!friends&&!pending){page=Mathf.Clamp(page,0,Mathf.Max(0,(lobby.Count-1)/PageSize));RequestRefresh();}}
   }
   if(busy&&Time.unscaledTime-requestStarted>RequestTimeout){generation++;busy=false;Failure("Request timed out. Retrying...");}
   if(!pending&&Time.unscaledTime>=next&&!busy)Fetch();
   if(dirty)Refresh();
   if(!view||ui==null)return;
   // Desktop tracking proxies also have valid transforms; XR state determines the input path.
   if(XRSettings.isDeviceActive&&player&&player.TrackingReady){Hand(true,ref leftHeld,ref leftTouch);Hand(false,ref rightHeld,ref rightTouch);}
   else if(!XRSettings.isDeviceActive&&Mouse.current!=null){int hit=ui.Point(view.ScreenPointToRay(Mouse.current.position.ReadValue()),6,1);ui.Hover(hit);if(Mouse.current.leftButton.wasPressedThisFrame)ui.Press(hit);}
  }
  void Hand(bool left,ref bool held,ref bool touching){
   if(fingers==null||fingers.Length==0)fingers=FindObjectsOfType<MokraLocalFinger>();int hit=-1;
   foreach(var f in fingers)if(f&&f.left==left&&f.owner&&f.owner.proxy==player&&MokraLocalFinger.Accept(f.GetComponent<Collider>(),out _)){hit=f.Touch(ui);if(hit>=0)break;}
   bool touch=hit>=0;var hand=left?player.leftHand:player.rightHand;
   bool down=InputDevices.GetDeviceAtXRNode(left?XRNode.LeftHand:XRNode.RightHand).TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton,out bool pressed)&&pressed;
   // No ray or trigger-button activation in VR.
   ui.Hover(hit);if(touch&&!touching){ui.Press(hit);MokraHaptics.Pulse(left,.2f,.04f);}held=down;touching=touch;
  }
  static bool ValidId(string id)=>!string.IsNullOrEmpty(id)&&id.Length<=64&&id.All(c=>c>='A'&&c<='Z'||c>='a'&&c<='z'||c>='0'&&c<='9');
  void Fetch(){
   next=Time.unscaledTime+RefreshSeconds;
   if(!account||!account.IsReady){status="OFFLINE / Sign in at M.O.S to load levels and friends.";dirty=true;return;}
   var lobby=Lobby();
   var ids=lobby.Select(r=>(string)r["Id"]).Where(ValidId).Distinct().Take(10).ToArray();
   if(!friends&&ids.Length==0){status="Waiting for player identities...";dirty=true;return;}
   busy=true;requestStarted=Time.unscaledTime;dirty=true;
   int request=++generation,requestedPage=page;bool requestedFriends=friends;string requestedIdentity=account.PlayFabId;
   account.Cloud("GetMOSBoard",new JObject{["Page"]=friends?"Friends":"Lobby",["Offset"]=page*PageSize,["Players"]=new JArray(ids)},(result,error)=>{
    if(!this||request!=generation||!isActiveAndEnabled||!account||account.PlayFabId!=requestedIdentity||requestedFriends!=friends||requestedPage!=page)return;
    Accept(result,error);
   });
  }
  void Failure(string message){status=message;failures=Mathf.Min(failures+1,4);next=Time.unscaledTime+Mathf.Min(30,3*(1<<failures));dirty=true;}
  void Accept(JObject result,string error){
   busy=false;
   if(error!=null||result?["Success"]?.Type!=JTokenType.Boolean||(bool)result["Success"]!=true||!(result["Players"] is JArray rows)||result["Total"]?.Type!=JTokenType.Integer){Failure("Levels unavailable / REFRESH to retry.");return;}
   data=new JArray(rows.OfType<JObject>().Where(r=>ValidId((string)r["Id"])).Take(PageSize));
   total=Mathf.Clamp((int)result["Total"],0,10000);failures=0;lastUpdated=Time.unscaledTime;status="";
   int maxPage=Mathf.Max(0,(total-1)/PageSize);
   if(friends&&page>maxPage){page=maxPage;data.Clear();next=0;}
   dirty=true;
  }
  JArray Lobby(){var rows=new JArray();
#if PHOTON_UNITY_NETWORKING
   if(PhotonNetwork.InRoom){foreach(var peer in PhotonNetwork.PlayerList.Where(p=>!p.IsInactive).OrderBy(p=>p.ActorNumber)){
    int rgb=peer.CustomProperties["mokra-rgb9"] is int code?code:0x999;
    rows.Add(new JObject{["Id"]=peer.UserId,["Name"]=peer.NickName,["RGB"]=peer.IsLocal&&services?services.ColorCodes:rgb});
   }return rows;}
#endif
   rows.Add(new JObject{["Id"]=account&&account.IsReady?account.PlayFabId:"",["Name"]=account&&account.IsReady?account.DisplayName:"Offline",["RGB"]=services?services.ColorCodes:0x999});return rows;
  }
  void Tab(bool value){actionId=null;if(!pending&&friends==value){dirty=true;return;}pending=false;friends=value;page=total=failures=0;data.Clear();lastUpdated=-1;status="";RequestRefresh();}
  void ChangePage(int delta){int count=pending?(services?.OSApplications["State"]?["requests"] as JArray)?.Count??0:friends?total:Lobby().Count;int target=Mathf.Clamp(page+delta,0,Mathf.Max(0,(count-1)/PageSize));if(target==page)return;page=target;data.Clear();RequestRefresh();}
  static string Name(JToken value){string raw=value?.Type==JTokenType.String?(string)value:"";var clean=new string((raw??"").Where(c=>!char.IsControl(c)).Take(25).ToArray()).Trim();return clean.Length>0?clean:"Player";}
  static string Level(JToken value){if(value?.Type!=JTokenType.Integer)return "--";long level=(long)value;return level>=1&&level<=1000000?level.ToString("N0",System.Globalization.CultureInfo.InvariantCulture):"--";}
  static Color Tint(JToken value){if(value?.Type!=JTokenType.Integer)return Color.white;long code=(long)value;return code>=0&&code<=0x999&&((code>>8)&15)<=9&&((code>>4)&15)<=9&&(code&15)<=9?MokraServices.DecodeDigits((int)code):Color.white;}
  void DrawPlayerActions(){
   string id=actionId, name=actionName;
   ui.Label(new Rect(45,254,1110,70),name,38,bold:true);
   bool blocked=services&&services.IsBlocked(id), muted=services&&services.IsMuted(id);
   ui.Button(new Rect(45,355,530,75),muted?"UNMUTE":"MUTE",()=>{services.Social("muted",id,!muted);dirty=true;},enabled:services&&!blocked);
   ui.Button(new Rect(625,355,530,75),blocked?"UNBLOCK":"BLOCK",()=>{services.Social("blocked",id,!blocked);dirty=true;},enabled:services);
   ui.Button(new Rect(45,460,530,75),"SEND FRIEND REQUEST",()=>services.OSApplicationAction("friend.request",
    new JObject{["TargetPlayFabId"]=id,["ExpectedName"]=name}),enabled:services&&services.OSAvailable&&!services.Busy&&!blocked);
   ui.Button(new Rect(625,460,530,75),"REPORT",()=>{
     var terminal=FindObjectsOfType<MokraWardrobe>().FirstOrDefault(s=>!s.portable&&!s.WardrobeOnly&&s.player==player);
     if(terminal){terminal.OpenPlayerReport(id,name);status="Continue the report at the M.O.S computer.";}
     else status="Place a M.O.S computer to submit reports.";
     dirty=true;
   },enabled:services&&services.Verified&&services.ControlVersion>=6&&!services.Busy);
   ui.Button(new Rect(45,723,310,58),"BACK",()=>{actionId=null;dirty=true;});
   ui.Label(new Rect(45,821,1110,48),services&&services.Busy?"Waiting for server...":status.Length>0?status:services?services.Feedback:"Offline",19,color:MokraPanel.Muted);
  }
  void Draw(){
   ui.Clear();ui.Fill(new Rect(0,0,1200,900),MokraPanel.Ink);
   ui.Fill(new Rect(28,24,3,75),MokraPanel.Muted);
   ui.Label(new Rect(48,28,820,65),"M.O.S / PLAYERS",42,bold:true);
   ui.Button(new Rect(45,123,350,62),"LOBBY",()=>Tab(false),!friends&&!pending);ui.Button(new Rect(425,123,350,62),"FRIENDS",()=>Tab(true),friends&&!pending);ui.Button(new Rect(805,123,350,62),"PENDING",()=>{actionId=null;pending=true;page=0;dirty=true;if(services)services.RefreshOSApplications();},pending);
   if(actionId!=null){DrawPlayerActions();ui.Finish();return;}
   var requests=services?.OSApplications["State"]?["requests"] as JArray??new JArray();
   var all=pending?requests:friends?data:Lobby();int count=pending?requests.Count:friends?total:all.Count;page=Mathf.Clamp(page,0,Mathf.Max(0,(count-1)/PageSize));
   var rows=friends&&!pending?all:new JArray(all.Skip(page*PageSize).Take(PageSize));
   ui.Label(new Rect(45,209,820,34),(friends?"FRIENDS":"IN ROOM")+" / "+count,19,color:MokraPanel.Muted);
   ui.Label(new Rect(135,245,730,34),"USERNAME",21,color:MokraPanel.Muted);
   ui.Label(new Rect(945,245,195,34),"LEVEL",21,TextAnchor.MiddleRight,color:MokraPanel.Muted);
   ui.Fill(new Rect(45,283,1110,1),MokraPanel.Muted*.3f);
   for(int i=0;i<rows.Count&&i<PageSize;i++){
    var row=rows[i];string id=(string)row["Id"];
    if(pending){float py=300+i*78;string invite=(string)row["id"];ui.Label(new Rect(60,py,610,58),Name(row["name"]),25);ui.Button(new Rect(700,py,210,58),"ACCEPT",()=>services.OSApplicationAction("friend.reply",new JObject{["InviteId"]=invite,["Accept"]=true}),enabled:services&&services.OSAvailable&&!services.Busy);ui.Button(new Rect(930,py,210,58),"DECLINE",()=>services.OSApplicationAction("friend.reply",new JObject{["InviteId"]=invite,["Accept"]=false}),enabled:services&&services.OSAvailable&&!services.Busy);continue;}
    var verified=data.FirstOrDefault(r=>(string)r["Id"]==id);
    bool own=account&&account.IsReady&&id==account.PlayFabId;
    float y=300+i*78;
    ui.Fill(new Rect(45,y,1110,68),i%2==0?new Color(.075f,.08f,.09f):new Color(.055f,.06f,.07f));
    if(own)ui.Fill(new Rect(45,y,3,68),MokraPanel.Paper);
    ui.Fill(new Rect(68,y+18,32,32),Tint(row["RGB"]??verified?["RGB"]));
    ui.Label(new Rect(135,y+3,570,34),Name(verified?["Name"]??row["Name"]),28);
    string connection=own?"YOU":"PLAYER";
#if PHOTON_UNITY_NETWORKING
    if(PhotonNetwork.InRoom){var peer=PhotonNetwork.PlayerList.FirstOrDefault(p=>p.UserId==id);if(peer!=null){if(peer.IsMasterClient)connection+=" / HOST";int ping=peer.IsLocal?PhotonNetwork.GetPing():peer.CustomProperties["mokra-ping"] is int value?Mathf.Clamp(value,0,999):0;if(ping>0)connection+=" / "+ping+" MS";}}
#endif
    ui.Label(new Rect(135,y+37,640,26),connection,17,color:MokraPanel.Muted);
    if(!own&&ValidId(id))ui.Button(new Rect(720,y+5,180,58),"ACTIONS",()=>{
     actionId=id;actionName=Name(verified?["Name"]??row["Name"]);dirty=true;
    });
    if(own)ui.Label(new Rect(795,y+5,95,58),"YOU",19,TextAnchor.MiddleRight,color:MokraPanel.Muted);
    ui.Label(new Rect(930,y+5,210,58),Level(verified?["Level"]??row["Level"]),31,TextAnchor.MiddleRight);
   }
   if(pending)ui.Label(new Rect(45,209,820,34),services&&services.OSAvailable?"PENDING FRIEND REQUESTS / "+requests.Count:"PENDING / Online service unavailable",19,color:MokraPanel.Muted);
   if(rows.Count==0)ui.Label(new Rect(65,320,1070,150),pending?"No pending friend requests.":busy?"LOADING PLAYERS...":friends?(lastUpdated<0?"Sign in to load your friends.":"No friends yet. Add a friend at M.O.S."):"No players in this lobby.",27,TextAnchor.MiddleCenter,color:MokraPanel.Muted);
   ui.Button(new Rect(45,723,310,58),"PREVIOUS",()=>ChangePage(-1),enabled:page>0);
   ui.Label(new Rect(390,723,420,58),"PAGE "+(page+1)+" / "+Mathf.Max(1,(count+4)/PageSize),23,TextAnchor.MiddleCenter);
   ui.Button(new Rect(845,723,310,58),"NEXT",()=>ChangePage(1),enabled:(page+1)*PageSize<count);
   ui.Fill(new Rect(45,805,1110,1),MokraPanel.Muted*.3f);
   string feedback=services&&services.Busy?"PENDING / Waiting for server...":busy?"UPDATING...":status.Length>0?status:lastUpdated>=0?"LIVE / Server levels / Auto refresh 15s":"LEVELS / Waiting for account";
   ui.Label(new Rect(45,821,850,48),feedback,19,color:MokraPanel.Muted);
   ui.Button(new Rect(925,821,230,48),busy?"LOADING":"REFRESH",RequestRefresh,enabled:!busy);
   ui.Finish();
  }
 }
}
