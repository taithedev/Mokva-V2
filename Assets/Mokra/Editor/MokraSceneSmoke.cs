using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Mokra {
    [InitializeOnLoad]
    public static class MokraSceneSmoke {
        static readonly List<string> errors=new List<string>();static double start;static bool requested,joined;
        static MokraSceneSmoke(){EditorApplication.update+=Tick;Application.logMessageReceived+=Log;}
        [MenuItem("Mokra/Player/Test Current Scene")]
        public static void Begin(){SessionState.SetBool("MokraSmoke",true);errors.Clear();EditorApplication.isPlaying=true;}
        static void Log(string message,string trace,LogType kind){if(SessionState.GetBool("MokraSmoke",false)&&(kind==LogType.Error||kind==LogType.Exception))errors.Add(message);}
        static void Tick(){
            if(!SessionState.GetBool("MokraSmoke",false)||!EditorApplication.isPlaying)return;
            if(start==0)start=EditorApplication.timeSinceStartup;
            var rooms=UnityEngine.Object.FindObjectOfType<MokraRooms>();var account=UnityEngine.Object.FindObjectOfType<MokraPlayFab>();
            if(!SessionState.GetBool("MokraSmokeOffline",false)&&!requested&&rooms&&account&&account.IsReady){requested=true;rooms.Create("FIX"+UnityEngine.Random.Range(100000,999999),"Repair check",true,"Explore");}
            if(rooms&&rooms.InRoom)joined=true;
            if(EditorApplication.timeSinceStartup-start<(SessionState.GetBool("MokraSmokeOffline",false)?8:35) && !joined)return;
            var avatars=UnityEngine.Object.FindObjectsOfType<MokraTrackedAvatarBinding>();
            var report=new {errors=errors.Distinct().ToArray(),joined=joined,roomStatus=rooms?rooms.Status:"No room service",accountStatus=account?account.Status:"No account service",cameras=UnityEngine.Object.FindObjectsOfType<Camera>().Count(c=>c.enabled&&c.targetTexture==null),listeners=UnityEngine.Object.FindObjectsOfType<AudioListener>().Count(c=>c.enabled),bindings=avatars.Length,shapes=avatars.SelectMany(a=>a.face.meshes).Where(m=>m&&m.sharedMesh).Sum(m=>m.sharedMesh.blendShapeCount)};
            File.WriteAllText("Logs/MokraSceneSmoke.json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));
            SessionState.SetBool("MokraSmoke",false);if(rooms&&rooms.InRoom)rooms.Leave();EditorApplication.isPlaying=false;
        }
    }
}

