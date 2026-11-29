using System.Collections.Generic;
using UnityEngine;
using Key = UnityEngine.InputSystem.Key;
using UnityEngine.XR;

namespace Mokra {
    public sealed class MokraServiceStation : MonoBehaviour {
        public enum StationType { Recycler, Stash }
        public StationType stationType;
        public MokraRound round;
        public Transform output;
        public Renderer indicator;
        public int capacity=12;
        public float reach=.65f;
        public float desktopReach=2.2f;
        readonly Queue<ScrapItem> storage=new Queue<ScrapItem>();
        MaterialPropertyBlock properties;
        bool leftPressed,rightPressed;
        float feedbackUntil;
        Color lastColor;
        bool hasColor;
        Color feedback;
        static int Emission;
        void Awake() { properties=new MaterialPropertyBlock();Emission=Shader.PropertyToID("_EmissionColor"); }

        public void ResetStation() {
            storage.Clear();feedbackUntil=0;
            UpdateIndicator();
        }
        void Update() {
            if(!round || !round.player)return;
            var player=round.player;
            bool l=Pressed(XRNode.LeftHand),r=Pressed(XRNode.RightHand);
            if(!round.ended && !round.playerMonster) {
                if(XRSettings.isDeviceActive && player.TrackingReady) {
                    if(l&&!leftPressed&&Near(player.leftHand,reach))Use(player,true);
                    if(r&&!rightPressed&&Near(player.rightHand,reach))Use(player,false);
                } else if(!XRSettings.isDeviceActive && MokraInput.Down(Key.G)&&Near(player.head,desktopReach))Use(player,true);
            }
            leftPressed=l;rightPressed=r;
            UpdateIndicator();
        }
        bool Near(Transform hand,float range) => hand && (hand.position-transform.position).sqrMagnitude<=range*range;
        static bool Pressed(XRNode node) {
            return InputDevices.GetDeviceAtXRNode(node).TryGetFeatureValue(CommonUsages.primaryButton,out bool pressed)&&pressed;
        }
        void Use(MokraPlayer player,bool left) {
            var item=player.GetHeld(left);
            bool ok=false;
            if(stationType==StationType.Recycler) {
                if(item && !item.sold){round.Sell(item);ok=item.sold;}
            } else if(item && !item.sold) {
                if(storage.Count<capacity && round.scrapPrefabs!=null) {
                    foreach(var prefab in round.scrapPrefabs) {
                        if(!prefab || prefab.rarity!=item.rarity || prefab.value!=item.value)continue;
                        storage.Enqueue(prefab);item.Sell();ok=true;break;
                    }
                }
            } else if(storage.Count>0 && output) {
                var prefab=storage.Dequeue();
                Instantiate(prefab,output.position,output.rotation);ok=true;
            }
            player.ClearConsumedHands();
            feedback=ok?new Color(.15f,1,.35f):new Color(1,.12f,.05f);
            feedbackUntil=Time.unscaledTime+1;
            MokraHaptics.Pulse(left,ok?.35f:.15f,.08f);
            UpdateIndicator();
        }
        void UpdateIndicator() {
            if(!indicator || properties==null)return;
            Color color=Time.unscaledTime<feedbackUntil?feedback:stationType==StationType.Stash&&storage.Count>=capacity?new Color(1,.4f,.04f):new Color(.05f,.45f,.2f);
            if(hasColor&&color==lastColor)return;
            hasColor=true;lastColor=color;
            indicator.GetPropertyBlock(properties);properties.SetColor(Emission,color*1.5f);indicator.SetPropertyBlock(properties);
        }
    }
}