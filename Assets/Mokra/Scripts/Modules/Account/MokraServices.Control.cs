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
                ApplyObjects();foreach(var notice in ControlState["notices"] as JArray??new JArray())if(notice is JObject item&&notices.Add((string)item["id"])){noticeOrder.Enqueue((string)item["id"]);while(noticeOrder.Count>128)notices.Remove(noticeOrder.Dequeue());NoticeReceived?.Invoke(item);}Changed?.Invoke();
            });
        }
        public void RefreshControlPanel(){if(ControlVersion<6||!IsStaff)return;account.Cloud("GetMokraControlPanel",new JObject{["Room"]=rooms&&rooms.InRoom?rooms.RoomId:""},(data,error)=>{if(data!=null)ControlPanel=data["Panel"] as JObject??new JObject();else Feedback="Staff information is temporarily unavailable";Changed?.Invoke();});}
        public void ControlAction(string action,JObject args){
            if(ControlVersion<6||Busy||!Verified)return;args=args??new JObject();args["Action"]=action;args["RequestId"]=Guid.NewGuid().ToString("N");args["Room"]=rooms&&rooms.InRoom?rooms.RoomId:"";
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
            }
            var remove=new List<string>();foreach(var pair in spawned)if(!current.Contains(pair.Key)){if(pair.Value)Destroy(pair.Value);remove.Add(pair.Key);}foreach(string id in remove)spawned.Remove(id);
        }
        void ClearObjects(){foreach(var go in spawned.Values)if(go)Destroy(go);spawned.Clear();}
        #endregion
    }
}
