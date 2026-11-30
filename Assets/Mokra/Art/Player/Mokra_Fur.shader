// Mokra player body (URP). Passes reuse the vertex/fragment code from URP Lit; only the surface inputs are ours.
// _MainTex   neutral grayscale detail (ear / mouth / bandage keep their own colour)
// _MaskMap   R = fur (tinted by _Color, driven per player by MokraAvatarColor)  G = skin (tinted by _SkinColor)
//            B = eye sockets, nostrils, mouth: never tinted, never damaged       A = smoothness
// _DamageMap R = head bruises  G = body bruises  B = scratches  A = scuffs, each scaled by its own 0-1 slider
Shader "Mokra/Fur"
{
    Properties
    {
        _Color ("Fur Tint", Color) = (0.36, 0.62, 0.24, 1)
        _MainTex ("Detail (grayscale)", 2D) = "white" {}
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Float) = 1
        [NoScaleOffset] _MaskMap ("Mask: Fur (R) Skin (G) Features (B) Smoothness (A)", 2D) = "red" {}
        _SmoothnessScale ("Smoothness Scale", Range(0, 2)) = 1
        _SkinColor ("Skin Tint", Color) = (0.985, 0.981, 1, 1)

        [Header(Damage)]
        [NoScaleOffset] _DamageMap ("Damage: Head (R) Body (G) Scratches (B) Scuffs (A)", 2D) = "black" {}
        _BruiseHead ("Head Bruises", Range(0, 1)) = 0
        _BruiseBody ("Body Bruises", Range(0, 1)) = 0
        _Scratches ("Scratches", Range(0, 1)) = 0
        _Scuffs ("Scuffs", Range(0, 1)) = 0
        _BruiseCore ("Bruise Core", Color) = (0.42, 0.25, 0.55, 1)
        _BruiseEdge ("Bruise Edge", Color) = (0.62, 0.55, 0.35, 1)
        _ScratchColor ("Scratch", Color) = (0.86, 0.72, 0.66, 1)
        _ScuffColor ("Scuff", Color) = (0.28, 0.24, 0.2, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" }
        LOD 200

        HLSLINCLUDE
        #define _NORMALMAP 1
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            half4 _Color, _SkinColor, _BruiseCore, _BruiseEdge, _ScratchColor, _ScuffColor;
            half _BumpScale, _SmoothnessScale;
            half _BruiseHead, _BruiseBody, _Scratches, _Scuffs;
        CBUFFER_END

        TEXTURE2D(_MainTex);   SAMPLER(sampler_MainTex);
        TEXTURE2D(_MaskMap);   SAMPLER(sampler_MaskMap);
        TEXTURE2D(_DamageMap); SAMPLER(sampler_DamageMap);

        // Names LitForwardPass.hlsl expects.
        #define _BaseMap_ST _MainTex_ST
        #define _Surface 0

        void InitializeStandardLitSurfaceData(float2 uv, out SurfaceData s)
        {
            s = (SurfaceData)0;
            half3 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
            half4 m = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uv);
            s.albedo = c * lerp(lerp(half3(1, 1, 1), _SkinColor.rgb, m.g), _Color.rgb, m.r);
            s.smoothness = saturate(m.a * _SmoothnessScale);

            half4 amount = half4(_BruiseHead, _BruiseBody, _Scratches, _Scuffs);
            half4 d = SAMPLE_TEXTURE2D(_DamageMap, sampler_DamageMap, uv) * amount * (1 - m.b);
            half bruise = max(d.r, d.g);
            s.albedo = lerp(s.albedo, c * lerp(_BruiseEdge.rgb, _BruiseCore.rgb, smoothstep(0.3, 0.8, bruise)), bruise * 0.8);
            s.albedo = lerp(s.albedo, _ScuffColor.rgb * c, d.a * 0.7);
            s.albedo = lerp(s.albedo, _ScratchColor.rgb, d.b);
            s.smoothness *= 1 - 0.5 * max(d.a, d.b);

            s.normalTS = SampleNormal(uv, TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), _BumpScale);
            s.occlusion = 1;
            s.alpha = 1;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex LitPassVertex
            #pragma fragment LitPassFragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _FORWARD_PLUS
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer

            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
