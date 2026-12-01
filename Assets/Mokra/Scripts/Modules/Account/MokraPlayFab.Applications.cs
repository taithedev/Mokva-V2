using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using PlayFab;
using PlayFab.ClientModels;
namespace Mokra {
    public sealed partial class MokraPlayFab {
        #region Authenticated Applications
        public void ReadApplication(string kind,string statistic,Action<JObject,string> done){
            if(!IsReady||string.IsNullOrEmpty(ticket)){done(null,"Sign in to load this application.");return;}
            string session=ticket;var context=new PlayFabAuthenticationContext{ClientSessionTicket=session,PlayFabId=PlayFabId};
            void Result(object value){if(this&&session==ticket)done(JObject.FromObject(value),null);}
            void Error(PlayFabError error){if(this&&session==ticket)done(null,"This information could not be loaded. Try Refresh.");}
            if(kind=="Friends")PlayFabClientAPI.GetFriendsList(new GetFriendsListRequest{AuthenticationContext=context},r=>Result(r),Error);
            else if(kind=="Rankings")PlayFabClientAPI.GetLeaderboard(new GetLeaderboardRequest{AuthenticationContext=context,StatisticName=statistic,StartPosition=0,MaxResultsCount=20},r=>Result(r),Error);
            else if(kind=="Statistics")PlayFabClientAPI.GetPlayerStatistics(new GetPlayerStatisticsRequest{AuthenticationContext=context},r=>Result(r),Error);
            else if(kind=="Achievements")PlayFabClientAPI.GetPlayerStatistics(new GetPlayerStatisticsRequest{AuthenticationContext=context},r=>{var data=JObject.FromObject(r);PlayFabClientAPI.GetTitleData(new GetTitleDataRequest{AuthenticationContext=context,Keys=new List<string>{"MokraAchievements"}},definitions=>{data["Definitions"]=(string)(JObject.FromObject(definitions)["Data"]?["MokraAchievements"]);Result(data);},Error);},Error);
            else PlayFabClientAPI.GetTitleData(new GetTitleDataRequest{AuthenticationContext=context,Keys=new List<string>{"MokraChangelog","MokraEvents","MokraAchievements","MokraLeaderboard"}},r=>Result(r),Error);
        }
        #endregion
    }
}
