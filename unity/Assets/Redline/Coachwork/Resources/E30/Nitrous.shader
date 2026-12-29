Shader "Redline/Nitrous"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend One One
            ColorMask RGB
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Exhaust; // volume half-size and half the pipe spacing
                float4 _Pulse;   // injection, combustion pulse, speed, game time
            CBUFFER_END

            struct Output { float4 clipPos:SV_POSITION; float3 local:TEXCOORD0; };
            Output vert(float3 p:POSITION)
            {
                Output o;
                o.clipPos = TransformObjectToHClip(p);
                o.local = p;
                return o;
            }

            // Integrate incandescent gas from the front face of a small box to
            // its back face. Remains round in a chase view and tapered in profile.
            half4 frag(Output i):SV_Target
            {
                float3 ray = normalize(i.local - TransformWorldToObject(GetCameraPositionWS()));
                float3 span = (_Exhaust.xyz - sign(ray)*i.local) / max(abs(ray), .00001);
                float dt = min(span.x,min(span.y,span.z)) / 18;
                float time = _Pulse.w;
                float fuel = _Pulse.x;
                float lengthM = (.45 + .18*_Pulse.z) * (.35 + .65*fuel) * _Pulse.y;
                float3 light = 0;
                [loop] for (int k=0;k<18;k++)
                {
                    float3 p = i.local + ray*((k+.5)*dt);
                    float z = _Exhaust.z - p.z;
                    float side = p.x < 0 ? -1 : 1;
                    float t = time*36 + side*1.73;
                    float u = z / (lengthM*(1 + .085*sin(1.3*t)));
                    if (u >= 1) continue;
                    float phase = 29*u - t;
                    float2 drift = float2(sin(phase*.65),sin(phase+side)+.48*sin(phase*1.8));
                    float2 radial = float2(p.x-side*_Exhaust.w,p.y) - u*u*(float2(side*.021,.032)+drift*.019);
                    float radius = .026*(1 + .25*sin(u*4.2) - .52*u + .13*sin(phase));
                    float r2 = dot(radial,radial)/max(radius*radius,.00004);
                    float tip = 1-smoothstep(.52,1,u);
                    float core = exp2(-4.2*r2-8*u);
                    float envelope = exp2(-1.7*r2)*(.72+.28*cos(phase));
                    float3 blue = lerp(float3(.035,.32,1.7),float3(.50,.025,1.25),smoothstep(.14,.78,u));
                    float halo = exp2(-.39*r2)*(1-smoothstep(6,14,r2));
                    light += tip*(core*float3(2.6,4,5) + blue*envelope + float3(.018,.055,.24)*halo);
                }
                return half4(light*(dt*10*fuel*_Pulse.y),0);
            }
            ENDHLSL
        }
    }
}
