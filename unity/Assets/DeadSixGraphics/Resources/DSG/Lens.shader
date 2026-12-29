Shader "Hidden/DeadSixGraphics/Light lens"
{
    Properties {
        [HDR] _EmissionColor("Lit glass", Color)=(1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+5" "RenderType"="Opaque" }
        Pass
        {
            Name "Running light"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _EmissionColor;
            CBUFFER_END
            float4 Vert(float3 pos:POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(pos);
            }
            half4 Frag() : SV_Target { return half4(_EmissionColor.rgb,1); }
            ENDHLSL
        }
    }
}