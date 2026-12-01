using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace Mokra.ModMenus {
    public sealed class MokraModMenu : MonoBehaviour {
        public enum Page {Teleport,OP,Punch}
        public Page page;public Transform rig,head,leftHand,rightHand;public Rigidbody body;public Transform[] destinations=Array.Empty<Transform>();
        public MokraServices services;public MokraPlayer player;public MokraOSMenu menu;public bool authorizedSandbox,fly,platforms;public float flySpeed=4,punchCooldown=25;public UnityEngine.Events.UnityEvent onPunchRequested;
        public bool punchConsent;public string targetId,targetName;float nextPlatform;bool grip;float nextRenew;
        #region Server Authorized Actions
        public bool Authorized=>services&&services.Verified&&services.Permission("TestingPowers")&&services.rooms&&services.rooms.PlayFabNetworkAuthenticated&&services.rooms.InRoom&&(bool?)services.ControlState["testingAccess"]==true;
        public float CooldownRemaining=>services?Mathf.Max(0,(((long?)services.ControlState["punchReadyAt"]??0)-DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())/1000f):0;
        void Awake(){Bind();}
        public void Bind(){if(!services)services=FindObjectOfType<MokraServices>();if(!player)player=FindObjectOfType<MokraPlayer>();if(!menu)menu=FindObjectOfType<MokraOSMenu>();if(player){rig=player.transform;head=player.head;leftHand=player.leftHand;rightHand=player.rightHand;body=player.GetComponent<Rigidbody>();}}
        public void Open(){Bind();if(menu){menu.OpenPage(MokraOS.Screen.Mods);var screen=FindObjectsOfType<MokraWardrobe>().FirstOrDefault(s=>s.portable&&s.gameObject.activeInHierarchy);if(screen)screen.SelectModPage((int)page);}}
        public void Teleport(int index){if(!Authorized||destinations==null||index<0||index>=destinations.Length||!destinations[index])return;var p=destinations[index].position;var q=destinations[index].rotation;services.ControlAction("test.teleport",new JObject{["Pose"]=new JArray(p.x,p.y,p.z,q.x,q.y,q.z,q.w)});}
        public void ReturnToSpawn(){if(!Authorized||!player)return;Vector3 p=player.SpawnPosition;services.ControlAction("test.teleport",new JObject{["Pose"]=new JArray(p.x,p.y,p.z,0,0,0,1)});}
        void OnTriggerEnter(Collider other){if(other.CompareTag("FC"))Open();}
        public void Visit(string id,string name){if(!services||!Authorized)return;services.ControlAction("teleport.request",new JObject{["TargetPlayFabId"]=id,["ExpectedName"]=name,["Mode"]="visit",["Reason"]="Authorized testing visit"});}
        public void ToggleFly(){if(!Authorized)return;fly=!fly;Renew();}
        public void TogglePunchConsent(){if(!Authorized)return;punchConsent=!punchConsent;Renew();}
        public void TogglePlatforms(){if(!Authorized)return;platforms=!platforms;}
        void Renew(){services.ControlAction("test.grant",new JObject{["Flight"]=fly,["Speed"]=Mathf.Clamp(flySpeed/3,1,2),["PunchConsent"]=punchConsent});nextRenew=Time.unscaledTime+20;}
        public void Platform(){if(!Authorized||services.Busy||Time.unscaledTime<nextPlatform)return;nextPlatform=Time.unscaledTime+10;Vector3 p=player.transform.position+Vector3.ProjectOnPlane(head.forward,Vector3.up).normalized*.8f+Vector3.up*.05f;services.ControlAction("platform",new JObject{["Pose"]=new JArray(p.x,p.y,p.z,0,0,0,1),["Quantity"]=1});}
        public void RequestPunch(){if(!Authorized||CooldownRemaining>0||string.IsNullOrEmpty(targetId)||services.Busy)return;services.ControlAction("punch",new JObject{["TargetPlayFabId"]=targetId,["ExpectedName"]=targetName,["Reason"]="Opt-in private room punch test"});}
        void Update(){var mouse=UnityEngine.InputSystem.Mouse.current;if(mouse!=null&&mouse.leftButton.wasPressedThisFrame&&Camera.main&&Physics.Raycast(Camera.main.ScreenPointToRay(mouse.position.ReadValue()),out var hit,3.5f,~(1<<2),QueryTriggerInteraction.Collide)&&hit.collider.GetComponentInParent<MokraModMenu>()==this)Open();if(!Authorized){fly=platforms=punchConsent=false;targetId=targetName="";grip=false;return;}if((fly||punchConsent)&&Time.unscaledTime>=nextRenew&&!services.Busy)Renew();if(MokraInput.EditingText||MokraOSMenu.IsOpen){grip=false;return;}bool pressed=UnityEngine.InputSystem.Keyboard.current?.pKey.isPressed==true;if(UnityEngine.XR.XRSettings.isDeviceActive){var hand=UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.RightHand);hand.TryGetFeatureValue(UnityEngine.XR.CommonUsages.gripButton,out pressed);}if(pressed&&!grip){if(page==Page.Punch)RequestPunch();else if(platforms)Platform();}grip=pressed;}
        void OnDisable(){if((fly||punchConsent)&&Authorized&&!services.Busy){fly=punchConsent=false;Renew();}fly=platforms=false;}
        #endregion
    }
}
