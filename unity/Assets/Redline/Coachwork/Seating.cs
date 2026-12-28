using UnityEngine;
using static UnityEngine.Mathf;

namespace Redline
{
    public static partial class Coupe
    {
        // Closed upholstery sections share vertices through every bend. All
        // parts are baked into the same body mesh as the cabin.
        static void Seating()
        {
            void Roll(int mat,Vector3 face,params (Vector3 p,float w,float d)[] profile)
            {
                const int n=32;
                float Round(float v)=>Sign(v)*Pow(Abs(v),.58f);
                int first=vertices.Count;
                foreach(var r in profile)
                {
                    int start=vertices.Count;
                    for(int k=0;k<n;k++)
                    {
                        float a=Tau*k/n;
                        vertices.Add(r.p+X*(r.w*Round(Cos(a)))+face*(r.d*Round(Sin(a))));
                    }
                    if(start==first)continue;
                    for(int k=0;k<n;k++)
                    {
                        int a=start+k,b=start+(k+1)%n;
                        Quad(mat,a-n,b-n,b,a,vertices[a]+vertices[b]-2*r.p);
                    }
                }
                int last=vertices.Count-n;
                Vector3 axis=face==Z?Y:Z;
                for(int k=0;k<n;k++)
                {
                    int j=(k+1)%n;
                    var bottom=profile[0].p;
                    var top=profile[profile.Length-1].p;
                    Face(mat,bottom,vertices[first+k],vertices[first+j],bottom,-axis);
                    Face(mat,top,vertices[last+k],vertices[last+j],top,axis);
                }
            }

            // A pleated insert has a recessed joint between adjacent ribs.
            // Run the welt down the same profile as the face of the cloth.
            void Insert(Vector3 a,Vector3 b,Vector3 face,float width,float crown,int ribs)
            {
                Vector3 Point(float lateral,float t,float lift)=>
                    Vector3.Lerp(a,b,t)+X*lateral+
                    face*(crown*Sin(PI*t)+lift-.008f*Pow(Abs(2*t-1),10));
                Grid(Textile,ribs*6,16,face,(u,v)=>
                    Point((2*u-1)*width,v,.0045f*Abs(Sin(u*ribs*PI))));
                foreach(int side in new[]{-1,1})
                    Grid(Piping,1,16,face,(u,v)=>Point(side*(width-.0016f*u),v,.0016f));
            }

            void Buckle(float x,float y,float z)
            {
                Vector3 p=new(x,y,z);
                Rod(Seal,p-Y*.129f-Z*.04f,p,.011f);
                Box(Satin,p,new(.028f,.060f,.047f));
                Box(Seal,p+Y*.030f,new(.027f,.004f,.045f));
                Box(Caliper,p+Y*.034f+Z*.009f,new(.023f,.007f,.020f));
            }

            foreach(int side in new[]{-1,1})
            {
                float x=side*.365f;
                foreach(int edge in new[]{-1,1})
                {
                    float track=x+.144f*edge;
                    Box(Seal,new(track,.395f,.012f),new(.036f,.05f,.455f));
                    Box(Satin,new(track,.431f,.008f),new(.028f,.036f,.41f));
                }
                Roll(Vinyl,Y,(new(x,.493f,-.226f),.162f,.035f),
                    (new(x,.497f,-.186f),.210f,.057f),(new(x,.505f,.198f),.21f,.058f),
                    (new(x,.514f,.255f),.183f,.044f),(new(x,.516f,.270f),.143f,.023f));
                Insert(new(x,.550f,-.147f),new(x,.566f,.217f),Y,.149f,.009f,7);
                Roll(Hide,Y,(new(x,.543f,.195f),.142f,.017f),
                    (new(x,.545f,.219f),.151f,.028f),(new(x,.538f,.282f),.143f,.034f),
                    (new(x,.533f,.304f),.128f,.020f));

                Roll(Hide,Z,(new(x,.494f,-.171f),.177f,.042f),
                    (new(x,.567f,-.183f),.206f,.059f),(new(x,.72f,-.217f),.201f,.060f),
                    (new(x,.964f,-.266f),.209f,.056f),(new(x,1.033f,-.279f),.192f,.056f),
                    (new(x,1.064f,-.286f),.154f,.049f),(new(x,1.071f,-.288f),.126f,.033f));
                Insert(new(x,.562f,-.120f),new(x,.996f,-.209f),Z,.143f,.009f,7);
                Roll(Vinyl,Z,(new(x,.980f,-.258f),.151f,.044f),
                    (new(x,1.002f,-.26f),.158f,.058f),(new(x,1.044f,-.271f),.135f,.049f));

                foreach(int edge in new[]{-1,1})
                {
                    float lateral=x+.173f*edge;
                    float depth=club?.021f:0;
                    Roll(Hide,Y,(new(lateral,.535f,-.184f),.041f,.046f),
                        (new(lateral,.555f,-.085f),.053f,.079f+depth),
                        (new(lateral,.558f,.128f),.054f,.072f+depth),
                        (new(lateral,.551f,.235f),.045f,.054f),
                        (new(lateral,.536f,.263f),.029f,.032f));
                    Roll(Hide,Z,(new(lateral,.538f,-.152f),.036f,.054f),
                        (new(lateral,.627f,-.148f),.048f,.084f+depth),
                        (new(lateral,.749f,-.172f),.049f,.096f+depth),
                        (new(lateral,.905f,-.213f),.058f,.088f+depth),
                        (new(lateral,.968f,-.238f),.057f,.079f),
                        (new(lateral,1.020f,-.265f),.037f,.051f),
                        (new(lateral,1.032f,-.272f),.019f,.036f));
                    float post=x+.071f*edge;
                    Rod(Satin,new(post,1.056f,-.289f),new(post,1.079f,-.289f),.015f,12);
                    Rod(Chrome,new(post,1.079f,-.289f),new(post,1.133f,-.296f),.006f,12);
                }
                Roll(Hide,Z,(new(x,1.106f,-.294f),.091f,.029f),
                    (new(x,1.117f,-.294f),.119f,.053f),
                    (new(x,1.144f,-.29f),.127f,.062f),
                    (new(x,1.205f,-.285f),.121f,.061f),
                    (new(x,1.226f,-.283f),.107f,.052f),
                    (new(x,1.235f,-.283f),.080f,.028f));
                foreach(int face in new[]{1,-1})
                    Grid(Piping,24,1,Z*face,(u,v)=>
                        new Vector3(x+.116f*(u*2-1),1.152f+v*.0016f,
                            -.2893f+face*.0627f*Pow(1-Pow(Abs(u*2-1)*.926f,3.45f),.29f)));
                // Recliner dial and the red release at the inboard hip.
                Vector3 pivot=new(side*.574f,.515f,-.133f);
                Rod(Satin,pivot-X*side*.03f,pivot+X*side*.014f,.043f,18);
                Rod(Seal,pivot+X*side*.014f,pivot+X*side*.016f,.029f,16);
                Buckle(side*.133f,.571f,-.088f);

                // Unoccupied front belt hangs from a guide at the B-pillar.
                Vector3 hanger=SideGlass(side,-.381f,.633f,-.025f);
                Box(Satin,hanger,new(.042f,.063f,.055f));
                Rod(Steel,hanger,hanger-side*X*.023f,.011f,12);
                Vector3 anchor=new(side*.599f,.419f,-.256f);
                Vector3 web=hanger-side*X*.018f-Y*.022f;
                Block(Seal,.5f*(web+anchor),.002f*X,.5f*(web-anchor),.023f*Z);
                Vector3 tongue=Vector3.Lerp(anchor,web,.535f);
                Box(Satin,tongue,new(.013f,.034f,.052f));
                Box(Steel,tongue-Y*.027f+Z*.031f,new(.006f,.036f,.018f));

                if(club)
                {
                    // Twin shoulder straps stowed over the harness bar.
                    foreach(int edge in new[]{-1,1})
                    {
                        float strap=x+edge*.096f;
                        Vector3 bar=new(strap,.997f,-.570f);
                        Vector3 shoulder=new(strap,1.075f,-.267f);
                        Vector3 tip=new(strap,1.006f,-.194f);
                        Block(Caliper,(bar+shoulder)*.5f,.025f*X,.002f*Y,(bar-shoulder)*.5f);
                        Block(Caliper,(tip+shoulder)*.5f,.025f*X,.002f*Z,(tip-shoulder)*.5f);
                        Vector3 Webbing(float t)
                        {
                            float drop=.405f*t;
                            return tip-drop*Y-edge*.038f*t*t*X+Z*(.23f*drop+.034f*t*t*t+.010f*Sin(PI*t));
                        }
                        for(int k=0;k<24;k++)
                        {
                            Vector3 p=Webbing(k/24f),q=Webbing((k+1)/24f);
                            Block(Caliper,(p+q)*.5f,.025f*X,(p-q)*.5f,.0018f*Z);
                            foreach(int line in new[]{-1,1})
                            {
                                Vector3 seam=X*(line*.0224f)+Z*.002f;
                                Rod(Hide,p+seam,q+seam,.00053f,4);
                            }
                        }
                        Vector3 adjust=Webbing(.26f);
                        Box(Satin,adjust,new(.058f,.037f,.017f));
                        foreach(int sign in new[]{1,-1})
                            Box(Steel,adjust+Z*.009f+Y*(sign*.011f),new(.050f,.0035f,.003f));
                        Vector3 tab=Webbing(1);
                        Box(Satin,tab,new(.053f,.022f,.019f));
                        Box(Steel,tab-Y*.012f+Z*.012f,new(.029f,.023f,.004f));
                    }
                    continue;
                }

                // Two tailored rear cushions meet at the central bolster.
                float rear=side*.305f;
                Roll(Seat,Y,(new(rear,.509f,-1.017f),.28f,.062f),
                    (new(rear,.512f,-.892f),.301f,.075f),
                    (new(rear,.530f,-.56f),.301f,.076f),
                    (new(rear,.524f,-.515f),.284f,.047f));
                Insert(new(rear,.592f,-.888f),new(rear,.611f,-.553f),Y,.198f,.011f,9);
                Roll(Hide,Z,(new(rear,.529f,-.921f),.288f,.052f),
                    (new(rear,.594f,-.94f),.300f,.073f),
                    (new(rear,.911f,-1.036f),.297f,.068f),
                    (new(rear,.975f,-1.05f),.275f,.059f),
                    (new(rear,.99f,-1.052f),.245f,.04f));
                Insert(new(rear,.593f,-.863f),new(rear,.949f,-.972f),Z,.198f,.011f,9);
                Buckle(side*.088f,.604f,-.832f);
            }
        }
    }
}
