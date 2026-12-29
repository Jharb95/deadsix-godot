using UnityEngine;

namespace Redline
{
    // This component owns visual parts only. It neither spawns a controller
    // nor installs a second player camera, listener or global render volume.
    [DisallowMultipleComponent]
    public sealed class E30Visual : MonoBehaviour
    {
        public bool Lights = true;
        E30 car;
        readonly Transform[] hubs = new Transform[4], brakes = new Transform[4];
        readonly MeshRenderer[][] spinning = new MeshRenderer[4][];
        MaterialPropertyBlock wheelProperties;
        static readonly int TreadTurns = Shader.PropertyToID("_TreadTurns");
        Light left, right, rear;
        bool club;
        static E30Visual owner;

        public void Build(E30 vehicle)
        {
            if (car || !vehicle) return;
            car = vehicle;
            owner = this;
            Transform Child(string label)
            {
                var part = new GameObject(label).transform;
                part.SetParent(transform,false);
                return part;
            }
            for (int i=0;i<4;i++)
            {
                hubs[i] = Child("Hub "+i);
                brakes[i] = Child("Caliper "+i);
                hubs[i].localPosition = brakes[i].localPosition = car.Tires[i].rest;
            }
            club = car.Club;
            Coupe.Create(transform,hubs,brakes,club);
            gameObject.AddComponent<E30Mirrors>();
            wheelProperties = new MaterialPropertyBlock();
            for (int i=0;i<4;i++) spinning[i]=hubs[i].GetComponentsInChildren<MeshRenderer>();
            Light Beam(string name, Vector3 at, Quaternion turn, float range, float angle, float power)
            {
                var light = Child(name).gameObject.AddComponent<Light>();
                light.transform.SetLocalPositionAndRotation(at,turn);
                light.type=LightType.Spot;
                light.shadows=LightShadows.None;
                light.color=new Color(1,.91f,.76f);
                light.intensity=power;
                light.range=range;
                light.spotAngle=angle;
                light.innerSpotAngle=angle*.49f;
                return light;
            }
            left=Beam("Left dipped beam",new Vector3(-.637f,.656f,2.18f),Quaternion.Euler(5.7f,-3,0),41,45,355);
            right=Beam("Right dipped beam",new Vector3(.637f,.656f,2.18f),Quaternion.Euler(5.7f,3,0),41,45,355);
            rear=Beam("Tail light spill",new Vector3(0,.56f,-2.18f),Quaternion.Euler(46,180,0),4,140,.45f);
            UpdateParts();
        }

        void LateUpdate()
        {
            if (owner == this && car && car.Body) UpdateParts();
        }

        void UpdateParts()
        {
            if (club != car.Club) Coupe.Club(club = car.Club);
            // Keep the driver's light preference for the next start.
            bool lights=car.Running && Lights;
            bool braking=car.Running && (car.Brake>.06f || car.Handbrake);
            bool reverse=car.Running && car.Gear<0;
            left.enabled=right.enabled=lights;
            rear.enabled=reverse || braking || lights;
            rear.intensity=reverse?5.6f:braking?2.8f:.48f;
            rear.color=reverse?new Color(1,.83f,.70f):new Color(1,.028f,.006f);
            Coupe.Lamps(braking,reverse,lights);
            Shader.SetGlobalFloat("_R6Weather",car.Weather);
            Coupe.Wipers(car.Running ? car.Weather : 0);
            Coupe.SetSteer(car.RackDegrees*14.1f);
            Coupe.Instruments(car.Speed*3.6f,car.Rpm);

            // Match R6 interpolation, retaining the direction of every wheel at the wrap.
            float dt=Mathf.Max(.001f,Time.fixedDeltaTime);
            float fraction=car.Body && car.Body.interpolation==RigidbodyInterpolation.Interpolate
                ? Mathf.Clamp01((float)((Time.timeAsDouble-Time.fixedTimeAsDouble)/dt)) : 1;
            float exposure=Mathf.Min(Time.deltaTime,.033f)/(360*dt);
            for(int i=0;i<4;i++)
            {
                var t=car.Tires[i];
                hubs[i].localScale=brakes[i].localScale=Vector3.one*(car.Tuning.radius/E30.Radius);
                hubs[i].localPosition=brakes[i].localPosition=t.rest+Vector3.up*t.travel;
                brakes[i].localRotation=Quaternion.Euler(0,t.toe,0);
                hubs[i].localRotation=brakes[i].localRotation*Quaternion.Euler(t.angle-(1-fraction)*t.angleStep,0,0);
                wheelProperties.SetFloat(TreadTurns,Mathf.Abs(t.angleStep)*exposure);
                foreach(var part in spinning[i]) part.SetPropertyBlock(wheelProperties);
            }
        }
        void OnDestroy()
        {
            if (owner == this) owner=null;
        }
    }
}

