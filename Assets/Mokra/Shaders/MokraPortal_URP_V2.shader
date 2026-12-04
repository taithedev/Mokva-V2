Shader "Mokra/Portal/Rift (URP)"
{
    Properties
    {
        [HDR] _VoidColor ("Abyss Color", Color) = (0.012,0.003,0.014,1)
        [HDR] _BodyColor ("Rift Color", Color) = (0.23,0.018,0.055,1)
        [HDR] _RimColor ("Rim / Vein Color", Color) = (1,0.13,0.035,1)
        _Speed ("Flow Speed", Range(0,3)) = 0.8
        _Twist ("Vortex Twist", Range(0,12)) = 5.5
        _RimWidth ("Rim Width", Range(0.005,0.12)) = 0.035
        _RimIntensity ("Rim Emission", Range(0,5)) = 2.0
        _EdgeChaos ("Edge Distortion", Range(0,0.18)) = 0.11
        _HaloStrength ("Outer Halo", Range(0,2)) = 0.75
        _VeinStrength ("Energy Veins", Range(0,3)) = 1.1
        _EmberStrength ("Embers", Range(0,3)) = 0.65
        _Opacity ("Opacity", Range(0,1)) = 1
        _Activation ("Activation", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "RIFT"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
float4 _VoidColor, _BodyColor, _RimColor;
float _Speed, _Twist, _RimWidth, _RimIntensity, _EdgeChaos;
float _HaloStrength, _VeinStrength, _EmberStrength, _Opacity, _Activation;
CBUFFER_END
            #ifndef MOKRA_RIFT_CORE
#define MOKRA_RIFT_CORE
float RiftHash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}
float RiftNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(RiftHash(i), RiftHash(i + float2(1,0)), f.x),
                lerp(RiftHash(i + float2(0,1)), RiftHash(i + float2(1.0, 1.0)), f.x), f.y);
}
float2 RiftRotate(float2 p, float angle)
{
    float s, c; sincos(angle, s, c);
    return float2(c*p.x-s*p.y,s*p.x+c*p.y);
}
float4 RiftSurface(float2 uv, float seconds)
{
    float2 p = uv * 2.0 - 1.0;
    float r = length(p);
    float t = seconds * _Speed;
    float2 direction = p / max(r, 0.001);
    float rimNoise = RiftNoise(direction * 5.0 + float2(t*0.17,-t*0.11));
    float boundary = 0.88 + (rimNoise-0.5)*_EdgeChaos;
    float d = r - boundary;
    float aa = max(fwidth(r), 0.004);
    float interior = 1.0 - smoothstep(-aa, aa, d);
    float halo = (1.0-smoothstep(0.0, 0.105, abs(d))) * _HaloStrength;
    float rim = 1.0-smoothstep(_RimWidth*0.22, _RimWidth+aa, abs(d));
    float2 q = RiftRotate(p, -r*_Twist + t*0.38);
    float n = RiftNoise(q*5.0 + float2(t*0.15, -t*0.19));
    float m = RiftNoise(q*11.0 + float2(n, n)*2.8 + float2(-t*0.17,t*0.12));
    float2 v = RiftRotate(direction, -r*_Twist + t*0.38 + n*0.9);
    float stream = 0.5+0.5*sin(dot(v,float2(7.3,4.1)) + r*15.0 + n*5.0 - t*1.4);
    float veins = pow(saturate(stream), 8.0) * smoothstep(0.25,0.72,m);
    float abyss = smoothstep(0.13,0.83,r);
    float3 color = lerp(_VoidColor.rgb, _BodyColor.rgb, saturate((n*0.65+m*0.35)*abyss));
    color += _RimColor.rgb * veins * _VeinStrength * abyss;
    float ember = smoothstep(0.75,0.95,RiftNoise(q*22.0 + float2(t*0.11,-t*0.2))) * abyss;
    color += _RimColor.rgb * ember * _EmberStrength;
    float pulse = 0.92 + 0.08*sin(t*0.75);
    float edgeAlpha = saturate(interior + rim*0.6 + halo*0.35);
    float alpha = saturate(edgeAlpha * _Opacity * _Activation);
    float3 premul = color * interior * alpha;
    premul += _RimColor.rgb * (rim*_RimIntensity*pulse + halo*0.22) * _Opacity * _Activation;
    return float4(premul, alpha);
}
#endif
            struct Attributes { float4 vertex : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o = (Varyings)0;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.vertex.xyz);
                o.uv = v.uv;
                return o;
            }
            float4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return RiftSurface(i.uv, _Time.y);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
