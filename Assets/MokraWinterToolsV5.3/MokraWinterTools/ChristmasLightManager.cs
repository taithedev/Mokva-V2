using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[AddComponentMenu("Mokra/Winter/Christmas Light Manager")]
public class ChristmasLightManager : MonoBehaviour
{
    public enum LightPattern { Steady, Off, Blink, Pulse, Chase, Wave, Twinkle, ColorCycle }
    public LightPattern pattern = LightPattern.Steady;
    public bool lightsOn = true;
    [Min(0)] public float speed = 1;
    [Range(0,4)] public float brightness = 1;
    [Range(0,1)] public float minimumGlow = 0.05f;
    [Range(0.05f,0.95f)] public float blinkDuty = 0.5f;
    [Range(1,60)] public int updatesPerSecond = 24;
    public Color[] cycleColors = { Color.red, Color.blue, Color.green };
    [Tooltip("Optional: other collections to control together with this one.")]
    public MeshRenderer[] additionalCollections = Array.Empty<MeshRenderer>();
    [SerializeField, HideInInspector] public int bulbCount;
    const int Phases = 8;
    class Slot
    {
        public MeshRenderer renderer;
        public int index, phase, colorId, emissionId;
        public Color color, emission;
        public MaterialPropertyBlock original;
    }
    readonly List<Slot> slots = new List<Slot>();
    MaterialPropertyBlock work;
    double last, phaseTime, next;
    void OnEnable()
    {
        last = Time.unscaledTimeAsDouble; phaseTime = last; next = 0;
        RefreshCollections();
    }
    void OnDisable() => Restore();
    void Restore()
    {
        foreach (var s in slots) if (s.renderer && s.index < s.renderer.sharedMaterials.Length)
            s.renderer.SetPropertyBlock(s.original, s.index);
        slots.Clear();
    }
    public void RefreshCollections()
    {
        Restore();
        var seen = new HashSet<MeshRenderer>();
        void Add(MeshRenderer r)
        {
            if (!r || !seen.Add(r)) return;
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i]; if (!m || !m.name.StartsWith("MokraBulb_", StringComparison.Ordinal)) continue;
                string[] parts = m.name.Split('_');
                if (parts.Length < 4 || !int.TryParse(parts[2], out int phase)) continue;
                int c = m.HasProperty("_BaseColor") ? Shader.PropertyToID("_BaseColor") : m.HasProperty("_Color") ? Shader.PropertyToID("_Color") : -1;
                int e = m.HasProperty("_EmissionColor") ? Shader.PropertyToID("_EmissionColor") : m.HasProperty("_EmissiveColor") ? Shader.PropertyToID("_EmissiveColor") : -1;
                var old = new MaterialPropertyBlock(); r.GetPropertyBlock(old, i);
                slots.Add(new Slot { renderer = r, index = i, phase = phase, colorId = c, emissionId = e, color = c == -1 ? Color.white : m.GetColor(c), emission = e == -1 ? Color.black : m.GetColor(e), original = old });
            }
        }
        Add(GetComponent<MeshRenderer>());
        if(additionalCollections!=null) foreach (var r in additionalCollections) Add(r);
        if (work == null) work = new MaterialPropertyBlock();
    }
    public void SetPattern(LightPattern value) { pattern = value; next = 0; }
    public void SetLights(bool value) { lightsOn = value; next = 0; }
    public void RestartAnimation() { phaseTime = 0; last = Time.unscaledTimeAsDouble; next = 0; }
    float Noise(int phase, int tick) => Mathf.Repeat(Mathf.Sin(phase * 71.13f + tick * 19.19f) * 4375.87f, 1);
    void Update()
    {
        double now = Time.unscaledTimeAsDouble;
        phaseTime += Math.Max(0, now-last) * Mathf.Max(0, speed); last = now;
        if (now < next) return;
        next = now + 1.0 / Mathf.Clamp(updatesPerSecond,1,60);
        float t = (float)(phaseTime % 100000.0);
        foreach (var s in slots)
        {
            if (!s.renderer) continue;
            float p = s.phase / (float)Phases, power = 1;
            Color color = s.color, emission = s.emission;
            switch (pattern)
            {
                case LightPattern.Off: power = 0; break;
                case LightPattern.Blink: power = Mathf.Repeat(t,1) < blinkDuty ? 1 : minimumGlow; break;
                case LightPattern.Pulse: power = Mathf.Lerp(minimumGlow,1,0.5f+0.5f*Mathf.Cos(t*6.283185f)); break;
                case LightPattern.Chase: power = Mathf.FloorToInt(Mathf.Repeat(t,1)*Phases) == s.phase ? 1 : minimumGlow; break;
                case LightPattern.Wave: power = Mathf.Lerp(minimumGlow,1,0.5f+0.5f*Mathf.Cos((t-p)*6.283185f)); break;
                case LightPattern.Twinkle:
                    float step = t*3; int tick = Mathf.FloorToInt(step);
                    power = Mathf.Lerp(minimumGlow,1,Mathf.Lerp(Noise(s.phase,tick),Noise(s.phase,tick+1),Mathf.SmoothStep(0,1,step-tick))); break;
                case LightPattern.ColorCycle:
                    if (cycleColors != null && cycleColors.Length > 0)
                    {
                        float a = Mathf.Repeat(t+p,cycleColors.Length); int j = Mathf.FloorToInt(a);
                        color = Color.Lerp(cycleColors[j],cycleColors[(j+1)%cycleColors.Length],a-j);
                        emission = color*s.emission.maxColorComponent;
                    }
                    break;
            }
            power = lightsOn ? power*brightness : 0;
            s.renderer.GetPropertyBlock(work,s.index);
            if(s.colorId != -1) { var c = color*Mathf.Lerp(0.14f,1,Mathf.Clamp01(power)); c.a = s.color.a; work.SetColor(s.colorId,c); }
            if(s.emissionId != -1) { var c = emission*power; c.a = 1; work.SetColor(s.emissionId,c); }
            s.renderer.SetPropertyBlock(work,s.index);
        }
    }
}
