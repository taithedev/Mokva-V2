// Mokra player body. Albedo alpha is the fur mask: 1 = fur (tinted by _Color, which
// MokraAvatarColor drives per player), 0 = skin (face, chest, palms, ears keep their colour).
Shader "Mokra/Fur"
{
    Properties
    {
        _Color ("Fur Tint", Color) = (0.36, 0.62, 0.24, 1)
        _MainTex ("Albedo (RGB) Fur Mask (A)", 2D) = "white" {}
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Float) = 1
        _FurSmoothness ("Fur Smoothness", Range(0, 1)) = 0.12
        _SkinSmoothness ("Skin Smoothness", Range(0, 1)) = 0.35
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
        fixed4 _Color;
        half _BumpScale, _FurSmoothness, _SkinSmoothness;

        struct Input { float2 uv_MainTex; };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex);
            o.Albedo = lerp(c.rgb, c.rgb * _Color.rgb, c.a);
            o.Normal = UnpackScaleNormal(tex2D(_BumpMap, IN.uv_MainTex), _BumpScale);
            o.Smoothness = lerp(_SkinSmoothness, _FurSmoothness, c.a);
            o.Metallic = 0;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
