using System.Collections.Generic;
using System.Linq;
using UnityEngine;
#if PHOTON_UNITY_NETWORKING
using Photon.Pun;
using Photon.Realtime;
#endif
namespace Mokra {
    public sealed partial class MokraRooms {
        readonly Dictionary<string,(bool online,string room,float stamp)> friendPresence=new Dictionary<string,(bool,string,float)>();float nextFriendQuery;
        #region Verified Friend Presence
        public void RefreshFriendPresence(string[] ids){
#if PHOTON_UNITY_NETWORKING
            if(!PlayFabNetworkAuthenticated||!PhotonNetwork.IsConnectedAndReady||PhotonNetwork.InRoom||Time.unscaledTime<nextFriendQuery)return;nextFriendQuery=Time.unscaledTime+10;PhotonNetwork.FindFriends(ids.Where(id=>!string.IsNullOrEmpty(id)).Take(20).ToArray());
#endif
        }
        public string FriendPresence(string id,out string room){room="";if(!PlayFabNetworkAuthenticated||!friendPresence.TryGetValue(id,out var info)||Time.unscaledTime-info.stamp>30)return "STATUS UNAVAILABLE";room=info.online?info.room:"";return info.online?string.IsNullOrEmpty(room)?"ONLINE":"IN ROOM":"OFFLINE";}
#if PHOTON_UNITY_NETWORKING
        public override void OnFriendListUpdate(List<FriendInfo> friends){if(!PlayFabNetworkAuthenticated)return;foreach(var friend in friends)friendPresence[friend.UserId]=(friend.IsOnline,friend.Room,Time.unscaledTime);Changed?.Invoke();}
#endif
        #endregion
    }
}
