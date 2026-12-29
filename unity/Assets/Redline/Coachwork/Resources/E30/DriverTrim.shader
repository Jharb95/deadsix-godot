Shader "Redline/Driver trim"
{
    Properties
    {
        _MainTex ("Scale ink", 2D) = "black" {}
        _Finish ("Material", Float) = 0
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
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "R6Light.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float _Finish;
            struct interpolator
            {
                float4 pos : SV_POSITION;
                float3 local : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 wp : TEXCOORD2;
            };
            interpolator vert(R6Vertex v)
            {
                interpolator o;
                o.pos=TransformObjectToHClip(v.vertex.xyz);
                o.local=v.vertex.xyz;
                o.normal=TransformObjectToWorldNormal(v.normal);
                o.wp=TransformObjectToWorld(v.vertex.xyz);
                return o;
            }
            float hash(float3 p)
            {
                p=frac(p*.1031);
                p+=dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }
            float grain(float3 p)
            {
                float3 c=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(lerp(hash(c),hash(c+float3(1,0,0)),f.x),
                                 lerp(hash(c+float3(0,1,0)),hash(c+float3(1,1,0)),f.x),f.y),
                            lerp(lerp(hash(c+float3(0,0,1)),hash(c+float3(1,0,1)),f.x),
                                 lerp(hash(c+float3(0,1,1)),hash(c+float3(1,1,1)),f.x),f.y),f.z)-.5;
            }
            float4 frag(interpolator i):SV_Target
            {
                float3 v=normalize(_WorldSpaceCameraPos-i.wp);
                float3 n=normalize(i.normal);
                float3 p=i.local;
                float facing=saturate(dot(v,n));
                float edge=pow(1-facing,3);
                float top=saturate(n.y*.82+.18);
                float3 sun=_MainLightColor.rgb*saturate(dot(n,R6LightDirection()));
                if(_Finish>5.5)
                {
                    // Cut the cloth along the seat and door axes so its fine
                    // weave stays anchored as the car moves. Fade before aliasing.
                    float2 uv=abs(p.x)>.60 ? float2(p.z,p.y) : float2(p.x,p.y+p.z);
                    float2 cell=uv*float2(360,540);
                    float warp=sin(6.28318*cell.x)*sin(6.28318*cell.y);
                    float band=frac((uv.x-.105*uv.y)*12);
                    float aa=max(.002,fwidth(band));
                    float stripe=1-smoothstep(.013,.016+aa,abs(band-.5));
                    float3 yarn=band<.49 ? float3(.08,.24,.38) :
                        (band<.51 ? float3(.04,.07,.17) : float3(.44,.04,.028));
                    float3 weave=lerp(float3(.050,.055,.063),float3(.028,.032,.038),_R6Club);
                    weave=lerp(weave,yarn,stripe*(1-smoothstep(.022,.21,aa)));
                    weave*=1+.29*warp*(1-smoothstep(.21,.79,length(fwidth(cell))));
                    float3 colour=_Finish>6.5 ? float3(.149,.147,.139) : weave;
                    // Low in the cabin the seats and door pockets sit in shadow.
                    float cover=smoothstep(.42,.93,p.y);
                    float3 key=normalize(float3(-.55,.85,.36));
                    float rim=pow(saturate(dot(n,normalize(key+v))),8);
                    colour*=lerp(.62,1,cover)*(.76+.33*saturate(dot(n,key)));
                    colour+=float3(.012,.015,.018)*rim;
                    colour*=.54+.57*top+.21*sun+.30*edge;
                    return float4(colour*lerp(1,float3(.15,.21,.29),_R6Night),1);
                }
                if(_Finish>4.5) return float4(.44+.18*top+.10*sun,1);
                if(_Finish>3.5) return float4(lerp(float3(.31,.30,.27),float3(.95,.26,.047),_R6Headlights),1);
                if(_Finish>2.5) return float4(lerp(float3(.92,.044,.009),float3(1.75,.079,.009),_R6Headlights),1);
                if(_Finish>1.5)
                {
                    // The printed scale stays fixed in chassis space. A low
                    // contrast reflection slides across its cover as eyes move.
                    float dial=step(-.365,p.x);
                    float2 uv=(p.xy-float2(lerp(-.435,-.295,dial),.984))/.057;
                    float r=length(uv);
                    float2 sampleUV=uv*.5+.5;
                    sampleUV.x=(sampleUV.x+dial)*.5;
                    float3 ink=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,sampleUV).rgb;
                    float3 ivory=lerp(float3(.76,.72,.62),float3(1.25,.335,.06),_R6Headlights);
                    float3 markings=ink.r*ivory+ink.g*float3(.75,.018,.003)+ink.b*.12;
                    float bevel=smoothstep(.79,1,r);
                    float reflection=saturate(.60+.65*uv.y-.17*uv.x+.19*reflect(-v,n).x);
                    float3 glass=float3(.009,.010,.013)*(1-.64*bevel)
                        +float3(.010,.014,.019)*reflection*reflection;
                    float filament=lerp(1,lerp(.17,.82,_R6Headlights),_R6Night);
                    return float4(glass*(1-.55*_R6Night)+markings*filament*(1-.28*bevel),1);
                }
                // Broad sheen of a padded fascia, with highlights broken up
                // by millimetre-scale grain and filtered out at chase distance.
                float leather=step(.5,_Finish);
                float3 uvw=p*lerp(950,1220,leather);
                float fade=1-smoothstep(.54,1.75,length(fwidth(uvw)));
                float roughness=grain(uvw)*fade;
                float3 base=lerp(float3(.013,.014,.016),float3(.010,.0105,.011),leather);
                float3 bounce=base*(.68+top*.90)+sun*.008;
                float3 sheen=(float3(.044,.047,.055)*edge+.007*top*top)*(1+.45*leather);
                float3 col=(bounce+sheen)*(1+roughness*.48);
                // Soft daylight reflected from the side glazing on rolled trim.
                float3 lightDir=normalize(float3(-.84,.68,.22));
                float windowGlint=pow(saturate(dot(normalize(v+lightDir),n)),12);
                float cabin=step(.26,p.y);
                col+=cabin*float3(.019,.021,.025)*windowGlint;
                col*=lerp(1,.72+.28*smoothstep(.39,.82,p.y),cabin);
                // Amber instrument light picks up the column and the edge
                // of the binnacle without lighting the entire dashboard.
                float2 dash=(p.xy-float2(-.365,.984))*float2(4.8,7.1);
                float falloff=leather>.5?.45:exp2(-dot(dash,dash));
                col*=lerp(1,float3(.21,.28,.40),_R6Night);
                col+=float3(.025,.0054,.0011)*_R6Headlights*_R6Night*falloff*(.34+.66*edge);
                // The Club trim carries a leather alignment stripe at twelve.
                if(leather>.5 && p.y>.141 && p.y<.20 && abs(p.x)<.004 && abs(p.z)<.021 && _R6Club>.5)
                    col=col*float3(8,.42,.30)+float3(.11,.004,.003);
                return float4(col,1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}

