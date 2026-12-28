Shader "Redline/Rear glass"
{
    Properties
    {
        _MainTex ("Rear view", 2D) = "black" {}
        _Live ("In cockpit", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "R6Light.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float _Live;

            struct Glass
            {
                float4 pos:SV_POSITION;
                float2 uv:TEXCOORD0;
                float3 normal:TEXCOORD1;
                float3 view:TEXCOORD2;
            };
            Glass vert(R6Vertex v)
            {
                Glass o;
                o.pos=TransformObjectToHClip(v.vertex.xyz);
                o.uv=v.texcoord;
                o.normal=TransformObjectToWorldNormal(v.normal);
                o.view=GetWorldSpaceViewDir(TransformObjectToWorld(v.vertex.xyz));
                return o;
            }
            half4 frag(Glass i):SV_Target
            {
                float3 ray=reflect(-normalize(i.view),normalize(i.normal));
                float3 exterior=R6Probe(ray,1.2)*.42 + float3(.034,.047,.062)*saturate(.64+ray.y);
                float3 road=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).rgb;
                float3 tint=road*float3(.87,.93,.99)+float3(.003,.005,.007);
                return half4(lerp(exterior,tint,_Live),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}

