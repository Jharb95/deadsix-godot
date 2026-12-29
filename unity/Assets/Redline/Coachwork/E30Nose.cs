using System.Collections.Generic;
using UnityEngine;

namespace Redline
{
    // Body-local trim on the coupe shell. No extra wheel or chassis
    // colliders. The one shared mesh also includes both mirror housings.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    internal static class E30Nose
    {
        static Mesh trim;
        public static Material Bulb => surfaces[Optical];
        static Material[] surfaces;
        const int Red=0, Rubber=1, Satin=2, Chrome=3, Reflector=4, Glass=5, Blue=6, Optical=7;

        public static MeshRenderer Create(Transform parent,Material coat)
        {
            if(!trim || !surfaces[0]) Build(coat);
            var part=new GameObject("Front valance, optics and mirrors");
            part.transform.SetParent(parent,false);
            part.AddComponent<MeshFilter>().sharedMesh=trim;
            var renderer=part.AddComponent<MeshRenderer>();
            renderer.sharedMaterials=surfaces;
            return renderer;
        }

        static void Build(Material coat)
        {
            Material Finish(string name,byte r,byte g,byte b,float gloss,float metal)
            {
                var mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name,color=new Color32(r,g,b,255)};
                mat.SetFloat("_Smoothness",gloss);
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
                Finish("Roundel blue",31,128,221,.66f,.12f),
                Finish("H4 lens",213,221,227,.91f,.18f)
            };
            var optics=Resources.Load<Shader>("E30/EnamelGT");
            if(optics)
            {
                void Refinish(Material m)
                {
                    var tint=m.GetColor("_BaseColor");
                    var gloss=m.GetFloat("_Smoothness");
                    m.shader=optics;
                    m.SetColor("_Color",tint);
                    m.SetFloat("_Glossiness",gloss);
                }
                Refinish(surfaces[Chrome]);
                surfaces[Chrome].SetFloat("_Lens",6);
                Refinish(Bulb);
                Bulb.SetFloat("_Lens",1);
            }
            var vertices=new List<Vector3>(18000);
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
            // Small enamel discs on the hood and trunk, following the panel normals.
            void Badge(Vector3 centre,Vector3 axis)
            {
                axis.Normalize();
                Vector3 right=-Mathf.Sign(axis.z)*X, up=Vector3.Cross(right,axis);
                Vector3 P(float r,int i,float h=0) => centre+axis*h+
                    (right*Mathf.Sin(i*Mathf.PI/32)+up*Mathf.Cos(i*Mathf.PI/32))*r;
                for(int i=0;i<64;i++)
                {
                    Face(Rubber,P(.046f,i),P(.047f,i,-.005f),P(.047f,i+1,-.005f),P(.046f,i+1));
                    Face(Chrome,P(.043f,i,.001f),P(.046f,i),P(.046f,i+1),P(.043f,i+1,.001f));
                    Face(Rubber,P(.030f,i,.001f),P(.043f,i,.001f),P(.043f,i+1,.001f),P(.030f,i+1,.001f));
                    Face(Chrome,P(.028f,i,.002f),P(.030f,i,.001f),P(.030f,i+1,.001f),P(.028f,i+1,.002f));
                    var hub=centre+.003f*axis;
                    Face(i/16%2==0?Glass:Blue,hub,P(.028f,i,.002f),P(.028f,i+1,.002f),hub);
                }
                // Crown lettering on the narrow enamel band. Dimensions here
                // are in millimetres, projected into each badge's tangent frame.
                void Line(float t,float x,float y,float x1,float y1)
                {
                    Vector3 radial=right*Mathf.Sin(t)+up*Mathf.Cos(t);
                    Vector3 across=right*Mathf.Cos(t)-up*Mathf.Sin(t);
                    Vector3 A=centre+axis*.0014f+(.0365f+.001f*y)*radial+across*(x*.001f);
                    Vector3 B=A+.001f*(radial*(y1-y)+across*(x1-x));
                    Vector3 w=Vector3.Cross(B-A,axis).normalized*.00065f;
                    Face(Glass,A-w,A+w,B+w,B-w);
                }
                Line(-.91f,-3,-4,-3,4); Line(-.91f,-3,4,2,4);
                Line(-.91f,2,4,3,2); Line(-.91f,3,2,2,0);
                Line(-.91f,-3,0,2,0); Line(-.91f,2,0,3,-2);
                Line(-.91f,3,-2,2,-4); Line(-.91f,2,-4,-3,-4);
                foreach(int s in new[]{-1,1})
                {
                    Line(0,4*s,-4,4*s,4); Line(0,4*s,4,0,-1);
                    Line(.91f,5*s,4,3*s,-4); Line(.91f,3*s,-4,0,3);
                }
            }
            Badge(new Vector3(0,.8076f,1.964f),Y+Z*.192f);
            Badge(new Vector3(0,.871f,-2.114f),-Z);
            void Lens(Vector3 center,float angle)
            {
                Vector3 u=new Vector3(Mathf.Cos(angle),0,-Mathf.Sin(angle));
                Vector3 f=Vector3.Cross(u,Y);
                // A faceted reflector inside a polished bezel. The lens is
                // slightly convex, with fluted ribs following its curvature.
                void Band(float inner,float iz,float outer,float oz,int m)
                {
                    inner+=.004f; outer+=.004f;
                    var last=u;
                    for(int i=1;i<=72;i++)
                    {
                        float a=i*Mathf.PI/36;
                        var p=u*Mathf.Cos(a)+Y*Mathf.Sin(a);

                        Face(m,center+last*inner+f*iz,center+last*outer+f*oz,
                            center+p*outer+f*oz,center+p*inner+f*iz);
                        last=p;
                    }
                }
                // Two thin bright rings with a black gasket between the glass
                // and the steel locator, then the rubber bucket behind them.
                Band(.0645f,.006f,.066f,.007f,Chrome);
                Band(.066f,.007f,.0675f,.005f,Satin);
                Band(.0675f,.005f,.070f,.0055f,Chrome);
                Band(.070f,.0055f,.072f,.0035f,Reflector);
                Band(.072f,.0035f,.073f,-.006f,Satin);
                Band(.073f,-.006f,.079f,-.0065f,Rubber);
                Band(.079f,-.0065f,.082f,-.010f,Satin);
                Band(.082f,-.010f,.085f,-.043f,Rubber);
                // Build a single smooth spherical cap rather than flat cards.
                const int segments=64;
                int start=vertices.Count;
                for(int j=0;j<=10;j++)
                {
                    float t=j*.1f;
                    for(int i=0;i<segments;i++)
                    {
                        float angleHere=2*Mathf.PI*i/segments;
                        Vector3 outward=u*Mathf.Cos(angleHere)+Y*Mathf.Sin(angleHere);
                        vertices.Add(center+outward*(t*.069f)+f*(.014f-.008f*t*t));
                        if(j==0)continue;
                        int a=start+(j-1)*segments+i,b=start+(j-1)*segments+(i+1)%segments;
                        var list=triangles[Optical];
                        list.Add(a);list.Add(a+segments);list.Add(b+segments);
                        if(j>1){list.Add(a);list.Add(b+segments);list.Add(b);}
                    }
                }
            }
            for(int s=-1;s<=1;s+=2)
            {
                Lens(new Vector3(.459f*s,.675f,2.099f),.119f*s);
                Lens(new Vector3(.637f*s,.669f,2.078f),.168f*s);
                // Body-colour rounded cap over the existing mirror. Leave the
                // rear glass and the black mounting foot exposed.
                var origin=new Vector3(s*.822f,.982f,.517f);
                Vector3 Shell(float a,float depth)
                {
                    float Soft(float v)=>Mathf.Sign(v)*Mathf.Pow(Mathf.Abs(v),.418f);
                    float scale=Mathf.Pow(Mathf.Max(0,Mathf.Cos(depth)),.56f);
                    float dx=.104f*Soft(Mathf.Cos(a))*scale;
                    return origin+new Vector3(dx,.067f*Soft(Mathf.Sin(a))*scale+.005f*Mathf.Sin(depth),
                        .139f*Mathf.Sin(depth)-s*dx*.319f);
                }
                int first=vertices.Count;
                for(int j=0;j<=24;j++)
                for(int i=0;i<48;i++)
                {
                    vertices.Add(Shell(i*Mathf.PI/24,j*Mathf.PI/48));
                    if(j==0)continue;
                    int a=first+(j-1)*48+i,b=first+(j-1)*48+(i+1)%48;
                    var list=triangles[j==1?Rubber:Red];
                    list.Add(a);list.Add(b);list.Add(b+48);
                    list.Add(a);list.Add(b+48);list.Add(a+48);
                }
            }

            trim=new Mesh{name="Coupe fascia"};
            trim.SetVertices(vertices);
            trim.subMeshCount=triangles.Length;
            for(int i=0;i<triangles.Length;i++)trim.SetTriangles(triangles[i],i);
            trim.RecalculateNormals();
            trim.UploadMeshData(true);
        }
    }
}


