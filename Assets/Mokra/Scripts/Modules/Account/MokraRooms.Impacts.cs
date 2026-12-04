#if PHOTON_UNITY_NETWORKING
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

namespace Mokra {
    public sealed partial class MokraRooms {
        const byte HandImpactEvent = 74;
        readonly float[] nextHandImpactSend = new float[2];
        static readonly RaiseEventOptions HandImpactOptions = new RaiseEventOptions { Receivers = ReceiverGroup.Others };

        public void SendHandImpact(bool left, Vector3 point, MokraHitSurface.MaterialKind material, float strength) {
            if (!PhotonNetwork.InRoom || !player || !player.TrackingReady) return;
            int hand = left ? 0 : 1;
            if (Time.unscaledTime < nextHandImpactSend[hand]) return;
            nextHandImpactSend[hand] = Time.unscaledTime + .12f;
            PhotonNetwork.RaiseEvent(HandImpactEvent,
                new object[] { (byte)hand, (byte)material, (byte)Mathf.RoundToInt(Mathf.Clamp01(strength) * 255), point },
                HandImpactOptions, SendOptions.SendUnreliable);
        }
        // Called by the existing IOnEventCallback route. Actor mapping never references the local rig.
        void ReceiveImpact(EventData data) {
            if (data.Code != HandImpactEvent || !PhotonNetwork.InRoom || data.Sender == PhotonNetwork.LocalPlayer.ActorNumber ||
                !(data.CustomData is object[] packet) || packet.Length != 4 || !(packet[0] is byte hand) || hand > 1 ||
                !(packet[1] is byte kind) || kind > (byte)MokraHitSurface.MaterialKind.Other || !(packet[2] is byte strength) ||
                !(packet[3] is Vector3 point) || !FiniteImpact(point) ||
                !peers.TryGetValue(data.Sender, out var peer) || !peer || !peer.gameObject.activeInHierarchy || !peer.HasFreshPose) return;
            Transform target = hand == 0 ? peer.leftHand : peer.rightHand;
            if (!target || (target.position - point).sqrMagnitude > 1f || !MokraHitFeedback.Local) return;
            var audio = peer.GetComponent<MokraRemoteImpactAudio>();
            if (!audio) audio = peer.gameObject.AddComponent<MokraRemoteImpactAudio>();
            audio.Play(hand, point, (MokraHitSurface.MaterialKind)kind, strength / 255f);
        }
        static bool FiniteImpact(Vector3 point) => !float.IsNaN(point.x) && !float.IsInfinity(point.x) && !float.IsNaN(point.y) && !float.IsInfinity(point.y) && !float.IsNaN(point.z) && !float.IsInfinity(point.z);
    }

    // Lives and dies with one remote actor; no world audio pool or local haptics is touched.
    public sealed class MokraRemoteImpactAudio : MonoBehaviour {
        readonly AudioSource[] sources = new AudioSource[2];
        readonly float[] next = new float[2];
        public void Play(int hand, Vector3 point, MokraHitSurface.MaterialKind material, float strength) {
            if (Time.unscaledTime < next[hand] || !MokraHitFeedback.Local) return;
            next[hand] = Time.unscaledTime + .12f;
            if (!sources[hand]) {
                var go = new GameObject(hand == 0 ? "Remote left hand impact" : "Remote right hand impact");
                go.transform.SetParent(transform, false); sources[hand] = go.AddComponent<AudioSource>();
                MokraHitFeedback.ConfigureSource(sources[hand]);
            }
            MokraHitFeedback.Local.PlayRemote(sources[hand], point, material, strength);
        }
        void OnDisable() { foreach (var source in sources) if (source) source.Stop(); }
    }
}
#endif
