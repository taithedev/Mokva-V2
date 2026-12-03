using UnityEngine;
using Key = UnityEngine.InputSystem.Key;
using System.Collections.Generic;
using UnityEngine.XR;

namespace Mokra {
    public class MokraRound : MonoBehaviour {
        public enum Mode { Scrap, DontSplash, BecomeMonster, Explore }
        public Mode mode;
        public float roundLength = 180;
        public bool autoRestart;
        public float restartDelay=8;
        float restartAt;
        readonly List<ScrapItem> cleanup=new List<ScrapItem>();
        bool beginning;
        public int ClaimDaily(){if(!progress)return 0;int reward=progress.Claim();if(reward>0){credits+=reward;PlayerPrefs.SetInt("Mokra.LocalCredits",credits);PlayerPrefs.Save();}return reward;}
        public void ReloadSaved(){credits=PlayerPrefs.GetInt("Mokra.LocalCredits",0);roundsWon=PlayerPrefs.GetInt("Mokra.RoundsWon",0);}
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
            if(beginning)return;
            beginning=true;
            if(next==Mode.BecomeMonster && !monster)next=Mode.Explore;
            mode=next;
            if(stations!=null)foreach(var station in stations)if(station)station.ResetStation();
            ScrapItem.Snapshot(cleanup);
            foreach(var item in cleanup)if(item&&item.gameObject.scene==gameObject.scene){item.gameObject.SetActive(false);Destroy(item.gameObject);}
            cleanup.Clear();
            score=0; remaining=next==Mode.BecomeMonster?120:roundLength; ended=false; won=false;
            playerMonster=mode==Mode.BecomeMonster;
            if(player){player.ResetPlayer(playerMonster);var recovery=player.GetComponent<MokraRecovery>();if(recovery)recovery.ResetCheckpoint();var lamp=player.GetComponent<MokraFlashlight>();if(lamp)lamp.Refill();}
            if(monster) {
                bool hasModel=monster.GetComponentInChildren<Renderer>(true)!=null;
                monster.gameObject.SetActive(hasModel && (next!=Mode.DontSplash || !survival));
                if(monster.gameObject.activeSelf)monster.ResetBrain(playerMonster);
            }
            if(player){
                var inventory=player.GetComponent<MokraInventory>();if(inventory)inventory.Clear();
            }
            if(access!=null)foreach(var a in access)if(a){a.gameObject.SetActive(true);if(a.reader&&a.door)a.door.locked=true;}
            if(ores!=null)foreach(var o in ores)if(o)o.gameObject.SetActive(true);
            if(next==Mode.DontSplash&&survival)survival.Begin();
            if((next==Mode.Scrap||next==Mode.Explore) && scrapPrefabs!=null && scrapPrefabs.Length>0 && spawnPoints!=null) {
                foreach(var point in spawnPoints) {
                    if(!point) continue;
                    var prefab=PickScrap();
                    if(prefab) Instantiate(prefab,point.position,point.rotation);
                }
            }
            beginning=false;
        }
        ScrapItem PickScrap(){
            float total=0;
            foreach(var item in scrapPrefabs)if(item)total+=1f/Mathf.Max(1,item.value);
            float roll=Random.value*total;
            foreach(var item in scrapPrefabs)if(item){roll-=1f/Mathf.Max(1,item.value);if(roll<=0)return item;}
            return null;
        }
        void Update() {
            if(!XRSettings.isDeviceActive){
                if(MokraInput.Down(Key.Digit1))Begin(Mode.Scrap);
                else if(MokraInput.Down(Key.Digit2))Begin(Mode.DontSplash);
                else if(MokraInput.Down(Key.Digit3))Begin(monster?Mode.BecomeMonster:Mode.Explore);
                else if(MokraInput.Down(Key.Digit4))Begin(Mode.Explore);
                if(MokraInput.Down(Key.H))ClaimDaily();
            }
            if(ended){if(autoRestart && Time.time>=restartAt)Begin(mode);return;}
            if(mode==Mode.Explore)return;
            if(mode==Mode.DontSplash&&survival){remaining=survival.remaining;return;}
            remaining=Mathf.Max(0,remaining-Time.deltaTime);
            if(remaining<=0) End(mode==Mode.DontSplash);
        }
        public void Sell(ScrapItem item) {
            if(beginning || ended || playerMonster || !item || item.sold || (mode!=Mode.Scrap&&mode!=Mode.Explore)) return;
            int value=item.Sell();score+=value;if(progress)progress.RecordScrap(value);
            if(mode==Mode.Scrap && score>=scoreGoal) End(true);
        }
        public void WinSurvival(){if(!ended&&mode==Mode.DontSplash)End(true);}
        public void Caught() { if(!ended) End(false); }
        public void TagRunner() { if(!ended && playerMonster) End(true); }
        void End(bool success) {
            if(ended||beginning)return;
            ended=true; won=success;if(progress)progress.RecordRound(success);restartAt=Time.time+restartDelay;
            if(success) {
                roundsWon++;PlayerPrefs.SetInt("Mokra.RoundsWon",roundsWon);
                credits+=score+(mode==Mode.Scrap?25:50);
                PlayerPrefs.SetInt("Mokra.LocalCredits",credits);
                PlayerPrefs.Save();
            }
        }
    }
}
