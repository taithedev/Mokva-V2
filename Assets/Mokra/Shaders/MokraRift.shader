Shader "Mokra/Become The Monster/Rift"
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
            #include "MokraRiftCore.hlsl"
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
