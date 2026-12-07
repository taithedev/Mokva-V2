using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Mokra {
    [InitializeOnLoad]
    public static class MokraLocomotionSmoke {
        const string KeyName="Mokra.LocomotionSmoke";
        static GorillaLocomotion.Player solver;
        static MokraPlayer player;
        static Rigidbody body;
        static double started;
        static bool sampled,released,xr,steps;
        static Vector3 position;
        static float travel,peakSpeed;
        static int exceptions;
        static readonly StringBuilder errors=new StringBuilder();
        static string simulation;
        static MokraLocomotionSmoke(){
            EditorApplication.playModeStateChanged+=State;
            EditorApplication.update+=Update;
            EditorApplication.delayCall+=()=>{if(File.Exists("Temp/MokraLocomotionSmoke.request")&&!EditorApplication.isPlayingOrWillChangePlaymode){File.Delete("Temp/MokraLocomotionSmoke.request");Begin();}};
        }
        [MenuItem("Mokra/Locomotion/Run Quest Movement Smoke Check")]
        public static void Begin(){
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
            SessionState.SetBool(KeyName,true);EditorApplication.EnterPlaymode();
        }
        static void State(PlayModeStateChange state){
            if(!SessionState.GetBool(KeyName,false))return;
            if(state==PlayModeStateChange.EnteredPlayMode){
                started=EditorApplication.timeSinceStartup;sampled=released=steps=false;exceptions=0;errors.Clear();simulation="NOT RUN";
                solver=UnityEngine.Object.FindObjectOfType<GorillaLocomotion.Player>();player=solver?solver.GetComponent<MokraPlayer>():null;body=solver?solver.GetComponent<Rigidbody>():null;
                xr=false;Application.logMessageReceived+=Log;
            }
            if(state==PlayModeStateChange.ExitingPlayMode){Application.logMessageReceived-=Log;Release();SessionState.SetBool(KeyName,false);}
        }
        static void Log(string condition,string stack,LogType type){if(type==LogType.Exception){exceptions++;errors.AppendLine(condition);}}
        static void Release(){if(Keyboard.current!=null)InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());}
        static void Update(){
            if(!SessionState.GetBool(KeyName,false)||!EditorApplication.isPlaying||EditorApplication.isPaused)return;
            double elapsed=EditorApplication.timeSinceStartup-started;
            if(elapsed<2)return;
            try{
                if(body){
                    if(!sampled){
                        sampled=true;position=body.position;travel=peakSpeed=0;
                        xr=player&&player.VRActive;
                    }
                    if(!xr&&Keyboard.current!=null&&elapsed<3)InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(Key.W));
                    else if(!released){Release();released=true;}
                    travel=Mathf.Max(travel,Vector3.ProjectOnPlane(body.position-position,Vector3.up).magnitude);
                    peakSpeed=Mathf.Max(peakSpeed,Vector3.ProjectOnPlane(body.velocity,Vector3.up).magnitude);
                    if(!steps&&elapsed>=3&&Time.deltaTime>0&&Time.deltaTime<=.12f){steps=true;simulation=MokraGorillaSimulation.RunStepChecks();MokraInteractionsChecks.BeginPlay();}
                }
                if(elapsed<7)return;
                var report=new StringBuilder("Mokra Gorilla migration Play Mode check\n");
                report.AppendLine("XR runtime active: "+xr);
                report.AppendLine("Gorilla initialized and enabled: "+(solver&&solver.isActiveAndEnabled));
                report.AppendLine("Gravity waits for headset tracking: "+(xr?"SKIPPED (XR active)":body&&!body.useGravity?"PASS":"FAIL"));
                report.AppendLine("Injected keyboard planar travel: "+travel.ToString("F3")+"m; peak speed: "+peakSpeed.ToString("F3")+"m/s");
                report.AppendLine("Keyboard leaves the VR player stationary: "+(xr?"SKIPPED (XR active)":body&&travel<.01f&&peakSpeed<.01f?"PASS":"FAIL"));
                report.AppendLine("Managed exceptions after startup: "+exceptions+"\n"+errors);
                report.AppendLine(simulation);MokraInteractionsChecks.FinishPlay();
                report.AppendLine("Physical tracking, haptics, audio loudness, two-client Photon and device performance remain untested.");
                Directory.CreateDirectory("Logs");File.WriteAllText("Logs/MokraLocomotionSmoke.txt",report.ToString());
            }catch(Exception e){File.WriteAllText("Logs/MokraLocomotionSmoke.txt","FAIL "+e);}
            finally{if(elapsed>=7){Release();Application.logMessageReceived-=Log;SessionState.SetBool(KeyName,false);EditorApplication.ExitPlaymode();}}
        }
    }
}

