Shader "Custom/AmbientCG/FullMaterial"
{
    Properties
    {
        [Header(Main Textures)]

        _ColorMap ("Color", 2D) = "white" {}
        _Color1Map ("Color 1 (Optional)", 2D) = "white" {}

        [Normal]
        _NormalMap ("Normal Map", 2D) = "bump" {}
        _NormalStrength ("Normal Strength", Range(0, 2)) = 1

        _MetalnessMap ("Metalness", 2D) = "black" {}
        _EmissionMap ("Emission", 2D) = "black" {}
        _DisplacementMap ("Displacement", 2D) = "gray" {}
        _AOMap ("Ambient Occlusion", 2D) = "white" {}


        [Header(Color Settings)]

        _ColorTint ("Color Tint", Color) = (1,1,1,1)
        _Color1Tint ("Color 1 Tint", Color) = (1,1,1,1)

        [Header(Metalness)]

        _Metalness ("Metalness Strength", Range(0,1)) = 1
        _Smoothness ("Smoothness", Range(0,1)) = 0.5

        [Header(Emission)]

        _EmissionColor ("Emission Color", Color) = (1,1,1,1)
        _EmissionStrength ("Emission Strength", Range(0,20)) = 1

        [Header(Displacement)]

        _DisplacementStrength ("Displacement Strength", Range(0,1)) = 0.05
        _DisplacementMidpoint ("Displacement Midpoint", Range(0,1)) = 0.5

        [Header(Ambient Occlusion)]

        _AOStrength ("AO Strength", Range(0,1)) = 1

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
        // FORWARD PASS
        // ============================================================

        Pass
        {
            Name "ForwardLit"

            Tags
            {
                "LightMode"="UniversalForward"
            }

            HLSLPROGRAM

            #pragma vertex Vert
            #pragma fragment Frag

            #pragma target 3.5

            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"


            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;

                UNITY_VERTEX_INPUT_INSTANCE_ID
            };


            struct Varyings
            {
                float4 positionCS : SV_POSITION;

                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;

                float4 tangentWS  : TEXCOORD2;
                float2 uv         : TEXCOORD3;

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

            TEXTURE2D(_MetalnessMap);
            SAMPLER(sampler_MetalnessMap);

            TEXTURE2D(_EmissionMap);
            SAMPLER(sampler_EmissionMap);

            TEXTURE2D(_DisplacementMap);
            SAMPLER(sampler_DisplacementMap);

            TEXTURE2D(_AOMap);
            SAMPLER(sampler_AOMap);


            // ========================================================
            // MATERIAL DATA
            // ========================================================

            CBUFFER_START(UnityPerMaterial)

                float4 _ColorTint;
                float4 _Color1Tint;

                float4 _EmissionColor;

                float4 _Tiling;
                float4 _Offset;

                float _NormalStrength;

                float _Metalness;
                float _Smoothness;

                float _EmissionStrength;

                float _DisplacementStrength;
                float _DisplacementMidpoint;

                float _AOStrength;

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
                    input.uv * _Tiling.xy +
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
                    (height - _DisplacementMidpoint) *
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
                // SHADOW COORDINATES
                // ----------------------------------------------------

                output.shadowCoord =
                    TransformWorldToShadowCoord(
                        output.positionWS
                    );


                return output;
            }


            // ========================================================
            // FRAGMENT
            // ========================================================

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);


                float2 uv = input.uv;


                // ====================================================
                // COLOR
                // ====================================================

                float4 color =
                    SAMPLE_TEXTURE2D(
                        _ColorMap,
                        sampler_ColorMap,
                        uv
                    );


                float4 color1 =
                    SAMPLE_TEXTURE2D(
                        _Color1Map,
                        sampler_Color1Map,
                        uv
                    );


                float3 finalColor =
                    color.rgb *
                    _ColorTint.rgb;


                // Color 1 is optional.
                //
                // Since the default is white, it does not
                // change the main texture when unused.

                finalColor *=
                    color1.rgb *
                    _Color1Tint.rgb;


                // ====================================================
                // NORMAL MAP
                // ====================================================

                float3 normalTS =
                    UnpackNormalScale(
                        SAMPLE_TEXTURE2D(
                            _NormalMap,
                            sampler_NormalMap,
                            uv
                        ),
                        _NormalStrength
                    );


                float3 normalWS =
                    normalize(
                        TransformTangentToWorld(
                            normalTS,
                            float3x3(
                                normalize(input.tangentWS.xyz),
                                normalize(
                                    cross(
                                        input.normalWS,
                                        input.tangentWS.xyz
                                    ) *
                                    input.tangentWS.w
                                ),
                                normalize(input.normalWS)
                            )
                        )
                    );


                // ====================================================
                // METALNESS
                // ====================================================

                float metalMap =
                    SAMPLE_TEXTURE2D(
                        _MetalnessMap,
                        sampler_MetalnessMap,
                        uv
                    ).r;


                float metallic =
                    saturate(
                        metalMap *
                        _Metalness
                    );


                // ====================================================
                // SMOOTHNESS
                // ====================================================

                float smoothness =
                    saturate(
                        _Smoothness
                    );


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
                // MAIN LIGHT
                // ====================================================

                float4 shadowCoord =
                    input.shadowCoord;


                Light mainLight =
                    GetMainLight(
                        shadowCoord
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


                // ====================================================
                // SHADOW
                // ====================================================

                float shadow =
                    mainLight.shadowAttenuation;


                // ====================================================
                // DIFFUSE
                // ====================================================

                float3 diffuse =
                    finalColor *
                    mainLight.color *
                    NdotL *
                    shadow;


                // ====================================================
                // SPECULAR
                // ====================================================

                float3 viewDir =
                    normalize(
                        GetWorldSpaceViewDir(
                            input.positionWS
                        )
                    );


                float3 halfDir =
                    normalize(
                        lightDir +
                        viewDir
                    );


                float NdotH =
                    saturate(
                        dot(
                            normalWS,
                            halfDir
                        )
                    );


                // Convert smoothness to a reasonable
                // Blinn-Phong exponent.

                float specPower =
                    lerp(
                        8.0,
                        256.0,
                        smoothness
                    );


                float specular =
                    pow(
                        NdotH,
                        specPower
                    );


                // ====================================================
                // F0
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
                        finalColor,
                        metallic
                    );


                float3 fresnel =
                    F0 +
                    (1.0 - F0) *
                    pow(
                        1.0 -
                        saturate(
                            dot(
                                viewDir,
                                halfDir
                            )
                        ),
                        5.0
                    );


                float3 specularColor =
                    fresnel *
                    specular *
                    mainLight.color *
                    NdotL *
                    shadow;


                // ====================================================
                // AMBIENT
                // ====================================================

                float3 ambient =
                    SampleSH(
                        normalWS
                    );


                float3 ambientDiffuse =
                    finalColor *
                    ambient *
                    ao;


                // ====================================================
                // METALLIC ENERGY
                // ====================================================

                float3 metallicColor =
                    lerp(
                        float3(1,1,1),
                        finalColor,
                        metallic
                    );


                diffuse *=
                    lerp(
                        1.0,
                        0.05,
                        metallic
                    );


                // ====================================================
                // ADDITIONAL LIGHTS
                // ====================================================

                float3 additionalLighting =
                    0;


                #ifdef _ADDITIONAL_LIGHTS

                uint pixelLightCount =
                    GetAdditionalLightsCount();


                for (
                    uint i = 0;
                    i < pixelLightCount;
                    i++
                )
                {
                    Light light =
                        GetAdditionalLight(
                            i,
                            input.positionWS
                        );


                    float3 additionalDir =
                        normalize(
                            light.direction
                        );


                    float additionalNdotL =
                        saturate(
                            dot(
                                normalWS,
                                additionalDir
                            )
                        );


                    additionalLighting +=
                        finalColor *
                        light.color *
                        light.distanceAttenuation *
                        light.shadowAttenuation *
                        additionalNdotL;
                }

                #endif


                // ====================================================
                // FINAL
                // ====================================================

                float3 result =
                    diffuse +
                    specularColor +
                    ambientDiffuse +
                    additionalLighting +
                    emission;


                // ====================================================
                // FOG
                // ====================================================

                result =
                    MixFog(
                        result,
                        input.positionCS.z
                    );


                return half4(
                    result,
                    color.a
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

            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag

            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"


            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;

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
                UNITY_TRANSFER_INSTANCE_ID(input, output);


                float2 uv =
                    input.uv * _Tiling.xy +
                    _Offset.xy;


                float height =
                    SAMPLE_TEXTURE2D_LOD(
                        _DisplacementMap,
                        sampler_DisplacementMap,
                        uv,
                        0
                    ).r;


                float displacement =
                    (height - _DisplacementMidpoint) *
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


                output.positionCS =
                    TransformWorldToHClip(
                        ApplyShadowBias(
                            positionWS,
                            normalWS,
                            0
                        )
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