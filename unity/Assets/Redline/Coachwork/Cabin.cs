using UnityEngine;
using static UnityEngine.Mathf;

namespace Redline
{
    public static partial class Coupe
    {
        // The curved glazing and the roof share rails. The little radius where
        // the inclined posts turn into the roof is also carried into the glass.
        static float CabWidth(float v)=>Lerp(.751f,.608f,v)+.014f*Sin(PI*v)
            -.014f*Sq(InverseLerp(.878f,1,v));
        static float A(float v)=>Lerp(.909f,.249f,v)-.030f*Sq(InverseLerp(.836f,1,v));
        static float C(float v)=>Lerp(-1.494f,-.886f,v)+.041f*Sq(InverseLerp(.811f,1,v));
        static float Height(float v,float z)=>Lerp(Deck(z)-.014f,
            1.321f+.009f*Sin(PI*InverseLerp(C(1),A(1),z)),v)
            -.012f*Sq(InverseLerp(.847f,1,v));

        static Vector3 SideGlass(int s,float z,float v,float extra=0)
        {
            float t=InverseLerp(C(v),A(v),z);
            float bow=.012f*Sin(PI*t)*Sin(PI*v);
            return new(s*(CabWidth(v)+extra+bow),Height(v,z),z);
        }
        static Vector3 Screen(int s,float x,float v,float extra=0)
        {
            float z=s>0?A(v):C(v);
            return new Vector3(CabWidth(v)*x,Height(v,z)+(.032f+.004f*v)*(1-x*x),
                z+s*((.039f+.015f*Sin(PI*v))*(1-x*x)+extra));
        }
        static void Cabin()
        {
            foreach(int s in new[]{-1,1})
            {
                Vector3 normal=s*X;
                void SidePatch(int m,float bottom,float top,System.Func<float,float> left,
                    System.Func<float,float> right,float offset=0)
                {
                    Vector3 P(float u,float v)
                    {
                        float h=Lerp(bottom,top,v);
                        return SideGlass(s,Lerp(left(h),right(h),u),h,offset);
                    }
                    Grid(m,12,32,normal,P);
                    if(m!=Glass)Grid(m==Paint?Satin:m,12,32,-normal,P);
                }
                // Rear quarter glass, with the characteristic reverse turn
                // of the lower rear corner before it meets the belt moulding.
                float RearWindow(float h)=>C(h)+.174f+.140f*Sq(InverseLerp(.37f,.117f,h))
                    +.044f*Sq(InverseLerp(.764f,.90f,h));
                float FrontWindow(float h)=>A(h)-.066f-.053f*Sq(InverseLerp(.38f,.128f,h))
                    -.045f*Sq(InverseLerp(.784f,.90f,h));
                float B(float h)=>-.336f-.072f*h;
                SidePatch(Paint,0,.066f,C,A);
                SidePatch(Trim,.066f,.118f,C,A);
                SidePatch(Paint,.066f,.952f,C,h=>RearWindow(h)-.040f,.001f);
                SidePatch(Trim,.117f,.897f,h=>RearWindow(h)-.040f,RearWindow);
                SidePatch(Trim,.117f,.905f,h=>B(h)-.038f,h=>B(h)+.056f);
                SidePatch(Trim,.117f,.139f,RearWindow,FrontWindow);
                SidePatch(Glass,.139f,.887f,RearWindow,h=>B(h)-.038f,.0005f);
                SidePatch(Trim,.117f,.906f,FrontWindow,h=>FrontWindow(h)+.033f);
                SidePatch(Glass,.139f,.887f,h=>B(h)+.056f,FrontWindow,.0005f);
                SidePatch(Paint,.066f,.952f,h=>FrontWindow(h)+.033f,A,.001f);
                SidePatch(Trim,.887f,.946f,h=>RearWindow(h)-.040f,h=>FrontWindow(h)+.033f,.002f);
                SidePatch(Paint,.946f,1,C,A);
                SidePatch(Satin,.105f,.94f,h=>B(h)-.015f,h=>B(h)+.043f,.002f);
                SidePatch(Seal,.089f,.948f,h=>B(h)-.019f,h=>B(h)-.012f,.005f);
                SidePatch(Satin,.14f,.867f,h=>RearWindow(h)-.026f,h=>RearWindow(h)-.02f,.005f);
                SidePatch(Trim,.143f,.388f,h=>FrontWindow(h)-.132f*Sq(InverseLerp(.388f,.143f,h)),FrontWindow,.002f);
                for(int j=0;j<32;j++)
                {
                    Vector3 TrimPoint(float v)=>SideGlass(s,A(v)-.019f,v,-.016f);
                    Rod(Satin,TrimPoint(j/32f),TrimPoint((j+1)/32f),.0105f);
                    Vector3 Corner(float v)=>SideGlass(s,A(v)-.003f,v,-.001f);
                    Rod(Paint,Corner(j/32f),Corner((j+1)/32f),.0068f,16);
                }
                Rod(Seal,SideGlass(s,A(1),.982f,-.016f),SideGlass(s,C(1),.982f,-.016f),.010f);

                Vector3 end=Z*s;
                void EndPatch(int m,float left,float right,float low,float high)
                {
                    Vector3 P(float u,float v)=>Screen(s,Lerp(left,right,u),Lerp(low,high,v));
                    Grid(m,40,24,end,P);
                    if(m!=Glass)Grid(Satin,40,24,-end,P);
                }
                EndPatch(Trim,-1,1,0,.103f);
                float inner=s==1?.954f:.908f;
                EndPatch(Trim,-inner,inner,.922f,.968f);
                EndPatch(Paint,-1,1,.968f,1);
                foreach(int sign in new[]{-1,1})
                {
                    EndPatch(Paint,inner*sign,sign,.102f,.969f);
                    EndPatch(Trim,(inner-.032f)*sign,inner*sign,.102f,.922f);
                    Grid(Trim,24,8,end,(u,v)=>{
                        float x=(inner-.032f-.10f*u)*sign;
                        return Screen(s,x,Lerp(.923f,.923f-.107f*Sq(1-u),v),.002f);
                    });
                }
                float span=inner-.032f;
                EndPatch(Glass,-span,span,.103f,.922f);
                if(s<0)
                {
                    for(int j=1;j<=9;j++)
                        Grid(Satin,32,1,-Z,(u,v)=>Screen(-1,Lerp(-.865f,.865f,u),.118f+j*.079f+v*.0012f,.001f));
                }
                // The front blades are mounted separately to permit a full sweep.
                // Side seals, rolled upper rain gutter and satin light-catching edge.
                Grid(Seal,42,1,normal,(u,v)=>SideGlass(s,Lerp(C(.094f)+.278f,A(.094f)-.075f,u),.083f+v*.018f,.008f));
                Grid(Satin,42,1,normal,(u,v)=>SideGlass(s,Lerp(C(.094f)+.279f,A(.094f)-.075f,u),.097f+v*.009f,.009f));
                Grid(Trim,42,4,normal,(u,v)=>SideGlass(s,Lerp(C(.965f)+.042f,A(.965f)-.016f,u),.933f+.027f*v,.010f+.005f*Sin(PI*v)));
            }
            Vector3 Roof(float u,float v)
            {
                float x=2*u-1;
                return Vector3.Lerp(Screen(-1,x,1),Screen(1,x,1),v)+Y*(.014f-.005f*x*x)*Sin(PI*v);
            }
            Grid(Paint,48,26,Y,Roof);
            Grid(Seat,24,8,-Y,Roof);
            if(club)
            {
                // Main hoop, harness rail and triangulated rear cage. Keep
                // every tube behind the front seats and inside the greenhouse.
                Vector3 Bent(int side,float angle)=>new(side*(.503f+.089f*Cos(angle)),1.188f+.089f*Sin(angle),-.544f);
                foreach(int s in new[]{-1,1})
                {
                    Rod(Paint,new(.641f*s,.73f,-.541f),Bent(s,0),.022f,24);
                    for(int k=0;k<10;k++)
                        Rod(Paint,Bent(s,k*PI/20),Bent(s,(k+1)*PI/20),.022f,24);
                    Rod(Paint,Bent(s,PI*.5f),new(.587f*s,.87f,-1.194f),.017f,20);
                    Rod(Paint,new(.506f*s,1.26f,-.544f),new(-.581f*s,.755f,-.623f),.018f,20);
                    Rod(Trim,new(.594f*s,.947f,-.548f),new(.606f*s,.894f,-.548f),.026f,16);
                }
                Rod(Paint,Bent(-1,PI*.5f),Bent(1,PI*.5f),.022f,24);
                Rod(Paint,new(-.604f,.976f,-.570f),new(.604f,.976f,-.570f),.0175f,20);
            }
            else
            {
                var foot=Roof(.5f,.785f);
                var mast=foot+new Vector3(0,.236f,-.138f);
                Rod(Seal,foot-Y*.003f,foot+Y*.020f,.020f);
                Rod(Satin,foot,mast,.0022f);
                Rod(Satin,mast,mast+Y*.009f,.0037f);
            }
            Interior();
        }

        static void Pad(int mat,Vector3 origin,Vector3 size,float radius)
        {
            Vector3 half=.5f*size;
            Vector3 core=half-Vector3.one*radius;
            float Segment(float v,float edge)
            {
                float k=2*v-1;
                return Sign(k)*(Abs(k)<.1f?0:edge-radius+radius*(Abs(k)-.25f)/.75f);
            }
            void Rounded(Vector3 dir,Vector3 a,Vector3 b)
            {
                Grid(mat,8,8,dir,(u,v)=>{
                    Vector3 p=Vector3.Scale(dir,half)+a*Segment(u,Vector3.Dot(a,half))
                                                    +b*Segment(v,Vector3.Dot(b,half));
                    Vector3 q=Vector3.Max(-core,Vector3.Min(core,p));
                    return origin+q+(p-q).normalized*radius;
                });
            }
            foreach(int side in new[]{-1,1})
            {
                Rounded(side*X,Y,Z);
                Rounded(side*Y,X,Z);
                Rounded(side*Z,X,Y);
            }
        }
        static void Interior()
        {
            Seating();
            DoorCards();
            // Carpeted floor with a sloping toe board, firewall and rear deck.
            Box(Hide,new(0,.35f,-.173f),new(1.391f,.04f,1.796f));
            Box(Satin,new(0,.54f,.672f),new(1.405f,.375f,.116f));
            Box(Vinyl,new(0,.916f,-1.186f),new(1.422f,.071f,.403f));
            Box(Hide,new(0,.633f,-1.052f),new(1.40f,.566f,.131f));
            foreach(int side in new[]{-1,1})
            {
                float x=side*.365f;
                Pad(Hide,new(x,.377f,.307f),new(.454f,.014f,.582f),.006f);
                for(int rib=-9;rib<=9;rib++)
                    Box(Satin,new(x+rib*.019f,.385f,.42f),new(.006f,.002f,.244f));
                Block(Hide,new(x,.443f,.585f),.309f*X,.005f*Y-.005f*Z,.076f*Z+.073f*Y);
                Pad(Seal,new(x,.956f,-1.131f),new(.262f,.016f,.131f),.006f);
                for(int k=-6;k<=6;k++)Box(Satin,new(x,.965f,-1.131f+.008f*k),new(.223f,.002f,.002f));
            }
            for(int i=0;i<3;i++)
            {
                float x=-.451f+.097f*i;
                Vector3 o=new(x,i==2?.464f:.505f,.524f);
                Rod(Satin,o,new(x,.69f,.607f),.009f,8);
                Block(i==2?Hide:Seat,o,X*(i==2?.023f:.032f),Y*(i==2?.064f:.036f)+Z*.014f,Z*.008f);
                for(int k=-3;k<=3;k++)
                    Box(Seal,o+Y*((i==2?.014f:.009f)*k)+Z*(k*.0034f-.008f),new(.041f,.003f,.005f));
            }
            Box(Seal,new(0,.797f,.560f),new(1.408f,.182f,.298f));
            Box(Satin,new(0,.767f,.385f),new(.239f,.194f,.058f));
            Box(Seal,new(0,.807f,.354f),new(.215f,.064f,.021f));
            foreach(float x in new[]{-.076f,0,.076f})
            {
                var pivot=new Vector3(x,.809f,.346f);
                Rod(Seat,pivot,pivot-Z*.026f,.0243f,24);
                Box(Ivory,pivot+Y*.016f-Z*.027f,new(.0024f,.011f,.002f));
            }
            Dashboard();
            ConsoleTrim();
            Pad(Hide,new(-.086f,1.310f,.316f),new(.052f,.027f,.025f),.009f);
            Rod(Hide,new(-.086f,1.307f,.316f),new(-.086f,1.262f,.332f),.0105f,20);
            Pad(Hide,new(-.086f,1.244f,.332f),new(.224f,.071f,.026f),.012f);
            Pad(Seal,new(-.086f,1.244f,.321f),new(.212f,.061f,.014f),.006f);
            Pad(Vinyl,new(-.086f,1.206f,.325f),new(.039f,.014f,.014f),.005f);
            Grid(Mirror,1,32,-Z,(u,v)=>
            {
                float y=.052f*(v-.5f);
                float halfWidth=.0925f+Sqrt(Max(0,.005f*.005f-Sq(Max(0,Abs(y)-.021f))));
                return new Vector3(-.088f+halfWidth*(2*u-1),1.244f+y,.313f);
            });
        }

        static void Dashboard()
        {
            // The padded coaming has a short rolled overhang. Its underside
            // clears the top graduations along the driver's actual sightline.
            const float driver=-.365f;
            Pad(Vinyl,new(0,.896f,.628f),new(1.406f,.117f,.308f),.035f);
            Pad(Vinyl,new(.276f,.911f,.541f),new(.817f,.107f,.212f),.036f);
            Pad(Hide,new(.385f,.91f,.45f),new(.424f,.061f,.059f),.012f);
            Pad(Vinyl,new(driver,.881f,.480f),new(.437f,.068f,.15f),.014f);
            Pad(Seal,new(driver,.986f,.470f),new(.406f,.146f,.058f),.018f);
            Vector3 Hood(float u,float depth,float lift)
            {
                float x=2*u-1;
                float y=1.056f-.004f*x*x-.092f*Sq(InverseLerp(.68f,1,Abs(x)));
                return new(driver+.211f*x,y+lift,depth+.011f*x*x);
            }
            Grid(Vinyl,64,10,Y,(u,v)=>Hood(u,.436f+v*.197f,.017f-.101f*v*v));
            Grid(Hide,64,1,-Y,(u,v)=>Hood(u,.436f+v*.032f,0));
            Grid(Vinyl,64,10,-Z,(u,v)=>Hood(u,.436f-.0085f*Sin(PI*v),.0085f*(1+Cos(PI*v))));
            for(int s=-1;s<=1;s+=2)
            {
                Pad(Hide,new(driver+.199f*s,.935f,.494f),new(.028f,.09f,.118f),.013f);
                // The cluster sides slope continuously into the main pad.
                Grid(Vinyl,32,6,X*s,(u,v)=>
                {
                    Vector3 p=Hood(.5f+s*(.5f-.15f*v),.436f+u*.197f,.016f-.101f*u*u);
                    return Vector3.Lerp(p,new Vector3(driver+s*.212f,.933f,p.z),u*u);
                });
                Vector3 end=new(driver+.179f*s,.944f,.397f);
                Rod(Seal,new(driver,.904f,.410f),end,.008f,16);
                Rod(Hide,end,end+X*(s*.050f),.014f,24);
                for(int j=0;j<3;j++)
                    Rod(Vinyl,end+X*(s*(.036f+j*.004f)),end+X*(s*(.038f+j*.004f)),.0147f,24);
                for(int j=-1;j<=1;j++)
                    Box(Legend,end+X*.021f*s+Y*(j*.004f)-Z*.0141f,new(.009f,.0011f,.0003f));
            }
            GaugeFaces();

            void Vent(float x,float y,float z,float halfWidth)
            {
                Vector3 o=new(x,y,z);
                Pad(Hide,o+Z*.008f,new(halfWidth*2+.009f,.064f,.026f),.007f);
                Pad(Seal,o+Z*.0005f,new(halfWidth*2,.055f,.015f),.004f);
                for(int j=-3;j<=3;j++)
                    Box(Vinyl,o-Z*.008f+X*(halfWidth*.207f*j),new(.0016f,.050f,.002f));
                for(int j=-2;j<=2;j++)
                {
                    Vector3 p=o+Y*(j*.0098f)-Z*.011f;
                    Block(Vinyl,p,X*(halfWidth-.002f),Y*.0011f-Z*.0006f,Z*.003f+Y*.0004f);
                    Box(Satin,p-Z*.0034f+Y*.00045f,new(halfWidth*2-.005f,.0008f,.001f));
                }
                Vector3 tab=o+X*(halfWidth*.21f)-Z*.017f;
                Pad(Vinyl,tab,new(.020f,.007f,.008f),.002f);
                for(int j=-2;j<=2;j++)
                    Box(Seat,tab+X*(j*.003f)-Z*.004f,new(.0012f,.005f,.001f));
                Box(Steel,tab+Y*.0027f-Z*.004f,new(.015f,.0006f,.0005f));
            }
            Pad(Vinyl,new(-.636f,.936f,.467f),new(.124f,.106f,.138f),.016f);
            Vent(-.637f,.951f,.402f,.048f);
            Vent(.632f,.916f,.411f,.047f);
            Pad(Vinyl,new(0,.931f,.454f),new(.263f,.144f,.139f),.015f);
            Pad(Hide,new(0,.932f,.393f),new(.252f,.129f,.030f),.009f);
            Vent(-.054f,.959f,.379f,.048f);
            Vent(.054f,.959f,.379f,.048f);
            foreach(float x in new[]{-.114f,.114f})
            {
                Pad(Seal,new(x,.958f,.378f),new(.014f,.059f,.012f),.003f);
                for(int i=-4;i<=4;i++)
                    Box(Vinyl,new(x,.958f+.0044f*i,.369f+.0002f*i*i),new(.010f,.0024f,.004f));
                Box(Legend,new(x,.959f,.366f),new(.006f,.0015f,.001f));
            }
            Pad(Seal,new(0,.893f,.379f),new(.241f,.058f,.017f),.006f);
            for(int i=-2;i<=2;i++)
            {
                Vector3 o=new(.0415f*i,.894f,.366f);
                Pad(i==0?Caliper:Vinyl,o+Z*.001f,new(.037f,.040f,.017f),.003f);
                Vector3 p=o-Z*.008f;
                if(i==0)
                {
                    Vector3 a=p-.009f*X-.006f*Y,b=p+.009f*X-.006f*Y,c=p+.009f*Y;
                    Rod(Emboss,a,b,.00094f);Rod(Emboss,b,c,.00094f);Rod(Emboss,c,a,.00094f);
                }
                else
                {
                    Box(Seal,p-Y*.013f,new(.015f,.0039f,.001f));
                    Box(Legend,p-Y*.013f-Z*.0006f,new(.010f,.0016f,.0005f));
                    if(Abs(i)==1)
                    {
                        foreach(int s in new[]{-1,1})
                        {
                            Box(Legend,p+Y*(s*.0055f),new(.019f,.001f,.0006f));
                            Box(Legend,p+X*(s*.009f),new(.001f,.011f,.0006f));
                        }
                        for(int j=-1;j<=1;j++)
                            Block(Legend,p+X*(j*.004f),X*.00045f,Y*.0035f+X*.0008f,Z*.0003f);
                    }
                    else
                    {
                        for(int k=0;k<3;k++)
                        {
                            float t=PI*k/3;
                            Block(Legend,p,(X*Cos(t)+Y*Sin(t))*.007f,
                                (Y*Cos(t)-X*Sin(t))*.0007f,Z*.0005f);
                        }
                    }
                }
            }
        }

        static void Steering()
        {
            // Slightly flattened hand grips swell beside the thumb rests.
            Vector3 Rim(float u,float v,float bias=0)
            {
                float a=Tau*u;
                Vector3 d=Cos(a)*X+Sin(a)*Y;
                float rise=Exp(-Sq((d.y-.32f)/.125f));
                float r=.0165f+.002f*rise+bias;
                return d*(.163f-.0023f*rise+r*Cos(Tau*v))+Z*(r*1.12f*Sin(Tau*v));
            }
            Grid(Hide,156,24,Vector3.zero,(u,v)=>Rim(u,v));
            for(int i=0;i<156;i++)
            {
                int tone=i%3==0?Blue:i%3==1?Steel:Caliper;
                float a=i/156f,b=(i+1)/156f;
                Rod(Seal,Rim(a,.656f),Rim(b,.656f),.00065f,4);
                Rod(tone,Rim(a,.629f,.0002f),Rim((i+.55f)/156,.679f,.0002f),.00049f,4);
                Rod(tone,Rim((i+.6f)/156,.679f,.0002f),Rim(b,.629f,.0002f),.00042f,4);
            }
            for(int j=0;j<3;j++)
            {
                float angle=PI+j*PI*.5f;
                Vector3 d=X*Cos(angle)+Y*Sin(angle),e=X*Sin(angle)-Y*Cos(angle);
                Vector3 Point(float u,float v)
                {
                    float width=.019f+.012f*Sq(2*u-1)+.007f*Sq(u);
                    return d*(.041f+.12f*u)+e*((v*2-1)*width)
                        +Z*(.002f-.013f*Sq(2*u-1))-(j==1?0:.007f*Sin(PI*u))*Y;
                }
                Grid(Hide,28,16,Vector3.zero,(u,v)=>Point(u,.5f+.5f*Cos(Tau*v))+.015f*Sin(Tau*v)*Z);
                Grid(Vinyl,24,12,-Z,(u,v)=>Point(.08f+.78f*u,.18f+.64f*v)-Z*(.0166f-.003f*Sq(2*v-1)));
                if(j==1)
                {
                    for(int k=-1;k<=1;k++)
                        Block(k<0?Blue:k==0?Steel:Caliper,d*.079f-Z*.018f+X*(k*.005f),
                            X*.0022f,Y*.006f+X*.002f,Z*.001f);
                }
            }
            Pad(Hide,new(0,-.005f,0),new(.126f,.086f,.055f),.022f);
            Pad(Seal,new(0,-.005f,-.022f),new(.117f,.078f,.021f),.010f);
            Pad(Vinyl,new(0,-.005f,-.025f),new(.112f,.073f,.022f),.010f);
            Rod(Hide,Z*.022f,Z*.106f,.035f,36);
            Vector3 hub=-Z*.036f;
            Rod(Seal,hub,hub-Z*.0014f,.0225f,64);
            Rod(Chrome,hub-Z*.0014f,hub-Z*.002f,.0213f,64);
            Rod(Seal,hub-Z*.002f,hub-Z*.0024f,.0201f,64);
            Rod(Chrome,hub-Z*.0024f,hub-Z*.0027f,.0138f,64);
            Vector3 emblem=hub-Z*.003f;
            Vector3 Segment(int j)=>emblem+.0129f*(Sin(Tau*j/64)*X+Cos(Tau*j/64)*Y);
            for(int i=0;i<64;i++)
                Face(i/16%2==0?Emboss:Blue,emblem,Segment(i),Segment(i+1),emblem,-Z);

            // Lettering follows the curvature of the enamel band on the hub.
            void Letter(float angle,params int[] path)
            {
                Vector3 radial=Sin(angle)*X+Cos(angle)*Y;
                Vector3 across=Cos(angle)*X-Sin(angle)*Y;
                Vector3 Point(int j)=>emblem+(.0169f+.00047f*path[j+1])*radial+.00047f*path[j]*across;
                for(int j=0;j<path.Length-2;j+=2)
                {
                    Vector3 a=Point(j),b=Point(j+2),side=.00034f*Vector3.Cross(a-b,Z).normalized;
                    Face(Emboss,a+side,a-side,b-side,b+side,-Z);
                }
            }
            Letter(-.91f,-3,-4,-3,4,2,4,3,2,2,0,-3,0);
            Letter(-.91f,2,0,3,-2,2,-4,-3,-4);
            Letter(0,-4,-4,-4,4,0,-1,4,4,4,-4);
            Letter(.91f,-5,4,-3,-4,0,3,3,-4,5,4);
        }

    }
}
