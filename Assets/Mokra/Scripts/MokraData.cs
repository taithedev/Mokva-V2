using System;
using UnityEngine;
#if PHOTON_UNITY_NETWORKING
using Photon.Pun;
#endif

namespace Mokra {
    public enum MokraPhotonAuthentication { Unconfigured = 0, PermittedUnverified = 1, PlayFabCustom = 2 }

    public sealed class MokraData : ScriptableObject {
        [Header("PlayFab")]
        public string playFabTitleId;
        public string gameVersion = "2.0.0";
        public string currencyCode = "CR";

        public string catalogVersion = "DLC";
        public bool useCloudScript = true;
        public string motdKey = "MOTD";
        [Min(30)] public float refreshSeconds = 60;
        public bool loginOnStart = true;
        [Header("Photon PUN / Voice")]
        [Tooltip("PermittedUnverified uses the app's existing unauthenticated connection method. PlayFabCustom requires valid PlayFab tokens for Realtime and Voice and never falls back.")]
        public MokraPhotonAuthentication photonAuthentication = MokraPhotonAuthentication.Unconfigured;
        public string photonRealtimeId;
        public string photonVoiceId;
        public string photonRegion = "us";
        public string photonAppVersion = "MokraFacility-2";

        static MokraData current;
        public static MokraData Current {
            get {
                if (!current) current = Resources.Load<MokraData>("MokraData");
                if (!current) throw new InvalidOperationException("Missing Resources/MokraData.asset. Open Mokra > MokraData.");
                return current;
            }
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
