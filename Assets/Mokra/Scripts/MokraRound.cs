using UnityEngine;

namespace Mokra {
    public class MokraRound : MonoBehaviour {
        public enum Mode { Scrap, DontSplash, BecomeMonster }
        public Mode mode;
        public float roundLength = 180;
        public bool autoRestart;
        public float restartDelay=8;
        float restartAt;
        public int roundsWon {get;private set;}
        public int scoreGoal = 100;
        public int score {get;private set;}
        public int credits {get;private set;}
        public float remaining {get;private set;}
        public bool ended {get;private set;}
        public bool won {get;private set;}
        public bool playerMonster {get;private set;}
        public MokraPlayer player;
        public MokraServiceStation[] stations;
        public SurvivalCourse survival;
        public MokraProgress progress;
        public MokraAccess[] access;
        public MokraOre[] ores;
        public MonsterBrain monster;
        public ScrapItem[] scrapPrefabs;
        public Transform[] spawnPoints;
        void Start() {
            credits = PlayerPrefs.GetInt("Mokra.LocalCredits",0);
            roundsWon=PlayerPrefs.GetInt("Mokra.RoundsWon",0);
            Begin(mode);
        }
        public void Begin(Mode next) {
            mode=next;
            if(stations!=null)foreach(var station in stations)if(station)station.ResetStation();
            foreach(var item in FindObjectsOfType<ScrapItem>()) Destroy(item.gameObject);
            score=0; remaining=next==Mode.BecomeMonster?120:roundLength; ended=false; won=false;
            playerMonster=mode==Mode.BecomeMonster;
            if(player) player.ResetPlayer(playerMonster);
            if(monster) {
                monster.ResetBrain(playerMonster);
                monster.gameObject.SetActive(next!=Mode.DontSplash || !survival);
            }
            if(player){
                var inventory=player.GetComponent<MokraInventory>();if(inventory)inventory.Clear();
            }
            if(access!=null)foreach(var a in access)if(a){a.gameObject.SetActive(true);if(a.reader&&a.door)a.door.locked=true;}
            if(ores!=null)foreach(var o in ores)if(o)o.gameObject.SetActive(true);
            if(next==Mode.DontSplash&&survival)survival.Begin();
            if(scrapPrefabs!=null && scrapPrefabs.Length>0 && spawnPoints!=null) {
                foreach(var point in spawnPoints) {
                    if(!point) continue;
                    var prefab=PickScrap();
                    if(prefab) Instantiate(prefab,point.position,point.rotation);
                }
            }
        }
        ScrapItem PickScrap(){
            float total=0;
            foreach(var item in scrapPrefabs)if(item)total+=1f/Mathf.Max(1,item.value);
            float roll=Random.value*total;
            foreach(var item in scrapPrefabs)if(item){roll-=1f/Mathf.Max(1,item.value);if(roll<=0)return item;}
            return null;
        }
        void Update() {
            if(ended){if(autoRestart && Time.time>=restartAt)Begin(mode);return;}
            if(mode==Mode.DontSplash&&survival){remaining=survival.remaining;return;}
            remaining=Mathf.Max(0,remaining-Time.deltaTime);
            if(remaining<=0) End(mode==Mode.DontSplash);
        }
        public void Sell(ScrapItem item) {
            if(ended || playerMonster || !item || item.sold) return;
            int value=item.Sell();score+=value;if(progress)progress.RecordScrap(value);
            if(mode==Mode.Scrap && score>=scoreGoal) End(true);
        }
        public void WinSurvival(){if(!ended&&mode==Mode.DontSplash)End(true);}
        public void Caught() { if(!ended) End(false); }
        public void TagRunner() { if(!ended && playerMonster) End(true); }
        void End(bool success) {
            ended=true; won=success;if(progress)progress.RecordRound(success);restartAt=Time.time+restartDelay;
            if(success) {
                roundsWon++;PlayerPrefs.SetInt("Mokra.RoundsWon",roundsWon);
                credits+=score+(mode==Mode.Scrap?25:50);
                PlayerPrefs.SetInt("Mokra.LocalCredits",credits);
                PlayerPrefs.Save();
            }
        }
        void OnGUI() {
            GUI.Label(new Rect(15,10,500,24),mode+" | Scrap: "+score+" | Credits: "+credits+" | "+Mathf.CeilToInt(remaining)+"s");
            if(ended) GUI.Label(new Rect(15,35,500,30),won?"Round won":"Round over");
            if(mode==Mode.DontSplash&&survival)GUI.Label(new Rect(15,100,350,24),"Stage "+survival.stage+"/"+survival.maxStages);
            if(progress){
                GUI.Label(new Rect(15,130,450,24),"Level "+progress.level+" | XP "+progress.xp+" | Daily scrap "+progress.dailyScrap+"/150 | Wins "+progress.dailyWins+"/3");
                if(GUI.Button(new Rect(15,160,180,28),"Claim daily rewards")){
                    credits+=progress.Claim();PlayerPrefs.SetInt("Mokra.LocalCredits",credits);PlayerPrefs.Save();
                }
            }
            if(GUI.Button(new Rect(15,65,130,30),"Scrap")) Begin(Mode.Scrap);
            if(GUI.Button(new Rect(150,65,130,30),"Don't Splash")) Begin(Mode.DontSplash);
            if(GUI.Button(new Rect(285,65,150,30),"Become Monster")) Begin(Mode.BecomeMonster);
        }
    }
}