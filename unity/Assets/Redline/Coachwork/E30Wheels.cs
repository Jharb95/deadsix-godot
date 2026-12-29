using UnityEngine;
using System.Collections.Generic;

namespace Redline
{
    // The spokes, stepped rim, roundel and brake disc share a draw call.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    internal static class E30Wheels
    {
        static Mesh powderWhite,bronze;
        static bool club;
        static readonly MeshFilter[] rims=new MeshFilter[4];
        static Material metal;
        public static void SetClub(bool enabled)
        {
            club=enabled;
            foreach(var rim in rims)
                if(rim)rim.sharedMesh=club?bronze:powderWhite;
        }
        public static void Create(Transform[] hubs)
        {
            if(!powderWhite)powderWhite=Build(false);
            if(!bronze)bronze=Build(true);
            if(!metal)metal=new Material(Resources.Load<Shader>("E30/BasketWeave")){name="Cast alloy and turned lip"};
            for(int i=0;i<4;i++)
            {
                var p=new GameObject("Cross-spoke alloy");
                p.transform.SetParent(hubs[i],false);
                if((i&1)==0)p.transform.localRotation=Quaternion.Euler(0,180,0);
                rims[i]=p.AddComponent<MeshFilter>();
                rims[i].sharedMesh=club?bronze:powderWhite;
                p.AddComponent<MeshRenderer>().sharedMaterial=metal;
            }
        }

        // Surface indices correspond to the finishes in BasketWeave.shader. The
        // tread mesh uses channel zero, leaving the hub a single material.
        const int Alloy=1, Bright=2, Dish=3, Flank=4, Iron=5, Dark=6, White=7, Blue=8, Plinth=9, Fastener=10;
        const float turn=2*Mathf.PI;
        static Vector3 P(float x,float r,float t)=>new(x,r*Mathf.Cos(t),r*Mathf.Sin(t));

        static Mesh Build(bool modified)
        {
            var points=new List<Vector3>(22000);
            var normals=new List<Vector3>(22000);
            var indices=new List<int>(52000);
            var uv=new List<Vector2>(22000);
            void Vertex(Vector3 p,Vector3 normal,int surface)
            {
                points.Add(p);
                normals.Add(normal);
                uv.Add(new Vector2(surface,0));
            }
            void Quad(int a,int b,int c,int d)
            {
                indices.Add(a);indices.Add(b);indices.Add(c);
                indices.Add(c);indices.Add(d);indices.Add(a);
            }
            // Analytic normals around turned profiles keep the specular band
            // continuous at grazing angles. Deliberately flat hex fasteners.
            void Ring(float x1,float r1,float x2,float r2,int surface,int n=120,Vector3 center=default)
            {
                int start=points.Count;
                var slope=new Vector2(r2-r1,x1-x2).normalized;
                for(int j=0;j<n;j++)
                {
                    float t=turn*j/n;
                    var a=center+P(x1,r1,t);
                    var b=center+P(x2,r2,t);
                    int k=points.Count;
                    if(n<=8)
                    {
                        float end=t+turn/n;
                        var face=P(slope.x,slope.y,t+.5f*turn/n);
                        Vertex(a,face,surface);Vertex(b,face,surface);
                        Vertex(center+P(x2,r2,end),face,surface);
                        Vertex(center+P(x1,r1,end),face,surface);
                        Quad(k,k+1,k+2,k+3);
                    }
                    else
                    {
                        var normal=P(slope.x,slope.y,t);
                        Vertex(a,normal,surface);Vertex(b,normal,surface);
                        int next=j==n-1?start:k+2;
                        Quad(k,k+1,next+1,next);
                    }
                }
            }

            // Shadowed inner barrel behind the steel friction track.
            Ring(-.067f,0,-.067f,.201f,Dark);
            Ring(-.067f,.201f,.060f,.197f,Plinth);
            Ring(.035f,.156f,.035f,.157f,Plinth);
            Ring(.035f,.157f,.027f,.157f,Iron);
            Ring(.026f,.157f,.013f,.157f,Plinth);
            Ring(.044f,0,.044f,.083f,Flank);
            Ring(.044f,.083f,.035f,.088f,Plinth);
            Ring(.035f,.088f,.035f,.150f,Iron);
            Ring(.035f,.150f,.035f,.156f,Iron);
            for(int hole=0;hole<18;hole++)
                for(int row=0;row<3;row++)
                {
                    var ctr=P(0,.105f+.0165f*row,hole*turn/18+.058f*row);
                    Ring(.03535f,0,.03535f,.0027f,Dark,6,ctr);
                }

            // Recessed cast web, machined ledge, two polished beads and rim.
            Ring(.060f,.197f,.075f,.198f,Flank);
            Ring(.075f,.198f,.079f,.201f,Alloy);
            Ring(.079f,.201f,.079f,.211f,Dish);
            Ring(.079f,.211f,.082f,.212f,Flank);
            Ring(.082f,.212f,.084f,.214f,Bright);
            Ring(.084f,.214f,.089f,.215f,Plinth);
            Ring(.089f,.215f,.093f,.217f,Dish);
            Ring(.093f,.217f,.097f,.220f,Bright);
            Ring(.097f,.220f,.099f,.223f,Dish);
            Ring(.099f,.223f,.100f,.225f,Alloy);
            Ring(.100f,.225f,.102f,.226f,Bright);
            Ring(.102f,.226f,.106f,.227f,Flank);
            Ring(.106f,.227f,.108f,.229f,Bright);
            Ring(.108f,.229f,.108f,.232f,Dish);
            Ring(.108f,.232f,.106f,.234f,Bright);
            Ring(.106f,.234f,.096f,.235f,Flank);

            // Classic uses intersecting tangents. The lighter Club design
            // branches out from ten rounded Y junctions on the same boss.
            int count=modified?10:15;
            for(int j=0;j<count;j++)
            {
                float t=j*turn/count;
                for(int side=-1;side<=1;side+=2)
                {
                    Vector3 start=P(.093f,.055f,t-side*(modified ? .248f : .103f));
                    Vector3 end=P(.072f,.201f,t+side*(modified ? .413f : .738f));
                    var across=Vector3.Cross(Vector3.right,end-start).normalized;
                    Vector3 Stem(float u,float width,float depth)
                    {
                        float w=.0053f-.00195f*u+.0018f*Mathf.Pow(u,8);
                        float camber=.007f*Mathf.Sin(Mathf.PI*u);
                        var center=Vector3.Lerp(start,end,u);
                        if(modified)
                        {
                            // Rounded root relief feeds two straight tapered
                            // load paths. Flare into the rim just at the toe.
                            w=.00435f+.0096f*Mathf.Pow(1-u,4)+.0026f*Mathf.Pow(u,8);
                            camber+=.004f*Mathf.Pow(1-u,3)-.0024f*u*(1-u);
                        }
                        return center+across*(w*width)+Vector3.right*(camber+depth);
                    }
                    void Strip(float w0,float d0,float w1,float d1,int surface)
                    {
                        int spans=modified?12:7;
                        for(int k=0;k<=spans;k++)
                        {
                            float u=k/(float)spans;
                            int index=points.Count;
                            var a=Stem(u,w0,d0);
                            var b=Stem(u,w1,d1);
                            var axis=Stem(u+.002f,0,0)-Stem(u-.002f,0,0);
                            var normal=Vector3.Cross(axis.normalized,(b-a).normalized).normalized;
                            Vertex(a,normal,surface);Vertex(b,normal,surface);
                            if(k>0)Quad(index-2,index,index+1,index-1);
                        }
                    }
                    Strip(-1.08f,-.014f,-1f,-.002f,Flank);
                    Strip(-1f,-.002f,-.58f,.00035f,Dish);
                    Strip(-.58f,.00035f,0,.00095f,Alloy);
                    Strip(0,.00095f,.58f,.00035f,Alloy);
                    Strip(.58f,.00035f,1f,-.002f,Dish);
                    Strip(1f,-.002f,1.08f,-.014f,Flank);

                }
            }
            for(int j=0;j<30;j++)
            {
                var bolt=P(0,.206f,(j+.5f)*turn/30);
                Ring(.0798f,0,.0798f,.00515f,Dark,12,bolt);
                Ring(.080f,.0045f,.084f,.0041f,Bright,6,bolt);
                Ring(.084f,0,.084f,.0041f,Fastener,6,bolt);
                Ring(.0842f,0,.0842f,.00175f,Dark,6,bolt);
            }
            // Raised centre, lug pockets and blue / white enamel insert.
            if(modified)
            {
                Ring(.098f,0,.098f,.056f,Alloy,72);
                Ring(.098f,.056f,.100f,.058f,Flank,72);
                Ring(.100f,.058f,.100f,.061f,Bright,72);
                Ring(.100f,.061f,.098f,.064f,Alloy,72);
                Ring(.098f,.064f,.095f,.069f,Alloy,72);
                Ring(.095f,.069f,.079f,.072f,Flank,72);
            }
            else
            {
                Ring(.098f,0,.098f,.052f,Alloy,72);
                Ring(.098f,.052f,.094f,.061f,Dish,72);
                Ring(.094f,.061f,.079f,.066f,Flank,72);
            }
            for(int i=0;i<5;i++)
            {
                var o=P(0,.048f,turn*i/5);
                Ring(.0985f,0,.0985f,.009f,Dark,16,o);
                Ring(.099f,.009f,.0986f,.010f,Bright,16,o);
                Ring(.101f,.006f,.0986f,.007f,Flank,6,o);
                Ring(.1025f,.0045f,.101f,.006f,Bright,6,o);
                Ring(.1025f,0,.1025f,.0045f,Flank,6,o);
            }
            Ring(.104f,.032f,.099f,.037f,Bright,60);
            Ring(.104f,0,.104f,.032f,Dark,60);
            Ring(.105f,.021f,.105f,.022f,Bright,60);
            for(int i=0;i<48;i++)
            {
                int k=points.Count;
                int finish=i/12%2==0?White:Blue;
                Vertex(P(.106f,0,0),Vector3.right,finish);
                Vertex(P(.105f,.0209f,turn*i/48),Vector3.right,finish);
                Vertex(P(.105f,.0209f,turn*(i+1)/48),Vector3.right,finish);
                indices.Add(k);indices.Add(k+1);indices.Add(k+2);
            }
            var wheel=new Mesh{name=modified?"Club split spokes":"Classic white basket weave"};
            wheel.SetVertices(points);wheel.SetNormals(normals);wheel.SetUVs(0,uv);
            wheel.SetTriangles(indices,0);
            // Include the larger outer lip and outboard Club fit in culling.
            if(modified)wheel.bounds=new Bounds(new Vector3(.058f,0,0),new Vector3(.24f,.55f,.55f));
            wheel.UploadMeshData(true);
            return wheel;
        }
    }
}


