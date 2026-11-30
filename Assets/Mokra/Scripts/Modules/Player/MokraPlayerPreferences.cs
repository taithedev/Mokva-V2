using System;
using UnityEngine;

namespace Mokra {
    [Serializable]
    public sealed class MokraPlayerPreferences {
        public int version = 1;
        [Range(0, 15)] public int red = 8, green = 8, blue = 8;
        [Range(.25f, 8)] public float microphoneSensitivity = 2;
        [Range(0, 2)] public float facialIntensity = 1, screamIntensity = 1;
        public bool automaticBlinking = true, voiceExpressions = true;
        public string[] cosmetics = new string[MokraLoadout.SlotCount];
        public int PackedColor => (red << 8) | (green << 4) | blue;
        public Color Color => new Color(red / 15f, green / 15f, blue / 15f, 1);
        public MokraPlayerPreferences Copy() => JsonUtility.FromJson<MokraPlayerPreferences>(JsonUtility.ToJson(this));

        public void Validate() {
            version = 1;
            red = Mathf.Clamp(red, 0, 15); green = Mathf.Clamp(green, 0, 15); blue = Mathf.Clamp(blue, 0, 15);
            microphoneSensitivity = Clamp(microphoneSensitivity, .25f, 8, 2);
            facialIntensity = Clamp(facialIntensity, 0, 2, 1);
            screamIntensity = Clamp(screamIntensity, 0, 2, 1);
            if (cosmetics == null || cosmetics.Length != MokraLoadout.SlotCount) cosmetics = new string[MokraLoadout.SlotCount];
            for (int i = 0; i < cosmetics.Length; i++)
                if (cosmetics[i] == null || cosmetics[i].Length > 80) cosmetics[i] = "";
        }
        static float Clamp(float value, float min, float max, float fallback) =>
            float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp(value, min, max);
        public static bool TryParse(string json, out MokraPlayerPreferences value) {
            value = null;
            if (string.IsNullOrWhiteSpace(json) || json.Length > 4096) return false;
            try {
                value = JsonUtility.FromJson<MokraPlayerPreferences>(json);
                if (value == null || value.version != 1) return false;
                value.Validate(); return true;
            } catch (ArgumentException) { return false; }
        }
    }
}
