Shader "Mokra/Library/Hologram/TargetReticle" {
    Properties {
        _MainTex ("Albedo / Mask", 2D) = "white" {}
        _Color ("Tint", Color) = (0.72,0.75,0.78,1)
        _Accent ("Accent", Color) = (0.25,0.65,0.8,1)
        _Scale ("Pattern Scale", Range(1,32)) = 6
        _Intensity ("Intensity", Range(0,4)) = 1
        _Opacity ("Opacity", Range(0,1)) = 1
    }
    SubShader {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        LOD 100
        ZWrite Off
        Cull Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Assets/Mokra/Shaders/Library/MokraCommon.cginc"
            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color,_Accent;
            half _Scale,_Intensity,_Opacity;
            struct appdata { float4 vertex:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; fixed4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float3 normal:TEXCOORD1; float3 view:TEXCOORD2; UNITY_FOG_COORDS(3) UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert(appdata v){
                v2f o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(v2f,o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos=UnityObjectToClipPos(v.vertex);o.uv=TRANSFORM_TEX(v.uv,_MainTex);
                o.normal=UnityObjectToWorldNormal(v.normal);o.view=WorldSpaceViewDir(v.vertex);
                UNITY_TRANSFER_FOG(o,o.pos);return o;
            }
            fixed4 frag(v2f i):SV_Target{
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv=i.uv,q=uv-.5;float t=_Time.y;
                float rad=saturate(1-length(q)*2);
                float rim=pow(saturate(1-abs(dot(normalize(i.normal),normalize(i.view)))),2);
                fixed4 tex=tex2D(_MainTex,uv);float3 c=tex.rgb*_Color.rgb;float a=1;
                float ring=1-smoothstep(.02,.05,abs(length(q)-.3));float cross=1-smoothstep(.005,.018,min(abs(q.x),abs(q.y)));a=max(ring,cross*step(length(q),.15))*_Opacity;c*=_Intensity;
                fixed4 result=fixed4(c,saturate(a*tex.a*_Color.a));
                UNITY_APPLY_FOG(i.fogCoord,result);return result;
            }
            ENDCG
        }
    }
    FallBack Off
}
