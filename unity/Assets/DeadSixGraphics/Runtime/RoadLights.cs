using UnityEngine;
using DeadSix;
namespace DeadSixGraphics
{
    public sealed class RoadLights : MonoBehaviour
    {
        public Car car;
        Transform rig;
        Light rear;
        void OnEnable()
        {
            if (!car) return;
            if (rig) {rig.gameObject.SetActive(true);return;}
            var size=car.kind.size;
            rig = new GameObject("Road lamps").transform;
            rig.SetParent(car.transform,false);
            Light Lamp(Vector3 pos,float angle,float yaw,float power, Color tint,float range,float spread)
            {
                var light = new GameObject("Lamp").AddComponent<Light>();
                light.transform.SetParent(rig,false);
                light.transform.SetLocalPositionAndRotation(pos,Quaternion.Euler(angle,yaw,0));
                light.type=LightType.Spot;
                light.color=tint;
                light.intensity=power;
                light.spotAngle=spread;
                light.innerSpotAngle=.58f*spread;
                light.range=range;
                return light;
            }
            for(int i=-1;i<=1;i+=2)
                Lamp(new Vector3(i*size.x*.34f,size.y*.45f,size.z*.51f),6,i*3,355,new Color(1,.935f,.82f),37,44);
            rear=Lamp(new Vector3(0,size.y*.43f,-size.z*.51f),48,180,.48f,new Color(1,.035f,.01f),3.4f,140);
        }
        void LateUpdate()
        {
            if (!car || !car.Drive || !rear) return;
            rear.intensity=car.Drive.handbrake || (car.Drive.gas<-.04f && Vector3.Dot(car.Drive.Velocity,car.transform.forward)>.2f)?2.6f:.48f;
        }
        void OnDisable(){if(rig)rig.gameObject.SetActive(false);}
        void OnDestroy(){if(rig)Destroy(rig.gameObject);}
    }
}