using UnityEngine;
using UnityEngine.XR;

namespace Mokra {
    public sealed class MokraModeConsole : MonoBehaviour {
        public MokraRound round;
        public Transform scrapButton,survivalButton,exploreButton;
        public float reach=.22f;
        bool lastLeft,lastRight;
        void Update(){
            if(!round||!round.player||!XRSettings.isDeviceActive)return;
            bool l=Pressed(XRNode.LeftHand),r=Pressed(XRNode.RightHand);
            if(round.player.TrackingReady){
                if(l&&!lastLeft)Select(round.player.leftHand,true);
                else if(r&&!lastRight)Select(round.player.rightHand,false);
            }
            lastLeft=l;lastRight=r;
        }
        static bool Pressed(XRNode node)=>InputDevices.GetDeviceAtXRNode(node).TryGetFeatureValue(CommonUsages.primaryButton,out bool value)&&value;
        void Select(Transform hand,bool left){
            if(!hand)return;
            MokraRound.Mode choice;
            if(Near(hand,scrapButton))choice=MokraRound.Mode.Scrap;
            else if(Near(hand,survivalButton))choice=MokraRound.Mode.DontSplash;
            else if(Near(hand,exploreButton))choice=MokraRound.Mode.Explore;
            else return;
            MokraHaptics.Pulse(left,.4f,.09f);
            round.Begin(choice);
        }
        bool Near(Transform hand,Transform button)=>button&&(button.position-hand.position).sqrMagnitude<=reach*reach;
    }
}