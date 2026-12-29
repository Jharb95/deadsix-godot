Shader "Redline/Enamel GT"
{
    Properties
    {
        _Color ("Pigment", Color) = (0.97,0.04,0.03,1)
        _Glossiness ("Clear coat", Range(0,1)) = 0.88
        _Metallic ("Aluminium fraction", Range(0,1)) = 0.12
        _Lens ("Lens profile", Float) = 0
        [HDR] _EmissionColor ("Filament",Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "COAT"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "R6Light.hlsl"

            float4 _Color, _EmissionColor;
            float _Metallic, _Glossiness, _Lens;
            struct interpolator
            {
                float4 pos : SV_POSITION;
                float3 wp : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 local : TEXCOORD2;

            };
            interpolator vert(R6Vertex v)
            {
                interpolator o;
                o.pos=TransformObjectToHClip(v.vertex.xyz);
                o.wp=TransformObjectToWorld(v.vertex.xyz);
                o.normal=TransformObjectToWorldNormal(v.normal);
                o.local=v.vertex.xyz;

                return o;
            }
            float3 sky(float3 direction,float level)
            {
                return R6Probe(direction,level);
            }

            // Isotropic GGX distribution and Smith visibility for the two layers.
            float glint(float NoH,float NoV,float NoL,float roughness)
            {
                float a2=roughness*roughness;
                float denom=NoH*NoH*(a2-1)+1;
                float visibility=.5/max(.07,NoL*sqrt(NoV*NoV*(1-a2)+a2)
                                    +NoV*sqrt(NoL*NoL*(1-a2)+a2));
                return a2*visibility/(PI*denom*denom);
            }
            float hash(float3 p)
            {
                p=frac(p*.1031);
                p+=dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }
            float micrograin(float3 p)
            {
                float3 a=floor(p),f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(lerp(hash(a),hash(a+float3(1,0,0)),f.x),
                                 lerp(hash(a+float3(0,1,0)),hash(a+float3(1,1,0)),f.x),f.y),
                            lerp(lerp(hash(a+float3(0,0,1)),hash(a+float3(1,0,1)),f.x),
                                 lerp(hash(a+float3(0,1,1)),hash(a+1),f.x),f.y),f.z)-.5;
            }
            float rib(float p)
            {
                float attenuation=1-smoothstep(.25,.8,fwidth(p));
                return .5+.5*cos(6.283185*p)*attenuation;
            }
            half4 frag(interpolator i):SV_Target
            {
                float3 p=i.local;
                float3 n=normalize(i.normal);
                float3 v=normalize(_WorldSpaceCameraPos.xyz-i.wp);
                float3 l=R6LightDirection();
                float3 h=normalize(l+v);
                float3 albedo=_Color.rgb;
                float3 emission=0;
                float3 axis=TransformObjectToWorldNormal(float3(1,0,0));
                float3 top=TransformObjectToWorldNormal(float3(0,1,0));
                float ao=1;
                float metallic=_Metallic;
                float3 pole=0;
                if(_R6Night>.5 && _Studio<.5)pole=CircuitIrradiance(i.wp);
                [branch] if(_Lens>5.5)
                {
                    // Polished surrounds, lettering and the rolled exhaust ends.
                    // Soften cubemap detail once a bright trim strip is subpixel.
                    float3 ray=reflect(-v,n);
                    float mip=.78+1.1*smoothstep(.06,.86,length(fwidth(n)));
                    float3 reflection=sky(ray,mip);
                    float height=dot(ray,top);
                    float strip=exp2(-pow(abs(height-.31)*19,2));
                    float edge=pow(1-saturate(dot(v,n)),3);
                    float shine=pow(saturate(dot(n,h)),145);
                    float3 bright=lerp(float3(.25,.28,.32),float3(.038,.051,.084),_R6Night);
                    float3 silver=bright*(.68+.45*height+.71*edge+1.6*strip);
                    silver+=reflection*(.38+.34*edge)+pole*(.18+.48*strip)+_MainLightColor.rgb*shine*.84;
                    float nearLight=exp2(-pow(abs(abs(p.x)-.64)*4,2));
                    silver+=float3(1,.77,.45)*_R6Headlights*smoothstep(2,2.08,p.z)*(.046+.18*nearLight);
                    half4 chrome=half4(silver,1);

                    return chrome;
                }
                [branch] if(_Lens>4.5)
                {
                    // Folded black edge, directional retroreflective enamel
                    // and twin warm light pools from the number plate housings.
                    float2 edge=abs(p.xy-float2(0,.672))-float2(.213,.0425);
                    float d=length(max(edge,0))+min(0,max(edge.x,edge.y));
                    float aa=max(.00045,fwidth(d)*.62);
                    float border=smoothstep(.004-aa,.004+aa,d)*(1-smoothstep(.008-aa,.008+aa,d));
                    float2 uv=(float2(abs(p.x),p.y)-float2(.147,.744))*float2(10,9);
                    float localLight=exp2(-dot(uv,uv)*1.38);
                    float sunlit=saturate(dot(n,l));
                    float direct=SampleMainLightRealtimeShadow(TransformWorldToShadowCoord(i.wp), false);
                    float3 illumination=.12+max(0,SampleSH(n))*.64+_MainLightColor.rgb*direct*sunlit*.44;
                    illumination=lerp(illumination,.46,_Studio);
                    illumination+=pole*.35+float3(1,.76,.42)*_R6Headlights*(.06+.58*localLight);
                    float3 face=albedo*illumination*(1-.96*border);
                    half4 plate=half4(face,1);

                    return plate;
                }
                [branch] if(_Lens>3.5)
                {
                    // Clear-coated twill only on composite exterior trim.
                    float mask=_R6Club*max(1-smoothstep(.159,.17,p.y),step(1.072,p.y)*step(p.z,-1.69));
                    float2 uv=float2(p.x+p.z,p.y*1.3)*185;
                    float phase=frac((floor(uv.x)+floor(uv.y))*.25);
                    float tow=rib(phase<.5?uv.x:uv.y);
                    float3 reflected=reflect(-v,n);
                    float graze=pow(1-saturate(dot(n,v)),5);
                    float3 light=sky(reflected,1.24);
                    float3 weave=lerp(.0034,.006+.022*tow,mask);
                    float3 result=weave*(.72+.35*n.y)+light*(.024+.20*graze);
                    result+=mask*lerp(.21,.038,_R6Night)*exp2(-pow(abs(reflected.y-.18)*31,2));
                    result+=pole*(.01+.12*graze);
                    result+=_R6Night*float3(.012,.018,.029)*saturate(.35+.65*reflected.y);
                    half4 composite=half4(result,1);

                    return composite;
                }
                [branch] if(_Lens>2.5)
                {
                    // Recesses are shielded from sky light by the valance.
                    float slots=.58+.42*rib(p.x*69)*rib(p.y*120);
                    half4 grille=half4(float3(.0045,.0053,.0067)*slots,1);

                    return grille;
                }
                float rain=step(1.5,_R6Weather)*(1-step(2.5,_R6Weather))*(1-_Studio);
                float4 beads=0;
                [branch] if(rain>.5)
                {
                    float side=abs(dot(n,axis));
                    float2 panel=side>.76?p.zy:float2(p.x,p.y-.84*abs(p.z));
                    beads=WaterBeads(panel,44,1-saturate(dot(n,top)),1);
                    beads+=WaterBeads(panel+.042,103,.28,1);
                    float3 tilt=side>.76?TransformObjectToWorldNormal(float3(0,0,1)):axis;
                    float3 fall=normalize(top-TransformObjectToWorldNormal(float3(0,0,1))*.84*sign(p.z));
                    float3 delta=beads.x*tilt+beads.y*fall;
                    n=normalize(n+.54*(delta-dot(delta,n)*n));
                }
                [branch] if(_Lens<.5)
                {
                    // The fine flake and paint texture are fixed to the panel.
                    // Attenuate them before their projected size drops below a pixel.
                    float fine=1-smoothstep(.001,.012,length(fwidth(p)));
                    float grain=micrograin(p*95);
                    float coarse=micrograin(p*22);
                    n=normalize(n+(axis*grain+top*coarse)*(.001+.003*fine));
                    albedo*=1+grain*.034*fine;
                    ao=.57+.43*smoothstep(.08,.62,p.y);
                    float edge=min(abs(p.z-1.428),abs(p.z+1.137));
                    float arch=length(float2(edge,max(p.y-.31,0)));
                    ao*=1-.18*(1-smoothstep(.345,.408,arch))*smoothstep(.68,.82,abs(p.x));
                    ao*=1-.30*(1-smoothstep(.12,.27,abs(p.z+2.0)))*saturate((1.05-p.y)*8)*smoothstep(.8,.92,p.y);
                }
                else if(_Lens<1.5)
                {
                    // Pressed glass over a deep silver reflector. Evaluate the
                    // flutes in the tilted lamp frame to keep the bezel concentric.
                    float ax=abs(p.x);
                    float inner=ax<.55?1:0;
                    float3 center=inner>0?float3(.459,.675,2.099):float3(.637,.669,2.078);
                    float angle=inner>0?.119:.168;
                    float3 forward=TransformObjectToWorldNormal(float3(0,0,1));
                    float3 across=axis*sign(p.x)*cos(angle)-forward*sin(angle);
                    float2 pt=float2((ax-center.x)*cos(angle)-(p.z-center.z)*sin(angle),p.y-center.y)/.069;
                    float rad=length(pt);
                    float2 gaze=float2(dot(v,across),dot(v,top));
                    float2 q=pt+gaze*(.34*(1-rad*rad));
                    float r=length(q);
                    float2 dir=q/max(.001,r);
                    float az=atan2(q.y,q.x+.00001)/6.2831853;
                    float fluting=lerp(15,22,inner);
                    // Separate optical zones, with horizontal prisms below
                    // the dipped-beam cutoff. Filter sub-pixel detail at range.
                    float zone=smoothstep(.135,.15,abs(pt.y));
                    float flute=pt.x*(fluting-5*zone)+.9*pt.x*pt.y*pt.y;
                    float lines=rib(flute);
                    float edge=rib(flute+.18);
                    float steps=rib(pt.y*14+.32*pt.x*pt.x);
                    float relief=.70+.22*lines+.19*edge*edge+.09*steps;
                    float offset=.042*(edge-.5)+.012*(steps-.5);
                    n=normalize(n+across*offset+top*(.018*(steps-.5)));
                    // Moving environment in the concave dish, polished radial
                    // facets, a rolled lip and the horizontal bulb support.
                    float face=rib(az*32+.2*inner);
                    float3 dish=normalize(n-.81*(across*q.x+top*q.y)+across*offset*3);
                    float3 reflected=sky(reflect(-v,dish),1.1);
                    float horizon=smoothstep(-.06,.026,-q.y+.09*q.x+.13*(face-.5));
                    float stripe=exp2(-pow(abs(q.y+.51-.26*q.x*q.x)*25,2));
                    float rim=exp2(-pow(abs(rad-.89)*52,2));
                    float rimLine=exp2(-pow(abs(rad-.96)*87,2));
                    float mould=exp2(-pow(abs(rad-.766)*58,2));
                    float falloff=1-.79*smoothstep(.80,.99,rad);
                    float wedge=.14+.39*horizon+.14*face+.17*abs(dir.x)+.53*stripe;
                    float3 silver=(wedge*(.65+.35*rib(r*5.2))+.14*reflected)*float3(.87,.93,1);
                    float arm=(1-smoothstep(.012,.03,abs(q.x)))*step(q.y,0)*(1-smoothstep(.41,.64,r));
                    silver*=1-.72*arm;
                    float cap=1-smoothstep(.166,.182,r);
                    float bevel=exp2(-pow(abs(r-.21)*58,2));
                    silver=lerp(silver,float3(.076,.08,.084)+.43*smoothstep(-.07,.15,q.y),cap);
                    silver+=.63*bevel+.17*mould;
                    float3 tint=lerp(float3(1,1,1),float3(1,.39,.017),inner*_R6Club);
                    float3 rimLight=(.72*rim+.58*rimLine)*float3(.84,.92,1);
                    float card=exp2(-pow(abs(pt.y-.58+.18*pt.x+.16*pt.x*pt.x)*31,2))*
                        (1-smoothstep(.16,.68,abs(pt.x+.32)));
                    float flare=exp2(-pow(abs(pt.x-.73+.23*pt.y)*44,2))*(1-smoothstep(.04,.58,abs(pt.y)));
                    albedo=(silver*relief*tint*falloff+rimLight)*1.11;
                    float bulb=exp2(-r*r*20);
                    float core=exp2(-dot(q*float2(7,20),q*float2(7,20)));
                    float scatter=.84*pow(saturate(1-r),2)+.36*face*lines;
                    float field=(.14+.18*horizon+.72*bulb+2.65*core+.36*scatter)*relief;
                    float dim=lerp(1,.35,inner);
                    emission=(_EmissionColor.rgb*float3(1,.84,.75)*dim*tint*field*falloff);
                    emission+=float3(.9,.95,1)*(.59*card+.23*flare+.082*rim);
                }
                else
                {
                    // Pressure-moulded rear lamps. Evaluate the fluting on the
                    // outer lens, then parallax the bulb and silver cup behind it.
                    float x=abs(p.x);
                    float y=p.y+.015*x*x;
                    float red=step(.398,x)*(1-step(.701,x));
                    float centre=x<.5?.449:x<.60?.549:x<.7?.649:.769;
                    float2 uv=float2(x*193,y*137);
                    float2 bulb=float2((x-centre)/.049,(y-(y>.682?.724:.641))/.041);
                    if(x<.398) bulb=float2((x-.3535)/.0425,(y-.683)/.082);
                    if(x>.701) bulb=float2((x-.769)/.067,(y-.683)/.082);
                    if(p.z>0 && p.z<1.5)bulb=float2((p.z-.908)/.014,(p.y-.549)/.014);
                    if(p.z>2)bulb=float2((x-.609)/.06,(p.y-.45)/.038);
                    float bevel=max(abs(bulb.x),abs(bulb.y));
                    float frame=.23+.77*(1-smoothstep(.78,1.02,bevel));
                    float2 gaze=float2(sign(p.x)*dot(v,axis),dot(v,top));
                    float2 q=bulb-.42*gaze*saturate(1-bevel*bevel);
                    float angle=atan2(q.y,q.x+.0001)/6.2831853;
                    float r=length(q);
                    float petals=rib(22*angle+.24*bulb.y);
                    float rings=rib(7.4*r+.23*petals);
                    float lines=rib(uv.x+.11*bulb.y);
                    float emboss=rib(uv.y+.17*bulb.x);
                    float prism=.38+.29*lines+.22*emboss+.19*rings+.16*petals;
                    float fil=exp2(-dot(q*float2(5,9),q*float2(5,9)));
                    float silver=exp2(-pow(abs(r-.63)*14,2));
                    float cup=.25+.31*petals+.19*rings+.42*silver+.18*saturate(-q.y)+.77*fil;
                    float hotspot=exp2(-dot(q,q)*2.24);
                    float running=red*step(.682,y);
                    float filament=(.08+.15*cup+.63*hotspot+1.6*fil)*prism;
                    filament*=1-.32*running*step(.6,x);
                    albedo*=frame*prism*(.24+.62*cup+.16*hotspot);
                    emission=_EmissionColor.rgb*frame*filament;
                    emission+=_EmissionColor.r*float3(.075,.045,.008)*red*fil;
                    n=normalize(n+axis*sign(p.x)*((lines-.5)*.073+bulb.x*.031)+
                                top*((emboss-.5)*.059+bulb.y*.063));
                }
                float nl=saturate(dot(n,l)),nv=max(.025,saturate(dot(n,v)));
                float nh=saturate(dot(n,h)),vh=saturate(dot(v,h));
                float3 refl=reflect(-v,n);
                float atten=SampleMainLightRealtimeShadow(TransformWorldToShadowCoord(i.wp), false);
                float3 sun=_MainLightColor.rgb*atten*nl;
                float3 ambient=max(float3(.024,.025,.028),SampleSH(n));
                float f=.045+.955*pow(1-nv,5);
                float fh=.045+.955*pow(1-vh,5);
                // Broaden distant highlights by the pixel's normal variance.
                float3 deltaX=ddx(n),deltaY=ddy(n);
                float variance=min(.012,.10*(dot(deltaX,deltaX)+dot(deltaY,deltaY)));
                float rough=max(.036,lerp(.40,.32,rain)*(1-_Glossiness));
                rough=sqrt(rough*rough+variance);
                float3 env=sky(refl,.35+1.9*(1-_Glossiness)+variance*78);
                float3 blurred=sky(refl,3.9);
                // The primer scatters colored light beneath a neutral varnish.
                float3 baseLight=albedo*(ambient*.87+.47*sun)*(1-metallic*.58);
                float3 varnish=env*f*(.89+.25*_Glossiness);
                float3 spec=sun*min(16,fh*glint(nh,nv,nl,rough));
                if(_Studio>.5)
                {
                    baseLight=albedo*(.58+.38*max(0,n.y)+.25*nl);
                    spec=0;
                }
                [branch] if(_Lens<.5)
                {
                    // A solid red basecoat under a clear dielectric, with a
                    // broad key, narrow specular kicker and ground bounce.
                    float3 right=TransformObjectToWorldNormal(float3(1,0,0));
                    float height=dot(n,top);
                    float roll=dot(refl,top);
                    float side=abs(dot(n,right));
                    float falloff=.18+.40*smoothstep(-.20,.23,height)+.19*height;
                    float bounce=.055*(1-smoothstep(-.46,-.1,height));
                    float light=max(.048,falloff+bounce+.068*nl);
                    light*=.76+.24*smoothstep(.31,.78,p.y);
                    float3 outside=lerp(.078,.125,_R6Night)+ambient*.64+.34*sun+.105*blurred+pole*.84;
                    float3 red=albedo*float3(.92,.65,.88);
                    float rich=lerp(1,lerp(.83,.51,_Studio),_R6Club);
                    float contour=.66+.34*smoothstep(-.16,.32,height);
                    float litBelt=smoothstep(.60,.865,p.y);
                    float facet=smoothstep(-.02,.06,dot(n,top));
                    float bodyShade=lerp(1,.58+.30*litBelt+.15*facet,_R6Club);
                    float broadPanel=smoothstep(.18,.68,p.y)*(1-smoothstep(.7,.80,p.y));
                    bodyShade*=1-.20*broadPanel*side;
                    bodyShade+=_R6Club*_Studio*.14*(1-smoothstep(.47,.74,p.y));
                    baseLight=red*lerp(outside*contour,light.xxx,_Studio)*rich*bodyShade;
                    float band=roll+.127*dot(refl,TransformObjectToWorldNormal(float3(0,0,1)));
                    float strip=exp2(-pow(abs(band-.608)*41,2))*smoothstep(.56,.76,p.y);
                    float edge=exp2(-pow(abs(band-.825)*25,2));
                    float kick=exp2(-pow(abs(band+.31)*34,2));
                    float lightCard=(.18*strip+.075*edge+.027*kick)*(.34+.66*side);
                    float multiplier=.041+.54*pow(1-nv,5);
                    varnish=env*multiplier*lerp(.85,.34,_Studio)
                        +lightCard*lerp(.136,.72,_Studio);
                    varnish*=.55+.45*smoothstep(.06,.4,p.y);
                    float face=dot(refl,TransformObjectToWorldNormal(float3(0,0,1)));
                    float roof=exp2(-pow(abs(dot(refl,axis)+.52*face+.3*roll)*45,2));
                    float fresnel=pow(1-nv,3);
                    varnish+=_Studio*roof*(.21+fresnel)*smoothstep(.06,.26,height);
                    varnish+=.021*pow(saturate(roll),2)*(.4+fresnel);
                    varnish*=1-.62*smoothstep(.26,.53,abs(band))*side*(1-smoothstep(.52,.76,p.y));
                    
                    // Soft strips standing just above the shoulder, with a hard
                    // edge in the clear coat and warm highlights from the pits.
                    float3 dir=float3(dot(refl,axis),roll,face);
                    float3 wall=p+dir*(2.24-abs(p.x))/max(.18,abs(dir.x));
                    float3 back=p+dir*(4.20-abs(p.z))/max(.15,abs(dir.z));
                    float3 spot=0;
                    float lit=exp2(-pow(abs(wall.y-1.06-.046*wall.z)*35,2));
                    float trim=exp2(-pow(abs(wall.y-1.43-.04*wall.z)*22,2));
                    float horizon=exp2(-pow(abs(back.y-1.64+.095*back.x)*42,2));
                    float topCard=exp2(-pow(abs(dir.x-.438+.068*p.x+.046*p.z)*39,2))
                                   *smoothstep(.15,.38,roll);
                    float front=exp2(-pow(abs(dir.z-.81+.046*p.x+.032*p.y)*46,2));
                    float brightEdge=exp2(-pow(abs(roll-.34-.048*face+.047*p.z)*60,2));
                    float stripMask=1-smoothstep(3.8,5.8,abs(wall.z));
                    float upStrip=exp2(-pow(abs(dir.x-.41-.034*p.z)*38,2))*smoothstep(.12,.5,roll);
                    spot+=float3(1,.81,.64)*(.31*lit+.047*trim)*stripMask;
                    spot+=float3(.92,.93,1)*(.49*horizon+topCard*.55+.35*upStrip);
                    spot+=float3(1,.92,.87)*(.135*front+.36*brightEdge)*smoothstep(.1,.6,p.y);
                    float glaze=lerp(.5,1,smoothstep(.08,.84,p.y));
                    float coatDetail=(.36+1.92*fresnel)*glaze;
                    varnish+=spot*coatDetail*lerp(.27,1,_Studio)*lerp(.6,1,_R6Club);
                    float outsideSkin=smoothstep(.743,.832,abs(p.x));
                    float archDistance=min(abs(p.z-1.428),abs(p.z+1.137));
                    float archMask=(1-smoothstep(.39,.66,archDistance))*outsideSkin;
                    float shallow=1-smoothstep(.696,.804,p.y);
                    varnish*=1-.86*archMask*shallow;
                    float rounded=smoothstep(1.79,1.94,p.z)*smoothstep(.67,.73,abs(p.x));
                    varnish*=1-.98*rounded*(1-smoothstep(.739,.77,p.y));
                    varnish*=1-.75*outsideSkin*(1-smoothstep(.72,.81,p.y));
                    float topCrease=exp2(-pow(abs(p.y-.676+.006*p.z)*235,2));
                    float sideFace=dot(v,axis)*sign(p.x);
                    float box=topCrease*archMask*lerp(.012,.046,_R6Club);
                    varnish+=box*(.22+.78*saturate(dot(v,n)));
                    float shoulder=exp2(-pow(abs(p.y-.741+.017*p.z)*170,2));
                    varnish+=outsideSkin*shoulder*(.013+.047*sideFace)*(.54+.46*sin(p.z*4.1+sideFace*3.2));
                    // A higher lamp picks up the crown of the fender. Its
                    // highlight follows the gentle fall of the bonnet.
                    float crown=.871-.024*p.z-.052*pow(max(0,p.z-.75),2);
                    float highlight=exp2(-pow(abs(p.y-crown)*280,2));
                    float specularLine=outsideSkin*highlight*pow(saturate(sideFace+.21),2);
                    varnish+=specularLine*(.39+.29*cos(p.z*4+sideFace*5));
                    varnish+=exp2(-pow(abs(p.y-.23)*220,2))*outsideSkin*(.07+.058*sin(4*p.z-2*face));
                    float headlightBounce=exp2(-pow(abs(abs(p.x)-.637)*21,2));
                    float sillLight=exp2(-pow(abs(p.y-.525)*106,2))*smoothstep(2.04,2.13,p.z);
                    varnish+=float3(1,.74,.50)*headlightBounce*sillLight*_R6Headlights*_Studio*.285;
                    // Small pools under the rear lenses and number plate.
                    float underLamp=exp2(-pow(abs(abs(p.x)-.547)*6.9,2));
                    float ledge=smoothstep(2.075,2.154,-p.z)*(1-smoothstep(.035,.146,abs(p.y-.536)));
                    float reverse=exp2(-pow(abs(abs(p.x)-.352)*23,2));
                    float deckEdge=exp2(-pow(abs(p.y-.948+.018*p.x*p.x)*115,2))*smoothstep(1.82,2.11,-p.z);
                    varnish+=deckEdge*(.019+.049*max(0,roll));
                    varnish*=1-.14*_R6Night;
                    // Reflected pit lamps travel over the rolled shoulder and
                    // deck rim as the normal swings through the overhead arc.
                    float rolling=exp2(-pow(abs(roll-.55+.13*face)*23,2));
                    float skyBand=exp2(-pow(abs(roll-.13-.041*sideFace)*37,2));
                    varnish+=_R6Night*(.34+.66*glaze)*(float3(.034,.047,.078)*skyBand+
                        (float3(.045,.038,.027)+.26*pole)*rolling)*(.38+side+.4*rain);
                    varnish+=pole*(.034+.20*fresnel+.17*pow(saturate(roll),4));
                    varnish+=ledge*underLamp*float3(1,.009,.002)*(.073*_R6Headlights+.28*_R6StopLamps);
                    varnish+=ledge*reverse*float3(1,.89,.57)*.205*_R6ReverseLamps;
                    varnish+=ledge*float3(1,.69,.35)*.03*_R6Headlights*exp2(-pow(abs(p.x)*5,2));
                    varnish+=float3(1,.66,.30)*_R6Night*_R6Headlights*headlightBounce*sillLight*.27;
                    // Grazing ridge of the rolled arch and skirt.
                    float rim=length(float2(min(abs(p.z-1.428),abs(p.z+1.137)),p.y-.31));
                    float crease=exp2(-pow(abs(rim-lerp(.357,.347,_R6Club))*270,2))
                                *smoothstep(.318,.621,p.y)*smoothstep(.77,.84,abs(p.x));
                    varnish+=crease*(.076+.159*max(0,face));
                    float beltLine=exp2(-pow(abs(p.y-.481+.009*p.z)*415,2))*side;
                    varnish+=beltLine*.054*smoothstep(.79,.84,abs(p.x));
                    float lip=exp2(-pow(abs(p.y-.526+.002*p.x*p.x)*165,2))*smoothstep(2.01,2.15,p.z);
                    varnish+=float3(1,.78,.54)*lip*.22*(.7+.3*cos(7.5*p.x));
                    float bottom=exp2(-pow(abs(p.y-.161)*245,2))*smoothstep(2.05,2.15,p.z);
                    varnish+=bottom*(.021+.05*pow(saturate(cos(9*p.x)),4));
                    spec*=.68;
                }
                else if(_Lens<1.5)
                {
                    varnish*=.29;
                    varnish+=.051*pow(saturate(dot(n,normalize(v+top*.32))),92);
                    spec*=.16;
                }
                else
                {
                    float topEdge=exp2(-pow(abs(p.y+.015*p.x*p.x-.752)*330,2));
                    float horizon=exp2(-pow(abs(dot(refl,top)-.085)*33,2));
                    varnish*=.63;
                    varnish+=float3(.89,.92,1)*(.11*topEdge+.044*horizon)*lerp(1,.29,_R6Night);
                    varnish+=pole*.08;
                    spec*=.38;
                }
                if(rain>.5)
                {
                    float coat=.45+.55*saturate(n.y);
                    varnish+=env*(.058+.065*f)*coat;
                    varnish+=beads.w*(.10+sun*.22+pole*.33)*coat;
                    baseLight*=.90-.20*beads.z;
                }
                float3 layer=baseLight*(1-f*.78);
                float3 rgb=(layer+varnish)*ao+spec+emission;
                half4 col=half4(max(0,rgb),1);

                return col;
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}

