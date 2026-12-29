using UnityEngine;
using static UnityEngine.Mathf;

namespace Redline
{
    public static partial class Coupe
    {
        const float Back=-2.058f, Nose=2.035f, FrontAxle=1.428f, RearAxle=-1.137f;
        static float Radius=>club?.342f:.352f;
        static float Sq(float x)=>x*x;
        static float Deck(float z)=>.903f-z*.024f-.055f*Sq(Max(0,z-.75f));
        static float Width(float z)=>.828f-.105f*Sq(InverseLerp(1.916f,Nose,z))
                                            -.10f*Sq(InverseLerp(-1.942f,Back,z));
        static float Side(float z,float y)
        {
            float d=Min(Abs(z-FrontAxle),Abs(z-RearAxle));
            float arch=SmoothStep(1,0,InverseLerp(.40f,.63f,d));
            float panel=SmoothStep(1,0,InverseLerp(.66f,Deck(z)-.04f,y));
            float crown=.005f*Sin(PI*Clamp01((y-.275f)/.49f));
            float crease=.002f*Exp(-Sq((y-.718f+.015f*z)/.058f));
            float nose=Width(z)+(.012f*arch-.016f)*panel+.017f*arch+crown+crease
                   -.019f*Sq(InverseLerp(.56f,.155f,y))-.056f*Sq(InverseLerp(Deck(z)-.085f,Deck(z),y));

            // The two box flares roll into the door skin beneath a single
            // shoulder. Both folds are continuous through the shut lines.
            float belt=.75f-.017f*z;
            float flared=SmoothStep(1,0,InverseLerp(.347f,.625f,d));
            float convex=1-Sq(Clamp((y-.617f)/.405f,-1,1));
            float height=SmoothStep(1,0,InverseLerp(belt-.166f,belt+.106f,y));
            float body=Width(z)-.024f+.014f*convex
                +.043f*flared*height+.0043f*Exp(-Sq((y-belt)/.041f))
                +.003f*Exp(-Sq((y-.49f+.009f*z)/.015f))
                -.022f*Sq(InverseLerp(.51f,.22f,y))
                -.058f*Sq(InverseLerp(Deck(z)-.105f,Deck(z),y));
            float side=Lerp(body,nose,SmoothStep(0,1,InverseLerp(1.78f,1.89f,z)));
            if(!club)return side;

            // Pressed wheel box. Ease only the folded edges, retaining
            // the substantially planar facets of the competition flares.
            float Fold(float x)
            {
                const float k=.10f;
                if(x<=0)return 0;
                if(x>=1)return 1;
                if(x<k)return x*x/(2*k*(1-k));
                if(x>1-k)return 1-Sq(1-x)/(2*k*(1-k));
                return (x-k*.5f)/(1-k);
            }
            float y0=.673f-.006f*z;
            float a=Fold((d+.29f*(y-.55f)-.335f)/.142f);
            float b=Fold((y-y0)/.084f);
            float blend=Clamp01(.5f*(a+b+Sqrt(Sq(a-b)+.0012f))-.005f);
            float archSkin=.892f-.007f*Sq((y-.405f)/.32f)-.013f*Sq(InverseLerp(.31f,.15f,y));
            float shut=SmoothStep(0,1,InverseLerp(1.806f,1.932f,z));
            float wide=Lerp(archSkin,side,blend);
            return Lerp(wide,side,shut)+.0022f*Exp(-Sq((y-.498f+.009f*z)/.021f));
        }
        static float Top(float x,float z)
        {
            float u=Abs(x)/Side(z,Deck(z));
            float hood=SmoothStep(0,1,InverseLerp(.83f,1.14f,z));
            float line=SmoothStep(0,1,InverseLerp(.571f,.486f,Abs(x)+.049f*(z-.92f)));
            return Deck(z)+.014f*(1-u*u)+HoodSpine(x,z)+hood*(.005f*line+.011f*Sin(PI*InverseLerp(.91f,2.03f,z))*(1-u*u));
        }

        static void Panels()
        {
            foreach(int s in new[]{-1,1})
            {
                Vector3 P(float z,float y,float outset=0)=>new(s*(Side(z,y)+outset),y,z);
                Vector3 outside=X*s;
                void Strip(float z0,float z1,int count,bool opening=false)
                {
                    float arch=(z0+z1)/2;
                    float Along(float u)=>opening?arch-Radius*Cos(PI*u):Lerp(z0,z1,u);
                    float Lower(float z)=>z<=RearAxle-Radius?.225f+.079f*SmoothStep(0,1,InverseLerp(-1.532f,Back,z)):z>=FrontAxle+Radius?.165f:.186f;
                    float Base(float u)=>opening?.31f+Radius*Sin(PI*u):Lower(Along(u));
                    // Resolve the character lines and the rolled top edge independently.
                    Grid(Paint,count,56,outside,(u,v)=>{
                        float z=Along(u);
                        return P(z,Lerp(Base(u),.68f,v));
                    });
                    Grid(Paint,count,37,outside,(u,v)=>{
                        float z=Along(u);
                        return P(z,Lerp(.68f,Deck(z),1-Sq(1-v)));
                    });
                    if(!opening)return;
                    // Narrow rolled sheet-metal return over a dark inner fender.
                    Vector3 Flare(float u,float v)
                    {
                        float r=Radius+.052f*v;
                        return P(arch-r*Cos(u*PI),.31f+r*Sin(u*PI),
                            .0006f+.007f*Sq(1-v)+.003f*Sin(PI*Sqrt(v)));
                    }
                    Grid(Paint,count,11,outside,Flare);
                    Grid(Paint,count,1,-Y+s*X*.6f,(u,v)=>Flare(u,0)-outside*.016f*v);
                    Grid(Seal,count,1,-Y,(u,v)=>Flare(u,0)-outside*(.015f+.28f*v));
                    Grid(Seal,count,1,outside,(u,v)=>new Vector3(s*.588f,Lerp(.201f,Base(u),v),Along(u)));
                    foreach(int sign in new[]{-1,1})
                    {
                        float lower=Lower(arch+sign*(Radius+.001f));
                        Grid(Paint,11,5,outside,(u,v)=>P(arch+sign*(Radius+.052f*u),Lerp(.31f,lower,v),
                            (.0006f+.007f*Sq(1-u)+.003f*Sin(PI*Sqrt(u)))*(1-v)));
                        Grid(Seal,1,1,-Z*sign,(u,v)=>P(arch+sign*Radius,Lerp(.31f,lower,v),.0076f*(1-v)-.255f*u));
                    }
                }
                Strip(Back,RearAxle-Radius,44);
                Strip(RearAxle-Radius,RearAxle+Radius,80,true);
                Strip(RearAxle+Radius,FrontAxle-Radius,126);
                Strip(FrontAxle-Radius,FrontAxle+Radius,80,true);
                Strip(FrontAxle+Radius,Nose,36);

                // A hollow rocker cover, kicks up into the front of the rear arch.
                var sill=new Vector2[]{new(.782f,.326f),new(.809f,.302f),new(.853f,.251f),
                    new(.860f,.217f),new(.853f,.192f),new(.811f,.177f),new(.69f,.184f)};
                Vector3 Sill(float u,Vector2 p)
                {
                    float z=Lerp(RearAxle+Radius,FrontAxle-Radius,u);
                    float flare=SmoothStep(1,0,InverseLerp(0,.29f,u))+.55f*SmoothStep(0,1,InverseLerp(.887f,1,u));
                    float h=InverseLerp(.18f,.326f,p.y);
                    return new(s*(p.x+.062f*h*flare),p.y+.014f*h*flare,z);
                }
                Press(sill,72,outside,Sill);
                Box(Seal,new(s*.718f,.178f,.145f),new(.208f,.039f,1.85f));
                foreach(int e in new[]{0,1})
                {
                    float z=e==0?RearAxle+Radius:FrontAxle-Radius;
                    Vector3 lined=Z*(e*2-1);
                    for(int j=1;j<sill.Length;j++)
                    {
                        var c=Sill(e,new(.77f,.228f));
                        Face(Seal,c,Sill(e,sill[j-1]),Sill(e,sill[j]),c,lined);
                    }
                    Grid(Seal,10,16,lined,(u,v)=>{
                        float h=Lerp(.173f,.32f,v);
                        float width=Max(.853f,Side(z,h)+.008f);
                        return new Vector3(s*Lerp(.61f,width,u),h,z)+lined*.0035f;
                    });
                }
                Grid(Trim,72,1,outside,(u,v)=>P(Lerp(-.337f,.825f,u),.320f+.003f*v,.0018f));
                if(club)
                {
                    // Rocker extension and a separate thin undertray blade.
                    float a=RearAxle+Radius+.002f,b=FrontAxle-Radius-.002f;
                    Pad(Trim,new(.836f*s,.154f,(a+b)*.5f),new(.106f,.088f,b-a),.011f);
                    Pad(Trim,new(.846f*s,.114f,(a+b)*.5f),new(.126f,.015f,b-a+.004f),.006f);
                    Pad(Satin,new(.889f*s,.155f,(a+b)*.5f),new(.005f,.009f,b-a-.015f),.002f);
                    Pad(Satin,new(.905f*s,.121f,(a+b)*.5f),new(.005f,.005f,b-a-.012f),.002f);
                    for(int k=0;k<=8;k++)
                    {
                        Vector3 fastener=new(.889f*s,.137f,Lerp(a+.045f,b-.045f,k*.125f));
                        Rod(Satin,fastener,fastener+outside*.002f,.004f,8);
                    }
                    Grid(Trim,72,1,outside,(u,v)=>P(Lerp(a,b,u),.482f-.009f*Lerp(a,b,u)+.003f*v,.0017f));
                }
                // Front edge of each door rolls over the horizontal shoulder.
                foreach(float a in new[]{-.351f,.85f})
                    Grid(Seal,1,82,outside,(u,v)=>{
                        float z=a+(u-.5f)*.0045f-.023f*Sin(PI*v)-Sign(a)*.022f*Sq(Max(0,1-10*v));
                        return P(z,Lerp(.321f,Deck(z)-.002f,v),.0018f);
                    });
                Pad(Seal,P(-.212f,.79f,.004f),new(.015f,.048f,.162f),.006f);
                Pad(Trim,P(-.212f,.792f,.014f),new(.018f,.032f,.156f),.007f);
                Pad(Satin,P(-.212f,.802f,.022f),new(.006f,.007f,.138f),.002f);
                Rod(Trim,P(-.274f,.728f),P(-.274f,.728f,.009f),.014f,16);
                Rod(Chrome,P(-.274f,.728f,.009f),P(-.274f,.728f,.011f),.010f,16);
                if(s==1)
                {
                    float Corner(float t)=>Sign(t)*Pow(Abs(t),.38f);
                    Grid(Trim,60,1,outside,(u,v)=>P(-1.565f+(.083f+.003f*v)*Corner(Cos(Tau*u)),
                        .66f+(.076f+.003f*v)*Corner(Sin(Tau*u)),.0016f));
                }
                Grid(Seal,1,62,Y,(u,v)=>{
                    float z=Lerp(.864f,Nose,v),x=(.663f+.004f*u)*s;
                    return new(x,Top(x,z)+.001f,z);
                });
                Grid(Trim,1,42,Y,(u,v)=>{
                    float z=Lerp(Back,-1.436f,v),x=(.652f+.004f*u)*s;
                    return new(x,Top(x,z)+.001f,z);
                });
            }
            Grid(Paint,120,224,Y,(u,v)=>{
                float z=Lerp(Back,Nose,v);
                float x=(2*u-1)*Side(z,Deck(z));
                float cabin=InverseLerp(-1.18f,-.99f,z)*InverseLerp(.80f,.645f,z)
                          *InverseLerp(.74f,.708f,Abs(x));
                return new(x,Lerp(Top(x,z),.305f,cabin),z);
            });
            Box(Seal,new(0,.269f,.09f),new(1.175f,.114f,3.87f));
            Box(Seal,new(0,.196f,.15f),new(1.60f,.076f,1.82f));
            foreach(float z in new[]{Back,Nose})
            {
                Grid(Paint,58,42,Z*Sign(z),(u,v)=>{
                    float y=Lerp(z==Back?.295f:.15f,Deck(z),v);
                    float x=(2*u-1)*Side(z,y);
                    return new Vector3(x,y+(Top(x,z)-Deck(z))*Pow(v,12),z);
                });
            }
        }

        static void TrimWork()=>Inlets();
    }
}
