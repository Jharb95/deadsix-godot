using UnityEngine;
using System;
using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace Redline
{
    // Both body meshes are shared across restarts. The only moving parts are mounted to
    // the four simulated spindles. All dimensions are metres above the road.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static partial class Coupe
    {
        const int Paint=0, Seal=1, Satin=2, Chrome=3, Glass=4, Rubber=5, Trim=6,
                  Brake=7, Reverse=8, Amber=9, Tail=10, Ivory=11, Seat=12, Steel=13,
                  Blue=14, Mirror=15, Caliper=16,Cavity=17;
        const float Tau=PI*2;
        static readonly Vector3 X=Vector3.right,Y=Vector3.up,Z=Vector3.forward;
        static Material[] materials;
        static readonly Dictionary<Mesh,Material[]> assignments=new Dictionary<Mesh,Material[]>();
        static Mesh modified, classic, tires, calipers, wheel;
        static bool club;

        // Meshes are shared, but changing one player's package, mirrors, lights
        // or steering must never mutate another car in the same scene.
        internal sealed class Parts
        {
            internal MeshFilter body;
            internal Transform rim;
            internal readonly Transform[] pointers = new Transform[2];
            internal readonly MeshFilter[] rims = new MeshFilter[4];
            readonly Dictionary<Material,Material> own = new Dictionary<Material,Material>();
            readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
            MeshRenderer[] renderers;
            int state = -1;

            internal Material RearGlass => own[materials[Mirror]];

            Material[] Local(Material[] originals)
            {
                var result = (Material[])originals.Clone();
                for (int i=0;i<result.Length;i++)
                    if (own.TryGetValue(result[i],out var local)) result[i]=local;
                return result;
            }

            internal void Fit(Transform root, MeshRenderer nose, bool custom)
            {
                foreach (int index in new[]{Brake,Tail,Reverse,Ivory,Mirror})
                    own.Add(materials[index],new Material(materials[index]));
                own.Add(E30Nose.Bulb,new Material(E30Nose.Bulb));
                own[E30Nose.Bulb].EnableKeyword("_EMISSION");
                nose.sharedMaterials=Local(nose.sharedMaterials);
                renderers=root.GetComponentsInChildren<MeshRenderer>(true);
                Club(custom);
            }

            internal void Club(bool custom)
            {
                var shell = custom ? modified : classic;
                E30Wheels.SetClub(rims,custom);
                body.sharedMesh=shell;
                body.GetComponent<MeshRenderer>().sharedMaterials=Local(assignments[shell]);
                properties.SetFloat("_R6Club",custom?1:0);
                state=-1;
            }

            internal void Lamps(bool brake,bool reverse,bool lights)
            {
                int next=(brake?1:0)|(reverse?2:0)|(lights?4:0);
                if (state==next) return;
                state=next;
                properties.SetFloat("_R6Headlights",lights?1:0);
                properties.SetFloat("_R6StopLamps",brake?1:0);
                properties.SetFloat("_R6ReverseLamps",reverse?1:0);
                foreach (var renderer in renderers) renderer.SetPropertyBlock(properties);
                Color red=new Color(1,.007f,.0015f);
                own[materials[Brake]].SetColor("_EmissionColor",red*(brake?4.95f:0));
                own[materials[Tail]].SetColor("_EmissionColor",red*(lights?.55f:0));
                own[materials[Reverse]].SetColor("_EmissionColor",new Color(1,.92f,.77f)*(reverse?3.75f:0));
                own[materials[Ivory]].SetColor("_EmissionColor",new Color(1,.37f,.056f)*(lights?.74f:.054f));
                own[E30Nose.Bulb].SetColor("_EmissionColor",new Color(1,.843f,.584f)*(lights?4.1f:0));
            }

            internal void Dispose()
            {
                foreach (var material in own.Values) UnityEngine.Object.Destroy(material);
                own.Clear();
            }
        }
        static List<Vector3> vertices;
        static List<int>[] indices;

        internal static Parts Create(Transform body, Transform[] hubs, Transform[] brakes, bool startClub)
        {
            if(!classic || !modified || !materials[Paint])
            {
                Finish();
                assignments.Clear();
                Mesh BuildBody(bool custom)
                {
                    club=custom;
                    Begin(); Panels(); Cabin(); TrimWork(); TailWork();
                    return End(custom?"Club body":"Classic body");
                }
                classic=BuildBody(false);
                modified=BuildBody(true);
                Begin(); Tire(); tires=End("205 section");
                Begin(); Steering(); wheel=End("Three spoke wheel");
                Begin(); Needle(); needle=End("Needle");
                Begin(); CaliperBody(); calipers=End("Caliper");
                var brakePaint=new Material(Resources.Load<Shader>("E30/BasketWeave")){name="Brake enamel"};
                brakePaint.SetFloat("_Brake",1);
                assignments[calipers]=new[]{brakePaint};
                vertices=null;
                indices=null;
            }
            var parts=new Parts { body=Mount(startClub?modified:classic,body) };
            var column=new GameObject("Column").transform;
            column.SetParent(body,false);
            column.localPosition=new Vector3(-.365f, .940f,.35f);
            column.localRotation=Quaternion.Euler(20,0,0);
            var rim=parts.rim=new GameObject("Rim").transform;
            rim.SetParent(column,false);
            Mount(wheel,rim);
            for(int j=0;j<2;j++)
            {
                var pointer=parts.pointers[j]=new GameObject("Gauge").transform;
                pointer.SetParent(body,false);
                pointer.localPosition=Dial(j)-.002f*Z;
                Mount(needle,pointer);
            }
            MountWipers(body);
            var nose=E30Nose.Create(body,materials[Paint]);
            E30Wheels.Create(hubs,parts.rims);
            for(int i=0;i<4;i++)
            {
                Mount(tires,hubs[i],(i&1)==0);
                var brake=Mount(calipers,brakes[i]);
                if((i&1)==0)brake.transform.localRotation=Quaternion.Euler(0,0,180);
            }
            parts.Fit(body,nose,startClub);
            return parts;
        }
        static MeshFilter Mount(Mesh mesh,Transform parent,bool flip=false)
        {
            var obj=new GameObject(mesh.name);
            obj.transform.SetParent(parent,false);
            if(flip)obj.transform.localRotation=Quaternion.Euler(0,180,0);
            var filter=obj.AddComponent<MeshFilter>();
            filter.sharedMesh=mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterials=assignments[mesh];
            return filter;
        }
        static void Finish()
        {
            var standard=Shader.Find("Universal Render Pipeline/Lit");
            Material Surface(string label,int c,float shine,float metal=0f,byte alpha=255)
            {
                var m=new Material(standard){name=label,color=new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,alpha)};
                m.SetFloat("_Smoothness",shine);
                m.SetFloat("_Metallic",metal);
                return m;
            }
            materials=new[]{
                Surface("Cinnabar",0xf8090a,.90f,.10f),
                Surface("Seam",0x0d0d11,.20f),
                Surface("Graphite",0x24262b,.39f,.07f),
                Surface("Aluminium",0xd6dce2,.76f,.69f),
                Surface("Solar glass",0x132534,.945f,.16f,161),
                Surface("Tread",0x19191b,.19f),
                Surface("Black lacquer",0x101114,.63f,.19f),
                Surface("Stop lamp",0xc30710,.61f),
                Surface("Backup lens",0xdfddce,.68f,.16f),
                Surface("Turn signal",0xff750c,.63f),
                Surface("Tail lens",0x97040a,.66f),
                Surface("Lettering",0xf5f1df,.34f),
                Surface("Charcoal leather",0x30323a,.30f),
                Surface("Steel",0x75808b,.51f,.39f),
                Surface("Enamel",0x287bd2,.66f,.09f),
                Surface("Rear view",0x708396,.82f,.51f),
                Surface("Caliper",0xb22219,.44f,.28f),
                Surface("Intake",0x101215,.05f)};
            materials[Mirror].shader=Resources.Load<Shader>("E30/RearGlass");
            CabinMaterials();
            var lacquer=Resources.Load<Shader>("E30/EnamelGT");
            Array.Resize(ref materials,Plate+1);
            materials[Plate]=Surface("Pressed registration plate",0xd8d5c9,.41f);
            if(lacquer)
            {
                void Refinish(int index)
                {
                    var m=materials[index];
                    var pigment=m.GetColor("_BaseColor");
                    var gloss=m.GetFloat("_Smoothness");
                    m.shader=lacquer;
                    m.SetColor("_Color",pigment);
                    m.SetFloat("_Glossiness",gloss);
                }
                Refinish(Chrome);
                materials[Chrome].SetFloat("_Lens",6);
                Refinish(Plate);
                materials[Plate].SetFloat("_Lens",5);
                Refinish(Paint);
                Refinish(Trim);
                materials[Trim].SetFloat("_Lens",4);
                Refinish(Cavity);
                materials[Cavity].SetFloat("_Lens",3);
                foreach(int index in new[]{Brake,Tail,Reverse,Amber})
                {
                    Refinish(index);
                    materials[index].SetFloat("_Lens",2);
                    materials[index].SetFloat("_Glossiness",.78f);
                }
            }
            var window=materials[Glass];
            var glassColor=window.GetColor("_BaseColor");
            window.shader=Resources.Load<Shader>("E30/EnamelGTGlass");
            window.SetColor("_Color",glassColor);
            foreach(int i in new[]{Brake,Tail,Reverse,Ivory}) materials[i].EnableKeyword("_EMISSION");
        }

        static void Begin()
        {
            vertices=new List<Vector3>();
            indices=new List<int>[materials.Length];
            for(int i=0;i<indices.Length;i++)indices[i]=new List<int>();
        }
        static Mesh End(string name)
        {
            var mesh=new Mesh{name=name};
            if(vertices.Count>=65535) mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            if(indices[Mirror].Count>0)
            {
                var uv=new Vector2[vertices.Count];
                foreach(int i in indices[Mirror])
                {
                    Vector3 p=vertices[i];
                    if(Abs(p.x)<.4f)
                        uv[i]=new Vector2(.5f-(p.x+.086f)*2.95f,.5f+(p.y-1.244f)*11.7f);
                    else
                        uv[i]=new Vector2(.5f-.327f*Sign(p.x)-(p.x-.822f*Sign(p.x))*1.91f,
                            .5f+(p.y-.982f)*9.79f);
                }
                mesh.uv=uv;
            }
            var used=new List<Material>();
            for(int i=0;i<indices.Length;i++)
                if(indices[i].Count>0) used.Add(materials[i]);
            assignments.Add(mesh,used.ToArray());
            mesh.subMeshCount=used.Count;
            int sub=0;
            for(int i=0;i<indices.Length;i++)
                if(indices[i].Count>0) mesh.SetTriangles(indices[i],sub++,false);
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
        }
        static void Quad(int m,int a,int b,int c,int d,Vector3 outside)
        {
            if(Vector3.Dot(Vector3.Cross(vertices[c]-vertices[a],vertices[d]-vertices[b]),outside)<0)
                (b,d)=(d,b);
            var list=indices[m];
            list.Add(a);list.Add(b);list.Add(c);list.Add(c);list.Add(d);list.Add(a);
        }
        static void Face(int m,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 outside)
        {
            int k=vertices.Count;
            vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
            Quad(m,k,k+1,k+2,k+3,outside);
        }
        static void Grid(int m,int nu,int nv,Vector3 outside,Func<float,float,Vector3> sample)
        {
            for(int j=0;j<=nv;j++)
            for(int i=0;i<=nu;i++)
            {
                int k=vertices.Count;
                vertices.Add(sample(i/(float)nu,j/(float)nv));
                if(i*j!=0) Quad(m,k-nu-2,k-nu-1,k,k-1,outside);
            }
        }
        static void Block(int m,Vector3 center,Vector3 a,Vector3 b,Vector3 c)
        {
            void End(Vector3 w,Vector3 u,Vector3 v)=>
                Face(m,center+w-u-v,center+w+u-v,center+w+u+v,center+w-u+v,w);
            End(c,a,b);End(-c,b,a);
            End(a,b,c);End(-a,c,b);
            End(b,c,a);End(-b,a,c);
        }
        static void Box(int m,Vector3 center,Vector3 size)=>Block(m,center,X*size.x*.5f,Y*size.y*.5f,Z*size.z*.5f);
        static void Rod(int m,Vector3 start,Vector3 end,float radius,int steps=8)
        {
            var axis=(end-start).normalized;
            var a=Vector3.Cross(axis,Abs(axis.y)>.8f?Z:Y).normalized;
            var b=Vector3.Cross(axis,a);
            Vector3 p=a*radius;
            for(int i=1;i<=steps;i++)
            {
                float t=Tau*i/steps;
                var q=radius*(a*Cos(t)+b*Sin(t));
                Face(m,start+p,start+q,end+q,end+p,p+q);
                Face(m,end,end+p,end+q,end,axis);
                p=q;
            }
        }

        static void CaliperBody()
        {
            // Fixed to the suspension, unlike the vented disc in E30Wheels.
            Box(Caliper,new(.037f,0,-.162f),new(.040f,.110f,.019f));
            Box(Caliper,new(.049f,0,-.137f),new(.018f,.091f,.038f));
            Box(Caliper,new(.058f,0,-.149f),new(.003f,.067f,.008f));
            foreach(int s in new[]{-1,1})
            {
                Rod(Caliper,new(.041f,s*.044f,-.139f),new(.057f,s*.044f,-.139f),.014f,16);
                Rod(Caliper,new(.057f,s*.044f,-.139f),new(.060f,s*.044f,-.139f),.0048f,6);
            }
        }

        static void Tire()
        {
            materials[Rubber].shader=Resources.Load<Shader>("E30/BasketWeave");
            // Curved shoulders share normals across the crown. Each recessed
            // channel has a pair of hard edges instead of a dark painted stripe.
            foreach(int s in new[]{-1,1})
            {
                float x0=0, r0=.31f;
                void Profile(params Vector2[] stations)
                {
                    const int steps=120;
                    for(int j=0;j<=stations.Length;j++)
                    {
                        float x=j==0?x0:stations[j-1].x;
                        float r=j==0?r0:stations[j-1].y;
                        for(int i=0;i<steps;i++)
                        {
                            float t=s*i*Tau/steps;
                            vertices.Add(new Vector3(s*x,r*Cos(t),r*Sin(t)));
                        }
                        if(j==0) continue;
                        for(int i=0;i<steps;i++)
                        {
                            int k=vertices.Count-steps+i;
                            int next=i==steps-1?k-steps+1:k+1;
                            Quad(Rubber,k-steps,next-steps,next,k,Vector3.zero);
                        }
                    }
                    x0=stations[stations.Length-1].x;
                    r0=stations[stations.Length-1].y;
                }
                Profile(new(.012f,.31f),new(.013f,.3097f));
                Profile(new(.014f,.304f),new(.019f,.304f),new(.020f,.3097f));
                Profile(new(.021f,.31f),new(.047f,.3096f),new(.048f,.3092f));
                Profile(new(.049f,.3036f),new(.054f,.3036f),new(.055f,.3092f));
                Profile(new(.056f,.3096f),new(.074f,.309f),new(.082f,.3076f),
                    new(.090f,.305f),new(.096f,.301f),new(.101f,.296f),
                    new(.105f,.289f),new(.108f,.281f),new(.1095f,.273f),
                    new(.110f,.268f),new(.1098f,.26f),new(.108f,.249f),new(.106f,.242f));
                Profile(new(.107f,.24f),new(.1072f,.238f),new(.1064f,.236f),
                    new(.103f,.234f),new(.096f,.233f));
                if(s<0)Profile(new(.090f,.201f),new(.089f,.120f),new(.088f,0));
                else
                {
                    // Slip the bead behind the barrel, clear of the machined
                    // rim, bolt heads and inset wheel face.
                    Profile(new(.069f,.231f),new(.038f,.221f),new(.016f,.199f));
                }
            }
        }

    }
}


