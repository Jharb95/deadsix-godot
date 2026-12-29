using UnityEngine;
using static UnityEngine.Mathf;

namespace Redline
{
    public static partial class Coupe
    {
        // Local-space centers of the two rolled exhaust tips.
        internal static readonly Vector3 Outlet = new Vector3(-.4685f,.268f,-2.211f);
        internal const float OutletOffset = .0385f;

        static void TailWork()
        {
            // A continuous urethane bumper and black insert wrap into the rear
            // arches. Follow the same corner radius at the top and bottom.
            Vector3 Apron(float u,float height,float z)
            {
                u=1-u;
                float t=Abs(u*2-1);
                float turn=InverseLerp(.53f,.72f,t)*PI*.5f;
                float x=.725f*Clamp01(t/.53f)+.115f*Sin(turn);
                float side=InverseLerp(.72f,1,t);
                float dz=.019f*Sq(Min(1,t/.53f))+.128f*(1-Cos(turn));
                float d=z+2.175f;
                float taper=.18f+.64f*SmoothStep(1,0,InverseLerp(.19f,.214f,height));
                x-=d*Sin(turn)*taper;
                x+=(club?.060f:.031f)*Sq(side);
                float lift=(.049f-.036f*side)*InverseLerp(.393f,.196f,height);
                return new(Sign(u-.5f)*x,height-.013f*x*x+lift,Lerp(z+dz-d*(1-Cos(turn)),RearAxle-Radius,side));
            }
            var apron=new Vector2[]{
                new(.19f,-1.954f),new(.214f,-2.142f),new(.227f,-2.143f),
                new(.242f,-2.096f),new(.358f,-2.148f),new(.373f,-2.165f),
                new(.458f,-2.176f),new(.501f,-2.176f),new(.536f,-2.158f),
                new(.546f,-2.119f),new(.546f,-2.066f),new(.555f,-2.066f)};
            Press(apron,156,Vector3.zero,(u,p)=>Apron(u,p.x,p.y));
            Grid(Trim,180,8,Vector3.zero,(u,v)=>Apron(u,.465f+.031f*v,-2.178f-.004f*Sin(v*PI)));
            Grid(Seal,180,1,Vector3.zero,(u,v)=>Apron(u,.538f+.006f*v,-2.150f));
            Pad(Trim,new(.395f,.302f,-2.132f),new(.129f,.046f,.016f),.007f);
            Pad(Satin,new(.395f,.307f,-2.139f),new(.101f,.013f,.009f),.004f);

            // Lower tailgate panel with a pressed recess, painted to match.
            float Sweep(float x)=>.041f*x*x+.130f*Sq(InverseLerp(.625f,.834f,Abs(x)));
            Grid(Paint,136,54,-Z,(u,v)=>{
                float x=.833f*(2*u-1), y=Lerp(.51f,.791f,v);
                float recess=SmoothStep(1,0,InverseLerp(.260f,.320f,Abs(x)))
                    *SmoothStep(0,1,InverseLerp(.549f,.586f,y))
                    *SmoothStep(1,0,InverseLerp(.770f,.79f,y));
                return new Vector3(x,y-.014f*x*x,-2.087f+Sweep(x)+.023f*recess);
            });
            var trunk=new Vector2[]{new(.777f,-2.072f),new(.791f,-2.111f),
                new(.91f,-2.111f),new(.944f,-2.105f),new(.965f,-2.08f),new(.97f,-2.024f),new(.947f,-1.91f)};
            Press(trunk,120,-Z,(u,p)=>{
                float x=.833f*(2*u-1);
                return new Vector3(x,p.x-.020f*x*x-.025f*Sq(InverseLerp(.681f,.83f,Abs(x))),p.y+Sweep(x));
            });
            Grid(Trim,69,1,-Z,(u,v)=>{
                float x=.654f*(2*u-1);
                return new(x,.787f-.014f*x*x+v*.004f,-2.111f+Sweep(x));
            });
            Pad(Seal,new(0,.777f,-2.106f),new(.085f,.021f,.019f),.007f);
            Rod(Chrome,new(0,.777f,-2.112f),new(0,.777f,-2.117f),.009f,16);
            Registration();

            foreach(int s in new[]{-1,1})
            {
                Grid(Trim,1,16,-Z,(u,v)=>{
                    float x=.654f+u*.004f;
                    return new(s*x,Lerp(.778f,.945f,v),-2.113f+Sweep(x));
                });
                // A common perimeter gasket surrounds eight moulded lens cells.
                void Lens(int mat,float from,float to,float lower,float upper,float inset=0)
                {
                    Grid(mat,Max(8,CeilToInt(200*(to-from))),9,-Z+s*X*.45f,(u,v)=>{
                        float x=Lerp(from,to,u);
                        float crown=mat==Seal?0:.0024f*Sin(PI*v)+.0018f*Sin(PI*u);
                        return new(s*x,Lerp(lower,upper,v)-.015f*x*x,
                            -2.112f+.053f*x*x+.106f*Sq(InverseLerp(.69f,.844f,x))+inset-crown);
                    });
                }
                // Moulded side wrap and rear corners close the space between the
                // horizontal deck seam, rear lamp assembly and bumper cap.
                Grid(Paint,24,30,X*s,(u,v)=>{
                    float y=.524f+.404f*v;
                    float z=Lerp(-2.007f,-1.826f,u);
                    return new(s*Lerp(.832f-.033f*Sq(InverseLerp(.827f,.928f,y)),Side(z,y)-.004f,u),y,z);
                });
                Grid(Paint,26,16,-Z,(u,v)=>{
                    float x=Lerp(.683f,.834f,u);
                    return new(s*x,.512f+.079f*v,-2.088f+.052f*x*x+.049f*Sq(u));
                });
                Grid(Seal,4,10,X*s,(u,v)=>new(s*.837f,.58f+.183f*v,-1.988f+.048f*u));
                Grid(Amber,12,10,X*s,(u,v)=>new(s*(.838f+.0015f*Sin(PI*v)),.591f+.164f*v,-1.986f+.039f*u));
                Grid(Paint,8,12,-Z,(u,v)=>new(s*Lerp(.795f,.833f,u),.539f+.047f*v,-2.025f+.039f*u));
                Lens(Seal,.301f,.842f,.589f,.776f,.004f);
                Lens(Reverse,.311f,.396f,.601f,.765f);
                for(int i=0;i<3;i++)
                {
                    float x=.4f+.10f*i;
                    Lens(Tail,x,x+.098f,.683f,.765f);
                    Lens(Brake,x,x+.098f,.601f,.681f);
                }
                Lens(Amber,.702f,.836f,.601f,.765f);
                Lens(Trim,.301f,.838f,.765f,.772f,-.0005f);
                Lens(Trim,.301f,.839f,.592f,.6f,-.0005f);
                if(club)continue;
                // Broad swept, slightly splayed side supports. Black trailing blade.
                Vector2[] flank={new(.937f,-2.082f),new(1.091f,-2.091f),new(1.114f,-2.069f),
                    new(1.111f,-1.943f),new(1.100f,-1.908f),new(.941f,-1.757f)};
                Vector3 Wing(int i,float x)=>new(s*(x+.255f*(1.11f-flank[i].x)),flank[i].x,flank[i].y);
                for(int i=0;i<flank.Length;i++)
                {
                    int next=(i+1)%flank.Length;
                    var d=flank[next]-flank[i];
                    Face(Paint,Wing(i,.60f),Wing(i,.680f),Wing(next,.680f),Wing(next,.60f),Y*d.y-Z*d.x);
                    foreach(int side in new[]{-1,1})
                    {
                        float x=.640f+side*.040f;
                        var center=new Vector3(s*(x+.255f*.086f),1.024f,-1.984f);
                        Face(Paint,center,Wing(i,x),Wing(next,x),center,X*side*s);
                    }
                }
            }
            if(club) CompetitionWing();
            else
            {
                Pad(Paint,new(0,1.088f,-1.988f),new(1.261f,.045f,.170f),.012f);
                Pad(Trim,new(0,1.113f,-2.031f),new(1.336f,.029f,.148f),.009f);
                Block(Trim,new(0,1.130f,-2.094f),X*.659f,Y*.010f,Z*.022f-Y*.009f);
            }
            // Slanted metal deck-lid lettering and inlaid enamel stripes.
            Vector3 Badge(float x,float y)
            {
                float a=.411f+.16f*x+.014f*y;
                return new Vector3(a,.841f+.047f*y,-2.115f+Sweep(a));
            }
            void Stroke(int m,float x,float y,float x1,float y1,float w)
            {
                Vector3 a=Badge(x,y),b=Badge(x1,y1);
                var half=(b-a)*.5f;
                Block(m,(a+b)*.5f,half,Vector3.Cross(half,Z).normalized*w,Z*.002f);
            }
            for(int i=0;i<3;i++)
                Stroke(i==0?Blue:i==1?Steel:Caliper,.043f+.084f*i,0,.043f+.084f*i,1,.0061f);
            Stroke(Chrome,.31f,0,.31f,1,.0059f);
            Stroke(Chrome,.299f,.97f,.457f,.30f,.0059f);
            Stroke(Chrome,.457f,.30f,.609f,.97f,.0059f);
            Stroke(Chrome,.606f,1,.606f,0,.0059f);
            foreach(float y in new[]{.074f,.5f,.926f})Stroke(Chrome,.705f,y,.951f,y,.0041f);
            Stroke(Chrome,.945f,.11f,.945f,.89f,.0052f);
            Pad(Cavity,new(-.472f,.275f,-2.131f),new(.218f,.096f,.029f),.012f);
            foreach(float x in new[]{Outlet.x+OutletOffset,Outlet.x-OutletOffset})
            {
                // Rolled stainless outlet with a dark, hollow inner wall.
                void Tube(int metal,float r0,float z0,float r1,float z1)
                    =>Grid(metal,36,1,Vector3.zero,(u,v)=>{
                        float r=Lerp(r0,r1,v);
                        return new Vector3(x+r*Cos(Tau*u),Outlet.y+r*Sin(Tau*u),Lerp(z0,z1,v));
                    });
                Tube(Chrome,.035f,-2.209f,.035f,-2.046f);
                Tube(Chrome,.034f,Outlet.z,.035f,-2.209f);
                Tube(Chrome,.031f,Outlet.z,.034f,Outlet.z);
                Tube(Steel,.030f,-2.205f,.031f,Outlet.z);
                Tube(Seal,.030f,-2.162f,.030f,-2.205f);
                Tube(Cavity,0,-2.163f,.030f,-2.163f);
            }
        }

        static void CompetitionWing()
        {
            // A cambered airfoil with separate endplates and two swept brackets.
            Vector3 Foil(float u,float v,float side)
            {
                float x=.834f*(2*u-1);
                float rise=.016f*Sq(v)-.009f*Sin(PI*v);
                float thickness=.018f*Sqrt(Max(0,1-Sq(2*v-1)))*(1.24f-.68f*v);
                return new(x,1.164f+rise+side*thickness+.006f*x*x,-1.951f-.213f*v);
            }
            Grid(Trim,64,28,Y,(u,v)=>Foil(u,v,1));
            Grid(Trim,64,28,-Y,(u,v)=>Foil(u,v,-1));
            Block(Trim,new(0,1.184f,-2.161f),X*.827f,Y*.008f-Z*.001f,Z*.004f);
            foreach(int s in new[]{-1,1})
            {
                Pad(Trim,new(.618f*s,.964f,-1.998f),new(.067f,.032f,.145f),.006f);
                Block(Trim,new(.618f*s,1.061f,-2.028f),X*.010f,Y*.105f-Z*.038f,Z*.039f);
                Rod(Satin,new(.618f*s,.969f,-1.952f),new(.618f*s,1.155f,-2.040f),.008f,12);
                for(int j=-1;j<=1;j+=2)
                {
                    Vector3 stud=new(.628f*s,1.127f,-2.048f+.021f*j);
                    Rod(Steel,stud,stud+s*.002f*X,.006f,8);
                }
                Pad(Trim,new(.834f*s,1.165f,-2.063f),new(.011f,.108f,.247f),.0048f);
                for(int j=-1;j<=1;j+=2)
                {
                    Vector3 stud=new(.839f*s,1.163f+.006f*j,-2.063f-.054f*j);
                    Rod(Steel,stud,stud+s*.002f*X,.004f,8);
                }
            }
        }
    }
}
