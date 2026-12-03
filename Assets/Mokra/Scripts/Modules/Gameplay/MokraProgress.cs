using System;
using UnityEngine;

namespace Mokra {
    public class MokraProgress : MonoBehaviour {
        public int xp {get;private set;}
        public int level=>1+xp/250;
        public int dailyScrap {get;private set;}
        public int dailyWins {get;private set;}
        public bool scrapClaimed {get;private set;}
        public bool winsClaimed {get;private set;}
        string day;
        public void ReloadSaved(){xp=PlayerPrefs.GetInt("Mokra.XP",0);LoadDay();}
        void Awake()=>ReloadSaved();
        void LoadDay(){
            day=DateTime.UtcNow.ToString("yyyy-MM-dd");
            if(PlayerPrefs.GetString("Mokra.QuestDay")!=day){
                dailyScrap=0;dailyWins=0;scrapClaimed=false;winsClaimed=false;Save();return;
            }
            dailyScrap=PlayerPrefs.GetInt("Mokra.DailyScrap");
            dailyWins=PlayerPrefs.GetInt("Mokra.DailyWins");
            scrapClaimed=PlayerPrefs.GetInt("Mokra.ScrapClaimed")!=0;
            winsClaimed=PlayerPrefs.GetInt("Mokra.WinsClaimed")!=0;
        }
        void CheckDay(){if(day!=DateTime.UtcNow.ToString("yyyy-MM-dd"))LoadDay();}
        public void RecordScrap(int amount){CheckDay();dailyScrap+=Mathf.Max(0,amount);xp+=Mathf.Max(0,amount/4);Save();}
        public void RecordRound(bool won){CheckDay();xp+=won?60:15;if(won)dailyWins++;Save();}
        public int Claim(){
            CheckDay();int bonus=0;
            if(dailyScrap>=150&&!scrapClaimed){scrapClaimed=true;bonus+=100;}
            if(dailyWins>=3&&!winsClaimed){winsClaimed=true;bonus+=150;}
            Save();return bonus;
        }
        void Save(){
            PlayerPrefs.SetInt("Mokra.XP",xp);
            PlayerPrefs.SetString("Mokra.QuestDay",day);
            PlayerPrefs.SetInt("Mokra.DailyScrap",dailyScrap);
            PlayerPrefs.SetInt("Mokra.DailyWins",dailyWins);
            PlayerPrefs.SetInt("Mokra.ScrapClaimed",scrapClaimed?1:0);
            PlayerPrefs.SetInt("Mokra.WinsClaimed",winsClaimed?1:0);PlayerPrefs.Save();
        }
    }
}