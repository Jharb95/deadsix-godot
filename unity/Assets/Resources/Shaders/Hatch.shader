// The shaft under a hatch in the ground: one flat square that looks like a hole, because every dot of it follows your eye down to
// whatever it would hit there: four walls of cast concrete, a ladder, and at the bottom a lit tunnel leading away.
// 0, 0, 0 is the middle of the opening, y is up. The ladder is on the side of -z, the tunnel under +z.
Shader "DeadSix/Hatch"
{
    Properties
    {
        _Half("Half the opening: across, how deep, along", Vector) = (0.511, 3.4, 0.661, 0)
        _Lamp("The light in the tunnel", Color) = (1, 0.62, 0.30, 1)
        _Smoke("Smoke of the blast that still hangs in it", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-20" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One Zero
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Half;
                half4 _Lamp;
                half _Smoke;
            CBUFFER_END

            #include "Shaft.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 at : TEXCOORD0;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.at = v.positionOS.xyz;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 eye = TransformWorldToObject(GetCameraPositionWS());
                float3 sky = SampleSH(half3(0, 1, 0)) + _MainLightColor.rgb * saturate(_MainLightPosition.y) * 0.4;
                float3 c = Shaft(i.at, i.at - eye, _Half.xyz, sky, _Lamp.rgb, _Smoke);
                return half4(clamp(c, 0.0, 8.0), 1);
            }
            ENDHLSL
        }
    }
}
