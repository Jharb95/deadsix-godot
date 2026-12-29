Shader "Hidden/DeadSixGraphics/Speed"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float4 _Travel;
            float4x4 _CarSpace;

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                half4 center = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0);
                float raw = SampleSceneDepth(uv);
                float eye = LinearEyeDepth(raw, _ZBufferParams);
                if (eye < .8 || eye > 125) return center;
                #if !UNITY_REVERSED_Z
                    raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
                #endif
                float3 hit = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                // Wheel, spoiler and body positions in metres from the ground
                // pivot. The feather also protects the contact shadow.
                float3 p = mul(_CarSpace, float4(hit, 1)).xyz - float3(0,.76,0);
                float3 outside = max(0, abs(p) - float3(1.1,.94,2.45));
                float mask = smoothstep(.025,.45,length(outside));
                if (mask <= 0) return center;
                float2 previous = ComputeNormalizedDeviceCoordinatesWithZ(hit + _Travel.xyz, UNITY_MATRIX_VP).xy;
                float2 span = (previous-uv) * mask;
                float pixels = length(span * _ScaledScreenParams.xy);
                if (pixels < .6) return center;
                span *= .25 * min(1, _Travel.w / pixels);
                half3 sum = center.rgb;
                half weights = 1;
                [unroll] for (int j = -2; j <= 2; j++)
                {
                    if (j == 0) continue;
                    float2 q = saturate(uv + span * j);
                    float z = LinearEyeDepth(SampleSceneDepth(q), _ZBufferParams);
                    half weight = saturate(1 - abs(z-eye) / max(.25, .12*eye));
                    sum += weight * SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, q, 0).rgb;
                    weights += weight;
                }
                return half4(sum / weights, center.a);
            }
            ENDHLSL
        }
    }
}
