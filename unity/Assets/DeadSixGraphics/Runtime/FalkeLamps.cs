using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using DeadSix;

namespace DeadSixGraphics
{
    // Local coordinates measured on the Falke body. Use a separate visual
    // mesh for the fluted lenses so no parts of the glTF atlas are remapped.
    public sealed class FalkeLamps : MonoBehaviour
    {
        public Car car;
        GameObject rig;
        Material dipped, running, stop;
        Light spill;
        Mesh lenses;
        bool braking;

        void OnEnable()
        {
            if (!car || !car.Drive) return;
            if (rig) { rig.SetActive(true); return; }
            rig = new GameObject("Falke road lights") { hideFlags=HideFlags.DontSave };
            rig.transform.SetParent(car.transform,false);
            var shader = Resources.Load<Shader>("DSG/Lens");
            Material Lamp(Color c)
            {
                var m = new Material(shader) {hideFlags=HideFlags.DontSave};
                m.SetColor("_EmissionColor",c);
                return m;
            }
            dipped = Lamp(new Color(6.8f,5.8f,4.4f));
            running = Lamp(new Color(2.45f,.028f,.007f));
            stop = Lamp(new Color(.58f,.006f,.001f));

            Light Beam(Vector3 at, Quaternion turn, Color color, float range,float angle,float power)
            {
                var l = new GameObject("Beam").AddComponent<Light>();
                l.transform.SetParent(rig.transform,false);
                l.transform.SetLocalPositionAndRotation(at,turn);
                l.type=LightType.Spot;
                l.shadows=LightShadows.None;
                l.color=color;
                l.intensity=power;
                l.range=range;
                l.spotAngle=angle;
                l.innerSpotAngle=angle*.47f;
                return l;
            }
            var v = new List<Vector3>();
            var tris = new [] { new List<int>(), new List<int>(), new List<int>() };
            void Triangle(int slot,int a,int b,int c)
            {
                tris[slot].Add(a); tris[slot].Add(b); tris[slot].Add(c);
            }
            foreach (int side in new[] {-1,1})
            {
                Beam(new Vector3(side*.616f,.665f,2.17f),Quaternion.Euler(6f,side*3f,0),
                    new Color(1,.935f,.79f),39,45,380);
                int hub=v.Count;
                for (int i=-1;i<=48;i++)
                {
                    float a=i*(2*Mathf.PI/48f);
                    float x=i<0 ? 0 : Mathf.Cos(a)*.061f;
                    float y=i<0 ? 0 : Mathf.Sin(a)*.061f;
                    v.Add(new Vector3(side*(.62f+x),.662f+y,2.083f-.17f*x));
                    if (i>0) Triangle(0,hub,hub+i,hub+i+1);
                }
                // Leave reverse and indicator sections visible on the original model.
                Vector3 Tail(float x,float y)
                {
                    float z=x<.50f ? 2.101f-(x-.40f)*.07f :
                        x<.60f ? 2.094f-(x-.50f)*.11f : 2.083f-(x-.60f)*.163f;
                    return new Vector3(side*x,y-.023f*(x-.4f),-z-.006f+.018f*(y-.61f));
                }
                for(int i=0;i<21;i++)
                for(int j=0;j<2;j++)
                {
                    float x=.409f+i*.0125f, y=.618f+j*.077f;
                    int n=v.Count, slot=j==0 ? 1 : 2;
                    v.Add(Tail(x,y)); v.Add(Tail(x+.0112f,y));
                    v.Add(Tail(x+.0112f,y+.060f)); v.Add(Tail(x,y+.060f));
                    Triangle(slot,n,n+1,n+2); Triangle(slot,n,n+2,n+3);
                }
            }
            spill=Beam(new Vector3(0,.56f,-2.14f),Quaternion.Euler(49,180,0),new Color(1,.035f,.01f),3.4f,140,.48f);
            lenses = new Mesh {name="Falke lens inserts",hideFlags=HideFlags.DontSave};
            lenses.SetVertices(v);
            lenses.subMeshCount=3;
            for(int i=0;i<3;i++) lenses.SetTriangles(tris[i],i);
            lenses.RecalculateNormals();
            lenses.RecalculateBounds();
            rig.AddComponent<MeshFilter>().sharedMesh=lenses;
            var renderer=rig.AddComponent<MeshRenderer>();
            renderer.sharedMaterials=new[] {dipped,running,stop};
            renderer.shadowCastingMode=ShadowCastingMode.Off;
        }

        void LateUpdate()
        {
            if (!car || !car.Drive || !spill) return;
            bool now=car.Drive.handbrake || car.Drive.both ||
                (car.Drive.gas<-.05f && Vector3.Dot(car.Drive.Velocity,car.transform.forward)>.2f);
            if (now==braking) return;
            braking=now;
            spill.intensity=now?2.6f:.48f;
            stop.SetColor("_EmissionColor",now ? new Color(7.6f,.12f,.013f) : new Color(.58f,.006f,.001f));
        }
        void OnDisable() { if (rig) rig.SetActive(false); }
        void OnDestroy()
        {
            if (rig) Destroy(rig);
            foreach (var m in new[] {dipped,running,stop}) if (m) Destroy(m);
            if (lenses) Destroy(lenses);
        }
    }
}