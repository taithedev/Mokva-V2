using System;
using UnityEngine;

namespace Mokra {
    // Reads resolved followers after locomotion and avatar pose updates. Never drives tracking.
    [DefaultExecutionOrder(250), DisallowMultipleComponent, RequireComponent(typeof(MokraPlayer))]
    public sealed class MokraHitFeedback : MonoBehaviour {
        [Header("Material sound banks")]
        public AudioClip[] concrete = Array.Empty<AudioClip>(), metal = Array.Empty<AudioClip>(), wood = Array.Empty<AudioClip>();
        public AudioClip[] rock = Array.Empty<AudioClip>(), dirt = Array.Empty<AudioClip>(), other = Array.Empty<AudioClip>();
        [Tooltip("Optional legacy fallback clips. Surface components can override individual clips.")]
        public AudioClip hardHit, metalHit, softHit;
        [Header("Contact sounds")]
        [Range(0, 1)] public float volume = .65f;
        [Min(.01f)] public float minimumSpeed = .3f;
        [Min(.1f)] public float fullStrengthSpeed = 7f;
        [Range(.05f, .5f)] public float cooldown = .15f;
        [Range(.02f, .2f)] public float releaseTime = .055f;
        [Range(0, .05f)] public float contactMargin = .012f;
        [Header("Controller feedback")]
        public bool vibration = true;
        [Range(0, 1)] public float minimumVibration = .08f, maximumVibration = .7f;
        [Range(.01f, .2f)] public float minimumDuration = .025f, maximumDuration = .075f;
        [Header("Networking")]
        public bool synchronizeImpacts = true;

        readonly Collider[] overlaps = new Collider[32];
        readonly Vector3[] previous = new Vector3[2];
        readonly bool[] touching = new bool[2];
        readonly float[] nextHit = new float[2], releaseAt = new float[2];
        readonly AudioSource[] sources = new AudioSource[2];
        MokraPlayer player;
        MokraComfort comfort;
        MokraRooms rooms;
        bool sampled, warned;
        public static MokraHitFeedback Local { get; private set; }

        void Awake() {
            player = GetComponent<MokraPlayer>();
            comfort = GetComponent<MokraComfort>();
            rooms = FindObjectOfType<MokraRooms>();
            Local = this;
            for (int i = 0; i < 2; i++) {
                var go = new GameObject(i == 0 ? "Left hand audio" : "Right hand audio");
                go.transform.SetParent(transform, false);
                sources[i] = go.AddComponent<AudioSource>();
                ConfigureSource(sources[i]);
            }
        }
        public static void ConfigureSource(AudioSource source) {
            source.playOnAwake = false; source.loop = false; source.spatialBlend = 1;
            source.dopplerLevel = 0; source.minDistance = .25f; source.maxDistance = 12;
            source.rolloffMode = AudioRolloffMode.Linear;
        }
        void OnEnable() { Local = this; }
        void LateUpdate() {
            if (!player.TrackingReady || !Application.isFocused || Time.unscaledDeltaTime > .12f) {
                ResetContacts(); return;
            }
            Sample(0, player.leftHand, player.LeftContact);
            Sample(1, player.rightHand, player.RightContact);
            sampled = true;
        }
        void Sample(int index, Transform raw, Transform contact) {
            if (!raw || !contact) { touching[index] = false; return; }
            float dt = Time.unscaledDeltaTime;
            Vector3 localDelta = raw.localPosition - previous[index];
            Vector3 velocity = sampled && dt > .0001f ? (raw.parent ? raw.parent.TransformVector(localDelta) : localDelta) / dt : Vector3.zero;
            previous[index] = raw.localPosition;
            // Reacquisition or teleport must not produce an impact/launch-strength vibration.
            if (localDelta.sqrMagnitude > .5f * .5f) velocity = Vector3.zero;
            Vector3 point = contact.position;
            float radius = player.Locomotion ? player.Locomotion.minimumRaycastDistance : player.aylyn && player.aylyn.enabled ? player.aylyn.minRaycastDist : player.handRadius;
            int count = Physics.OverlapSphereNonAlloc(point, Mathf.Max(.01f, radius) + contactMargin, overlaps, player.handSurfaces, QueryTriggerInteraction.Ignore);
            Collider nearest = null; float distance = float.MaxValue;
            for (int i = 0; i < count; i++) {
                Collider hit = overlaps[i];
                if (!hit || hit.transform.IsChildOf(player.transform) || hit.GetComponentInParent<MokraRemoteRig>()) continue;
                float d = (hit.ClosestPoint(point) - point).sqrMagnitude;
                if (d < distance) { nearest = hit; distance = d; }
            }
            if (!nearest) {
                if (touching[index] && Time.unscaledTime >= releaseAt[index]) touching[index] = false;
                return;
            }
            releaseAt[index] = Time.unscaledTime + releaseTime;
            if (!touching[index] && sampled && Time.unscaledTime >= nextHit[index]) {
                Vector3 normal = point - nearest.ClosestPoint(point);
                // Disregard tangential sliding when a reliable contact normal is available.
                float speed = normal.sqrMagnitude > .000001f ? Mathf.Max(0, -Vector3.Dot(velocity, normal.normalized)) : velocity.magnitude;
                if (speed >= minimumSpeed) Impact(index == 0, point, speed, nearest);
            }
            touching[index] = true;
        }
        public void Impact(bool left, Vector3 point, float speed, Collider surface = null, bool haptic = true) {
            int index = left ? 0 : 1;
            if (!isActiveAndEnabled || Time.unscaledTime < nextHit[index] || !Finite(speed) || !Finite(point.x) || !Finite(point.y) || !Finite(point.z)) return;
            nextHit[index] = Time.unscaledTime + cooldown;
            float strength = Mathf.InverseLerp(minimumSpeed, Mathf.Max(minimumSpeed + .1f, fullStrengthSpeed), speed);
            var material = surface ? surface.GetComponentInParent<MokraHitSurface>() : null;
            var kind = material ? material.material : MokraHitSurface.MaterialKind.Concrete;
            AudioClip clip = material && material.clip ? material.clip : material && material.soft && softHit ? softHit : SelectClip(kind);
            Play(sources[index], point, strength, clip);
            if (haptic && vibration && (!comfort || comfort.contactFeedback))
                MokraHaptics.Pulse(left, Mathf.Lerp(minimumVibration, maximumVibration, strength), Mathf.Lerp(minimumDuration, maximumDuration, strength));
#if PHOTON_UNITY_NETWORKING
            if (haptic && synchronizeImpacts && rooms) rooms.SendHandImpact(left, point, kind, strength);
#endif
        }
        public void Tap(bool left, Vector3 point) => Impact(left, point, .9f, null, false);
        public void PlayRemote(AudioSource source, Vector3 point, MokraHitSurface.MaterialKind material, float strength) {
            if (synchronizeImpacts && isActiveAndEnabled) Play(source, point, Mathf.Clamp01(strength), SelectClip(material));
        }
        AudioClip SelectClip(MokraHitSurface.MaterialKind kind) {
            AudioClip[] bank;
            switch (kind) {
                case MokraHitSurface.MaterialKind.Metal: bank = metal; break;
                case MokraHitSurface.MaterialKind.Wood: bank = wood; break;
                case MokraHitSurface.MaterialKind.Rock: bank = rock; break;
                case MokraHitSurface.MaterialKind.Dirt: bank = dirt; break;
                case MokraHitSurface.MaterialKind.Other: bank = other; break;
                default: bank = concrete; break;
            }
            if (bank != null && bank.Length > 0) {
                int start = UnityEngine.Random.Range(0, bank.Length);
                for (int i = 0; i < bank.Length; i++) if (bank[(start + i) % bank.Length]) return bank[(start + i) % bank.Length];
            }
            if (kind == MokraHitSurface.MaterialKind.Metal && metalHit) return metalHit;
            if (kind == MokraHitSurface.MaterialKind.Dirt && softHit) return softHit;
            if (hardHit) return hardHit;
            // Use the supplied real concrete recording if a specialized material has no bank.
            if (concrete != null) for (int i = 0; i < concrete.Length; i++) if (concrete[i]) return concrete[i];
            if (!warned) { warned = true; Debug.LogWarning("Mokra hand sounds need an AudioClip or a material sound bank in MokraHitFeedback. Haptics remain available.", this); }
            return null;
        }
        void Play(AudioSource source, Vector3 point, float strength, AudioClip clip) {
            if (!source || !clip) return;
            source.transform.position = point;
            source.pitch = Mathf.Lerp(.93f, 1.07f, strength);
            source.PlayOneShot(clip, volume * Mathf.Clamp01(PlayerPrefs.GetFloat("Mokra.Audio.Effects", 1)) * Mathf.Lerp(.16f, 1, strength));
        }
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        void ResetContacts() { sampled = false; touching[0] = touching[1] = false; }
        void OnValidate() { minimumSpeed = Mathf.Max(.01f, minimumSpeed); fullStrengthSpeed = Mathf.Max(minimumSpeed + .1f, fullStrengthSpeed); maximumVibration = Mathf.Max(minimumVibration, maximumVibration); maximumDuration = Mathf.Max(minimumDuration, maximumDuration); }
        void OnDisable() { ResetContacts(); foreach (var source in sources) if (source) source.Stop(); if (Local == this) Local = null; }

        // Compatibility API for older UI callers. Locomotion uses imported sound banks.
        public static AudioClip CreateImpact() {
            const int rate = 22050, count = 2646;
            var data = new float[count]; uint noise = 1729;
            for (int i = 0; i < count; i++) {
                float t = i / (float)rate; noise = 1664525 * noise + 1013904223;
                float n = ((noise >> 8) / 8388607.5f - 1);
                data[i] = (.55f * Mathf.Sin(2 * Mathf.PI * 185 * t) + .4f * n) * Mathf.Exp(-t * 52) * Mathf.Min(1, i / 12f);
            }
            var clip = AudioClip.Create("Mokra legacy UI contact", count, 1, rate, false); clip.SetData(data, 0); return clip;
        }
    }
}
