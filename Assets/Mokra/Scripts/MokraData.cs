using System;
using UnityEngine;
#if PHOTON_UNITY_NETWORKING
using Photon.Pun;
#endif

namespace Mokra {
    public sealed class MokraData : ScriptableObject {
        [Header("PlayFab")]
        public string playFabTitleId;
        public string currencyCode = "MB";
        public string catalogVersion;
        public string motdKey = "MOTD";
        [Min(30)] public float refreshSeconds = 60;
        public bool loginOnStart = true;
        [Header("Economy V2")]
        public string currencyItemId;
        public string inventoryCollection = "default";
        public ItemLink[] cosmeticIds = Array.Empty<ItemLink>();
        [Header("Photon PUN / Voice")]
        public string photonRealtimeId;
        public string photonVoiceId;
        public string photonRegion = "us";
        public string photonAppVersion = "MokraFacility-1";

        [Serializable]
        public class ItemLink {
            public string wardrobeId;
            public string catalogItemId;
        }

        static MokraData current;
        public static MokraData Current {
            get {
                if (!current) current = Resources.Load<MokraData>("MokraData");
                if (!current) throw new InvalidOperationException("Missing Resources/MokraData.asset. Open Mokra > MokraData.");
                return current;
            }
        }

        public string WardrobeId(string catalogId) {
            foreach (var link in cosmeticIds ?? Array.Empty<ItemLink>())
                if (link != null && !string.IsNullOrWhiteSpace(link.wardrobeId) &&
                    string.Equals(link.catalogItemId, catalogId, StringComparison.OrdinalIgnoreCase))
                    return link.wardrobeId;
            return catalogId;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => current = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ConfigurePhoton() {
#if PHOTON_UNITY_NETWORKING
            if (!PhotonNetwork.PhotonServerSettings) return;
            var data = Current;
            var settings = PhotonNetwork.PhotonServerSettings.AppSettings;
            settings.AppIdRealtime = (data.photonRealtimeId ?? "").Trim();
            settings.AppIdVoice = (data.photonVoiceId ?? "").Trim();
            settings.FixedRegion = (data.photonRegion ?? "").Trim();
            settings.AppVersion = data.photonAppVersion;
#endif
        }
    }
}
