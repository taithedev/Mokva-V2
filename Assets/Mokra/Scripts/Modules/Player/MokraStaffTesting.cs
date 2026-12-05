using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
namespace Mokra {
    [DefaultExecutionOrder(1200)]
    public sealed class MokraStaffTesting : MonoBehaviour {
        public MokraServices services;public Prism.Locomotion.AYLYN.AYLYN locomotion;public MokraPlayer player;
        public GorillaLocomotion.Player gorilla;
        bool HasSolver=>gorilla||locomotion;
        float SpeedLimit{get=>gorilla?gorilla.maxJumpSpeed:locomotion.maxJumpSpeed;set{if(gorilla)gorilla.maxJumpSpeed=value;else locomotion.maxJumpSpeed=value;}}
        float Jump{get=>gorilla?gorilla.jumpMultiplier:locomotion.jumpMultiplier;set{if(gorilla)gorilla.jumpMultiplier=value;else locomotion.jumpMultiplier=value;}}
        Rigidbody body;bool modified,gravity;float speedLimit,jumpMultiplier;
        #region Verified Testing Lease
        void Awake(){if(!gorilla)gorilla=GetComponent<GorillaLocomotion.Player>();body=HasSolver?GetComponent<Rigidbody>():null;}
        void OnDisable()=>Restore();
        void Restore(){if(!modified||!HasSolver||!body)return;body.useGravity=gravity;SpeedLimit=speedLimit;Jump=jumpMultiplier;modified=false;}
        void FixedUpdate(){
            if(!HasSolver||!body||!player||!player.head){Restore();return;}
            var lease=services?services.ControlState["lease"]:null;
            bool allowed=services&&services.isActiveAndEnabled&&services.CanPlay&&services.Permission("TestingPowers")&&services.rooms&&services.rooms.InRoom&&services.rooms.PlayFabNetworkAuthenticated&&(bool?)services.ControlState["testingAccess"]==true&&lease!=null&&(string)lease["room"]==services.rooms.RoomId&&(long?)lease["expires"]>DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if(!allowed){Restore();return;}
            if(!modified){gravity=body.useGravity;speedLimit=SpeedLimit;jumpMultiplier=Jump;modified=true;}
            float speed=Mathf.Clamp((float?)lease["speed"]??1,1,2);SpeedLimit=speedLimit*speed;Jump=jumpMultiplier*speed;
            bool flight=(int?)lease["flight"]==1;body.useGravity=flight?false:gravity;if(!flight)return;
            Vector2 axis=Vector2.zero;float vertical=0;
            if(!MokraOSMenu.IsOpen&&!MokraInput.EditingText){
                if(UnityEngine.XR.XRSettings.isDeviceActive){var left=InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);left.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxis,out axis);var right=InputDevices.GetDeviceAtXRNode(XRNode.RightHand);if(right.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton,out bool up)&&up)vertical++;if(right.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton,out bool down)&&down)vertical--;}
                else if(Keyboard.current!=null){var keys=Keyboard.current;axis=new Vector2((keys.dKey.isPressed?1:0)-(keys.aKey.isPressed?1:0),(keys.wKey.isPressed?1:0)-(keys.sKey.isPressed?1:0));vertical=(keys.spaceKey.isPressed?1:0)-(keys.leftCtrlKey.isPressed?1:0);}
            }
            Vector3 forward=Vector3.ProjectOnPlane(player.head.forward,Vector3.up).normalized;Vector3 direction=Vector3.ClampMagnitude(forward*axis.y+Vector3.Cross(Vector3.up,forward)*axis.x+Vector3.up*vertical,1);
            body.velocity=Vector3.MoveTowards(body.velocity,direction*(3*speed),Time.fixedDeltaTime*12);
        }
        #endregion
    }
}
