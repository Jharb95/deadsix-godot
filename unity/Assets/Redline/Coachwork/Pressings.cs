using UnityEngine;
using static UnityEngine.Mathf;

namespace Redline
{
    public static partial class Coupe
    {
        // Quadratic returns around each pressed fold retain the original
        // silhouette while letting the varnish carry a continuous highlight.
        static void Press(Vector2[] section,int count,Vector3 normal,System.Func<float,Vector2,Vector3> project)
        {
            var strip=new System.Collections.Generic.List<Vector2>{section[0]};
            for(int i=1;i<section.Length-1;i++)
            {
                Vector2 pivot=section[i];
                Vector2 a=Vector2.MoveTowards(pivot,section[i-1],Min(.013f,(pivot-section[i-1]).magnitude*.36f));
                Vector2 b=Vector2.MoveTowards(pivot,section[i+1],Min(.013f,(pivot-section[i+1]).magnitude*.36f));
                for(int j=0;j<=5;j++)
                {
                    float t=j*.2f;
                    strip.Add(Vector2.Lerp(Vector2.Lerp(a,pivot,t),Vector2.Lerp(pivot,b,t),t));
                }
            }
            strip.Add(section[section.Length-1]);
            Grid(Paint,count,strip.Count-1,normal,(u,v)=>project(u,strip[RoundToInt(v*(strip.Count-1))]));
        }
        static void Inlets()
        {
            FrontBumper();
            Grille();
            foreach(int s in new[]{-1,1})
            {
                float Soft(float a)=>Sign(a)*Pow(Abs(a),.418f);
                // The mounting foot grows out of the triangular sail below the A pillar.
                Pad(Seal,new(s*.719f,.960f,.620f),new(.055f,.068f,.104f),.014f);
                Pad(Trim,new(s*.731f,.957f,.575f),new(.052f,.048f,.061f),.012f);
                Vector3 O=new(.822f*s,.982f,.517f);
                Grid(Mirror,48,1,-Z,(u,v)=>{
                    float x=.087f*Soft(Cos(Tau*u))*v;
                    return O+new Vector3(x,.050f*Soft(Sin(Tau*u))*v,.002f-s*x*.319f);
                });
                Grid(Seal,48,1,-Z,(u,v)=>{
                    float x=(.087f+v*.017f)*Soft(Cos(Tau*u));
                    return O+new Vector3(x,(.050f+v*.017f)*Soft(Sin(Tau*u)),.002f-.002f*v-s*x*.319f);
                });
            }
        }

        static void FrontBumper()
        {
            // Developed length runs across the front, around a quarter
            // ellipse and back down the wing. The centre has a shallow bow.
            const float end=1.10f;
            Vector3 Shell(float w,float y,float z,float proud=0)
            {
                float a=Abs(w),s=Sign(w);
                float widen=SmoothStep(0,.011f,InverseLerp(.378f,.397f,y))
                           -SmoothStep(0,.030f,InverseLerp(.508f,.554f,y));
                if(club)widen+=.037f*SmoothStep(0,1,InverseLerp(.79f,1.08f,a));
                float x=Min(a,.74f),angle=PI*.5f*InverseLerp(.74f,.93f,a);
                float depth=z-.063f*x*x+proud;
                x+=(.111f+widen+proud)*Sin(angle);
                depth-=.153f*(1-Cos(angle))+.013f*Sin(angle);
                float side=InverseLerp(.93f,1.074f,a);
                depth=Lerp(depth,club?1.778f:1.797f,side);
                x-=.003f*side+.067f*InverseLerp(1.074f,end,a);
                return new Vector3(s*x,y,depth);
            }
            void Panel(float a,float b,params Vector2[] profile)=>
                Press(profile,Max(4,CeilToInt((b-a)*76)),Vector3.zero,(u,p)=>Shell(Lerp(a,b,u),p.x,p.y));

            if(!club)
            {
                // Thin rubber lip on the classic air dam.
                Grid(Trim,168,8,Vector3.zero,(u,v)=>{
                    float t=PI*v;
                    return Shell(Lerp(-end,end,u),.148f-.011f*Cos(t),2.178f,.004f*Sin(t));
                });
                Grid(Trim,168,1,Y,(u,v)=>Shell(Lerp(-end,end,u),.159f,2.178f-.032f*v));
                Grid(Seal,168,1,-Y,(u,v)=>Shell(Lerp(-end,end,u),.137f,2.178f-.18f*v));
            }
            // The club apron uses the same car-side mounting points but drops
            // to a black aero lip with a longer, flatter splitter beneath it.
            void TrackApron()
            {
                float Forward(float w)=>SmoothStep(0,1,InverseLerp(.290f,.348f,Abs(w)));
                float LowerEdge(float w)=>2.145f+.026f*Forward(w);
                // A narrow return separates the two planes of the lower lip.
                Grid(Trim,208,18,Vector3.zero,(u,v)=>{
                    float w=Lerp(-end,end,u);
                    float z=LowerEdge(w)+.021f*(1-v)+.0025f*Sin(PI*v)+.004f*Sq(1-v);
                    return Shell(w,.105f+.049f*v,z,.009f*(1-v));
                });
                Grid(Trim,208,7,Vector3.zero,(u,v)=>{
                    float w=Lerp(-end,end,u);
                    return Shell(w,.154f+.005f*v,LowerEdge(w),.002f*Sin(PI*v));
                });
                Grid(Seal,208,1,-Y,(u,v)=>Shell(Lerp(-end,end,u),.096f,Lerp(2.228f,1.973f,v),.014f));
                Grid(Trim,208,8,Vector3.zero,(u,v)=>{
                    float a=v*PI;
                    return Shell(Lerp(-end,end,u),.103f-.007f*Cos(a),2.228f+.004f*Sin(a),.014f);
                });
                Grid(Trim,208,1,Y,(u,v)=>Shell(Lerp(-end,end,u),.110f,Lerp(2.228f,2.115f,v),.014f*(1-v)));
                for(int i=-8;i<=8;i++)
                {
                    float w=i*.103f;
                    Vector3 p=Shell(w,.109f,2.210f,.012f);
                    Rod(Satin,p,p+.002f*Y,.004f);
                }
                Grid(Paint,208,16,Vector3.zero,(u,v)=>{
                    float w=Lerp(-end,end,u);
                    float z=Lerp(LowerEdge(w),2.124f,v)+.002f*Sin(PI*v);
                    float edge=.010f*SmoothStep(0,1,InverseLerp(.67f,.86f,Abs(w)));
                    return Shell(w,.159f+.055f*v,z,edge*Sin(v*PI));
                });
                // Aperture lips turn inwards before meeting the honeycomb.
                void Mouth(float x,float r,float top,float back)
                {
                    Vector3 P(float u,float v,float d)
                    {
                        float round=.020f*Sq(Max(0,1-Min(v,1-v)*6));
                        float w=x+(u*2-1)*(r-d*(.012f+round));
                        float z=Lerp(2.124f,back,v);
                        return Shell(w,Lerp(.214f+.013f*d,top-.013f*d,v),z-.027f*d);
                    }
                    Grid(Cavity,24,7,Z,(u,v)=>P(u,v,1));
                    foreach(int i in new[]{0,1})
                    {
                        int s=1-i*2;
                        Grid(Paint,24,5,Y*s,(u,v)=>P(u,i,v));
                        Grid(Paint,32,5,X*s,(u,v)=>P(i,u,v));
                    }
                    int col=FloorToInt((r-.035f)/.022f);
                    int rows=x==0?8:6;
                    for(int j=0;j<rows;j++)
                    for(int i=-col;i<=col;i++)
                    {
                        float a=x+.022f*i+.011f*(j%2);
                        float h=.244f+j*(top-.274f)/(rows-1);
                        float y=InverseLerp(.214f,top,h);
                        float z=Lerp(2.124f,back,y)-.024f;
                        Grid(x==0?Satin:Trim,6,1,Z,(u,v)=>{
                            float t=Tau*u,radius=.0113f+v*.00142f;
                            return Shell(a+radius*Sin(t),h+radius*Cos(t),z+.0004f*v);
                        });
                    }
                    if(x!=0)
                    {
                        Block(Trim,new(x,.294f,2.108f-.063f*x*x),
                            X*.137f-.0173f*x*Z,Y*.005f,Z*.009f);
                    }
                }
                Mouth(0,.305f,.409f,2.159f);
                foreach(int s in new[]{-1,1})
                {
                    void Section(float lo,float hi,params Vector2[] profile)
                    {
                        // Run the taller central opening smoothly into the
                        // shorter side ducts without exposing a side seam.
                        Press(profile,CeilToInt((hi-lo)*87),Vector3.zero,(u,p)=>{
                            float w=Lerp(lo,hi,s<0?1-u:u);
                            float bevel=SmoothStep(1,0,InverseLerp(.305f,.348f,w));
                            float neck=Lerp(2.124f,2.159f,InverseLerp(.214f,.409f,p.x));
                            return Shell(s*w,p.x,Lerp(p.y,neck,bevel));
                        });
                    }
                    Section(.305f,.455f,new(.214f,2.124f),new(.374f,2.123f));
                    Section(.738f,end,new(.214f,2.124f),new(.374f,2.123f));
                    Section(.305f,end,new(.374f,2.123f),new(.382f,2.125f),new(.386f,2.158f),new(.409f,2.159f));
                    Mouth(.5965f*s,.1415f,.374f,2.123f);
                }
                HoodLouvers();
            }

            if(club)TrackApron();
            else
            {
                Panel(-end,end,new(.158f,2.165f),new(.174f,2.161f),new(.211f,2.137f));
                Panel(-end,end,new(.260f,2.110f),new(.274f,2.106f));
                Panel(-end,end,new(.369f,2.116f),new(.383f,2.117f),new(.389f,2.152f),
                    new(.401f,2.159f),new(.409f,2.159f));
            }
            Panel(-end,end,new(.492f,2.159f),new(.504f,2.158f),
                new(.512f,2.164f),new(.524f,2.164f),new(.535f,2.151f),
                new(.547f,2.084f),new(.570f,2.077f),new(.584f,2.060f));

            // Actual holes in the fascia with return walls and dark recessed grilles.
            void Well(float x,float r,float low,float high,float bottom,float top,float depth,bool turn=false)
            {
                Vector3 P(float u,float v,float d)
                {
                    float narrow=turn?.014f:.009f;
                    float w=x+(2*u-1)*(r-narrow*d);
                    return Shell(w,Lerp(low+.005f*d,high-.005f*d,v),Lerp(bottom,top,v)-depth*d);
                }
                Grid(Cavity,16,1,Z,(u,v)=>P(u,v,1));
                for(int k=0;k<2;k++)
                {
                    int side=k*2-1;
                    float step=turn?.51f:0;
                    if(turn)
                    {
                        Grid(Paint,16,1,-side*Y,(u,v)=>P(u,k,v*step));
                        Grid(Paint,1,1,-side*X,(u,v)=>P(k,u,v*step));
                    }
                    Grid(Trim,16,1,-side*Y,(u,v)=>P(u,k,Lerp(step,1,v)));
                    Grid(Trim,1,1,-side*X,(u,v)=>P(k,u,Lerp(step,1,v)));
                }
                if(turn)
                {
                    Grid(Amber,24,8,Z,(u,v)=>P(u,v,1)+Z*(.009f+.003f*Sin(PI*v)+.002f*Sin(PI*u)));
                    foreach(int s in new[]{-1,1})
                    {
                        Vector3 p=P(.5f+s*.45f,.5f,1)+Z*.015f;
                        Rod(Satin,p,p+Z*.002f,.0033f);
                    }
                }
                else if(x==0)
                {
                    foreach(int s in new[]{-1,1})
                        Block(Satin,new(s*.077f,(high+low)/2,(top+bottom)*.5f-.015f),
                            X*.004f,Y*((high-low)*.5f)+Z*((top-bottom)*.5f),Z*.011f);
                }
            }
            Panel(-.515f,.515f,new(.409f,2.159f),new(.492f,2.159f));
            foreach(int s in new[]{-1,1})
            {
                Panel(s>0?.703f:-end,s>0?end:-.703f,new(.409f,2.159f),new(.492f,2.159f));
                Well(s*.609f,.094f,.409f,.492f,2.159f,2.159f,.016f,true);
            }
            if(!club)
            {
                Well(0,.235f,.211f,.260f,2.137f,2.110f,.040f);
                Well(0,.239f,.323f,.369f,2.110f,2.116f,.048f);
                Panel(-.239f,.239f,new(.274f,2.106f),new(.323f,2.110f));
                foreach(int s in new[]{-1,1})
                {
                    void Pair(float lo,float hi,params Vector2[] profile)=>
                        Panel(s>0?lo:-hi,s>0?hi:-lo,profile);
                    Pair(.235f,end,new(.211f,2.137f),new(.260f,2.110f));
                    Pair(.239f,.515f,new(.274f,2.106f),new(.323f,2.110f),new(.369f,2.116f));
                    Pair(.729f,end,new(.274f,2.106f),new(.323f,2.110f),new(.369f,2.116f));
                    Well(s*.622f,.107f,.274f,.369f,2.106f,2.116f,.033f);
                    // Stamped knockout outline on either side of the oil cooler.
                    for(int j=0;j<2;j++)
                    {
                        Grid(Trim,12,1,Z,(u,v)=>Shell(s*(.298f+.148f*u),.280f+j*.083f+.002f*v,2.108f+.009f*j));
                        Grid(Trim,1,8,Z,(u,v)=>Shell(s*(.298f+.148f*j+.002f*u),.280f+.085f*v,2.108f+.010f*v));
                    }
                }
            }
            void Moulding(float from,float to)=>
                Grid(Trim,72,10,Vector3.zero,(u,v)=>Shell(Lerp(from,to,u),.463f+v*.029f,
                    2.159f,Min(1,Min(u,1-u)*100)*(.002f+.004f*Pow(Max(0,Sin(PI*v)),.35f))));
            if(club)
            {
                Moulding(.248f,.476f);
                Moulding(-.476f,-.248f);
                Grid(Paint,38,8,Z,(u,v)=>Shell(.468f*(u-.5f),.428f+v*.062f,
                    2.159f,.005f*Min(1,Min(u,1-u)*48)*Sin(PI*v)));
            }
            else Moulding(-.471f,.471f);
            Moulding(-1.045f,-.729f);
            Moulding(.729f,1.045f);
        }

        static void HoodLouvers()
        {
            foreach(int s in new[]{-1,1})
            {
                // Flush side indicator just behind the front flare.
                Vector3 Marker(float u,float r,float height)
                {
                    float z=.908f+r*Cos(Tau*u),y=.549f+r*Sin(Tau*u);
                    return new Vector3(s*(Side(z,y)+height),y,z);
                }
                Grid(Trim,32,1,X*s,(u,v)=>Marker(u,.018f-.003f*v,.0007f+.004f*v));
                Grid(Amber,32,7,X*s,(u,v)=>Marker(u,.015f*v,.0047f+.005f*(1-v*v)));

                // Thin recess follows the crown of the bonnet. Each slat has
                // a turned lip that catches the light independently.
                Vector3 Slot(float u,float v,float height)
                {
                    float corner=Sq(Max(0,1-1.8f*(1-Abs(v*2-1))*9));
                    float x=s*(.453f+.027f*(.5f-v)+(u*2-1)*(.116f-.012f*corner));
                    float z=1.333f+.410f*v;
                    return new Vector3(x,Top(x,z)+height,z);
                }
                Grid(Cavity,24,44,Y,(u,v)=>Slot(u,v,.0022f));
                for(int i=0;i<7;i++)
                {
                    float a=.052f+i*.132f;
                    Grid(Cavity,24,12,Y,(u,v)=>
                        Slot(.037f+.926f*u,a+v*.112f,.003f+.012f*(1-v)*SmoothStep(0,1,Min(u,1-u)*9)));
                    Grid(Trim,24,1,Y,(u,v)=>
                        Slot(.037f+.926f*u,a+v*.009f,.0034f+.012f*(1-.08f*v)*SmoothStep(0,1,Min(u,1-u)*9)));
                    Grid(Satin,24,2,-Z,(u,v)=>
                        Slot(.037f+.926f*u,a,.003f+.012f*v*SmoothStep(0,1,Min(u,1-u)*9)));
                }
                foreach(float v in new[]{.05f,.95f})
                foreach(float u in new[]{.02f,.98f})
                {
                    Vector3 p=Slot(u,v,.002f);
                    Rod(Steel,p,p+.0014f*Y,.0029f);
                }
            }
        }

        // Two shallow pressed ridges run from the base of the windscreen to
        // the outer edge of each kidney. Keep the roundel pad level on both.
        static float HoodSpine(float x,float z)
        {
            float t=InverseLerp(.960f,Nose,z);
            float r=Lerp(club?.272f:.246f,.149f,t);
            float edge=club?.020f:.028f;
            float rib=SmoothStep(1,0,InverseLerp(r-edge,r+edge,Abs(x)));
            float height=.008f+.006f*Sin(t*PI);
            return rib*height*SmoothStep(0,1,InverseLerp(.960f,1.155f,z));
        }
        static void Grille()
        {
            // Full-width curved grille, tucked behind the bonnet return.
            float TopEdge(float x)=>.764f-.026f*x*x+HoodSpine(x,Nose);
            float Depth(float x)=>2.098f-.091f*x*x;
            Vector3 HoodLip(float x,float v)
            {
                float a=Lerp(x*.912f,x,v);
                float y=Lerp(Top(x*.912f,Nose),TopEdge(x),v)+.0035f*Sin(v*PI);
                return new Vector3(a,y,Lerp(Nose,Depth(x)+.003f,v));
            }
            Grid(Paint,144,12,Y,(u,v)=>HoodLip((2*u-1)*.734f,v));
            // Continue the fender seams around the leading edge, including the
            // narrow overhang above the grille, and across the rear shut line.
            foreach(int s in new[]{-1,1})
            {
                Grid(Seal,1,12,Y,(u,v)=>{
                    float x=s*(.662f+u*.006f)/Lerp(.912f,1,v);
                    return HoodLip(x,v)+Y*.0015f;
                });
                Vector3 edge=HoodLip(s*.665f,1);
                Rod(Seal,edge+Y*.001f,edge-Y*.011f-Z*.001f,.0027f);
            }
            Grid(Seal,64,1,Y,(u,v)=>{
                float x=.665f*(2*u-1),z=.956f+.026f*(1-Sq(x/.665f))+.005f*v;
                return new Vector3(x,Top(x,z)+.0013f,z);
            });
            Grid(Seal,96,1,-Y,(u,v)=>{
                float x=(2*u-1)*.734f;
                return new(x,TopEdge(x)-.011f,Depth(x)+.001f-.012f*v);
            });
            Grid(Paint,144,3,Z,(u,v)=>{
                float x=(2*u-1)*.734f;
                return new(x,TopEdge(x)-.011f*v,Depth(x)+.003f-.002f*v*v);
            });
            Grid(Cavity,96,1,Z,(u,v)=>{
                float x=(2*u-1)*.734f;
                return new(x,Lerp(.559f,TopEdge(x)-.010f,v),Depth(x)-.010f);
            });
            Grid(Paint,96,5,Z,(u,v)=>{
                float x=(2*u-1)*.734f;
                return new(x,.541f+.028f*v,Lerp(2.115f-.067f*x*x,Depth(x),v)+.009f*Sin(v*PI));
            });
            foreach(int s in new[]{-1,1})
            {
                // Radiused fender end around the outside of the black lamp mask.
                Grid(Paint,12,30,X*s,(u,v)=>{
                    float y=.552f+v*.200f,z=Lerp(Depth(.734f),1.998f,u);
                    float x=Lerp(.734f,Side(1.998f,y),u)+.006f*Sin(PI*u);
                    return new Vector3(s*x,y,z);
                });
                // Rolled edge at each end, with a broad radius on top.
                Grid(Paint,12,60,Z,(u,v)=>{
                    float y=.566f+.177f*v;
                    float r=.007f+.033f*Sq(InverseLerp(.703f,.743f,y))+.017f*Sq(InverseLerp(.594f,.566f,y));
                    float x=.734f-r*(1-u);
                    return new(s*x,y,Depth(x)-.003f*Sq(1-u)+.002f*Sin(PI*u));
                });
                for(int i=0;i<9;i++)
                {
                    float h=.581f+i*.0204f;
                    Grid(Satin,12,5,Z,(u,v)=>{
                        float x=s*(.156f+u*.223f);
                        return new(x,h+.006f*v,Depth(x)+.0025f+.002f*Sin(PI*v));
                    });
                    Grid(Seal,12,1,Y,(u,v)=>{
                        float x=s*(.156f+u*.223f);
                        return new(x,h+.006f,Depth(x)+.0025f-.013f*v);
                    });
                }
                // Twin chrome frames around recesses with black vertical vanes.
                float Round(float x)=>Sign(x)*Pow(Abs(x),.278f);
                Vector3 Shape(float u,float offset,float dz)
                {
                    float y=Round(Sin(u*Tau));
                    float x=s*(.076f+.0035f*y)+(.064f+offset+.003f*y)*Round(Cos(u*Tau));
                    return new(x,.665f+(.086f+offset)*y,2.110f-y*.006f+dz);
                }
                Grid(Chrome,72,8,Z,(u,v)=>Shape(u,.009f*v,.0032f*Sin(v*PI)));
                Grid(Satin,72,1,Z,(u,v)=>Shape(u,-.002f*v,-.017f*v));
                Grid(Chrome,72,1,Z,(u,v)=>Shape(u,.009f+.002f*v,-.014f*v));
                for(int k=0;k<7;k++)
                {
                    float x=(.025f+.017f*k)*s;
                    Block(Satin,new(x,.666f,2.099f),X*.0026f,Y*.081f-Z*.006f+X*.003f*s,Z*.003f);
                }
            }
            // Small slanted M3 grille emblem with a black enamel backing.
            Box(Seal,new(-.238f,.667f,2.101f),new(.119f,.041f,.009f));
            for(int i=0;i<3;i++)
                Block(i==0?Blue:i==1?Steel:Caliper,new(-.193f-i*.013f,.667f,2.108f),
                    X*.0056f,Y*.014f-X*.006f,Z*.002f);
            void Stroke(float a,float b,float x,float y)
            {
                Vector3 Point(float u,float v)=>new(-.239f-.007f*(u+.21f*v),.653f+.007f*v,2.110f);
                var p=Point(a,b);var q=Point(x,y);
                Block(Chrome,(p+q)/2,Vector3.Cross(q-p,Z).normalized*.0036f,(q-p)*.5f,Z*.001f);
            }
            Stroke(0,0,0,4); Stroke(0,4,2,1); Stroke(2,1,4,4); Stroke(4,4,4,0);
            Stroke(5,4,8,4); Stroke(8,4,8,0); Stroke(5,2,8,2); Stroke(5,0,8,0);
        }
    }
}

