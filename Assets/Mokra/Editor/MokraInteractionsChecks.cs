using System;
using System.IO;
using System.Text;
using UnityEngine;
namespace Mokra {
    public static class MokraInteractionsChecks {
        static readonly StringBuilder report=new StringBuilder();static MokraAvatarRagdoll rag;static MokraPlayer player;static Transform cameraParent;static Vector3 cameraLocal;static Quaternion cameraRotation;
        static void Check(bool pass,string label){report.AppendLine((pass?"PASS ":"FAIL ")+label);}
        public static void BeginPlay(){
            report.Clear();Check(MokraStarterName.For("test-account")==MokraStarterName.For("test-account"),"Starter name stable for an account");Check(System.Text.RegularExpressions.Regex.IsMatch(MokraStarterName.For("other-account"),"^ape-[0-9]{8}$"),"Starter name format");
            var go=new GameObject("Temporary interaction test peer");go.SetActive(false);var head=new GameObject("head").transform;head.SetParent(go.transform);var left=new GameObject("left").transform;left.SetParent(go.transform);var right=new GameObject("right").transform;right.SetParent(go.transform);
            var remote=go.AddComponent<MokraRemoteRig>();remote.head=head;remote.leftHand=left;remote.rightHand=right;go.SetActive(true);
            var pose=new float[21];pose[1]=100;pose[6]=1;pose[7]=-1;pose[8]=100;pose[13]=1;pose[14]=1;pose[15]=100;pose[20]=1;remote.Receive(pose);
            Check(!remote.TryGrabPoint(head.position,.05f,false,out var a,out var b),"Nonfriend head grab rejected");
            Check(!remote.TryGrabPoint(head.position-Vector3.up*.38f,.05f,false,out a,out b),"Nonfriend torso grab rejected");
            Check(remote.TryGrabPoint(left.position,.05f,false,out a,out b)&&a==left,"Nonfriend hand hold accepted");
            Check(remote.TryGrabPoint(head.position,.05f,true,out a,out b),"Friend head grab volume available");
            Check(remote.TryGrabPoint(head.position-Vector3.up*.38f,.05f,true,out a,out b),"Friend torso grab volume available");

            player=UnityEngine.Object.FindObjectOfType<MokraPlayer>();var binding=player?player.GetComponent<MokraTrackedAvatarBinding>():null;
            rag=binding&&binding.avatar?binding.avatar.GetComponent<MokraAvatarRagdoll>():null;
            if(player){cameraParent=player.head.parent;cameraLocal=player.head.localPosition;cameraRotation=player.head.localRotation;}
            Check(rag&&rag.KnockDown(Vector3.right),"Existing model enters physical ragdoll");
            Check(rag&&rag.IsDown&&!binding.avatar.enabled,"Ragdoll takes ownership from avatar IK");
            remote.avatar=binding.avatar.gameObject;
            Check(remote.HandAnchor(true)==binding.avatar.leftArm.tip,"Ragdoll hand grab follows the physical model");
            Check(remote.TryGrabPoint(binding.avatar.headBone.position,.05f,true,out a,out b)&&a==binding.avatar.headBone,"Ragdoll body grab follows the physical model");
            UnityEngine.Object.Destroy(go);
        }
        public static void FinishPlay(){
            Check(rag&&!rag.IsDown,"Ragdoll automatically recovers");Check(rag&&rag.GetComponent<MokraAvatar>().enabled,"Avatar IK resumes after recovery");
            Check(player&&player.head.parent==cameraParent&&(player.head.localPosition-cameraLocal).sqrMagnitude<.0001f&&Quaternion.Angle(cameraRotation,player.head.localRotation)<.01f,"Ragdoll leaves the camera pose unchanged in the verification fixture");
            var rooms=UnityEngine.Object.FindObjectOfType<MokraRooms>();Check(rooms&&!rooms.CanPlayFight(null),"Missing/unverified peer cannot play-fight");
            report.AppendLine("Not verified: live PlayFab friendship/name persistence, two-client hit delivery, physical VR tracking/haptics, visual quality and Quest performance.");File.WriteAllText("Logs/MokraInteractionsChecks.txt",report.ToString());
        }
    }
}
