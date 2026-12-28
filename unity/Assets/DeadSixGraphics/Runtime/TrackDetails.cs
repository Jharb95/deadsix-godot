using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeadSixGraphics
{
    // Visual road furniture only. All coordinates are local to Test track,
    // including its 180 degree rotation at the garage. No collider or lights.
    [DisallowMultipleComponent]
    public sealed class TrackDetails : MonoBehaviour
    {
        public Transform trackRoot;
        GameObject markers;
        Mesh mesh;
        Material[] finishes;

        void OnEnable()
        {
            if (!Application.isPlaying || !trackRoot || !trackRoot.Find("Course/Paint")) return;
            if (markers)
            {
                markers.SetActive(true);
                return;
            }
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (!lit || !lit.isSupported) return;
            Material Finish(string label, Color color, float metal, float smooth, float glow = 0)
            {
                var m = new Material(glow>0 ? Resources.Load<Shader>("DSG/Lens") : lit) { name = label, hideFlags = HideFlags.DontSave };
                if (glow>0) m.SetColor("_EmissionColor", color*(glow*.53f));
                else
                {
                    m.SetColor("_BaseColor", color);
                    m.SetFloat("_Metallic", metal);
                    m.SetFloat("_Smoothness", smooth);
                }
                return m;
            }
            finishes = new[]
            {
                Finish("Graphite surround", new Color(.09f,.11f,.13f), .21f,.38f),
                Finish("Rolled aluminium", new Color(.65f,.68f,.72f), .74f,.74f),
                Finish("Amber reflector", new Color(1,.52f,.13f), .08f,.86f,4.8f),
                Finish("Ice reflector", new Color(.46f,.84f,1), .08f,.86f,3.9f)
            };
            mesh = Build();
            markers = new GameObject("Track edge reflectors") { hideFlags = HideFlags.DontSave };
            markers.transform.SetParent(trackRoot,false);
            markers.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = markers.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = finishes;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        void OnDisable()
        {
            if (markers) markers.SetActive(false);
        }

        void OnDestroy()
        {
            if (markers) Destroy(markers);
            if (mesh) Destroy(mesh);
            if (finishes != null)
                foreach (var m in finishes) if (m) Destroy(m);
        }

        static Mesh Build()
        {
            const int graphite=0, silver=1, amber=2, ice=3;
            var points = new List<Vector3>(32000);
            var faces = new List<int>[4];
            for (int i=0;i<faces.Length;i++) faces[i]=new List<int>();
            void Quad(int finish,Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                int k=points.Count;
                points.Add(a); points.Add(b); points.Add(c); points.Add(d);
                var ix=faces[finish];
                ix.Add(k); ix.Add(k+1); ix.Add(k+2);
                ix.Add(k); ix.Add(k+2); ix.Add(k+3);
            }

            // Chamfered footprint, metal lip and two banks of individually
            // recessed lenses. Raised faces read at a low chase-camera angle.
            Vector2[] outline={ new(-.8f,-1),new(-1,-.65f),new(-1,.65f),new(-.8f,1),
                                new(.8f,1),new(1,.65f),new(1,-.65f),new(.8f,-1) };
            void Stud(float x,float z,float yaw,int lens)
            {
                var center=new Vector3(x,0,z);
                var rot=Quaternion.Euler(0,yaw,0);
                Vector3 P(float u,float h,float v) => center+rot*new Vector3(u,h,v);
                Vector3 Rim(int i,float w,float h,float d) => P(outline[i].x*w,h,outline[i].y*d);
                void Band(int finish,float w0,float h0,float d0,float w1,float h1,float d1)
                {
                    for (int i=0;i<8;i++)
                    {
                        int j=(i+1)%8;
                        Quad(finish,Rim(i,w0,h0,d0),Rim(j,w0,h0,d0),Rim(j,w1,h1,d1),Rim(i,w1,h1,d1));
                    }
                }
                Band(graphite,.175f,.001f,.124f, .17f,.009f,.12f);
                Band(silver,.17f,.009f,.12f, .159f,.016f,.109f);
                Band(graphite,.159f,.016f,.109f, .135f,.051f,.041f);
                for (int i=1;i<7;i++)
                {
                    int k=points.Count;
                    points.Add(Rim(0,.135f,.051f,.041f));
                    points.Add(Rim(i,.135f,.051f,.041f));
                    points.Add(Rim(i+1,.135f,.051f,.041f));
                    faces[silver].Add(k); faces[silver].Add(k+1); faces[silver].Add(k+2);
                }
                for(int side=-1;side<=1;side+=2)
                for(int j=-1;j<=1;j++)
                {
                    float u=.073f*j, edge=.033f*side;
                    Quad(lens, P(u+edge,.019f,side*.109f),P(u+edge,.052f,side*.046f),
                               P(u-edge,.052f,side*.046f),P(u-edge,.019f,side*.109f));
                }
                Quad(lens,P(-.095f,.052f,-.019f),P(-.095f,.052f,.019f),
                          P(.095f,.052f,.019f),P(.095f,.052f,-.019f));
            }

            // TrackBuilder.Course uses 6.4 m gates. Keep clear of cone bases,
            // arrows, checkers and stop lines, including on the return chicane.
            for(int side=-1;side<=1;side+=2)
            {
                int tint=side<0?amber:ice;
                for(int x=4;x<=36;x+=4) Stud(x,12-side*3.85f,90,tint);
                for(int z=10;z<=18;z+=2) Stud(45+side*4f,z,0,tint);
                for(int z=22;z<=102;z+=4) Stud(45+side*4f,z,0,tint);
                for(int x=-28;x<=28;x+=4) Stud(x,118+side*4f,90,tint);
                for(int turn=-1;turn<=1;turn+=2)
                for(int i=0;i<=9;i++)
                {
                    float a=i*10*Mathf.Deg2Rad;
                    float radius=14+side*4.45f;
                    Stud(turn*(31+radius*Mathf.Cos(a)),104+radius*Mathf.Sin(a),-turn*i*10,tint);
                }
                Vector2[] gates={ new(-45,104),new(-47.6f,88),new(-42.4f,68),new(-47.6f,48),
                                  new(-45,32),new(-45,24),new(-45,12) };
                for(int i=1;i<gates.Length;i++)
                {
                    var delta=gates[i]-gates[i-1];
                    int count=Mathf.RoundToInt(delta.magnitude/4);
                    for(int j=1;j<=count;j++)
                    {
                        var p=gates[i-1]+delta*(j/(float)count);
                        Stud(p.x-side*4,p.y,Mathf.Atan2(delta.x,delta.y)*Mathf.Rad2Deg,tint);
                    }
                }
                // The practice ring is independent of the timed course.
                // Leave gaps at both entrances and stay off the painted arcs.
                int n=side<0?14:20;
                float r=side<0?6.92f:14.51f;
                for(int i=0;i<n;i++)
                {
                    if(side>0 && (i==0 || i==10))continue;
                    float a=360f*i/n;
                    Stud(16+r*Mathf.Sin(a*Mathf.Deg2Rad),60+r*Mathf.Cos(a*Mathf.Deg2Rad),a+90,tint);
                }
            }
            var result=new Mesh { name="Bevelled track studs", hideFlags=HideFlags.DontSave };
            result.SetVertices(points);
            result.subMeshCount=faces.Length;
            for(int i=0;i<faces.Length;i++)result.SetTriangles(faces[i],i,false);
            result.RecalculateBounds();
            result.RecalculateNormals();
            result.UploadMeshData(true);
            return result;
        }
    }
}
