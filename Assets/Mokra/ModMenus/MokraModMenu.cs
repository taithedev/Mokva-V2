using UnityEngine;
using UnityEngine.XR;
namespace Mokra.ModMenus {
public class MokraModMenu : MonoBehaviour {
 public enum Page { Teleport, OP, Punch }
 public Page page;
 public Transform rig, head, leftHand, rightHand;
 public Rigidbody body;
 public Transform[] destinations;
 public bool authorizedSandbox;
 public bool fly, platforms;
 public float flySpeed=4f;
 public float punchCooldown=25f;
 public UnityEngine.Events.UnityEvent onPunchRequested;
 float nextPunch;
 GameObject leftPad,rightPad;
 bool previousGrip, gravitySaved, oldGravity;
 public float CooldownRemaining => Mathf.Max(0,nextPunch-Time.time);
 public void Teleport(int i) {
 if(!authorizedSandbox || rig==null || destinations==null || i<0 || i>=destinations.Length || destinations[i]==null)return;
 if(body){body.velocity=Vector3.zero;body.angularVelocity=Vector3.zero;}
 rig.position=destinations[i].position;
 }
 public void ToggleFly(){if(authorizedSandbox)fly=!fly;}
 public void TogglePlatforms(){if(authorizedSandbox)platforms=!platforms;}
 public void RequestPunch(){if(!authorizedSandbox || Time.time<nextPunch)return;nextPunch=Time.time+Mathf.Max(25,punchCooldown);onPunchRequested?.Invoke();}
 void FixedUpdate(){
 if(!authorizedSandbox){fly=false;platforms=false;}
 if(fly && body && head){
 if(!gravitySaved){oldGravity=body.useGravity;gravitySaved=true;}
 body.useGravity=false;
 var device=InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
 device.TryGetFeatureValue(CommonUsages.primary2DAxis,out Vector2 axis);
 body.velocity=(head.forward*axis.y+head.right*axis.x)*flySpeed;
 }else RestoreGravity();
 var left=InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
 var right=InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
 left.TryGetFeatureValue(CommonUsages.gripButton,out bool lg);
 right.TryGetFeatureValue(CommonUsages.gripButton,out bool rg);
 Pad(ref leftPad,leftHand,platforms&&lg);
 Pad(ref rightPad,rightHand,platforms&&rg);
 if(page==Page.Punch && rg&&!previousGrip)RequestPunch();
 previousGrip=rg;
 }
 void Pad(ref GameObject pad,Transform hand,bool active){
 if(!active||!hand){if(pad)pad.SetActive(false);return;}
 if(!pad){pad=GameObject.CreatePrimitive(PrimitiveType.Cube);pad.name="Mokra Sandbox Platform";pad.transform.localScale=new Vector3(.3f,.06f,.3f);pad.SetActive(false);}
 if(!pad.activeSelf){pad.transform.position=hand.position-Vector3.up*.08f;pad.SetActive(true);}
 }
 void RestoreGravity(){if(gravitySaved&&body)body.useGravity=oldGravity;gravitySaved=false;}
 void OnDisable(){RestoreGravity();if(leftPad)Destroy(leftPad);if(rightPad)Destroy(rightPad);fly=false;platforms=false;}
}
}
