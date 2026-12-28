Shader "DeadSix/Roam/Precipitation"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+40" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE3D(_CityOutside);
            float4x4 _LocalCar;
            float4 _DSRoamSky;
            float3 _CarVelocity;
            float _Driving;
            struct Drop { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 tint:COLOR; };

            Drop Vert(float3 seed:POSITION, float2 uv:TEXCOORD0)
            {
                Drop o;
                float snow = _DSRoamSky.y;
                float3 box = float3(42,24,42);
                float3 drift = lerp(float3(1.35,-10.6,-.35),float3(.85,-1.54,.27),snow);
                drift *= .82+.39*seed.z;
                float3 fall = drift*_Time.y;
                fall.xz += snow*float2(sin(1.4*_Time.y+seed.y*55),cos(2.3*_Time.y+seed.z*100))*.36;
                float3 relative = (frac(seed+(fall-_WorldSpaceCameraPos)/box+.5)-.5)*box;
                float3 p = relative+_WorldSpaceCameraPos;
                float3 local = mul(_LocalCar,float4(p,1)).xyz;
                float dist = length(relative);
                float fade = (1-smoothstep(11,20,dist))*smoothstep(.8,2.8,dist);
                fade *= 1-smoothstep(9.5,11.8,abs(relative.y));
                fade *= smoothstep(.03,.28,p.y);
                if (_Driving>.5 && abs(local.x)<1 && abs(local.z)<2.3 && local.y<1.45) fade=0;
                // Suppress flakes and rain under covered structures. This is
                // the same sky-access grid as the original city's lighting.
                float3 grid = (float3(-p.x,p.y,p.z)-float3(-264,-4,-224))/float3(528,48,448);
                float3 cells = SAMPLE_TEXTURE3D_LOD(_CityOutside,sampler_LinearClamp,grid,0).rgb;
                fade *= smoothstep(.04,.30,cells.r);

                float3 view = TransformWorldToView(p);
                float3 vel = mul((float3x3)UNITY_MATRIX_V,drift-_CarVelocity);
                float2 motion = vel.xy+vel.z*view.xy/max(.25,-view.z);
                float2 axis = normalize(motion+float2(.00001,.00002));
                float width = lerp(.0039,.013,snow)*(.58+seed.x)+dist*.00042;
                float stretch = min(.21,length(motion)*lerp(.008,.002,snow));
                o.uv = uv;
                view.xy += uv.x*float2(-axis.y,axis.x)*width+uv.y*axis*(width+stretch);
                o.pos = mul(UNITY_MATRIX_P,float4(view,1));
                float lit = (1-_DSRoamSky.x)*_Driving*smoothstep(2,5,local.z)*(1-smoothstep(9,20,local.z))
                          *(1-smoothstep(.6,1.35,local.y))*(1-smoothstep(1.5,4.8,abs(local.x)));
                float alpha = lerp(.34,.83,snow)*(.60+.53*seed.y);
                float3 tint = lerp(float3(.54,.66,.77),float3(.94,.98,1),snow);
                float3 lamps = float3(.72,.48,.23)*cells.g + float3(.43,.47,.50)*cells.b;
                o.tint = half4(tint*lerp(.30,1,_DSRoamSky.x)+float3(1.65,1.24,.82)*lit+lamps,alpha*fade);
                return o;
            }
            half4 Frag(Drop i):SV_Target
            {
                half density = saturate(1-dot(i.uv,i.uv));
                return half4(i.tint.rgb,i.tint.a*density);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
