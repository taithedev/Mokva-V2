Shader "Custom/AmbientCG/FullMaterial"
{
    Properties
    {
        // ============================================================
        // ALBEDO
        // ============================================================

        [Header(Albedo)]

        _ColorMap ("Color / Albedo", 2D) = "white" {}

        _Color1Map ("Color 1 (Optional)", 2D) = "white" {}

        _ColorTint ("Color Tint", Color) = (1,1,1,1)

        _Color1Tint ("Color 1 Tint", Color) = (1,1,1,1)


        // ============================================================
        // NORMALS
        // ============================================================

        [Header(Normal Mapping)]

        [Normal]
        _NormalMap ("Normal Map 1", 2D) = "bump" {}

        [Normal]
        _NormalDetailMap ("Normal Map 2 / Detail", 2D) = "bump" {}

        _NormalStrength ("Normal Strength", Range(0,2)) = 1

        _DetailNormalStrength ("Detail Normal Strength", Range(0,2)) = 1

        _DetailNormalTiling ("Detail Normal Tiling", Range(0.1,20)) = 1



        // ============================================================
        // SURFACE
        // ============================================================

        [Header(Surface)]

        _MetallicMap ("Metallic", 2D) = "black" {}

        _Metallic ("Metallic Strength", Range(0,1)) = 1

        _RoughnessMap ("Roughness", 2D) = "gray" {}

        _Roughness ("Roughness Strength", Range(0,1)) = 1

        [Toggle]
        _InvertRoughness ("Invert Roughness", Float) = 0


        // ============================================================
        // AO
        // ============================================================

        [Header(Ambient Occlusion)]

        _AOMap ("Ambient Occlusion", 2D) = "white" {}

        _AOStrength ("AO Strength", Range(0,1)) = 1


        // ============================================================
        // EMISSION
        // ============================================================

        [Header(Emission)]

        _EmissionMap ("Emission", 2D) = "black" {}

        _EmissionColor ("Emission Color", Color) = (1,1,1,1)

        _EmissionStrength ("Emission Strength", Range(0,20)) = 1


        // ============================================================
        // DISPLACEMENT
        // ============================================================

        [Header(Displacement)]

        _DisplacementMap ("Displacement / Height", 2D) = "gray" {}

        _DisplacementStrength ("Displacement Strength", Range(0,1)) = 0.05

        _DisplacementMidpoint ("Displacement Midpoint", Range(0,1)) = 0.5


        // ============================================================
        // UV
        // ============================================================

        [Header(Texture Settings)]

        _Tiling ("Texture Tiling", Vector) = (1,1,0,0)

        _Offset ("Texture Offset", Vector) = (0,0,0,0)
    }


    SubShader
    {
        Tags
        {
            "RenderType"="Opaque"
            "Queue"="Geometry"
            "RenderPipeline"="UniversalPipeline"
        }


        // ============================================================
        // FORWARD
        // ============================================================

        Pass
        {
            Name "ForwardLit"

            Tags
            {
                "LightMode"="UniversalForward"
            }

            HLSLPROGRAM

            #pragma target 3.5

            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_SCREEN

            #pragma multi_compile _ _ADDITIONAL_LIGHTS

            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS

            #pragma multi_compile _ _SHADOWS_SOFT


            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"


            // ========================================================
            // STRUCTS
            // ========================================================

            struct Attributes
            {
                float4 positionOS : POSITION;

                float3 normalOS : NORMAL;

                float4 tangentOS : TANGENT;

                float2 uv : TEXCOORD0;

                UNITY_VERTEX_INPUT_INSTANCE_ID
            };


            struct Varyings
            {
                float4 positionCS : SV_POSITION;

                float3 positionWS : TEXCOORD0;

                float3 normalWS : TEXCOORD1;

                float4 tangentWS : TEXCOORD2;

                float2 uv : TEXCOORD3;

                float4 shadowCoord : TEXCOORD4;

                UNITY_VERTEX_INPUT_INSTANCE_ID

                UNITY_VERTEX_OUTPUT_STEREO
            };


            // ========================================================
            // TEXTURES
            // ========================================================

            TEXTURE2D(_ColorMap);
            SAMPLER(sampler_ColorMap);

            TEXTURE2D(_Color1Map);
            SAMPLER(sampler_Color1Map);


            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);

            TEXTURE2D(_NormalDetailMap);
            SAMPLER(sampler_NormalDetailMap);


            TEXTURE2D(_MetallicMap);
            SAMPLER(sampler_MetallicMap);

            TEXTURE2D(_RoughnessMap);
            SAMPLER(sampler_RoughnessMap);

            TEXTURE2D(_AOMap);
            SAMPLER(sampler_AOMap);

            TEXTURE2D(_EmissionMap);
            SAMPLER(sampler_EmissionMap);

            TEXTURE2D(_DisplacementMap);
            SAMPLER(sampler_DisplacementMap);


            // ========================================================
            // MATERIAL CONSTANTS
            // ========================================================

            CBUFFER_START(UnityPerMaterial)

                float4 _ColorTint;

                float4 _Color1Tint;

                float4 _EmissionColor;

                float4 _Tiling;

                float4 _Offset;


                float _NormalStrength;

                float _DetailNormalStrength;

                float _DetailNormalTiling;


                float _Metallic;

                float _Roughness;

                float _InvertRoughness;


                float _AOStrength;


                float _EmissionStrength;


                float _DisplacementStrength;

                float _DisplacementMidpoint;

            CBUFFER_END


            // ========================================================
            // VERTEX
            // ========================================================

            Varyings Vert(Attributes input)
            {
                Varyings output;

                UNITY_SETUP_INSTANCE_ID(input);

                UNITY_TRANSFER_INSTANCE_ID(input, output);

                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);


                // ----------------------------------------------------
                // UV
                // ----------------------------------------------------

                float2 uv =
                    input.uv *
                    _Tiling.xy +
                    _Offset.xy;


                // ----------------------------------------------------
                // DISPLACEMENT
                // ----------------------------------------------------

                float height =
                    SAMPLE_TEXTURE2D_LOD(
                        _DisplacementMap,
                        sampler_DisplacementMap,
                        uv,
                        0
                    ).r;


                float displacement =
                    (height - _DisplacementMidpoint)
                    *
                    _DisplacementStrength;


                input.positionOS.xyz +=
                    input.normalOS *
                    displacement;


                // ----------------------------------------------------
                // POSITION
                // ----------------------------------------------------

                VertexPositionInputs positionInputs =
                    GetVertexPositionInputs(
                        input.positionOS.xyz
                    );


                VertexNormalInputs normalInputs =
                    GetVertexNormalInputs(
                        input.normalOS,
                        input.tangentOS
                    );


                output.positionCS =
                    positionInputs.positionCS;


                output.positionWS =
                    positionInputs.positionWS;


                output.normalWS =
                    normalize(
                        normalInputs.normalWS
                    );


                // ----------------------------------------------------
                // TANGENT
                // ----------------------------------------------------

                output.tangentWS.xyz =
                    normalize(
                        normalInputs.tangentWS
                    );


                output.tangentWS.w =
                    input.tangentOS.w *
                    GetOddNegativeScale();


                output.uv = uv;


                // ----------------------------------------------------
                // SHADOW
                // ----------------------------------------------------

                output.shadowCoord =
                    TransformWorldToShadowCoord(
                        output.positionWS
                    );


                return output;
            }


            // ========================================================
            // NORMAL BLENDING
            // ========================================================

            float3 BlendNormals(
                float3 normalA,
                float3 normalB
            )
            {
                float3 n;

                n.xy =
                    normalA.xy +
                    normalB.xy;

                n.z =
                    normalA.z *
                    normalB.z;

                return normalize(n);
            }


            // ========================================================
            // FRAGMENT
            // ========================================================

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);


                float2 uv =
                    input.uv;


                // ====================================================
                // ALBEDO
                // ====================================================

                float4 albedoSample =
                    SAMPLE_TEXTURE2D(
                        _ColorMap,
                        sampler_ColorMap,
                        uv
                    );


                float4 color1Sample =
                    SAMPLE_TEXTURE2D(
                        _Color1Map,
                        sampler_Color1Map,
                        uv
                    );


                float3 albedo =
                    albedoSample.rgb *
                    _ColorTint.rgb;


                // Optional second color layer.
                //
                // Default Color 1 is white, so if you don't
                // have a Color 1 texture it doesn't ruin the
                // main texture.

                albedo *=
                    color1Sample.rgb *
                    _Color1Tint.rgb;


                // ====================================================
                // NORMAL 1
                // ====================================================

                float3 normal1 =
                    UnpackNormalScale(
                        SAMPLE_TEXTURE2D(
                            _NormalMap,
                            sampler_NormalMap,
                            uv
                        ),
                        _NormalStrength
                    );


                // ====================================================
                // NORMAL 2
                // ====================================================

                float2 detailUV =
                    uv *
                    _DetailNormalTiling;


                float3 normal2 =
                    UnpackNormalScale(
                        SAMPLE_TEXTURE2D(
                            _NormalDetailMap,
                            sampler_NormalDetailMap,
                            detailUV
                        ),
                        _DetailNormalStrength
                    );


                // ====================================================
                // COMBINE NORMALS
                // ====================================================

                float3 tangentNormal =
                    BlendNormals(
                        normal1,
                        normal2
                    );


                // ====================================================
                // TANGENT BASIS
                // ====================================================

                float3 T =
                    normalize(
                        input.tangentWS.xyz
                    );


                float3 N =
                    normalize(
                        input.normalWS
                    );


                float3 B =
                    normalize(
                        cross(
                            N,
                            T
                        ) *
                        input.tangentWS.w
                    );


                float3x3 TBN =
                    float3x3(
                        T,
                        B,
                        N
                    );


                float3 normalWS =
                    normalize(
                        mul(
                            tangentNormal,
                            TBN
                        )
                    );


                // ====================================================
                // METALLIC
                // ====================================================

                float metallicMap =
                    SAMPLE_TEXTURE2D(
                        _MetallicMap,
                        sampler_MetallicMap,
                        uv
                    ).r;


                float metallic =
                    saturate(
                        metallicMap *
                        _Metallic
                    );


                // ====================================================
                // ROUGHNESS
                // ====================================================

                float roughness =
                    SAMPLE_TEXTURE2D(
                        _RoughnessMap,
                        sampler_RoughnessMap,
                        uv
                    ).r;


                if (_InvertRoughness > 0.5)
                {
                    roughness =
                        1.0 -
                        roughness;
                }


                roughness =
                    saturate(
                        roughness *
                        _Roughness
                    );


                // Prevent completely zero roughness
                // from creating ugly infinite highlights.

                roughness =
                    max(
                        roughness,
                        0.025
                    );


                float smoothness =
                    1.0 -
                    roughness;


                // ====================================================
                // AO
                // ====================================================

                float ao =
                    SAMPLE_TEXTURE2D(
                        _AOMap,
                        sampler_AOMap,
                        uv
                    ).r;


                ao =
                    lerp(
                        1.0,
                        ao,
                        _AOStrength
                    );


                // ====================================================
                // EMISSION
                // ====================================================

                float3 emission =
                    SAMPLE_TEXTURE2D(
                        _EmissionMap,
                        sampler_EmissionMap,
                        uv
                    ).rgb;


                emission *=
                    _EmissionColor.rgb *
                    _EmissionStrength;


                // ====================================================
                // VIEW DIRECTION
                // ====================================================

                float3 viewDir =
                    normalize(
                        GetWorldSpaceViewDir(
                            input.positionWS
                        )
                    );


                // ====================================================
                // MAIN LIGHT
                // ====================================================

                Light mainLight =
                    GetMainLight(
                        input.shadowCoord
                    );


                float3 lightDir =
                    normalize(
                        mainLight.direction
                    );


                float NdotL =
                    saturate(
                        dot(
                            normalWS,
                            lightDir
                        )
                    );


                float3 halfDir =
                    normalize(
                        lightDir +
                        viewDir
                    );


                // ====================================================
                // SHADOW
                // ====================================================

                float shadow =
                    mainLight.shadowAttenuation *
                    mainLight.distanceAttenuation;


                // ====================================================
                // FRESNEL
                // ====================================================

                float3 dielectricF0 =
                    float3(
                        0.04,
                        0.04,
                        0.04
                    );


                float3 F0 =
                    lerp(
                        dielectricF0,
                        albedo,
                        metallic
                    );


                float viewHalf =
                    saturate(
                        dot(
                            viewDir,
                            halfDir
                        )
                    );


                float3 fresnel =
                    F0 +
                    (1.0 - F0) *
                    pow(
                        1.0 - viewHalf,
                        5.0
                    );


                // ====================================================
                // ROUGHNESS SPECULAR
                // ====================================================

                float NdotH =
                    saturate(
                        dot(
                            normalWS,
                            halfDir
                        )
                    );


                float alpha =
                    roughness *
                    roughness;


                float alpha2 =
                    alpha *
                    alpha;


                float denominator =
                    NdotH *
                    NdotH *
                    (alpha2 - 1.0)
                    + 1.0;


                float D =
                    alpha2 /
                    max(
                        denominator *
                        denominator *
                        3.14159265,
                        0.0001
                    );


                float NdotV =
                    saturate(
                        dot(
                            normalWS,
                            viewDir
                        )
                    );


                float visibility =
                    1.0 /
                    max(
                        4.0 *
                        NdotV *
                        NdotL,
                        0.001
                    );


                float3 specular =
                    D *
                    visibility *
                    fresnel;


                // ====================================================
                // DIFFUSE
                // ====================================================

                float3 kd =
                    (1.0 - fresnel) *
                    (1.0 - metallic);


                float3 diffuse =
                    kd *
                    albedo *
                    NdotL;


                diffuse *=
                    mainLight.color *
                    shadow;


                specular *=
                    mainLight.color *
                    NdotL *
                    shadow;


                // ====================================================
                // AMBIENT / GI
                // ====================================================

                float3 bakedGI =
                    SampleSH(
                        normalWS
                    );


                float3 indirect =
                    bakedGI *
                    albedo *
                    kd *
                    ao;


                // ====================================================
                // ADDITIONAL LIGHTS
                // ====================================================

                float3 additionalLighting =
                    0;


                #ifdef _ADDITIONAL_LIGHTS

                uint lightCount =
                    GetAdditionalLightsCount();


                for (
                    uint i = 0;
                    i < lightCount;
                    i++
                )
                {
                    Light light =
                        GetAdditionalLight(
                            i,
                            input.positionWS
                        );


                    float3 L =
                        normalize(
                            light.direction
                        );


                    float3 H =
                        normalize(
                            L +
                            viewDir
                        );


                    float NdotL2 =
                        saturate(
                            dot(
                                normalWS,
                                L
                            )
                        );


                    float NdotH2 =
                        saturate(
                            dot(
                                normalWS,
                                H
                            )
                        );


                    float D2 =
                        alpha2 /
                        max(
                            pow(
                                NdotH2 *
                                NdotH2 *
                                (alpha2 - 1.0)
                                + 1.0,
                                2.0
                            ) *
                            3.14159265,
                            0.0001
                        );


                    float3 spec2 =
                        D2 *
                        fresnel *
                        NdotL2;


                    float3 diff2 =
                        kd *
                        albedo *
                        NdotL2;


                    float attenuation =
                        light.distanceAttenuation *
                        light.shadowAttenuation;


                    additionalLighting +=
                        (
                            diff2 +
                            spec2
                        ) *
                        light.color *
                        attenuation;
                }

                #endif


                // ====================================================
                // FINAL
                // ====================================================

                float3 finalColor =
                    diffuse +
                    specular +
                    indirect +
                    additionalLighting +
                    emission;


                // ====================================================
                // FOG
                // ====================================================

                finalColor =
                    MixFog(
                        finalColor,
                        input.positionCS.z
                    );


                return half4(
                    finalColor,
                    albedoSample.a
                );
            }

            ENDHLSL
        }


        // ============================================================
        // SHADOW CASTER
        // ============================================================

        Pass
        {
            Name "ShadowCaster"

            Tags
            {
                "LightMode"="ShadowCaster"
            }

            ZWrite On

            ZTest LEqual

            ColorMask 0


            HLSLPROGRAM

            #pragma target 3.5

            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag

            #pragma multi_compile_instancing


            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"


            struct ShadowAttributes
            {
                float4 positionOS : POSITION;

                float3 normalOS : NORMAL;

                float2 uv : TEXCOORD0;

                UNITY_VERTEX_INPUT_INSTANCE_ID
            };


            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;

                UNITY_VERTEX_INPUT_INSTANCE_ID
            };


            TEXTURE2D(_DisplacementMap);

            SAMPLER(sampler_DisplacementMap);


            CBUFFER_START(UnityPerMaterial)

                float4 _Tiling;

                float4 _Offset;

                float _DisplacementStrength;

                float _DisplacementMidpoint;

            CBUFFER_END


            ShadowVaryings ShadowVert(
                ShadowAttributes input
            )
            {
                ShadowVaryings output;


                UNITY_SETUP_INSTANCE_ID(input);

                UNITY_TRANSFER_INSTANCE_ID(
                    input,
                    output
                );


                float2 uv =
                    input.uv *
                    _Tiling.xy +
                    _Offset.xy;


                float height =
                    SAMPLE_TEXTURE2D_LOD(
                        _DisplacementMap,
                        sampler_DisplacementMap,
                        uv,
                        0
                    ).r;


                float displacement =
                    (
                        height -
                        _DisplacementMidpoint
                    ) *
                    _DisplacementStrength;


                input.positionOS.xyz +=
                    input.normalOS *
                    displacement;


                float3 positionWS =
                    TransformObjectToWorld(
                        input.positionOS.xyz
                    );


                float3 normalWS =
                    TransformObjectToWorldNormal(
                        input.normalOS
                    );


                positionWS =
                    ApplyShadowBias(
                        positionWS,
                        normalWS,
                        0
                    );


                output.positionCS =
                    TransformWorldToHClip(
                        positionWS
                    );


                return output;
            }


            half4 ShadowFrag(
                ShadowVaryings input
            ) : SV_Target
            {
                return 0;
            }


            ENDHLSL
        }
    }


    FallBack "Universal Render Pipeline/Lit"
}