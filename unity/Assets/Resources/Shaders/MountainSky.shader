// The sky over the shooting range: the deep blue of thin mountain air, paler towards the horizon, with a few high, thin clouds.
Shader "DeadSix/MountainSky"
{
    Properties
    {
        _Top("Above", Color) = (0.12, 0.26, 0.60, 1)
        _Horizon("Horizon", Color) = (0.50, 0.66, 0.90, 1)
        _Ground("Below", Color) = (0.38, 0.35, 0.31, 1)
        _Clouds("Clouds", Range(0, 1)) = 0.5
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
                half _Clouds;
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

            float Dice(float2 p)
            {
                float3 q = frac(p.xyx * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Bumps(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Dice(i), Dice(i + float2(1, 0)), f.x), lerp(Dice(i + float2(0, 1)), Dice(i + float2(1, 1)), f.x), f.y);
            }

            float Cloud(float2 p)
            {
                float sum = 0.0, high = 0.5;
                for (int i = 0; i < 5; i++)
                {
                    sum += Bumps(p) * high;
                    p = float2(p.x * 1.6 - p.y * 1.2, p.x * 1.2 + p.y * 1.6) + 7.3;
                    high *= 0.5;
                }
                return sum;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 way = normalize(i.way);
                float up = saturate(way.y);
                half3 sky = lerp(_Horizon.rgb, _Top.rgb, 1.0 - pow(1.0 - up, 3.2));
                float sun = saturate(dot(way, normalize(_MainLightPosition.xyz)));      // points at the sun
                sky += half3(1.0, 0.86, 0.65) * (pow(sun, 24.0) * 0.16 + pow(sun, 400.0) * 0.6);
                if (way.y > 0.03)
                {
                    // wisps that the wind has drawn out
                    float2 p = way.xz / (way.y + 0.12) * float2(0.55, 1.5);
                    float wisp = Cloud(p + Cloud(p * 0.7 + 3.0) * 1.7);
                    float thick = smoothstep(0.50, 0.86, wisp) * smoothstep(0.03, 0.25, way.y) * _Clouds;
                    sky = lerp(sky, half3(1.15, 1.13, 1.10), thick);
                }
                sky += half3(1.0, 0.92, 0.80) * smoothstep(0.99985, 0.99992, sun) * 12.0;
                sky = lerp(sky, _Ground.rgb, saturate(-way.y * 12.0));
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
