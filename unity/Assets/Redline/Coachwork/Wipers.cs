using UnityEngine;
using static UnityEngine.Mathf;

namespace Redline
{
    public static partial class Coupe
    {
        // Both arms and their flexible blades share one small dynamic mesh.
        // Projecting each blade section back onto the curved windscreen keeps
        // the tips on the glass throughout the sweep.
        const int BladeSections=16, Sections=BladeSections+3;
        static readonly Vector3[] bladePoints=new Vector3[2*Sections*8];
        static Mesh wiperMesh;
        static float washPhase;
        static int lastWeather;
        static void MountWipers(Transform parent)
        {
            if(!wiperMesh)
            {
                wiperMesh=new Mesh{name="Twin windscreen wipers"};
                wiperMesh.MarkDynamic();
                var triangles=new int[2*Sections*36];
                int k=0;
                for(int i=0;i<bladePoints.Length;i+=8)
                {
                    void Side(int a,int b,int c,int d)
                    {
                        triangles[k++]=i+a;triangles[k++]=i+b;triangles[k++]=i+c;
                        triangles[k++]=i+a;triangles[k++]=i+c;triangles[k++]=i+d;
                    }
                    Side(0,3,2,1);Side(4,5,6,7);
                    for(int j=0;j<4;j++)
                    {
                        int next=(j+1)%4;
                        Side(j,next,next+4,j+4);
                    }
                }
                wiperMesh.vertices=bladePoints;
                wiperMesh.triangles=triangles;
            }
            var pair=new GameObject("Wiper linkage");
            pair.transform.SetParent(parent,false);
            pair.AddComponent<MeshFilter>().sharedMesh=wiperMesh;
            pair.AddComponent<MeshRenderer>().sharedMaterial=materials[Satin];
            washPhase=lastWeather=0;
            Sweep(0);
        }

        public static void Wipers(int weather)
        {
            if(!wiperMesh)return;
            if(weather<2)
            {
                if(lastWeather>=2)Sweep(0);
                washPhase=0;
            }
            else
            {
                float sweep=weather==2?1.09f:1.54f;
                float pause=weather==2?.055f:.81f;
                washPhase=Repeat(washPhase+Time.deltaTime,sweep+pause);
                if(washPhase<sweep || washPhase-Time.deltaTime<sweep || weather!=lastWeather)
                    Sweep(.5f-.5f*Cos(Tau*Clamp01(washPhase/sweep)));
            }
            lastWeather=weather;
            Shader.SetGlobalFloat("_R6WashPhase",washPhase);
        }

        static void Sweep(float amount)
        {
            float angle=(3+amount*68)*Deg2Rad;
            float along=Cos(angle),rise=Sin(angle);
            int k=0;
            for(int arm=0;arm<2;arm++)
            {
                float pivot=arm==0?-.592f:-.040f;
                Vector3 Contact(float d,float side,float lift)
                {
                    float v=.066f+(d*rise+side*along)/.789f;
                    float x=(pivot+d*along-side*rise)/CabWidth(v);
                    return Screen(1,x,v)+new Vector3(0,.84f,.54f)*lift;
                }
                void Link(Vector3 a,Vector3 b,float width,float thickness)
                {
                    Vector3 axis=(b-a).normalized;
                    Vector3 e=Vector3.Cross(new Vector3(0,.84f,.54f),axis).normalized;
                    Vector3 n=Vector3.Cross(axis,e)*thickness;
                    e*=width;
                    bladePoints[k++]=a-e-n;bladePoints[k++]=a+e-n;
                    bladePoints[k++]=a+e+n;bladePoints[k++]=a-e+n;
                    bladePoints[k++]=b-e-n;bladePoints[k++]=b+e-n;
                    bladePoints[k++]=b+e+n;bladePoints[k++]=b-e+n;
                }
                Vector3 hinge=Contact(.287f,.040f,.017f);
                Link(Contact(-.012f,0,.014f),Contact(.072f,0,.017f),.010f,.006f);
                Link(Contact(.062f,0,.017f),hinge,.005f,.004f);
                Link(Contact(.265f,.040f,.012f),Contact(.312f,.040f,.012f),.008f,.008f);
                Vector3 previous=Contact(.035f,.040f,.006f);
                for(int j=1;j<=BladeSections;j++)
                {
                    Vector3 p=Contact(.035f+j*(.504f/BladeSections),.040f,.006f);
                    Link(previous,p+(p-previous)*.012f,.0045f,.0055f);
                    previous=p;
                }
            }
            wiperMesh.SetVertices(bladePoints);
            wiperMesh.RecalculateNormals();
            wiperMesh.RecalculateBounds();
        }
    }
}


