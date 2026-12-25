// The sky over Downtown: dark blue above, orange along the horizon, with a glow around the sun.
Shader "DeadSix/EveningSky"
{
    Properties
    {
        _Top("Above", Color) = (0.2, 0.25, 0.4, 1)
        _Horizon("Horizon", Color) = (0.95, 0.62, 0.4, 1)
        _Ground("Below", Color) = (0.55, 0.42, 0.35, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Pass
        {
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Top;
                half4 _Horizon;
                half4 _Ground;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 way : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.way = v.positionOS.xyz;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 way = normalize(i.way);
                half3 sky = lerp(_Horizon.rgb, _Top.rgb, pow(saturate(way.y), 0.45));
                sky = lerp(sky, _Ground.rgb, saturate(-way.y * 12.0));
                // _MainLightPosition points at the sun
                float sun = saturate(dot(way, normalize(_MainLightPosition.xyz)));
                sky += half3(1.0, 0.55, 0.25) * (pow(sun, 12.0) * 0.35 + pow(sun, 900.0) * 6.0) * step(0.0, way.y);
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
