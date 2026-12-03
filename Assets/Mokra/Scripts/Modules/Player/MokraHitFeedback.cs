using UnityEngine;

namespace Mokra {
    // Runs after either locomotion implementation has resolved the contact followers.
    [DefaultExecutionOrder(250), DisallowMultipleComponent, RequireComponent(typeof(MokraPlayer))]
    public sealed class MokraHitFeedback : MonoBehaviour {
        public AudioClip hardHit, metalHit, softHit;
        [Range(0, 1)] public float volume = .65f;
        public float minimumSpeed = .25f, cooldown = .13f;
        readonly Collider[] overlaps = new Collider[24];
        readonly Vector3[] previous = new Vector3[2];
        readonly bool[] touching = new bool[2];
        readonly float[] nextHit = new float[2];
        readonly AudioSource[] sources = new AudioSource[2];
        MokraPlayer player;
        MokraComfort comfort;
        bool sampled;
        AudioClip generated;
        public static MokraHitFeedback Local { get; private set; }
        void Awake() {
            player = GetComponent<MokraPlayer>(); comfort = GetComponent<MokraComfort>(); Local = this;
            generated = CreateImpact();
            for (int i = 0; i < 2; i++) {
                var go = new GameObject(i == 0 ? "Left hand audio" : "Right hand audio"); go.transform.SetParent(transform, false);
                var source = go.AddComponent<AudioSource>(); source.playOnAwake = false;
                source.spatialBlend = 1; source.minDistance = .2f; source.maxDistance = 12; source.rolloffMode = AudioRolloffMode.Linear;
                sources[i] = source;
            }
        }
        void LateUpdate() {
            if (!player.TrackingReady || !Application.isFocused) { sampled = false; touching[0] = touching[1] = false; return; }
            Sample(0, player.leftHand, player.LeftContact); Sample(1, player.rightHand, player.RightContact); sampled = true;
        }
        void Sample(int index, Transform raw, Transform contact) {
            if (!raw || !contact) return;
            Vector3 point = contact.position;
            float dt = Time.unscaledDeltaTime;
            float speed = sampled && dt > .0001f && dt < .1f ? Mathf.Min(12, (raw.localPosition - previous[index]).magnitude / dt) : 0;
            previous[index] = raw.localPosition;
            Collider nearest = null; float distance = float.MaxValue;
            // Query only solid surfaces, excluding the player's body, fingers, previews and UI.
            int count = Physics.OverlapSphereNonAlloc(point, player.handRadius + .025f, overlaps, player.handSurfaces, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) {
                var hit = overlaps[i];
                if (!hit || hit.transform.IsChildOf(player.transform) || hit.GetComponentInParent<MokraRemoteRig>()) continue;
                float d = (hit.ClosestPoint(point) - point).sqrMagnitude;
                if (d < distance) { nearest = hit; distance = d; }
            }
            bool now = nearest;
            if (now && !touching[index] && speed >= minimumSpeed && Time.unscaledTime >= nextHit[index]) {
                nextHit[index] = Time.unscaledTime + cooldown;
                Impact(index == 0, point, speed, nearest);
            }
            touching[index] = now;
        }
        public void Impact(bool left, Vector3 point, float speed, Collider surface = null, bool haptic = true) {
            int index = left ? 0 : 1;
            float strength = Mathf.InverseLerp(0, 8, speed);
            var source = sources[index]; if (!source) return;
            var material = surface ? surface.GetComponentInParent<MokraHitSurface>() : null;
            AudioClip clip = material && material.clip ? material.clip : surface && surface.attachedRigidbody && metalHit ? metalHit : hardHit ? hardHit : generated;
            if (material && material.soft && softHit) clip = softHit;
            source.transform.position = point; source.pitch = Mathf.Lerp(.88f, 1.12f, strength);
            source.PlayOneShot(clip, volume * Mathf.Clamp01(PlayerPrefs.GetFloat("Mokra.Audio.Effects",1)) * Mathf.Lerp(.18f, 1, strength));
            if (haptic && (!comfort || comfort.contactFeedback)) MokraHaptics.Pulse(left, Mathf.Lerp(.10f, .8f, strength), Mathf.Lerp(.025f, .085f, strength));
        }
        public void Tap(bool left, Vector3 point) => Impact(left, point, .9f, null, false);
        public static AudioClip CreateImpact() {
            const int rate = 22050, count = 2646;
            var data = new float[count]; uint noise = 1729;
            for (int i = 0; i < count; i++) {
                float t = i / (float)rate; noise = 1664525 * noise + 1013904223;
                float n = ((noise >> 8) / 8388607.5f - 1);
                data[i] = (.55f * Mathf.Sin(2 * Mathf.PI * 185 * t) + .4f * n) * Mathf.Exp(-t * 52) * Mathf.Min(1, i / 12f);
            }
            var clip = AudioClip.Create("Mokra generated contact", count, 1, rate, false); clip.SetData(data, 0); return clip;
        }
        void OnDisable() { sampled = false; touching[0] = touching[1] = false; foreach (var source in sources) if (source) source.Stop(); }
        void OnDestroy() { if (Local == this) Local = null; if (generated) Destroy(generated); }
    }
}
