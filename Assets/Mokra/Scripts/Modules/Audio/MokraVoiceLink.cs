#if PHOTON_UNITY_NETWORKING && PUN_2_OR_NEWER
using System.Collections.Generic;
using Photon.Realtime;
using Photon.Voice.PUN;
using Photon.Voice.Unity;
using UnityEngine;

namespace Mokra {
    public sealed class MokraVoiceLink : PunVoiceClient {
        readonly Dictionary<Speaker, string> speakers = new();
        Recorder microphone;
        MokraRooms rooms;
        MokraServices services;
        public static bool MicEnabled => PlayerPrefs.GetInt("Mokra.Voice.Mic", 0) != 0;
        public static float VoiceVolume => Mathf.Clamp01(PlayerPrefs.GetFloat("Mokra.Voice.Volume", .85f));

        protected override void Start() {
            rooms = FindObjectOfType<MokraRooms>();
            services = FindObjectOfType<MokraServices>();
            microphone = GetComponent<Recorder>() ?? gameObject.AddComponent<Recorder>();
            microphone.VoiceDetection=true;microphone.UseMicrophoneTypeFallback=true;
            microphone.RecordingEnabled = MicEnabled && Photon.Pun.PhotonNetwork.InRoom;
            microphone.TransmitEnabled = MicEnabled;
            PrimaryRecorder = microphone;
            SpeakerLinked += ApplySpeaker;
            base.Start();
            if (!UsePrimaryRecorder) AddRecorder(microphone);
        }

        public void SetOptIn(bool on) {
            PlayerPrefs.SetInt("Mokra.Voice.Mic", on ? 1 : 0);
            PlayerPrefs.Save();
            if (microphone) {
                microphone.TransmitEnabled = on&&Client.InRoom;
                microphone.RecordingEnabled = on&&Client.InRoom;
            }
        }

        protected override bool ConnectVoice(){if(!Photon.Pun.PhotonNetwork.InRoom||Client.AuthValues==null)return false;Settings.FixedRegion=Photon.Pun.PhotonNetwork.CloudRegion;return ConnectUsingSettings(Settings);}

        protected override bool JoinVoiceRoom(string roomName) {
            if (string.IsNullOrEmpty(roomName)) return false;
            return Client.OpJoinOrCreateRoom(new EnterRoomParams {
                RoomName = roomName,
                RoomOptions = new RoomOptions { IsVisible = false, MaxPlayers = MokraRooms.Capacity, PlayerTtl = 2000, PublishUserId = true }
            });
        }

        protected override Speaker InstantiateSpeakerForRemoteVoice(int playerId, byte voiceId, object userData) {
            string id = Client.CurrentRoom?.GetPlayer(playerId)?.UserId;
            if (string.IsNullOrEmpty(id)) return null;
            var body = rooms ? rooms.AvatarFor(id,false) : null;
            if (!body) return null;
            var source = new GameObject("Room voice");
            source.transform.SetParent(body, false);
            var audio = source.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = .85f;
            audio.minDistance = 1.8f;
            audio.maxDistance = 28f;
            audio.rolloffMode = AudioRolloffMode.Linear;
            var speaker = source.AddComponent<Speaker>();
            speaker.OnRemoteVoiceRemoveAction += view => {
                speakers.Remove(view);
                if (source) Destroy(source);
            };
            speakers.Add(speaker, id);
            ApplySpeaker(speaker);
            return speaker;
        }

        void ApplySpeaker(Speaker speaker) {
            if (!speaker || !speakers.TryGetValue(speaker,out var id)) return;
            var audio = speaker.GetComponent<AudioSource>();
            if (!audio) return;
            audio.mute = services && services.IsMuted(id);
            audio.volume = VoiceVolume;
        }

        bool askedPermission;
        protected override void Update(){
            base.Update();if(!microphone)return;
            bool allowed=MicEnabled&&Client.InRoom&&Application.isFocused;
#if UNITY_ANDROID && !UNITY_EDITOR
            if(allowed&&!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone)){
                if(!askedPermission){askedPermission=true;UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);}allowed=false;
            }
#endif
            if(microphone.RecordingEnabled!=allowed)microphone.RecordingEnabled=allowed;
            if(microphone.TransmitEnabled!=allowed)microphone.TransmitEnabled=allowed;
        }
        void LateUpdate() {
            foreach (var entry in speakers) ApplySpeaker(entry.Key);
        }
    }
}
#endif

