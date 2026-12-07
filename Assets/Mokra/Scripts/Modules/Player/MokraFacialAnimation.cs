using System;
using UnityEngine;

namespace Mokra {
    public enum MokraExpression {
        Blink_Left, Blink_Right, Eyes_Wide, Eyes_Squint, Eyes_Big, Eyes_Small,
        Mouth_Open, Mouth_Closed, Talking_A, Talking_E, Talking_I, Talking_O, Talking_U,
        Talking_FV, Talking_MBP, Scream, Jaw_Open, Angry, Scared, Cheek_Compression,
        Impact_Left, Impact_Right, Head_Dent, Body_Dent
    }

    public interface IMokraPhonemeSource {
        bool TryGetWeight(MokraExpression expression, out float weight);
    }

    [DefaultExecutionOrder(150), DisallowMultipleComponent]
    public sealed class MokraFacialAnimation : MonoBehaviour {
        [Serializable]
        public sealed class Binding {
            public MokraExpression expression;
            public string blendShape;
            [Range(0, 2)] public float strength = 1;
        }
        public const int ExpressionCount = 24;
        public SkinnedMeshRenderer[] meshes = Array.Empty<SkinnedMeshRenderer>();
        public Binding[] bindings = DefaultBindings();
        public MokraPlayerPreferences preferences = new MokraPlayerPreferences();
        public MonoBehaviour phonemeSource;
        public bool remote;
        [Range(0, .2f)] public float noiseFloor = .015f;
        [Range(.05f, 1)] public float voiceRange = .35f, screamThreshold = .65f;
        [Range(1, 40)] public float attack = 24, release = 12;
        public Vector2 blinkInterval = new Vector2(2.5f, 6);
        [Range(.06f, .4f)] public float blinkDuration = .14f;
        [Range(0, 1)] public float independentBlinkChance = .15f;
        public float Amplitude { get; set; }
        public MokraPlayerPreferences PreviewPreferences { get; set; }
        public float[] Weights => weights;
        readonly float[] weights = new float[ExpressionCount], desired = new float[ExpressionCount];
        int[,] indices;
        float nextBlink, blinkStart = -10, impact, impactSide, damage, angry, scared, receivedAt;
        bool winkLeft, winkRight;
        IMokraPhonemeSource phonemes;

        public static Binding[] DefaultBindings() {
            var result = new Binding[ExpressionCount];
            for (int i = 0; i < result.Length; i++) result[i] = new Binding { expression = (MokraExpression)i, blendShape = ((MokraExpression)i).ToString() };
            return result;
        }
        void Awake() { Rebind(); }
        public void Rebind() {
            indices = new int[meshes.Length, bindings.Length];
            for (int m = 0; m < meshes.Length; m++)
                for (int b = 0; b < bindings.Length; b++)
                    indices[m, b] = meshes[m] && meshes[m].sharedMesh && !string.IsNullOrEmpty(bindings[b].blendShape)
                        ? meshes[m].sharedMesh.GetBlendShapeIndex(bindings[b].blendShape) : -1;
            phonemes = phonemeSource as IMokraPhonemeSource;
            ScheduleBlink();
        }
        void ScheduleBlink() {
            float minimum = Mathf.Max(.2f, blinkInterval.x);
            nextBlink = Time.unscaledTime + UnityEngine.Random.Range(minimum, Mathf.Max(minimum, blinkInterval.y));
        }
        public void Impact(float strength, float side = 0, float dent = 0) {
            impact = Mathf.Clamp01(strength); impactSide = Mathf.Clamp(side, -1, 1); damage = Mathf.Clamp01(dent);
            scared = Mathf.Max(scared, impact * .7f);
        }
        public void SetEmotion(float anger, float fear) { angry = Mathf.Clamp01(anger); scared = Mathf.Clamp01(fear); }
        public void Receive(byte[] packet) {
            if (!remote || packet == null || packet.Length != ExpressionCount) return;
            for (int i = 0; i < desired.Length; i++) desired[i] = packet[i] / 255f;
            receivedAt = Time.unscaledTime;
        }
        void LateUpdate() {
            if (indices == null) Rebind();
            float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
            if (remote) {
                if (Time.unscaledTime - receivedAt > .75f) Array.Clear(desired, 0, desired.Length);
            } else Animate(dt);
            for (int i = 0; i < weights.Length; i++)
                weights[i] = Mathf.Lerp(weights[i], desired[i], 1 - Mathf.Exp(-(desired[i] > weights[i] ? attack : release) * dt));
            for (int m = 0; m < meshes.Length; m++) {
                if (!meshes[m]) continue;
                for (int b = 0; b < bindings.Length; b++)
                    if (indices[m, b] >= 0) meshes[m].SetBlendShapeWeight(indices[m, b], 100 * Mathf.Clamp01(weights[(int)bindings[b].expression] * bindings[b].strength));
            }
        }
        void Animate(float dt) {
            Array.Clear(desired, 0, desired.Length);
            var settings = PreviewPreferences ?? preferences;
            float intensity = settings?.facialIntensity ?? 1;
            float amplitude = float.IsNaN(Amplitude) || float.IsInfinity(Amplitude) ? 0 : Mathf.Max(0, Amplitude - noiseFloor);
            float voice = settings != null && !settings.voiceExpressions ? 0 : Mathf.Clamp01(amplitude * (settings?.microphoneSensitivity ?? 2) / Mathf.Max(.01f, voiceRange));
            float scream = Mathf.InverseLerp(screamThreshold, 1, voice) * (settings?.screamIntensity ?? 1);
            Set(MokraExpression.Mouth_Open, voice);
            Set(MokraExpression.Mouth_Closed, Mathf.Max(0, 1 - voice * 5));
            Set(MokraExpression.Jaw_Open, voice * .65f + scream * .35f);
            Set(MokraExpression.Talking_A, voice * .65f);
            Set(MokraExpression.Talking_O, voice * .25f);
            for (int i = (int)MokraExpression.Talking_A; i <= (int)MokraExpression.Talking_MBP; i++)
                if (phonemes != null && phonemes.TryGetWeight((MokraExpression)i, out float weight)) Set((MokraExpression)i, weight);
            Set(MokraExpression.Scream, scream); Set(MokraExpression.Eyes_Big, scream);
            Set(MokraExpression.Eyes_Wide, scream * .65f + scared * .35f);
            Set(MokraExpression.Angry, angry); Set(MokraExpression.Scared, scared);
            Set(MokraExpression.Eyes_Squint, impact * .6f);
            Set(MokraExpression.Cheek_Compression, impact * .5f);
            Set(MokraExpression.Impact_Left, impact * Mathf.Clamp01(1 - impactSide));
            Set(MokraExpression.Impact_Right, impact * Mathf.Clamp01(1 + impactSide));
            Set(MokraExpression.Head_Dent, damage * impact); Set(MokraExpression.Body_Dent, damage * impact);
            impact = Mathf.MoveTowards(impact, 0, dt * 2); scared = Mathf.MoveTowards(scared, 0, dt * .4f);
            for (int i = 2; i < desired.Length; i++) desired[i] = Mathf.Clamp01(desired[i] * intensity);
            if (settings == null || settings.automaticBlinking) {
                if (Time.unscaledTime >= nextBlink) {
                    blinkStart = Time.unscaledTime;
                    bool independent = UnityEngine.Random.value < independentBlinkChance;
                    winkLeft = !independent || UnityEngine.Random.value < .5f; winkRight = !independent || !winkLeft;
                    ScheduleBlink();
                }
                float phase = (Time.unscaledTime - blinkStart) / Mathf.Max(.06f, blinkDuration);
                float blink = phase >= 0 && phase <= 1 ? Mathf.Sin(phase * Mathf.PI) : 0;
                Set(MokraExpression.Blink_Left, winkLeft ? blink : 0); Set(MokraExpression.Blink_Right, winkRight ? blink : 0);
            }
        }
        void Set(MokraExpression expression, float value) => desired[(int)expression] = float.IsNaN(value) ? 0 : Mathf.Clamp01(value);
        void OnDisable() {
            Array.Clear(weights, 0, weights.Length); Array.Clear(desired, 0, desired.Length);
            if (indices == null) return;
            for (int m = 0; m < meshes.Length; m++) if (meshes[m])
                for (int b = 0; b < bindings.Length; b++) if (indices[m, b] >= 0) meshes[m].SetBlendShapeWeight(indices[m, b], 0);
        }
    }
}

