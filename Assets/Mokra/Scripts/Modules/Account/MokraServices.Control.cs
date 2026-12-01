using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace Mokra {
    public sealed partial class MokraServices {
        public int ControlVersion {get;private set;}
        public JObject ControlState {get;private set;}=new JObject();
        public JObject ControlPanel {get;private set;}=new JObject();
        public MokraSpawnRegistry registry;
        readonly Dictionary<string,GameObject> spawned=new Dictionary<string,GameObject>();readonly HashSet<string> notices=new HashSet<string>();
        public event Action<JObject> NoticeReceived;
        bool controlPolling;float nextControl;string objectRoom;readonly Queue<string> noticeOrder=new Queue<string>();
        public void ReportFeedback(string value){Feedback=value;Changed?.Invoke();}
        static bool ActiveFlag(JToken value)=>value?.Type==JTokenType.Boolean?(bool)value:value?.Type==JTokenType.Integer&&(long)value==1;
        readonly HashSet<string> staffCommands=new HashSet<string>();
        void ApplyStaffCommands(){
            if(ControlVersion<7||!rooms||!rooms.InRoom||!rooms.PlayFabNetworkAuthenticated)return;
            foreach(var token in ControlState["commands"] as JArray??new JArray())if(token is JObject command){string id=(string)command["id"];if(string.IsNullOrEmpty(id)||staffCommands.Contains(id)||(string)command["room"]!=rooms.RoomId||(long?)command["expires"]<=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())continue;
                staffCommands.Add(id);if(staffCommands.Count>128)staffCommands.Clear();if((string)command["kind"]=="teleport-point"){
                    try{var pose=JArray.Parse((string)command["pose"]).ToObject<float[]>();if(pose.Length==7&&!Array.Exists(pose,v=>float.IsNaN(v)||float.IsInfinity(v)||Mathf.Abs(v)>10000)){var p=new Vector3(pose[0],pose[1],pose[2]);if(Physics.Raycast(p+Vector3.up,Vector3.down,out var pointFloor,5,1,QueryTriggerInteraction.Ignore)&&!Physics.CheckCapsule(pointFloor.point+Vector3.up*.25f,pointFloor.point+Vector3.up*1.3f,.2f,1,QueryTriggerInteraction.Ignore))rooms.player.Teleport(pointFloor.point+Vector3.up*.1f,Quaternion.Euler(0,new Quaternion(pose[3],pose[4],pose[5],pose[6]).eulerAngles.y,0));}}catch(Newtonsoft.Json.JsonException){}continue;
                }var target=rooms.AvatarFor((string)command["target"]);if(!target||!rooms.player)continue;
                if((string)command["kind"]=="punch"){
                    var body=rooms.player.GetComponent<Rigidbody>();if(body&&(bool?)ControlState["testingAccess"]==true&&ControlState["lease"] is JObject ownLease&&(int?)ownLease["punch"]==1&&(long?)ownLease["expires"]>DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()){
                        Vector3 direction=Vector3.ProjectOnPlane(body.position-target.position,Vector3.up).normalized;if(direction.sqrMagnitude<.01f)direction=Vector3.back;body.AddForce(direction*3+Vector3.up*1.5f,ForceMode.VelocityChange);body.velocity=Vector3.ClampMagnitude(body.velocity,6);foreach(var ragdoll in rooms.player.GetComponentsInChildren<Rigidbody>())if(ragdoll!=body&&!ragdoll.isKinematic){ragdoll.AddForce(direction*2+Vector3.up,ForceMode.VelocityChange);ragdoll.velocity=Vector3.ClampMagnitude(ragdoll.velocity,6);}
                    }continue;
                }
                Vector3 destination=target.position+Vector3.ProjectOnPlane(target.forward,Vector3.up).normalized*1.2f;
                if(Physics.Raycast(destination+Vector3.up,Vector3.down,out var floor,5,1,QueryTriggerInteraction.Ignore)){destination=floor.point+Vector3.up*.1f;if(!Physics.CheckCapsule(destination+Vector3.up*.25f,destination+Vector3.up*1.3f,.2f,1,QueryTriggerInteraction.Ignore))rooms.player.Teleport(destination,Quaternion.Euler(0,target.eulerAngles.y,0));}
            }
        }
        #region Authoritative Control
        void PollControl(){
            if(ControlVersion<6||controlPolling||!Verified||Time.unscaledTime<nextControl)return;
            controlPolling=true;nextControl=Time.unscaledTime+5;int request=generation;
            account.Cloud("GetMokraControlSession",new JObject{["Room"]=rooms&&rooms.InRoom?rooms.RoomId:""},(data,error)=>{
                controlPolling=false;if(request!=generation)return;
                if(data==null){Feedback="Online tools are temporarily unavailable";Debug.LogWarning("Mokra control polling: "+error);Changed?.Invoke();return;}
                ControlState=data["State"] as JObject??new JObject();if(data["Permissions"] is JObject p)permissions=p;
                if(ControlState["policy"] is JObject policy){bool deny=ActiveFlag(policy["maintenance"]);if(deny&&!Permission("BypassMaintenance")||ActiveFlag(policy["beta"])&&!Permission("BetaAccess")){CanPlay=false;AccessStatus=deny?"Maintenance":"BetaOnly";if(rooms&&rooms.InRoom)rooms.Leave();}}
                if(ControlState["restriction"] is JObject restriction&&(long?)restriction["expires"]>DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()&&rooms&&rooms.InRoom)rooms.Leave();
                ApplyObjects();ApplyStaffCommands();foreach(var notice in ControlState["notices"] as JArray??new JArray())if(notice is JObject item&&notices.Add((string)item["id"])){noticeOrder.Enqueue((string)item["id"]);while(noticeOrder.Count>128)notices.Remove(noticeOrder.Dequeue());NoticeReceived?.Invoke(item);}Changed?.Invoke();
            });
        }
        public void RefreshControlPanel(){if(ControlVersion<6||!IsStaff)return;int request=generation;account.Cloud("GetMokraControlPanel",new JObject{["Room"]=rooms&&rooms.InRoom?rooms.RoomId:""},(data,error)=>{if(request!=generation||!Verified)return;if(data!=null)ControlPanel=data["Panel"] as JObject??new JObject();else Feedback="Staff information is temporarily unavailable";Changed?.Invoke();});}
        public void ControlAction(string action,JObject args){
            if(Busy||!Verified){ReportFeedback("Wait for the current request or sign in again.");return;}
            args=args??new JObject();
            if(ControlVersion<6){
                string handler=action=="ban"?"BanPlayer":action=="unban"?"UnbanPlayer":action=="credits"?"GrantCredits":null;
                if(handler==null){ReportFeedback("This action needs the matching online staff service. Your staff rank is already recognized.");return;}
                Send(handler,args,data=>StaffResult=data);return;
            }args["Action"]=action;args["RequestId"]=Guid.NewGuid().ToString("N");args["Room"]=rooms&&rooms.InRoom?rooms.RoomId:"";
            Send("MokraControlAction",args,data=>{nextControl=0;RefreshControlPanel();});
        }
        void ApplyObjects(){
            string room=rooms&&rooms.InRoom?rooms.RoomId:"";if(objectRoom!=room){ClearObjects();objectRoom=room;}if(string.IsNullOrEmpty(room))return;
            if(!registry)registry=Resources.Load<MokraSpawnRegistry>("MokraSpawnRegistry");if(!registry)return;
            var current=new HashSet<string>();int count=0;
            foreach(var token in ControlState["objects"] as JArray??new JArray()){
                if(++count>40||!(token is JObject item))break;string id=(string)item["id"];var entry=registry.Find((string)item["prefab"]);if(string.IsNullOrEmpty(id)||entry==null||!entry.prefab)continue;
                float[] pose;try{pose=JArray.Parse((string)item["pose"]).ToObject<float[]>();}catch(Exception){continue;}
                if(pose==null||pose.Length!=7||Array.Exists(pose,v=>float.IsNaN(v)||float.IsInfinity(v)||Mathf.Abs(v)>10000))continue;
                var rotation=new Quaternion(pose[3],pose[4],pose[5],pose[6]);float length=Quaternion.Dot(rotation,rotation);if(length<.95f||length>1.05f)continue;
                current.Add(id);if(!spawned.TryGetValue(id,out var instance)){instance=Instantiate(entry.prefab);instance.name=entry.label;foreach(var t in instance.GetComponentsInChildren<Transform>(true))t.gameObject.isStatic=false;spawned[id]=instance;}
                instance.transform.SetPositionAndRotation(new Vector3(pose[0],pose[1],pose[2]),rotation.normalized);
                if(item["scale"]!=null)try{var scale=JArray.Parse((string)item["scale"]).ToObject<float[]>();if(scale.Length==3&&!Array.Exists(scale,v=>float.IsNaN(v)||float.IsInfinity(v)||v<.1f||v>3))instance.transform.localScale=Vector3.Scale(entry.prefab.transform.localScale,new Vector3(scale[0],scale[1],scale[2]));}catch(Exception){}
            }
            var remove=new List<string>();foreach(var pair in spawned)if(!current.Contains(pair.Key)){if(pair.Value)Destroy(pair.Value);remove.Add(pair.Key);}foreach(string id in remove)spawned.Remove(id);
        }
        void ClearObjects(){foreach(var go in spawned.Values)if(go)Destroy(go);spawned.Clear();}
        #endregion
    }
}
