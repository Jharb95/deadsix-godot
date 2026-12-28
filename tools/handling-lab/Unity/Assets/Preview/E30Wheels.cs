using UnityEngine;
using System.Collections.Generic;

namespace DeadSix
{
    // Silver cross-spokes and a turned lip, kept on the four spinning hubs.
    internal static class E30Wheels
    {
        static Mesh wheel;
        static Material metal;
        static Texture2D palette;
        public static void Create(Transform[] hubs)
        {
            if(!wheel || !metal)Build();
            for(int i=0;i<4;i++)
            {
                var p=new GameObject("Cross-spoke alloy");
                p.transform.SetParent(hubs[i],false);
                if((i&1)==0)p.transform.localRotation=Quaternion.Euler(0,180,0);
                p.AddComponent<MeshFilter>().sharedMesh=wheel;
                p.AddComponent<MeshRenderer>().sharedMaterial=metal;
            }
        }
        static void Build()
        {
            var points=new List<Vector3>();
            var indices=new List<int>();
            var uv=new List<Vector2>();
            Color32[] paint={new Color32(241,244,248,255),new Color32(129,140,153,255),
                new Color32(22,24,28,255),new Color32(70,80,91,255),
                new Color32(255,255,255,255),new Color32(24,112,203,255)};
            palette=new Texture2D(paint.Length,1,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
            palette.SetPixels32(paint);palette.Apply(false,true);
            metal=new Material(Shader.Find("Standard")){mainTexture=palette,name="Turned silver"};
            metal.SetFloat("_Metallic",.36f);
            metal.SetFloat("_Glossiness",.56f);
            const float tau=2f*Mathf.PI;
            Vector3 Point(float x,float r,float t)=>new Vector3(x,r*Mathf.Cos(t),r*Mathf.Sin(t));
            void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int color)
            {
                int i=points.Count;
                points.Add(a);points.Add(b);points.Add(c);points.Add(d);
                for(int j=0;j<4;j++)uv.Add(new Vector2((color+.5f)/paint.Length,.5f));
                indices.Add(i);indices.Add(i+1);indices.Add(i+2);
                indices.Add(i+2);indices.Add(i+3);indices.Add(i);
            }
            void Ring(float x1,float r1,float x2,float r2,int color,int n=64,Vector3 center=default)
            {
                for(int j=0;j<n;j++)
                {
                    float a=tau*j/n,b=tau*(j+1)/n;
                    Face(center+Point(x1,r1,a),center+Point(x2,r2,a),center+Point(x2,r2,b),center+Point(x1,r1,b),color);
                }
            }
            // Brake rotor and deep dish. The original rubber tire stays in place.
            Ring(.050f,0,.050f,.248f,2);
            Ring(.051f,.034f,.051f,.162f,3);
            Ring(.052f,.157f,.052f,.161f,1);
            Ring(.050f,.202f,.083f,.205f,1);
            Ring(.083f,.205f,.084f,.217f,0);
            Ring(.084f,.217f,.099f,.229f,1);
            Ring(.099f,.229f,.106f,.232f,4);
            Ring(.106f,.232f,.1065f,.236f,1);
            Ring(.1065f,.236f,.110f,.245f,2);
            Ring(.110f,.245f,.111f,.265f,2);
            Ring(.111f,.265f,.100f,.283f,2);
            Ring(.089f,.207f,.089f,.211f,4);
            for(int n=0;n<15;n++)
            {
                float t=tau*n/15;
                for(int side=-1;side<=1;side+=2)
                {
                    float a=t-side*.054f,b=t+side*.333f;
                    Vector3 u=Point(.092f,.054f,a-.091f),v=Point(.078f,.208f,b-.024f);
                    Vector3 w=Point(.078f,.208f,b+.024f),x=Point(.092f,.054f,a+.091f);
                    Vector3 bevel=Vector3.right*.006f,back=Vector3.left*.017f;
                    var s=(u+x)/2+bevel;var e=(v+w)/2+bevel;
                    Face(u,v,e,s,0);Face(s,e,w,x,4);
                    Face(v,u,u+back,v+back,1);Face(x,w,w+back,x+back,1);
                }
                Ring(.085f,0,.086f,.0038f,2,8,Point(0,.214f,t));
            }
            Ring(.091f,.020f,.096f,.054f,0);Ring(.096f,.054f,.088f,.071f,1);
            Ring(.098f,0,.098f,.032f,2);Ring(.098f,.030f,.096f,.034f,4);
            for(int i=0;i<5;i++)
            {
                Vector3 o=Point(0,.045f,tau*i/5);
                Ring(.098f,0,.098f,.008f,2,10,o);
                Ring(.101f,0,.101f,.005f,1,6,o);
            }
            for(int i=0;i<24;i++)
                Face(Point(.100f,0,0),Point(.100f,.022f,tau*i/24),Point(.100f,.022f,tau*(i+1)/24),
                    Point(.100f,0,0),(i/6%2)==0?4:5);
            wheel=new Mesh{name="E30 cross-spoke face"};
            wheel.SetVertices(points);wheel.SetUVs(0,uv);wheel.SetTriangles(indices,0);
            wheel.RecalculateNormals();wheel.UploadMeshData(true);
        }
    }
}
