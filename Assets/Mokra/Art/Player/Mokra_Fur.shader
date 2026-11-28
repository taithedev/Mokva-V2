// Mokra player body. Albedo alpha is the fur mask: 1 = fur (tinted by _Color, which
// MokraAvatarColor drives per player), 0 = skin (face, chest, palms, ears keep their colour).
// Roughness map (R) is baked per texel: fur strands, glossier nose/lips, dry palms.
Shader "Mokra/Fur"
{
    Properties
    {
        _Color ("Fur Tint", Color) = (0.36, 0.62, 0.24, 1)
        _MainTex ("Albedo (RGB) Fur Mask (A)", 2D) = "white" {}
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Float) = 1
        _RoughMap ("Roughness (R)", 2D) = "white" {}
        _SmoothnessScale ("Smoothness Scale", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        sampler2D _MainTex;
        sampler2D _BumpMap;
        sampler2D _RoughMap;
        fixed4 _Color;
        half _BumpScale, _SmoothnessScale;

        struct Input { float2 uv_MainTex; };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex);
            o.Albedo = lerp(c.rgb, c.rgb * _Color.rgb, c.a);
            o.Normal = UnpackScaleNormal(tex2D(_BumpMap, IN.uv_MainTex), _BumpScale);
            o.Smoothness = saturate((1 - tex2D(_RoughMap, IN.uv_MainTex).r) * _SmoothnessScale);
            o.Metallic = 0;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
