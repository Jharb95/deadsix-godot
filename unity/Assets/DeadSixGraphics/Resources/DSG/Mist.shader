Shader "Hidden/DeadSixGraphics/Ground Mist"
{
    Properties
    {
        _MistTint ("Ambient tint", Color) = (.63,.70,.76,1)
        [HideInInspector] _BoxCenter ("Center", Vector) = (0,1.5,0,0)
        [HideInInspector] _HalfSize ("Half dimensions", Vector) = (40,1.5,55,0)
        [HideInInspector] _March ("Extinction, sun, steps", Vector) = (.018,.38,8,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-100" "RenderType"="Transparent" }
        Pass
        {
            Name "Ground mist"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off ZWrite Off ZTest Always
            Blend One OneMinusSrcAlpha
            ColorMask RGB

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BoxCenter, _HalfSize, _March, _MistTint;
            CBUFFER_END

            float4 Vert(uint vertexID : SV_VertexID) : SV_POSITION
            {
                return GetFullScreenTriangleVertexPosition(vertexID);
            }

            // Intersect the view ray with the box, then shorten the path to
            // the closest opaque surface. Also works with the eye inside.
            half4 Frag(float4 pixel : SV_POSITION) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(pixel.xy);
                float depth = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                #endif
                float3 origin = GetCameraPositionWS();
                float3 hit = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float3 ray = hit - origin;
                float opaqueDistance = length(ray);
                ray /= max(.00001, opaqueDistance);
                float3 invRay = (step(0, ray) * 2 - 1) / max(abs(ray), .000001);
                float3 toBox = _BoxCenter.xyz - origin;
                float3 a = (toBox - _HalfSize.xyz) * invRay;
                float3 b = (toBox + _HalfSize.xyz) * invRay;
                float3 nearBox = min(a, b), farBox = max(a, b);
                float first = max(.3, max(nearBox.x, max(nearBox.y, nearBox.z)));
                float last = min(opaqueDistance, min(farBox.x, min(farBox.y, farBox.z)));
                if (last <= first) return 0;

                float ds = (last - first) / _March.z;
                float3 halfExtent = max(.001, _HalfSize.xyz);
                float glow = pow(saturate(dot(ray, _MainLightPosition.xyz)), 10);
                float3 beam = _MainLightColor.rgb * _March.y * (.18 + 1.4 * glow);
                float3 scatter = 0;
                float transmit = 1;
                // A fixed sub-pixel offset hides banding without animated grain.
                float jitter = frac(52.982 * frac(dot(pixel.xy, float2(.06711, .00584))));
                float t = first + ds * (.22 + .56 * jitter);
                [loop] for (int j = 0; j < (int)_March.z; ++j, t += ds)
                {
                    float3 p = origin + t * ray;
                    float3 local = (p - _BoxCenter.xyz) / halfExtent;
                    float h = saturate(.5 + .5 * local.y);
                    float edge = 1 - smoothstep(.72, 1, max(abs(local.x), abs(local.z)));
                    float layer = exp2(-3.4 * h) * (1 - smoothstep(.62, 1, h));
                    float2 drift = p.xz * .18 + _Time.y * float2(.12, -.04);
                    float cloud = .86 + .14 * sin(drift.x + .7 * sin(drift.y)) * cos(.65 * drift.y);
                    float opacity = 1 - exp(-ds * _March.x * layer * edge * cloud);
                    float lit = 1;
                    if (MainLightShadowsAvailable() && _March.y > 0)
                    {
                        float4 coord = TransformWorldToShadowCoord(p, true);
                        lit = lerp(SampleMainLightRealtimeShadow(coord, true), 1, GetMainLightShadowFade(p));
                    }
                    scatter += transmit * opacity * (_MistTint.rgb + lit * beam);
                    transmit *= 1 - opacity;
                }
                return half4(scatter, 1 - transmit);
            }
            ENDHLSL
        }
    }
}
