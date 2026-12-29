Shader "Redline/Basket Weave"
{
    Properties
    {
        [HideInInspector] _Brake ("Caliper",Float) = 0
        [HideInInspector] _TreadTurns ("Revolutions per frame",Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "R6Light.hlsl"
        // The Club centres sit deeper inside a larger, outboard rim. Scale
        // the sidewall back toward the same 310 mm rolling radius. Use the
        // identical displacement for the visible and depth / shadow passes.
        float4 fitWheel(float4 p)
        {
            float r=length(p.yz);
            float fit=min(.149*r,.46*max(0,.310-r));
            float seat=smoothstep(-.020,.030,p.x);
            float dish=lerp(-.015-.005*smoothstep(.064,.183,r),.008,smoothstep(.211,.228,r));
            p.x+=_R6Club*(.045+seat*dish*(1-smoothstep(.237,.285,r)));
            p.yz*=1+_R6Club*fit/max(.0001,r);
            return p;
        }
        ENDHLSL

        Pass
        {
            Name "WHEEL"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE

            float _TreadTurns;

            float _Brake;

        
            struct data
            {
                float4 pos:SV_POSITION;
                float3 wp:TEXCOORD0;
                float3 normal:TEXCOORD1;
                float4 local:TEXCOORD2;

            };
            data vert(R6Vertex v)
            {
                data o;
                o.local=float4(v.vertex.xyz,v.texcoord.x);
                v.vertex=fitWheel(v.vertex);
                o.pos=TransformObjectToHClip(v.vertex.xyz);
                o.wp=TransformObjectToWorld(v.vertex.xyz);
                o.normal=TransformObjectToWorldNormal(v.normal);

                return o;
            }
            float3 mapLight(float3 r,float blur)
            {
                return R6Probe(r,blur);
            }
            // Suppress subpixel grooves at driving distance.
            float bandFilter(float phase,float width)
            {
                float w=max(.0001,.5*fwidth(phase));
                float arc=abs(frac(phase+.5)-.5);
                return (1-smoothstep(width-w,width+w,arc))*(1-smoothstep(.21,.48,w));
            }
            // Above half a pattern repeat per frame the tread can appear to
            // race backwards. Blend to its mean groove coverage as it spins.
            float treadBand(float phase,float width,float repeats)
            {
                float blend=smoothstep(.22,.75,repeats*_TreadTurns);
                return lerp(bandFilter(phase,width),2*width,blend);
            }
            half4 frag(data i):SV_Target
            {
                float3 v=normalize(_WorldSpaceCameraPos-i.wp);
                float3 n=normalize(i.normal);
                float3 l=R6LightDirection();
                float3 p=i.local.xyz;
                int surface=(int)(i.local.w+.5);
                float h=i.wp.y-unity_ObjectToWorld._m13;
                float r=length(p.yz);
                float nv=saturate(dot(n,v));
                float3 ray=reflect(-v,n);
                float atten=SampleMainLightRealtimeShadow(TransformWorldToShadowCoord(i.wp), false);
                float3 sun=_MainLightColor.rgb*(saturate(dot(n,l))*atten*(1-_Studio));
                float3 col;
                [branch] if(_Brake>.5)
                {
                    float3 enamel=lerp(float3(.027,.031,.039),float3(.40,.008,.006),_R6Club);
                    col=enamel*(.56+.32*n.y+sun*.44)+mapLight(ray,2.2)*.036;
                    if(p.x>.0576 && abs(p.z+.149)<.004) col=float3(.11,.12,.14);
                }
                else if(surface==0)
                {
                    // Moulded shoulder cuts, offset inner blocks and fine radial
                    // sidewall knurling. Tread coordinates rotate with the hub.
                    float ax=abs(p.x);
                    float t=atan2(p.z,p.y)/(2*PI);
                    float shoulder=treadBand(t*61-ax*14+sign(p.x)*.25,.060,61);
                    float block=treadBand(t*61-ax*21+.31,.044,61);
                    float tread=smoothstep(.286,.304,r);
                    float cuts=lerp(block,shoulder,smoothstep(.048,.055,ax))*tread;
                    float rib=treadBand(t*334,.165,334)*smoothstep(.274,.279,r)*(1-smoothstep(.282,.288,r));
                    float beads=bandFilter((r-.279)*240,.10)*(1-smoothstep(.002,.006,abs(r-.279)));
                    float seat=bandFilter((r-.248)*290,.12)*(1-smoothstep(.001,.004,abs(r-.248)));
                    float groove=saturate(.76*cuts+.14*rib+.25*(beads+seat));
                    float channel=(1-smoothstep(.303,.309,r))*(1-smoothstep(.056,.059,ax));
                    float ao=(1-groove)*(1-channel*.64);
                    ao*=.33+.67*smoothstep(-.31,-.235,h);
                    ao*=1-.42*smoothstep(.178,.31,h);
                    float3 room=min(1.3,mapLight(ray,3.6));
                    float rim=pow(1-nv,4);
                    float glancing=pow(saturate(dot(n,normalize(l+v))),13);
                    float3 rubber=float3(.012,.0123,.0135);
                    col=(rubber*(1.13+sun*.62+.24*n.y)+room*(.028+.074*rim)
                         +sun*(.016*glancing))*ao;
                    // Highlight the smooth raised sidewall, leaving the rough
                    // contact patch and tread blocks matte.
                    float3 sideLight=mapLight(ray,1.85);
                    float shoulderGloss=smoothstep(.237,.248,r)*(1-smoothstep(.286,.301,r));
                    col+=_R6Club*shoulderGloss*ao*(.042+.055*rim)*min(1.85,sideLight);
                    float wet=(1-_Studio)*step(.5,_R6Weather)*(1-step(2.5,_R6Weather));
                    col=lerp(col,col*.69+ao*min(1.5,sideLight)*(.063+.088*rim),wet);
                }
                else
                {
                    // A brushed face, more reflective turned lip, and dark cast
                    // sides supply depth even when the wheel is in full shade.
                    float polished=surface==2?1:surface==3 ? .66:0;
                    float blur=lerp(2.8,1.15,polished);
                    float3 room=mapLight(ray,blur);
                    float3 environment=room/(1+.56*room);
                    float face=.5+.5*n.y;
                    float fresnel=pow(1-nv,4);
                    float spec=pow(saturate(dot(n,normalize(l+v))),lerp(44,172,polished));
                    float3 neutral=float3(.98,.99,1.025);
                    float3 ambient=neutral*(.166+.188*face);
                    col=ambient*(1-.30*polished)+sun*.106;
                    col+=environment*(.33+.66*polished+.15*fresnel)+sun*(.31*spec);
                    // Bronze anodised web and a separate neutral stainless
                    // stepped lip. Keep the polished rivet heads uncoloured.
                    float bronze=_R6Club*(1-smoothstep(.210,.216,r));
                    if(surface==2 && r>.201) bronze=0;
                    float3 warm=col*float3(.38,.226,.124);
                    warm*=(.45+.82*face)*(1-.36*smoothstep(.01,.23,h));
                    warm+=environment*(.026+.116*fresnel)+sun*.059*spec;
                    warm+=float3(.11,.073,.041)*pow(saturate(ray.y),4);
                    warm+=float3(.094,.044,.016)*(.50+.79*face)*(1+.42*fresnel);
                    col=lerp(col,warm,bronze);
                    if(surface==4) col*=.236;
                    if(_R6Club<.5 && surface<=4 && p.x>.054)
                    {
                        // Porcelain-white powder coat on both the Classic web
                        // and rim. Leave the barrel, brake and fasteners bare.
                        float cavity=surface==4 ? .27 : 1;
                        float roll=surface==2 ? 1.23 : 1;
                        col=(.85+.49*face+.16*sun)*cavity*roll;
                        col+=environment*(.13+.18*fresnel)+sun*.21*spec;
                    }
                    if(_R6Club>.5 && r>.215 && surface<=4)
                    {
                        float ring=.25+.75*abs(n.y);
                        float3 shine=mapLight(ray,.82);
                        float strip=exp2(-pow(abs(ray.y+.18)*11,2));
                        float kicker=exp2(-pow(abs(ray.y-.59)*7,2));
                        col=col*(.27+.33*ring)+shine*.54/(1+shine*.27);
                        col+=float3(.88,.96,1)*(.28*strip+.35*kicker)*(.56+.44*ring);
                        float turned=.53+.47*smoothstep(.217,.223,r);
                        turned*=1-.77*(1-smoothstep(.0004,.0019,abs(r-.2258)));
                        col*=turned*(1-.46*smoothstep(.03,.251,h));
                        col+=.067*ring*(1-smoothstep(.217,.221,r));
                    }
                    if(surface==5)
                    {
                        float grind=1-.19*bandFilter(r*165,.083);
                        col=(.017+.048*environment+.017*sun)*grind;
                    }
                    if(surface==6) col=.0035+.012*environment;
                    if(surface==7) col=.66+.12*sun+.24*environment;
                    if(surface==8) col=float3(.008,.154,.49)+.06*environment;
                    if(surface==9) col=.014+.039*environment;
                    if(surface==10) col=.21+.34*face+.48*environment+.36*sun;
                    col*=.82+.18*smoothstep(.068,.094,p.x);
                    col*=1-.17*smoothstep(.11,.225,h);
                }
                // In the dark the white wheel centres pick up the changing
                // colour of individual pools of light along the circuit.
                if(_R6Night>.5 && _Studio<.5)
                {
                    float3 pool=CircuitIrradiance(i.wp);
                    float3 exposure=lerp(float3(.17,.19,.218),float3(.43,.36,.31),_R6Club)+pool*.79;
                    col*=lerp(exposure,.44+pool*.58,surface==0?1:0);
                    col+=pool*pow(saturate(ray.y),5)*(surface==0?.022:.136);
                }
                half4 result=half4(max(0,col),1);

                return result;
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex wheelShadow
            #pragma fragment wheelDepth
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection, _LightPosition;
            float4 wheelShadow(R6Vertex v) : SV_POSITION
            {
                float3 p = TransformObjectToWorld(fitWheel(v.vertex).xyz);
                float3 n = TransformObjectToWorldNormal(v.normal);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 sun = normalize(_LightPosition - p);
                #else
                float3 sun = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p,n,sun)));
            }
            half4 wheelDepth():SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex wheelDepth
            #pragma fragment wheelDepthFrag
            float4 wheelDepth(R6Vertex v):SV_POSITION { return TransformObjectToHClip(fitWheel(v.vertex).xyz); }
            half wheelDepthFrag(float4 clipPos:SV_POSITION):SV_Target { return clipPos.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex wheelNormal
            #pragma fragment wheelNormalFrag
            struct R6WheelNormal
            {
                float4 pos:SV_POSITION;
                float3 normal:TEXCOORD0;
            };
            R6WheelNormal wheelNormal(R6Vertex v)
            {
                R6WheelNormal q;
                q.pos = TransformObjectToHClip(fitWheel(v.vertex).xyz);
                q.normal = TransformObjectToWorldNormal(v.normal);
                return q;
            }
            half4 wheelNormalFrag(R6WheelNormal q):SV_Target { return half4(normalize(q.normal),0); }
            ENDHLSL
        }
    }
}

