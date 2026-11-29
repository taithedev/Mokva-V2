using UnityEngine;
using Key = UnityEngine.InputSystem.Key;
using UnityEngine.XR;

namespace Mokra {
    [DisallowMultipleComponent]
    public sealed class MokraTerminal : MonoBehaviour {
        public MokraPlayFab account;
        public MokraRound round;
        public TextMesh screen;
        public Transform refreshButton,claimButton;
        public float reach=.24f, desktopReach=2.4f;
        bool leftHeld,rightHeld;
        float nextPaint,nextAction,feedbackUntil;
        string feedback="";
        void Awake(){if(screen)screen.richText=false;}
        void Update(){
            if(!round||!round.player)return;
            var player=round.player;
            bool vr=XRSettings.isDeviceActive;
            if(vr){
                bool l=Pressed(XRNode.LeftHand),r=Pressed(XRNode.RightHand);
                if(player.TrackingReady){
                    if(l&&!leftHeld)Activate(player.leftHand,true);
                    if(r&&!rightHeld)Activate(player.rightHand,false);
                }
                leftHeld=l;rightHeld=r;
            }else{
                leftHeld=rightHeld=false;
                if(player.head&&(player.head.position-transform.position).sqrMagnitude<desktopReach*desktopReach){
                    if(MokraInput.Down(Key.R))Use(false);
                    if(MokraInput.Down(Key.J))Use(true);
                }
            }
            if(Time.unscaledTime>=nextPaint){nextPaint=Time.unscaledTime+.25f;Paint();}
        }
        static bool Pressed(XRNode node)=>InputDevices.GetDeviceAtXRNode(node).TryGetFeatureValue(CommonUsages.primaryButton,out bool value)&&value;
        void Activate(Transform hand,bool left){
            if(!hand)return;
            float a=refreshButton?(hand.position-refreshButton.position).sqrMagnitude:float.PositiveInfinity;
            float b=claimButton?(hand.position-claimButton.position).sqrMagnitude:float.PositiveInfinity;
            if(Mathf.Min(a,b)>reach*reach)return;
            if(Use(b<a))MokraHaptics.Pulse(left,.25f,.06f);
        }
        bool Use(bool claim){
            if(Time.unscaledTime<nextAction)return false;
            nextAction=Time.unscaledTime+.6f;
            if(claim){int reward=round.ClaimDaily();feedback=reward>0?"Reward: "+reward+" local":"No daily reward ready";}
            else if(account){account.Refresh();feedback=account.IsRefreshing?"Account refreshing":"Account: "+account.State;}
            else feedback="Account unavailable";
            feedbackUntil=Time.unscaledTime+3;Paint();return true;
        }
        static string Clean(string value,int limit){
            if(string.IsNullOrEmpty(value))return "";
            value=value.Replace('\n',' ').Replace('\r',' ').Replace('\t',' ');
            return value.Length>limit?value.Substring(0,limit-1)+"…":value;
        }
        void Paint(){
            if(!screen)return;
            string mode=round.mode==MokraRound.Mode.DontSplash?"Survival":round.mode.ToString();
            int seconds=Mathf.Max(0,Mathf.CeilToInt(round.remaining));
            string clock=round.mode==MokraRound.Mode.Explore?"Free roam":round.ended?(round.won?"Complete":"Failed"):(seconds/60)+":"+(seconds%60).ToString("00");
            string state=account?account.State.ToString():"Offline";
            string name=account&&account.IsReady?Clean(account.DisplayName,24):"Guest";
            if(string.IsNullOrEmpty(name))name="Guest";
            string balance=account&&account.IsReady&&account.BalanceAvailable?account.Balance.ToString("N0")+" "+account.currencyCode:"--";
            string xp=round.progress?"Level "+round.progress.level:"Level --";
            string line=Time.unscaledTime<feedbackUntil?feedback:account&&account.IsReady?Clean(account.Motd,30):"Refresh account to connect";
            string value="MOKRA / OPERATIONS\n"+mode+"  |  "+clock+"\nScore "+round.score+" / "+round.scoreGoal+"\n"+xp+"  |  Local "+round.credits+"\n---------------------------\n"+name+"  /  "+state+"\nCloud balance: "+balance+"\n"+line+"\nREFRESH (R)      CLAIM (J)";
            if(screen.text!=value)screen.text=value;
        }
    }
}
