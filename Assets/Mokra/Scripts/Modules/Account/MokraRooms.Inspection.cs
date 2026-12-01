using System;
using System.Linq;
namespace Mokra {
    public sealed partial class MokraRooms {
        #region Reported Appearance
        public string AppearanceFor(string id){
#if PHOTON_UNITY_NETWORKING
            var peer=Photon.Pun.PhotonNetwork.PlayerListOthers.FirstOrDefault(p=>p.UserId==id);if(peer==null)return "Player disconnected";
            string color="UNAVAILABLE";if(peer.CustomProperties["mokra-color"] is int packed)color=UnityEngine.Mathf.RoundToInt(((packed>>8)&15)*.6f)+" "+UnityEngine.Mathf.RoundToInt(((packed>>4)&15)*.6f)+" "+UnityEngine.Mathf.RoundToInt((packed&15)*.6f);
            if(peer.CustomProperties["mokra-rgb9"] is int digits&&digits>=0&&digits<=0x999&&((digits>>8)&15)<=9&&((digits>>4)&15)<=9&&(digits&15)<=9)color=((digits>>8)&15)+" "+((digits>>4)&15)+" "+(digits&15);
            var items=peer.CustomProperties["mokra-outfit-1"] as string[]??Array.Empty<string>();return "REPORTED RGB / "+color+"\nCOSMETICS / "+string.Join(", ",items.Where(item=>!string.IsNullOrEmpty(item)));
#else
            return "Unavailable";
#endif
        }
        #endregion
    }
}
