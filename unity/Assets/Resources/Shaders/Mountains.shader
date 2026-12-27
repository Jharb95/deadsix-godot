// The mountains around the shooting range: pictures on a band that goes along with the camera, so they stay as far away as they are.
// Drawn after the sky and behind everything else. The light is already in the pictures; see tools/range/mountains.py.
Shader "DeadSix/Mountains"
{
    Properties
    {
        [MainTexture] _BaseMap("Picture", 2D) = "white" {}
        _Edge("Where there is a mountain", 2D) = "white" {}
        _Bright("Brightness of white", Float) = 2.5
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-400" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Edge);
            SAMPLER(sampler_Edge);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _Bright;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformWorldToHClip(GetCameraPositionWS() + v.positionOS.xyz);
                o.positionCS.z = UNITY_RAW_FAR_CLIP_VALUE * o.positionCS.w;       // behind everything
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _Bright;
                return half4(c, SAMPLE_TEXTURE2D(_Edge, sampler_Edge, i.uv).r);
            }
            ENDHLSL
        }
    }
}
