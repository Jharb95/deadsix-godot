using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    // Body-local trim for the existing coupe shell. No extra wheel or chassis
    // colliders. The one shared mesh also includes both mirror housings.
    internal static class E30Nose
    {
        static Mesh trim;
        static Material[] surfaces;
        const int Red=0, Rubber=1, Satin=2, Chrome=3, Reflector=4, Glass=5, Amber=6,Blue=7;

        public static void Create(Transform parent,Material coat)
        {
            if(!trim || !surfaces[0]) Build(coat);
            var part=new GameObject("Falke | Front valance, optics and mirrors");
            part.transform.SetParent(parent,false);
            part.AddComponent<MeshFilter>().sharedMesh=trim;
            part.AddComponent<MeshRenderer>().sharedMaterials=surfaces;
        }

        static void Build(Material coat)
        {
            Material Finish(string name,byte r,byte g,byte b,float gloss,float metal)
            {
                var mat=new Material(coat){name=name,color=new Color32(r,g,b,255)};
                mat.SetFloat("_Glossiness",gloss);
                mat.SetFloat("_Metallic",metal);
                return mat;
            }
            surfaces=new[]{
                coat,
                Finish("Air inlet",13,15,18,.22f,.03f),
                Finish("Graphite",41,45,48,.45f,.14f),
                Finish("Bright trim",214,221,224,.78f,.48f),
                Finish("Reflector",133,148,163,.66f,.23f),
                Finish("Lens",233,236,235,.9f,.08f),
                Finish("Indicator",255,127,14,.64f,.04f),
                Finish("Roundel blue",31,128,221,.66f,.12f)
            };
            var vertices=new List<Vector3>(3400);
            var triangles=new List<int>[surfaces.Length];
            for(int j=0;j<triangles.Length;j++) triangles[j]=new List<int>();
            Vector3 X=Vector3.right,Y=Vector3.up,Z=Vector3.forward;
            void Face(int m,Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                int n=vertices.Count;
                vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
                var list=triangles[m];
                list.Add(n);list.Add(n+1);list.Add(n+2);
                list.Add(n);list.Add(n+2);list.Add(n+3);
            }
            void Block(int m,Vector3 center,Vector3 a,Vector3 b,Vector3 c)
            {
                void End(Vector3 p,Vector3 u,Vector3 v)=>Face(m,p-u-v,p+u-v,p+u+v,p-u+v);
                End(center+c,a,b);End(center-c,b,a);
                End(center+a,b,c);End(center-a,c,b);
                End(center+b,c,a);End(center-b,a,c);
            }
            // Small enamel discs on the hood and trunk, following the panel normals.
            void Badge(Vector3 centre,Vector3 axis)
            {
                Vector3 u=X, v=Vector3.Cross(axis.normalized,X);
                Vector3 P(float r,int i) => centre + (u*Mathf.Cos(i*Mathf.PI/16)+v*Mathf.Sin(i*Mathf.PI/16))*r;
                for(int i=0;i<32;i++)
                {
                    Face(Chrome,P(.041f,i),P(.046f,i),P(.046f,i+1),P(.041f,i+1));
                    Face(Rubber,P(.029f,i),P(.041f,i),P(.041f,i+1),P(.029f,i+1));
                    Face(i/8%2==0?Blue:Glass,centre,P(.029f,i),P(.029f,i+1),centre);
                }
            }
            Badge(new Vector3(0,.781f,1.964f),Y+Z*.31f);
            Badge(new Vector3(0,.858f,-2.103f),-Z+Y*.05f);
            // Split lower air intakes recessed within the bumper.
            for(int j=-3;j<=3;j++)
            {
                float x=.080f*j,z=2.119f-.16f*x*x;
                Block(Rubber,new Vector3(x,.268f,z),X*.038f-Z*x*.013f,Y*.037f+Z*.03f,Z*.012f);
                Block(Satin,new Vector3(x,.243f,z-.005f),X*.038f-Z*x*.013f,Y*.0025f,Z*.002f);
            }
            void Lens(Vector3 center,float angle)
            {
                Vector3 u=new Vector3(Mathf.Cos(angle),0,-Mathf.Sin(angle));
                Vector3 f=Vector3.Cross(u,Y);
                // A faceted reflector inside a polished bezel. The lens is
                // slightly convex, with fluted ribs following its curvature.
                void Band(float inner,float iz,float outer,float oz,int m)
                {
                    var last=u;
                    for(int i=1;i<=40;i++)
                    {
                        float a=i*Mathf.PI/20;
                        var p=u*Mathf.Cos(a)+Y*Mathf.Sin(a);
                        int finish=m==Reflector && i>22 && i<38 ? Glass:m;
                        Face(finish,center+last*inner+f*iz,center+last*outer+f*oz,
                            center+p*outer+f*oz,center+p*inner+f*iz);
                        last=p;
                    }
                }
                Band(.068f,.001f,.074f,-.018f,Rubber);
                Band(.074f,-.018f,.075f,-.053f,Rubber);
                Band(.063f,.004f,.068f,.001f,Chrome);
                Band(.060f,.002f,.063f,.004f,Satin);
                Band(.051f,.004f,.060f,.002f,Chrome);
                Band(.020f,.008f,.051f,.004f,Reflector);
                Band(.012f,.009f,.020f,.008f,Chrome);
                Band(0,.011f,.012f,.009f,Glass);
                for(int i=-5;i<=5;i++)
                {
                    float x=i*.009f;
                    float y=Mathf.Sqrt(.051f*.051f-x*x);
                    var p=center+u*x+f*(.009f-.004f*Mathf.Abs(i)/5);
                    var end=center+u*x+f*.0045f;
                    var d=u*.00085f;
                    Face(Chrome,end-Y*y-d,end-Y*y+d,p+d,p-d);
                    Face(Chrome,p-d,p+d,end+Y*y+d,end+Y*y-d);
                }
            }
            for(int s=-1;s<=1;s+=2)
            {
                // Dark lamp pockets connect the outer bezel to the fender.
                Block(Rubber,new Vector3(s*.541f,.673f,2.038f),X*.172f-Z*(s*.035f),Y*.068f,Z*.018f);
                Lens(new Vector3(.459f*s,.675f,2.099f),.176f*s);
                Lens(new Vector3(.637f*s,.669f,2.068f),.176f*s);
                // Straight bars in the twin centre inlets. Individual horizontal
                // slats fill the flat panel between the inlets and the lights.
                for(int i=0;i<8;i++)
                {
                    float x=(.038f+i*.0175f)*s;
                    Block(Satin,new Vector3(x,.672f,2.099f),X*.003f,Y*.076f-Z*.008f,Z*.003f);
                }
                for(int i=0;i<10;i++)
                {
                    float y=.60f+i*.0152f;
                    Block(Satin,new Vector3(.282f*s,y,2.083f),X*.094f-Z*(.004f*s),Y*.003f,Z*.004f);
                }
                // Bumper lights follow its outward sweep.
                // Carry the dark rub strip round the curve of the bumper.
                for(int j=0;j<7;j++)
                {
                    float x=(j+.5f)*.08f;
                    float z=2.164f-.188f*x*x;
                    Block(Rubber,new Vector3(x*s,.465f,z),X*.0405f-Z*(.015f*x*s),Y*.008f,Z*.004f);
                }
                var vent=new Vector3(.438f*s,.284f,2.103f);
                var tangent=X*.063f-Z*(.013f*s);
                Block(Rubber,vent,tangent,Y*.026f+Z*.021f,Z*.009f);
                Block(Satin,vent-Y*.019f-Z*.005f,tangent,Y*.002f,Z*.003f);
                var across=X*.916f-Z*(s*.401f);
                var forward=Vector3.Cross(across,Y);
                var marker=new Vector3(.646f*s,.442f,2.065f);
                Block(Rubber,marker,across*.085f,Y*.032f,forward*.005f);
                Block(Amber,marker+forward*.006f,across*.08f,Y*.027f,forward*.004f);
                for(int i=-5;i<=5;i++)
                    Block(i==0?Glass:Amber,marker+forward*.011f+across*(.013f*i),across*.002f,Y*.023f,forward*.0015f);
                var fog=new Vector3(.646f*s,.357f,2.064f);
                Block(Satin,fog,across*.092f,Y*.043f,forward*.006f);
                Block(Reflector,fog+forward*.008f,across*.086f,Y*.037f,forward*.005f);
                for(int i=-8;i<=8;i++)
                    Block(Chrome,fog+forward*.014f+across*(.009f*i),across*.0016f,Y*.032f,forward*.001f);

                // Body-colour rounded cap over the existing mirror. Leave the
                // original rear glass and the black mounting foot exposed.
                var origin=new Vector3(s*.795f,.983f,.522f);
                Vector3 Shell(float a,float depth)
                {
                    float Soft(float v)=>Mathf.Sign(v)*Mathf.Pow(Mathf.Abs(v),.52f);
                    float scale=Mathf.Cos(depth);
                    float dx=.099f*Soft(Mathf.Cos(a))*scale;
                    return origin+new Vector3(dx,.059f*Soft(Mathf.Sin(a))*scale,
                        .103f*Mathf.Sin(depth)-s*dx*.19f);
                }
                for(int j=0;j<6;j++)
                for(int i=0;i<24;i++)
                {
                    float a=i*Mathf.PI/12,b=(i+1)*Mathf.PI/12;
                    float lower=j*Mathf.PI/12,upper=(j+1)*Mathf.PI/12;
                    Face(Red,Shell(a,lower),Shell(b,lower),Shell(b,upper),Shell(a,upper));
                }
            }

            // The red air dam widens into a slim black lower lip. A radiused
            // plan lets it meet the rocker panels just ahead of the tires.
            var contour=new Vector2[]{
                new(0,2.20f),new(.28f,2.191f),new(.54f,2.154f),new(.655f,2.124f),
                new(.752f,2.072f),new(.815f,2.008f),new(.845f,1.934f),new(.848f,1.80f)
            };
            for(int i=1-contour.Length;i<contour.Length-1;i++)
            {
                Vector3 Edge(int j,float y,float inset)
                {
                    Vector2 p=contour[Mathf.Abs(j)];
                    float a=Mathf.InverseLerp(.60f,.86f,p.x);
                    return new Vector3(Mathf.Sign(j)*(p.x-a*inset*.45f),y,p.y-inset*(1-a*.65f));
                }
                void Strip(int m,float y,float dz,float next,float back)=>
                    Face(m,Edge(i,y,dz),Edge(i+1,y,dz),Edge(i+1,next,back),Edge(i,next,back));
                Strip(Rubber,.121f,0,.135f,0);
                Strip(Rubber,.135f,0,.137f,.015f);
                Strip(Red,.137f,.015f,.157f,.031f);
                Strip(Red,.157f,.031f,.211f,.123f);
                Strip(Rubber,.123f,.15f,.121f,0);
            }
            trim=new Mesh{name="Falke | Coupe fascia"};
            trim.SetVertices(vertices);
            trim.subMeshCount=triangles.Length;
            for(int i=0;i<triangles.Length;i++)trim.SetTriangles(triangles[i],i);
            trim.RecalculateNormals();
            trim.UploadMeshData(true);
        }
    }
}
