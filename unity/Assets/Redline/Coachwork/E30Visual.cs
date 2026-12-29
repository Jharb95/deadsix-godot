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
        DeadSix.CarDrive drive;
        Coupe.Parts parts;
        readonly Transform[] hubs = new Transform[4], brakes = new Transform[4];
        readonly MeshRenderer[][] spinning = new MeshRenderer[4][];
        MaterialPropertyBlock wheelProperties;
        static readonly int TreadTurns = Shader.PropertyToID("_TreadTurns");
        Light left, right, rear, spill;
        MeshRenderer jets;
        Material flame;
        Mesh volume;
        static readonly int Pulse = Shader.PropertyToID("_Pulse");
        static readonly Vector3 ExhaustSize = new Vector3(.32f,.28f,.68f);
        internal bool Spraying => jets && jets.enabled;
        bool club;

        public void Build(E30 vehicle)
        {
            if (car || !vehicle) return;
            car = vehicle;
            drive = car.GetComponent<DeadSix.CarDrive>();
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
            parts = Coupe.Create(transform,hubs,brakes,club);
            gameObject.AddComponent<E30Mirrors>().glass = parts.RearGlass;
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
            var shader = Resources.Load<Shader>("E30/Nitrous");
            if (shader && shader.isSupported)
            {
                // One small additive volume around both outlets, no particles
                // or colliders left in world space when the car moves.
                var exhaust = Child("Twin exhaust plumes");
                exhaust.localPosition = Coupe.Outlet + Vector3.back * (.5f*ExhaustSize.z);
                volume = DeadSix.Shapes.Box(ExhaustSize, 1f);
                exhaust.gameObject.AddComponent<MeshFilter>().sharedMesh = volume;
                jets = exhaust.gameObject.AddComponent<MeshRenderer>();
                jets.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                jets.receiveShadows = false;
                flame = new Material(shader);
                flame.SetVector("_Exhaust",new Vector4(ExhaustSize.x*.5f,ExhaustSize.y*.5f,ExhaustSize.z*.5f,Coupe.OutletOffset));
                jets.sharedMaterial = flame;
                spill = Child("Exhaust glow").gameObject.AddComponent<Light>();
                spill.transform.localPosition = Coupe.Outlet + Vector3.back*.13f;
                spill.type = LightType.Point;
                spill.range = 1.13f;
                spill.shadows = LightShadows.None;
                spill.color = new Color(.17f,.35f,1);
            }
            UpdateParts();
        }

        void UpdateExhaust()
        {
            if (!jets) return;
            // Use measured injection rather than the button or turbo boost.
            float flow = car.Running && car.Club ? car.Nitrous : 0f;
            jets.enabled = spill.enabled = flow > .001f;
            if (!jets.enabled) return;
            float t = Time.time;
            float pulse = .86f + .09f*Mathf.Sin(t*43f) + .05f*Mathf.Sin(t*67f);
            flame.SetVector(Pulse,new Vector4(flow, pulse, Mathf.Clamp01(car.Speed/48f), t));
            spill.intensity = .58f * flow * pulse;
        }

        void LateUpdate()
        {
            if (parts != null && car && car.Body) UpdateParts();
        }

        void UpdateParts()
        {
            if (club != car.Club) parts.Club(club = car.Club);
            // Keep the driver's light preference for the next start.
            bool lights=car.Running && Lights;
            bool braking=car.Running && (car.Brake>.06f || car.Handbrake);
            bool reverse=car.Running && car.Gear<0;
            left.enabled=right.enabled=lights;
            rear.enabled=reverse || braking || lights;
            rear.intensity=reverse?5.6f:braking?2.8f:.48f;
            rear.color=reverse?new Color(1,.83f,.70f):new Color(1,.028f,.006f);
            UpdateExhaust();
            parts.Lamps(braking,reverse,lights);
            // Local diagnostics and the weather pass follow just the player's
            // vehicle. Renderers carry their own package and lighting state.
            if (!DeadSix.Net.PrivateRaid || DeadSix.Car.Mine && DeadSix.Car.Mine.Drive == drive)
            {
                Shader.SetGlobalFloat("_R6Club",club?1:0);
                Shader.SetGlobalFloat("_R6Headlights",lights?1:0);
                Shader.SetGlobalFloat("_R6StopLamps",braking?1:0);
                Shader.SetGlobalFloat("_R6ReverseLamps",reverse?1:0);
                Shader.SetGlobalFloat("_R6Weather",car.Weather);
                Coupe.Wipers(car.Running ? car.Weather : 0);
            }
            parts.rim.localRotation=Quaternion.Euler(0,0,-car.RackDegrees*14.1f);
            Coupe.Instruments(parts.pointers,car.Speed*3.6f,car.Rpm);

            // Match R6 interpolation, retaining the direction of every wheel at the wrap.
            float dt=Mathf.Max(.001f,Time.fixedDeltaTime);
            float fraction=car.Body && car.Body.interpolation==RigidbodyInterpolation.Interpolate
                ? Mathf.Clamp01((float)((Time.timeAsDouble-Time.fixedTimeAsDouble)/dt)) : 1;
            float exposure=Mathf.Min(Time.deltaTime,.033f)/(360*dt);
            wheelProperties.SetFloat("_R6Club",club?1:0);
            for(int i=0;i<4;i++)
            {
                var t=car.Tires[i];
                if (drive && drive.Remote)
                {
                    // CarDrive.Follow already computes wheel speeds from the
                    // remote chassis velocity, yaw rate and handbrake state.
                    var w=drive.wheels[i];
                    t.toe=w.front ? drive.Turned : 0f;
                    t.travel=w.up;
                    float omega=drive.Silent < .25f ? w.spin : 0;
                    t.angleStep=omega*dt*Mathf.Rad2Deg;
                    t.angle=Mathf.Repeat(t.angle+omega*Time.deltaTime*Mathf.Rad2Deg,360f);
                }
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
            if (flame) Destroy(flame);
            if (volume) Destroy(volume);
            parts?.Dispose();
        }
    }
}

