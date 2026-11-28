Shader "Mokra/Library/Industrial/OxidizedIron" {
    Properties {
        _MainTex ("Albedo / Mask", 2D) = "white" {}
        _Color ("Tint", Color) = (0.72,0.75,0.78,1)
        _Accent ("Accent", Color) = (0.25,0.65,0.8,1)
        _Scale ("Pattern Scale", Range(1,32)) = 6
        _Intensity ("Intensity", Range(0,4)) = 1
        _Opacity ("Opacity", Range(0,1)) = 1
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0,2)) = 1
        _Metallic ("Metallic Multiplier", Range(0,1)) = 1
        _Smoothness ("Smoothness Multiplier", Range(0,1)) = 1
    }
    SubShader {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Standard fullforwardshadows addshadow
        #include "UnityStandardUtils.cginc"
        #include "Assets/Mokra/Shaders/Library/MokraCommon.cginc"
        sampler2D _MainTex,_BumpMap;
        fixed4 _Color,_Accent;
        half _Scale,_Intensity,_Opacity,_BumpScale,_Metallic,_Smoothness;
        struct Input { float2 uv_MainTex; float2 uv_BumpMap; float3 worldPos; };
        void surf(Input IN,inout SurfaceOutputStandard o){
            float2 uv=IN.uv_MainTex;
            float3 p=IN.worldPos;
            float n=noise(uv*_Scale*2);
            float3 c=tex2D(_MainTex,uv).rgb*_Color.rgb;
            float rust=smoothstep(.4,.72,n);c=lerp(c,float3(.34,.12,.045),rust);
            o.Albedo=saturate(c);
            o.Normal=UnpackScaleNormal(tex2D(_BumpMap,IN.uv_BumpMap),_BumpScale);
            o.Metallic=saturate((lerp(.78,.06,rust))*_Metallic);
            o.Smoothness=saturate((lerp(.45,.13,rust))*_Smoothness);
            o.Alpha=1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
