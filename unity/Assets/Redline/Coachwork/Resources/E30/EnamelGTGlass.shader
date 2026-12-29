Shader "Redline/Solar Glass"
{
    Properties
    {
        _Color ("Tint",Color)=(.06,.1,.2,.63)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "R6Light.hlsl"

            float4 _Color;

            struct v2f
            {
                float4 pos:SV_POSITION;
                float3 wp:TEXCOORD0;
                float3 normal:TEXCOORD1;

                float3 panel:TEXCOORD4;
            };
            v2f vert(R6Vertex v)
            {
                v2f o;
                o.pos=TransformObjectToHClip(v.vertex.xyz);
                o.wp=TransformObjectToWorld(v.vertex.xyz);
                o.normal=TransformObjectToWorldNormal(v.normal);
                o.panel=v.vertex.xyz;

                return o;
            }
            // Derive the last time the real blade crossed a point. Its
            // leading edge is offset 40 mm from the pivot arm's axis.
            float TimeSinceWipe(float2 p)
            {
                float r=length(p);
                if(p.x<-.045 || r<.055 || r>.54)return 1;
                float radians=atan2(p.y,p.x)-asin(.040/r);
                float t=(radians-.05236)/1.18682;
                if(t<0 || t>1)return 1;
                float arc=acos(clamp(1-2*t,-1,1))*(1.09/6.2831853);
                float outward=frac((_R6WashPhase-arc)/1.145)*1.145;
                float inward=frac((_R6WashPhase+arc-1.09)/1.145)*1.145;
                return min(outward,inward);
            }
            half4 frag(v2f i, bool facing:SV_IsFrontFace):SV_Target
            {
                float3 v=normalize(_WorldSpaceCameraPos.xyz-i.wp);
                float3 n=normalize(i.normal);
                float3 p=i.panel;
                float wet=step(1.5,_R6Weather)*(1-step(2.5,_R6Weather))*(1-_Studio);
                float4 beads=0;
                [branch] if(wet>.5)
                {
                    float3 localNormal=mul((float3x3)unity_WorldToObject,n);
                    bool side=abs(localNormal.x)>.7;
                    float2 panel=side?p.zy:float2(p.x,p.y-.84*abs(p.z));
                    float age=1;
                    if(!side && p.z>0)
                    {
                        float edge=1-saturate(p.x*p.x/.464);
                        float h=(.909+.049*edge-p.z)/.66;
                        float2 blade=float2(p.x+.592,(h-.066)*.789);
                        age=min(TimeSinceWipe(blade),TimeSinceWipe(blade-float2(.552,0)));
                    }
                    beads=WaterBeads(panel,69,1,age)+WaterBeads(panel+.05,141,.58,age);
                    float3 gradient=side?float3(0,beads.y,beads.x):
                        float3(beads.x,beads.y,-.84*sign(p.z)*beads.y);
                    float3 delta=mul((float3x3)unity_ObjectToWorld,gradient);
                    n=normalize(n+.54*(delta-n*dot(n,delta)));
                }
                // Keep the road fully visible from the driver's seat. The
                // inside face carries only water highlights on a rainy day.
                if(!facing)
                {
                    float3 glint=beads.w*float3(.44,.51,.59)*lerp(1,.37,_R6Night);
                    return half4(glint,.22*beads.z);
                }
                float3 r=reflect(-v,n);
                float3 env=R6Probe(r,.56);
                float nv=saturate(dot(n,v));
                float fresnel=.069+.89*pow(1-nv,4.2);
                float atten=SampleMainLightRealtimeShadow(TransformWorldToShadowCoord(i.wp), true);
                float highlight=pow(saturate(dot(R6LightDirection(),r)),720);
                float film=lerp(_Color.a-.064,.82,1-nv);
                float transmit=(1-film)*(1-fresnel);
                float3 lit=env*fresnel*.74+highlight*atten*_MainLightColor.rgb*3;
                if(_Studio<.5)
                {
                    float3 pools=0;
                    if(_R6Night>.5)pools=CircuitIrradiance(i.wp);
                    lit+=pools*(.033+.29*fresnel)*(.61+.39*saturate(r.y));
                    lit+=env*(.023+.058*wet);
                    lit+=beads.w*(.23+pools*.23);
                    transmit*=1-.19*beads.z;
                }
                if(_Studio>.5)
                {
                    float sheen=smoothstep(-.05,.98,r.y);
                    lit=min(env*.037,.055)*(.44+fresnel)+float3(.007,.012,.014)*sheen;
                    float card=1-smoothstep(.02,.036,abs(r.x+.78*r.z+.09*r.y));
                    float intensity=smoothstep(.44,.67,r.y)*smoothstep(.13,.35,abs(r.x));
                    lit+=float3(.82,.87,.93)*card*intensity*(.28+fresnel);
                    float3 d=mul((float3x3)unity_WorldToObject,r);
                    float3 reflected=p+d*.91;
                    float stripe=1-smoothstep(.025,.038,abs(reflected.x-.812+.26*(p.y-1.08)));
                    stripe*=smoothstep(.15,.43,d.y)*smoothstep(.03,.42,p.z);
                    float tube=1-smoothstep(.013,.021,abs(reflected.y-1.67-.077*reflected.z));
                    tube*=smoothstep(.51,.66,abs(p.x))*(1-smoothstep(.83,1.38,abs(reflected.z)));
                    lit*=(1-.65*_R6Club);
                    lit+=float3(1,.956,.86)*(stripe*.87+tube*.47)*(.11+.89*_R6Club);
                }
                float3 tint=_Color.rgb*(.18+.6*max(.05,SampleSH(n)))*film;
                half4 result=half4(lit+tint*(1-_R6Club*_Studio*.68),1-transmit);

                return result;
            }
            ENDHLSL
        }
    }

}


