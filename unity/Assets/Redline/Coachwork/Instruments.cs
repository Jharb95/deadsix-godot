using UnityEngine;
using static UnityEngine.Mathf;

namespace Redline
{
    public static partial class Coupe
    {
        const int Vinyl=18, Hide=19, Scale=20, Fluorescent=21, Legend=22, Emboss=23, Textile=24, Piping=25;
        const float DialRadius=.057f, ArcDegrees=244;
        static Vector3 Dial(int dial)=>new(dial==0?-.435f:-.295f,.984f,.437f);
        static readonly Transform[] pointers=new Transform[2];
        static Mesh needle;

        static void CabinMaterials()
        {
            var shader=Resources.Load<Shader>("E30/DriverTrim");
            System.Array.Resize(ref materials,Piping+1);
            void Surface(int index,string label)
            {
                var m=materials[index]=new Material(shader){name=label};
                m.SetFloat("_Finish",index-Vinyl);
            }
            Surface(Vinyl,"Dashboard grain");
            Surface(Hide,"Nappa");
            Surface(Scale,"Smoked dial glass");
            Surface(Fluorescent,"Gauge needles");
            Surface(Legend,"Switch backlight");
            Surface(Emboss,"Silk enamel");
            Surface(Textile,"Motorsport jacquard");
            Surface(Piping,"Contrast thread");
            materials[Scale].mainTexture=PrintScales();
        }

        // The dial faces are printed once into a linear, mipmapped mask. Red
        // carries the ivory ink, green the redline and blue the silver keyline.
        // Keeping the ink independent of the lighting lets it warm up with L.
        static Texture2D PrintScales()
        {
            const int n=512;
            Color32[] pixels=new Color32[2*n*n];
            Color32 white=new(255,0,0,255),red=new(0,255,0,255),silver=new(0,0,210,255);
            void Stroke(Vector2 a,Vector2 b,float weight,Color32 ink)
            {
                Vector2 d=b-a;
                float inv=1f/Max(.0001f,d.sqrMagnitude);
                float radius=weight*.5f;
                int x0=Max(0,FloorToInt(Min(a.x,b.x)-radius-1)),x1=Min(2*n-1,CeilToInt(Max(a.x,b.x)+radius+1));
                int y0=Max(0,FloorToInt(Min(a.y,b.y)-radius-1)),y1=Min(n-1,CeilToInt(Max(a.y,b.y)+radius+1));
                for(int y=y0;y<=y1;y++)
                for(int x=x0;x<=x1;x++)
                {
                    Vector2 p=new Vector2(x,y)-a;
                    float t=Clamp01(Vector2.Dot(p,d)*inv);
                    float coverage=Clamp01(radius+.5f-(p-t*d).magnitude);
                    if(coverage>0)
                    {
                        int i=y*2*n+x;
                        pixels[i]=Color32.Lerp(pixels[i],ink,coverage);
                    }
                }
            }
            // Condensed curved figures, measured in tenths of a cap height.
            void Text(string label,Vector2 pos,float size,float width,float weight,Color32 ink)
            {
                float step=size*(width+.225f);
                for(int i=0;i<label.Length;i++)
                {
                    Vector2 center=pos+Vector2.right*((i-.5f*(label.Length-1))*step);
                    void Path(params int[] path)
                    {
                        Vector2 Point(int j)=>center+new Vector2((path[j]-5)*width,path[j+1]-5)*(size*.1f);
                        for(int j=0;j+3<path.Length;j+=2) Stroke(Point(j),Point(j+2),weight,ink);
                    }
                    switch(label[i])
                    {
                        case '0':Path(0,2,0,8,2,10,8,10,10,8,10,2,8,0,2,0,0,2);break;
                        case '1':Path(1,8,6,10,6,0);break;
                        case '2':Path(0,8,2,10,8,10,10,8,10,7,0,1,0,0,10,0);break;
                        case '3':Path(0,9,2,10,8,10,10,8,9,6,5,5,9,5,10,3,10,2,8,0,2,0,0,1);break;
                        case '4':Path(8,0,8,10,0,3,10,3);break;
                        case '5':Path(10,10,0,10,0,5,3,6,8,6,10,4,10,2,8,0,2,0,0,1);break;
                        case '6':Path(9,9,7,10,3,10,0,7,0,2,2,0,8,0,10,2,10,4,8,6,4,6,0,4);break;
                        case '7':Path(0,10,10,10,2,0);break;
                        case '8':Path(2,5,0,7,0,8,2,10,8,10,10,8,10,7,8,5,2,5,0,3,0,2,2,0,8,0,10,2,10,3,8,5);break;
                        case '9':Path(1,1,3,0,7,0,10,3,10,8,8,10,2,10,0,8,0,6,2,4,6,4,10,6);break;
                        case 'k':Path(0,10,0,0);Path(10,7,0,2);Path(4,4,10,0);break;
                        case 'm':Path(0,0,0,7,4,7,5,6,6,7,9,7,10,6,10,0);Path(5,6,5,0);break;
                        case '/':Path(0,-1,10,11);break;
                        case 'h':Path(0,10,0,0);Path(0,6,4,7,8,7,10,5,10,0);break;
                        case 'x':Path(0,7,10,0);Path(0,0,10,7);break;
                    }
                }
            }
            for(int dial=0;dial<2;dial++)
            {
                bool revs=dial==1;
                Vector2 o=new((dial+.5f)*n,n*.5f);
                Vector2 Radial(float t)=>new(Sin(t),Cos(t));
                float Angle(float fraction)=>(fraction-.5f)*ArcDegrees*Deg2Rad;
                int divisions=revs?34:52;
                for(int i=0;i<=divisions;i++)
                {
                    float t=Angle(i/(float)divisions);
                    Vector2 a=Radial(t);
                    bool major=i%4==0;
                    float radius=major?204:i%2==0?215:226;
                    Stroke(o+a*radius,o+a*238,major?6:3.6f,revs&&i>=28?red:white);
                    if(major && i>0)
                        Text((revs?i/4:i*5).ToString(),o+a*169,revs?33:24,revs?.58f:.40f,revs?5:3.8f,white);
                }
                for(int i=0;i<150;i++)
                {
                    Vector2 a=Radial(Angle(i/150f)),b=Radial(Angle((i+1)/150f));
                    Stroke(o+a*243,o+b*243,2,silver);
                    if(revs && i>=123)Stroke(o+a*198,o+b*198,9,red);
                }
                Text(revs?"x1000":"km/h",o+Vector2.up*83,19,.60f,3,white);
            }
            var atlas=new Texture2D(2*n,n,TextureFormat.RGBA32,true,true)
                {name="Instrument silk screen",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
            atlas.SetPixels32(pixels);
            atlas.Apply(true,true);
            return atlas;
        }

        static void GaugeFaces()
        {
            for(int dial=0;dial<2;dial++)
            {
                Vector3 o=Dial(dial);
                Vector3 At(float radius,int step,float z=0)
                {
                    float t=Tau*step/96;
                    return o+(X*Sin(t)+Y*Cos(t))*radius+Z*z;
                }
                for(int i=0;i<96;i++)
                {
                    void Ring(int material,float inner,float outer,float rear,float front)
                    {
                        Face(material,At(inner,i,rear),At(outer,i,front),
                            At(outer,i+1,front),At(inner,i+1,rear),-Z);
                    }
                    Ring(Scale,0,DialRadius,0,0);
                    Ring(Seal,.057f,.0585f,0,-.005f);
                    Ring(Steel,.0585f,.0595f,-.005f,-.0055f);
                    Ring(Vinyl,.0595f,.0625f,-.0055f,-.003f);
                    Ring(Seal,.0625f,.065f,-.003f,.0035f);
                }
                Rod(Vinyl,o-Z*.001f,o-Z*.006f,.007f,36);
                Rod(Seal,o-Z*.006f,o-Z*.0068f,.0057f,36);
                Rod(Hide,o-Z*.0068f,o-Z*.0074f,.0049f,36);
            }
            // Thin tricolour flash and a small reset pin beneath the spindle.
            Vector3 center=Dial(1)-Y*.025f-Z*.00065f;
            for(int i=-1;i<=1;i++)
                Block(i==-1?Blue:i==0?Steel:Caliper,center+X*(i*.006f),
                    X*.0026f,Y*.004f+X*.002f,Z*.0005f);
            Rod(Seal,Dial(0)-Y*.026f,Dial(0)-Y*.026f-Z*.013f,.0036f,18);
            Rod(Vinyl,Dial(0)-Y*.026f-Z*.013f,Dial(0)-Y*.026f-Z*.014f,.003f,18);
        }

        static void Needle()
        {
            Face(Fluorescent,-Y*.012f-X*.0018f,-Y*.012f+X*.0018f,
                Y*.053f+X*.0007f,Y*.053f-X*.0007f,-Z);
        }
        public static void Instruments(float kmh,float rpm)
        {
            if(!pointers[0])return;
            pointers[0].localRotation=Quaternion.Euler(0,0,ArcDegrees*(.5f-Clamp01(Abs(kmh)/260)));
            pointers[1].localRotation=Quaternion.Euler(0,0,ArcDegrees*(.5f-Clamp01(rpm/8500f)));
        }
    }
}


