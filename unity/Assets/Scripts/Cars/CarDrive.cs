using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// How a car drives. Every wheel hangs on a spring and feels for the ground below it. What it finds pushes the car up, and its tire
    /// pushes the car forward, back and sideways, as much as its grip allows. Everything else follows from that: leaning in bends,
    /// diving when you brake, jumps, slides.
    ///
    /// Built like the cars of GTA 5, whose settings (handling.meta) are public: springs that carry the car exactly halfway down, grip that is
    /// best at a small slide and lower in a big one (its Sultan RS lets go at 22.5 degrees), less steering the faster you go, tire
    /// forces that work a bit above the road so the car leans but doesn't tip over. In the air you turn the car: see Tumble.
    ///
    /// In raids a car belongs to the computer of whoever drives it. The others get a Report many times a second and move theirs along.
    /// </summary>
    [RequireComponent(typeof(Car))]
    public partial class CarDrive : MonoBehaviour
    {
        const float G = 9.81f;
        const float Bump = 0.07f;                       // metres a wheel can go up before it hits the stop
        const float Reach = 0.35f;                      // the wheel looks for the ground from this far above its middle
        const float Lock = 36f;                         // degrees the front wheels turn at most
        const float BestSlide = 9f, WorstSlide = 22.5f; // degrees: a tire holds best at the first, and after the second it only slides
        const float LeansFrom = 0.12f;                  // how far up between the road and the middle of the car its tires push
        const float Heavy = 0.44f;                      // metres above the road: the middle of its weight
        const float Backwards = 11f;                    // metres a second
        static readonly float[] gears = { 0.23f, 0.39f, 0.57f, 0.78f, 1f };        // how fast each one goes, as a share of the top speed
        const float ShiftTime = 0.16f;

        // turning in the air: measured in footage of GTA 5, frame by frame. A front flip takes about 2.3 seconds, and a car that keeps
        // rolling goes around once every 1.4 seconds
        const float PitchPush = 4.3f, RollPush = 4.3f, YawPush = 3.0f;       // radians a second, more every second
        const float AirDrag = 0.9f, AirStop = 3f;       // share of the turning lost in a second, while you turn it and when you let go
        const float Righting = 1.5f;                    // it helps you land on your wheels
        const float RollOver = 17f;                     // on its roof: how hard A and D rock it
        const float HighUp = 1.3f, LongUp = 0.8f;      // metres and seconds: only then it flies. A hop over a curb is no jump, and you're still steering

        // staying on its wheels
        const float MayLean = 7f;                       // degrees: more than that, close to the ground, and it's pushed back
        const float Upright = 50f, UprightBrake = 8f;   // how hard
        const float RollsFast = 1.4f;                   // radians a second: rolling over faster than that is slowed down too

        // the handbrake throws the tail around: this fast at most, and with more grip in front to pull it through
        const float HandTurn = 1.9f, HandPush = 4.5f, HandGrip = 1.22f;

        // a burnout: the brake holds the front wheels, the engine spins the rear ones, and steering swings the tail around
        const float BurnBelow = 7f;                     // metres a second: faster, and it brakes first
        const float BurnTurn = 1.9f;                    // radians a second
        const float BurnPush = 0.45f;                   // how much of it still pushes at the car

        public class Wheel
        {
            public Vector3 rest;                        // its middle, when the car stands still
            public bool front;
            public float side, radius, share;           // -1 left, 1 right; share of the weight it carries
            public float up;                            // metres above (or below) rest
            public float spin;                          // radians a second
            public bool down;                           // it touches the ground
            public Vector3 at, normal;
            public float press;                         // newtons
            public float along, across;                      // road speed along each contact axis (m/s)
            public float slides;                        // metres a second between the tire and the road
        }

        public readonly Wheel[] wheels = new Wheel[4];
        public Rigidbody Body { get; private set; }
        public HandlingSetup Setup { get; private set; } = HandlingSetup.Stock;
        Vector3 authoredCenter, stockCenter;

        // Apply after configuring inertia and waking the body. Save Unity's measured
        // initial centre so the driver can switch back to the original setup.
        public void ApplySetup(HandlingSetup setup)
        {
            ReleaseBrake();
            ResetTurbo();
            Setup = setup;
            Balance();
        }

        void Balance()
        {
            if (Sim) { Sim.ApplyTuning(Sim.Tuning); return; }
            // A repeated assignment of the original vector can be a no-op after
            // the collider mass properties update. Reset before applying the fixed centre.
            Body.ResetCenterOfMass();
            Body.centerOfMass = Setup.useAuthoredCenter ? authoredCenter : stockCenter;
        }
        public int Gear => gear + 1;
        /// <summary>Turns a minute, for the engine sound. Only the Falke's engine has real ones; the others' are as CarSound takes them.</summary>
        public float EngineRpm => E30 ? Mathf.Max(950f, Revs * RevLimit) : Mathf.Lerp(950f, 7000f, Revs);
        /// <summary>0: the engine turns the wheels. 1: the clutch is open.</summary>
        public float ClutchOpen => 1f - clutch;
        bool E30 => Setup.e30 && kind.id=="falke";
        /// <summary>The Falke's handbrake, steering in a slide and catch afterwards: every car on Unity's wheels has them. Its engine stays its own (E30).</summary>
        bool Lever => E30 || OnColliders;
        public bool RearLocked { get; private set; }
        float clutch = 1f;
        float brakeRecovery;
        const float RecoveryTime=.40f;
        // The Falke's engine is a real tuned E30 M3, since Muzz asked for "its real life counterpart the BMW E30 (not stock, stage 2 or 3)":
        // "Great White" (fastcar.co.uk/cars/tuned-e30-m3-with-stroker-engine-great-white), an S14 stroked to 2.5 litres with a stage 2 head,
        // Schrick 284/276 cams and 48 mm throttle bodies. On the rollers it gave 225 hp and 175 lb ft (237 Nm) at the wheels, about 270 hp at
        // the engine. Its Getrag 265 five-speed is the M3's own, and so is the final drive. Where those peaks lie and the shape between them
        // are those of such an engine: the article doesn't say.
        static readonly float[] sportGears = {3.72f,2.40f,1.77f,1.26f,1f};
        const float FinalDrive = 3.25f;
        internal const float ToWheels = .823f;                   // share of the engine's torque that reaches the road
        const float PeakTorque = 237f/ToWheels, PeakPower = 225f*745.7f/ToWheels;      // newton metres and watts at the engine
        internal const float TorqueAt = 5500f, PowerAt = 7250f, ShiftAt = 7650f, RevLimit = 7950f;
        float SportEngine(float throttle, float roadSpeed, float dt)
        {
            float rpmPerRatio = Mathf.Abs(roadSpeed)*FinalDrive*60f/(2f*Mathf.PI*wheels[2].radius);
            float rpm = rpmPerRatio*sportGears[gear];
            shifting = Mathf.Max(0f,shifting-dt);
            if (!RearLocked && shifting<=0f && roadSpeed>=0)
            {
                if (gear<sportGears.Length-1 && rpm>=ShiftAt && throttle>0f)
                {
                    gear++;
                    shifting=.19f;
                }
                else if (gear>0 && rpmPerRatio*sportGears[gear-1] < (throttle>.5f?6100f:4350f))
                    gear--;
            }
            float ratio=sportGears[gear];
            rpm=Mathf.Max(rpmPerRatio*ratio,Mathf.Lerp(950f,3650f,Mathf.Clamp01(throttle)));
            Revs=Mathf.Lerp(Revs,Mathf.Clamp01(rpm/RevLimit),Calc.Toward(14f,dt));
            Push=RearLocked || shifting>0f ? 0f : Mathf.Abs(throttle)*clutch;
            if (RearLocked || shifting>0f) return 0f;
            if (throttle<0f) return roadSpeed < -Backwards ? 0f : throttle*kind.mass*4.2f*clutch;
            return Push*Stage2Torque(rpm)*ratio*FinalDrive*ToWheels/wheels[2].radius;
        }

        // The Falke and the optional Redline test engine share the PR 170 curve.
        internal static float Stage2Torque(float rpm)
        {
            // long cams: it pulls harder the higher it revs, up to its best at 5500, and holds most of that to the top
            float atPower=PeakPower/(PowerAt*Mathf.PI/30f);
            float torque=rpm<TorqueAt ? Mathf.Lerp(PeakTorque*.61f,PeakTorque,Mathf.InverseLerp(950f,TorqueAt,rpm))
                                      : Mathf.Lerp(PeakTorque,atPower,Mathf.InverseLerp(TorqueAt,PowerAt,rpm));
            if (rpm>PowerAt) torque=Mathf.Lerp(atPower,atPower*.9f,Mathf.InverseLerp(PowerAt,RevLimit,rpm));
            torque*=1f-Mathf.InverseLerp(RevLimit-250f,RevLimit,rpm);
            return torque;
        }
        public bool turboRequested;
        public bool HasTurbo => kind?.id == "falke" && Setup.turboGain > 0f;
        public float Boost { get; private set; }

        void ResetTurbo()
        {
            turboRequested = false;
            Boost = 0f;
        }

        void UpdateTurbo(float drive, float speed, float dt)
        {
            // Feed torque through the existing gears and contact patches. Dump
            // boost immediately under braking so it never fights the rear brakes.
            if (!turboRequested || !HasTurbo || !driven || drive <= 0f || Braking ||
                both || Down < 3 || speed < -.1f || Flying)
            {
                Boost = 0f;
                return;
            }
            // Prioritize the rear tires' lateral grip under hard steering.
            float target = drive * (1f - .8f * Mathf.InverseLerp(.20f, .85f, Mathf.Abs(steer)));
            Boost = Mathf.MoveTowards(Boost, target, dt / (target < Boost ? .10f : .34f));
        }

        // what the driver does
        public float gas, steer;                        // -1..1
        public Vector2 lean;                            // x: right, y: forward
        public bool handbrake, driven;                  // driven: somebody's in it
        public bool both;                               // brake and gas together
        /// <summary>The rear wheels spin while the car stands.</summary>
        public bool Burning { get; private set; }
        /// <summary>High enough to turn it in the air.</summary>
        public bool Flying { get; private set; }

        public float Turned { get; private set; }       // degrees of the front wheels, to the right
        public float AirTime { get; private set; }
        public int Down { get; private set; } = 4;         // wheels on the ground
        public bool Braking { get; private set; }
        public float Revs { get; private set; }         // 0 idling .. 1
        public float Push { get; private set; }         // 0..1: how hard the engine works
        public bool Parked { get; private set; } = true;
        public Vector3 Velocity => remote ? heard.velocity : Parked ? Vector3.zero : Body.linearVelocity;
        /// <summary>Forward, in metres a second.</summary>
        public float Speed => Vector3.Dot(Velocity, transform.forward);

        /// <summary>It came down after a jump, or drove into something: how hard, in metres a second, and where.</summary>
        public event Action<float> Landed;
        public event Action<float, Vector3, Vector3> Crashed;
        /// <summary>It stands still again and nobody is in it.</summary>
        public event Action<CarDrive> Stopped;

        Car car;
        CarKind kind;
        float wheelbase, wheelSteer, shifting, still, flipped, fell;
        int gear;
        PhysicsMaterial slippery;
        static readonly List<CarDrive> all = new List<CarDrive>();
        static readonly RaycastHit[] hits = new RaycastHit[12];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => all.Clear();

        void OnEnable() => all.Add(this);
        void OnDisable() { StopRedline(); ReleaseBrake(); ResetTurbo(); all.Remove(this); }
        void OnDestroy() => Destroy(slippery);

        /// <summary>hubs: the middles of the wheels in the car's own space: front left, front right, rear left, rear right.</summary>
        public void Build(Car car, Vector3[] hubs)
        {
            this.car = car;
            kind = car.kind;
            wheelbase = hubs[0].z - hubs[2].z;
            var middle = (hubs[0].z + hubs[2].z) / 2f + wheelbase * (kind.front > 0f ? 0.06f : 0.03f);         // the engine is in front
            for (var i = 0; i < 4; i++)
            {
                var front = i < 2;
                var share = (front ? middle - hubs[2].z : hubs[0].z - middle) / wheelbase / 2f;
                wheels[i] = new Wheel { rest = hubs[i], front = front, side = i % 2 == 0 ? -1f : 1f, radius = Mathf.Max(hubs[i].y, 0.2f), share = share };
            }
            slippery = new PhysicsMaterial("Car") { dynamicFriction = 0.25f, staticFriction = 0.25f, frictionCombine = PhysicsMaterialCombine.Minimum };
            foreach (var c in GetComponents<Collider>())
                c.sharedMaterial = slippery;            // it scrapes along a wall instead of sticking to it
            Body = gameObject.AddComponent<Rigidbody>();
            Body.isKinematic = true;
            Body.mass = kind.mass;
            Body.linearDamping = Body.angularDamping = 0f;
            Body.maxAngularVelocity = 9f;
            Body.maxDepenetrationVelocity = 3f;         // stuck in something, it's pushed out gently
            authoredCenter = new Vector3(0, Heavy, middle);
            Body.centerOfMass = authoredCenter;
            var s = kind.size;
            // as a box of its size, but slower to roll and to spin around, as GTA does it
            Setup = HandlingSetup.Tuned(kind.id);
            Body.inertiaTensor = kind.mass / 12f * new Vector3(Setup.pitch * (s.y * s.y + s.z * s.z), Setup.yaw * (s.x * s.x + s.z * s.z), Setup.roll * (s.x * s.x + s.y * s.y));
            Body.inertiaTensorRotation = Quaternion.identity;
            stockCenter = Body.centerOfMass;
            // InstallRedline builds its colliders after loading the E30 hub positions.
            if (kind != CarKind.Redline) BuildColliders();
        }

        // ================================================================= standing still, and starting again
        /// <summary>From now on this computer moves it.</summary>
        public void Wake()
        {
            if (Sim) StartClock();
            remote = false;
            still = 0f;
            if (!Parked)
                return;
            Parked = false;
            Body.isKinematic = false;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Body.excludeLayers = 1 << Layers.Body;      // people don't stop a car. Parked, they do bump into it
            Balance();
            WheelsOn(true);
        }

        /// <summary>It stays where it is, and nothing pushes it.</summary>
        void Park()
        {
            ReleaseBrake();
            Parked = true;
            RestoreClock();
            ResetTurbo();
            Hold();
            gas = steer = Push = Revs = AirTime = 0f;
            both = Burning = Flying = false;
            foreach (var w in wheels)
                w.spin = w.slides = 0f;
        }

        void Hold()
        {
            Body.interpolation = RigidbodyInterpolation.None;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;       // the only kind for something that isn't pushed
            Body.isKinematic = true;
            Body.excludeLayers = 0;
            WheelsOn(false);
        }

        /// <summary>Puts it somewhere, standing on its wheels.</summary>
        public void Place(Vector3 at, Quaternion turn)
        {
            if (!Parked)
                Park();
            transform.SetPositionAndRotation(at, turn);
            if (Sim) { ResetRedlineWheels(); Sim.ResetAt(at,turn); Recorder.Reset(); }
            Down = Vector3.Dot(turn * Vector3.up, Vector3.up) > 0.7f ? 4 : 0;
            foreach (var w in wheels)
                w.up = 0f;
        }

        /// <summary>Parked cars don't move until something comes close enough to hit them.</summary>
        void WakeOthers()
        {
            foreach (var c in all)
                if (c != this && c.Parked && !c.remote && (c.transform.position - transform.position).magnitude < 5f + Velocity.magnitude * 0.3f)
                    c.Wake();
        }

        // ================================================================= every step of the physics
        void FixedUpdate() => Step(Time.fixedDeltaTime);

        internal void Step(float dt)
        {
            if (!Body || Parked && !remote)
                return;
            if (Sim && !remote) { RedlineStep(dt); return; }
            Vector3 at = Body.position;
            var turn = Body.rotation;
            Down = 0;
            var rolling = OnColliders && !remote;
            if (rolling)
                ReadWheels();
            else
                foreach (var w in wheels)
                {
                    Feel(w, at, turn);
                    Down += w.down ? 1 : 0;
                }
            if (remote)
            {
                foreach (var w in wheels)
                    Follow(w, at, turn);
                return;
            }
            var velocity = Body.linearVelocity;
            var speed = velocity.magnitude;
            InTheAir(velocity, dt);
            Flying = AirTime > 0.08f && (AirTime > LongUp || !Ground(Body.worldCenterOfMass, Vector3.down, Heavy + HighUp, out _));
            Burning = driven && both && Down >= 2 && Mathf.Abs(Speed) < BurnBelow;
            UpdateHandbrake(dt);
            TurnWheels(Quaternion.Inverse(turn) * velocity, dt);
            if (rolling)
                Roll(dt);
            else
            {
                Springs(turn, dt);
                Tires(turn, dt);
            }
            if (Down >= 2 && (!handbrake || Assisted))
                Calm(turn, velocity);
            if (driven && Down >= 2 && ((!Assisted && handbrake) || Burning))
                Swing(turn);
            else if (driven && Down >= 3 && handbrake && OnColliders && tune.handTurn > 0f)
                Swing(turn, tune.handTurn, tune.handPush);       // on Unity's wheels the tires bring the tail out. This only makes it a little sharper
            if (driven && Down >= 3 && !handbrake && !Burning && Agile > 0f)
                TurnIn(turn, velocity);
            HoldTail(turn, velocity, dt);
            if (!Flying)
                StayUp(turn);
            Body.AddForce(-velocity * (speed * 0.40f));                                 // the wind
            if (Down > 0)
                Body.AddForce(turn * Vector3.down * (speed * speed * 0.35f));           // presses it onto the road
            if (driven)
                Tumble(turn, dt);
            if (driven && speed > 1f && Time.frameCount % 5 == 0)
                WakeOthers();
            // nobody in it and nothing happens: let go
            var calm = speed < 0.08f && Body.angularVelocity.magnitude < 0.08f && (Down >= 3 || AirTime < 0.1f);
            still = !driven && calm ? still + dt : 0f;
            if (still < 0.8f)
                return;
            Park();
            Stopped?.Invoke(this);
        }

        bool Ground(Vector3 from, Vector3 way, float far, out RaycastHit best)
        {
            best = default;
            var found = false;
            for (var n = Physics.RaycastNonAlloc(from, way, hits, far, 1 << Layers.World, QueryTriggerInteraction.Ignore) - 1; n >= 0; n--)
            {
                if (hits[n].transform == transform || found && hits[n].distance >= best.distance)
                    continue;
                best = hits[n];
                found = true;
            }
            return found;
        }

        /// <summary>How high the ground pushes a wheel. It looks in five places, so the wheel is round and rolls up a curb instead of jumping.</summary>
        void Feel(Wheel w, Vector3 at, Quaternion turn)
        {
            var up = turn * Vector3.up;
            var top = at + turn * (w.rest + Vector3.up * Reach);
            var ahead = Quaternion.AngleAxis(w.front ? Turned : 0f, up) * (turn * Vector3.forward);
            var most = -kind.droop;
            w.down = false;
            for (var i = -2; i <= 2; i++)
            {
                var off = i * 0.4f * w.radius;
                if (!Ground(top + ahead * off, -up, Reach + kind.droop + w.radius, out var hit) || Vector3.Dot(hit.normal, up) < 0.35f)
                    continue;
                var high = Mathf.Sqrt(w.radius * w.radius - off * off) + Reach - hit.distance;
                if (high <= most)
                    continue;
                most = high;
                w.down = true;
                w.at = hit.point;
                w.normal = hit.normal;
            }
            w.up = most;
        }

        /// <summary>What a wheel does when another computer drives: from how the car moves.</summary>
        void Follow(Wheel w, Vector3 at, Quaternion turn)
        {
            var ahead = Quaternion.AngleAxis(w.front ? Turned : 0f, turn * Vector3.up) * (turn * Vector3.forward);
            var v = Velocity + Vector3.Cross(heard.spin, turn * w.rest);
            var along = Vector3.Dot(v, ahead);
            w.spin = Burning ? w.front ? 0f : Mathf.Lerp(20f, 70f, Revs) : !w.front && handbrake ? 0f : along / w.radius;
            w.slides = w.down ? new Vector2(w.spin * w.radius - along, Vector3.Dot(v, turn * Vector3.right)).magnitude : 0f;
        }

        void Springs(Quaternion turn, float dt)
        {
            for (var i = 0; i < 4; i++)
            {
                var w = wheels[i];
                w.press = 0f;
                if (!w.down)
                    continue;
                var mass = w.share * kind.mass;
                var stiff = mass * G / kind.droop;              // hanging free it pushes with nothing, at rest it carries its share
                var soft = 2f * Mathf.Sqrt(stiff * mass);
                var closing = -Vector3.Dot(Body.GetPointVelocity(w.at), w.normal);
                var stop = Mathf.Max(0f, w.up - Bump);
                var brake = (stop > 0f ? 1.1f : closing > 0f ? 0.32f : 0.5f) * soft * closing * Setup.damping;
                brake = Mathf.Clamp(brake, -mass * Mathf.Abs(closing) * 0.6f / dt, mass * Mathf.Abs(closing) * 0.6f / dt);
                // the bar between left and right: it leans less
                var bar = (w.up - wheels[i ^ 1].up) * stiff * 0.15f * Setup.bar;
                // a curb under one side is soft, as a tire is: otherwise sliding into one throws the car over. Coming down hard, it may push hard
                var hard = Mathf.Lerp(2.2f, 12f, Mathf.InverseLerp(1.2f, 4.5f, closing));
                w.press = Mathf.Clamp(stiff * (w.up + kind.droop) + stiff * 7f * stop + brake + bar, 0f, mass * G * hard);
                Body.AddForceAtPosition(w.normal * w.press, w.at);
            }
        }

        // ================================================================= the engine and the tires
        float TurnWheels(Vector3 going, float dt)
        {
            var speed = Mathf.Abs(going.z);
            var reduction = Mathf.InverseLerp(12.5f, 25f, speed) * (0.4f + 0.6f * Mathf.Abs(steer));
            var request = Mathf.Clamp(steer * Mathf.Lerp(1f, Setup.highSpeedSteer, reduction), -1f, 1f);
            var boost = 1f + Setup.response * (0.4f - 0.25f * Mathf.InverseLerp(22f, 42f, speed));
            wheelSteer = Mathf.MoveTowards(wheelSteer, request, dt * (Mathf.Abs(request) < 0.1f || request * wheelSteer < 0f ? 6f : 3.6f) * boost * Setup.hands);
            var fast = Mathf.Max(going.z * going.z, 1f);
            // as much as the tires can use at this speed: at walking pace all of it, on the highway a few degrees
            var most = Mathf.Min(Lock, Mathf.Atan(wheelbase * Holds * G / fast) * Mathf.Rad2Deg + BestSlide * (handbrake ? (Assisted ? .90f : 1.4f) : Setup.angle));
            var drift = Lever ? Mathf.Atan2(going.x,Mathf.Max(going.z,2f))*Mathf.Rad2Deg*Mathf.InverseLerp(.5f,5f,going.z)
                            : going.z > 4f ? Mathf.Atan2(going.x, going.z) * Mathf.Rad2Deg : 0f;
            if (Mathf.Abs(drift) > 6f && drift * wheelSteer > 0f)
                most = Mathf.Min(Lock, Mathf.Max(most, Mathf.Abs(drift) + BestSlide));          // steering against a slide: take what you need
            // in a slide the wheels turn into it by themselves, as real ones do
            var caster = Mathf.Abs(drift) > 3f && Down > 0 ? Mathf.Clamp(drift, -Lock, Lock) * 0.55f * (1f - Mathf.Abs(wheelSteer) * 0.6f) : 0f;
            if(Lever && !RearLocked) caster*=1.24f*Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(3f,7f,Mathf.Abs(drift)));
            if (Sim) caster *= RedlineAssist;
            var target = Mathf.Clamp(wheelSteer * most + caster, -Lock, Lock);
            Turned = Mathf.MoveTowards(Turned, target, dt * 190f * boost * Setup.hands);
            return target;
        }

        /// <summary>Newtons at the wheels.</summary>
        float Engine(float gas, float rolls, float dt)
        {
            if (Burning)                                // no pause between the gears, or the tires would grab the road
                (gear, shifting) = (Mathf.Min(gear, 1), 0f);
            var top = gears[gear] * kind.topSpeed;
            Revs = Mathf.Lerp(Revs, Mathf.Clamp01(Mathf.Abs(rolls) / (gas < 0f && rolls < 1f ? Backwards * 1.4f : top)), Calc.Toward(14f, dt));
            shifting -= dt;
            if (shifting <= 0f && rolls > top * 0.96f && gear < (Burning ? 1 : gears.Length - 1) && gas > 0f)
                (gear, shifting) = (gear + 1, Burning ? 0f : ShiftTime - Setup.response * 0.06f);
            else if (shifting <= 0f && gear > 0 && rolls < gears[gear - 1] * kind.topSpeed * (gas > 0.5f ? 0.8f : 0.6f))
                gear--;
            Push = shifting > 0f ? 0.1f : Mathf.Abs(gas);
            if (gas < 0f)
                return rolls < -Backwards ? 0f : gas * kind.mass * 4.2f;
            if (rolls > top)
                return 0f;                              // it can't turn any faster
            var strength = 0.8f + 0.2f * Mathf.Sin(Mathf.Clamp01(rolls / top) * Mathf.PI);
            var response = Burning ? 0f : Setup.response;
            var pedal = shifting > 0f ? Push : Push + response * 0.45f * (1f - Push);
            return gas * pedal * strength * kind.power * 0.92f / top * (1f + response * 0.16f);
        }

        // Space is a digital input, so emulate pulling the lever from a light
        // initial bite to full pressure. Steering never chooses a heading.
        float handTime;
        public float HandPressure { get; private set; }
        void ReleaseBrake()
        {
            handTime=HandPressure=0f;
            brakeRecovery=0f;
            RearLocked=false;
            clutch=1f;
        }

        /// <summary>The handbrake as Muzz wants it: a tight turn that slows you down, and no long slide.</summary>
        bool Gripping => Setup.tail > 0f && handbrake && driven && !Burning;
        const float LetGo = 0.35f;                      // seconds after the handbrake until the nose is back in line
        float lined, wentTo, curves;                    // time left of that; where it was going, in degrees, and how fast that turns

        /// <summary>
        /// Holds the nose a few degrees into the bend while you pull the handbrake, and brings it back in line when you let go. The tires do the turning,
        /// this only keeps the tail from overtaking them.
        /// </summary>
        void HoldTail(Quaternion turn, Vector3 velocity, float dt)
        {
            var going = Quaternion.Inverse(turn) * velocity;
            var way = Mathf.Atan2(velocity.x, velocity.z) * Mathf.Rad2Deg;
            var fast = going.z > 2f && Down >= 3;
            curves = fast ? Mathf.Lerp(curves, Mathf.Clamp(Mathf.DeltaAngle(wentTo, way) * Mathf.Deg2Rad / dt, -3f, 3f), Calc.Toward(18f, dt)) : 0f;
            wentTo = way;
            lined = Gripping ? LetGo : Mathf.Max(0f, lined - dt);
            if (!fast || lined <= 0f || Setup.tail <= 0f || !driven || Burning)
                return;
            var inward = -Mathf.Atan2(going.x, going.z) * Mathf.Rad2Deg;                        // the nose points this far right of where it goes
            var want = Gripping ? wheelSteer * Setup.tail * Mathf.InverseLerp(2f, 7f, going.z) : 0f;
            var up = turn * Vector3.up;
            var spins = curves + Mathf.Clamp((want - inward) * Mathf.Deg2Rad * Setup.swing, -0.38f * Setup.swing, 0.38f * Setup.swing);
            Body.AddTorque(up * Mathf.Clamp((spins - Vector3.Dot(Body.angularVelocity, up)) * 14f, -30f, 30f) * (Gripping ? 1f : lined / LetGo) * Mathf.InverseLerp(2f, 5f, going.z), ForceMode.Acceleration);
        }

        void UpdateHandbrake(float dt)
        {
            if (Setup.tail > 0f && driven && !Burning)
            {
                brakeRecovery = 0f;
                RearLocked = false;
                HandPressure = handbrake ? 1f : 0f;
                clutch = handbrake ? 0f : Mathf.MoveTowards(clutch, 1f, dt / .14f);
                return;
            }
            if (Lever && driven && !Burning)
            {
                // Space is a firm lever pull. Disengage rear drive immediately.
                // Releasing reconnects the engine through a short clutch take-up.
                brakeRecovery=handbrake ? 0f : RearLocked ? RecoveryTime : Mathf.Max(0f,brakeRecovery-dt);
                RearLocked=handbrake;
                HandPressure=RearLocked ? 1f : 0f;
                clutch=RearLocked ? 0f : Mathf.MoveTowards(clutch,1f,dt/.14f);
                return;
            }
            brakeRecovery=0f;
            RearLocked=false;
            clutch=1f;
            if (!handbrake || !driven) { ReleaseBrake(); return; }
            if (!Assisted || Setup.handbrakeSeconds <= 0f)
            {
                handTime=0f;
                HandPressure=1f;
                return;
            }
            handTime=Mathf.Min(handTime+dt,Setup.handbrakeSeconds);
            float t=handTime/Setup.handbrakeSeconds;
            float ramp=(Mathf.Exp(2f*t)-1f)/(Mathf.Exp(2f)-1f);
            HandPressure=Mathf.Lerp(.12f,1f,ramp);
        }

        bool Assisted => Setup.stability > 0 && driven && !Burning;
        float Agile => OnColliders ? tune.agile : Setup.agile;
        float cornerGrip = 1f;

        void Tires(Quaternion turn, float dt)
        {
            var speed = Speed;
            cornerGrip = Gripping ? 1f : handbrake || Burning ? (Assisted ? 1f-HandPressure : 0f)
                : Mathf.MoveTowards(cornerGrip,1f,dt/(Assisted ? .14f : .32f));
            // Keep low-speed maneuvering predictable. Blend in over 41.4 to 48.6 km/h.
            var cornering = cornerGrip * Mathf.InverseLerp(11.5f,13.5f,speed);
            var sideBoost = Assisted && !handbrake ? .07f * cornerGrip * Mathf.InverseLerp(15.3f,18f,speed) : 0f;
            float drive = 0f, brake = 0f;
            if (Burning)
                drive = 1f;
            else if (both)
                brake = 1f;                             // too fast for a burnout: first it slows down
            else if (gas > 0f && speed < -1f || gas < 0f && speed > 1f)
                brake = Mathf.Abs(gas);                 // the other way: first it has to stop
            else
                drive = gas;
            if (driven && handbrake && !Burning && gas <= 0f && speed > 1f)     // pulled straight ahead you want to stop: the front brakes help
                brake = Mathf.Max(brake, 0.6f * (1f - Mathf.Abs(steer)));
            if (Gripping)                               // S too, and steering: the tires are for turning now, or it stops before it's around
                brake *= 1f - Setup.ease * Mathf.Abs(steer) * Mathf.InverseLerp(1.5f, 5f, speed);        // slow enough it stops, instead of spinning on
            Braking = driven && (brake > 0f || handbrake || Burning);
            var front = Burning ? 0f : kind.front;      // the brake holds those
            float rolls = 0f, turning = 0f;
            foreach (var w in wheels)
            {
                var part = (w.front ? front : 1f - front) / 2f;
                rolls += w.spin * w.radius * part;
                turning += part;
            }
            UpdateTurbo(drive, speed, dt);
            // During a slide the driven wheels can read zero at highway speed.
            // Select gears from longitudinal road speed, independent of rear lock.
            float force = E30 && !Burning ? SportEngine(drive,speed,dt)
                : Engine(drive, turning > 0f ? rolls / turning : speed, dt) * (Burning ? 1.3f : 1f);
            if (Boost > 0f) force *= 1f + Boost * Setup.turboGain;
            // Limited-slip approximation. Transfer at most 12.5% of axle force
            // from a faster rear wheel to the other without adding drive force.
            float bias=0f;
            if(E30 && !Burning && force>0f)
                bias=Mathf.Clamp((wheels[2].spin-wheels[3].spin)*80f,-.125f*force,.125f*force);
            var up = turn * Vector3.up;
            foreach (var w in wheels)
            {
                var part = (w.front ? front : 1f - front) / 2f;
                var weight = w.share * kind.mass * G;
                var hold = kind.grip * Setup.grip * (w.front ? handbrake && driven ? (Assisted ? 1f : HandGrip) : 1f : kind.rear);
                if (RearLocked && !w.front)
                {
                    LockedRear(w,up,hold,brake,dt);
                    continue;
                }
                float wheelForce = force*part;
                if(!w.front && bias!=0f) wheelForce+=w.side*bias;
                var torque = wheelForce*w.radius;
                var stop = brake * hold * weight * w.radius * (w.front ? 1.15f : 0.8f) * (1f + Setup.response * 0.08f) * Setup.stopping;
                if (handbrake && w.front)
                    stop *= 1f - 0.3f * Mathf.Abs(steer);                                         // leave the front tires something to steer with
                if (drive == 0f)
                    stop += kind.mass * G * 0.05f * part * w.radius;                              // the engine slows it down
                if (Gripping && !w.front)
                {
                    torque = 0f;
                    stop += hold * weight * w.radius * Setup.pull;                                // less than what locks them
                }
                else if (Assisted && handbrake && !w.front)
                {
                    torque *= .15f*(1f-HandPressure);
                    stop += hold * weight * w.radius * (1.65f*HandPressure);
                }
                else if (!driven || handbrake && !w.front || Burning && w.front)
                    stop += hold * weight * w.radius * 1.8f;
                Tire(w, turn, up, torque, stop, hold, cornering, sideBoost, brake > 0f ? Mathf.Lerp(1f, Setup.stopping, brake) : 1f, dt);
            }
        }

        // Share the Falke yaw response. Redline also exposes a driver assist
        // strength and records the corrective torque about its local Y axis.
        void HandlingYaw(Vector3 axis, float acceleration)
        {
            if (Sim)
            {
                acceleration *= RedlineAssist;
                Sim.AssistYawTorque += acceleration * Body.inertiaTensor.y;
            }
            Body.AddTorque(axis * acceleration, ForceMode.Acceleration);
        }

        /// <summary>Damp rotation into a slide, leaving the driver free to countersteer.</summary>
        void Calm(Quaternion turn, Vector3 velocity)
        {
            var going = Quaternion.Inverse(turn) * velocity;
            // A released rear brake lets the tires regain grip. When the
            // car is broadside, damp residual spin independently of heading.
            if (Assisted && !handbrake && going.z < 6f)
            {
                float fade=Mathf.InverseLerp(6f,3f,going.z)*Mathf.InverseLerp(1.5f,4.5f,Mathf.Abs(going.x));
                var axis=turn*Vector3.up;
                HandlingYaw(axis, -Vector3.Dot(Body.angularVelocity,axis)*fade*7f);
            }
            if (going.z < 5f)
                return;
            var drift = Mathf.Atan2(going.x, going.z) * Mathf.Rad2Deg;                          // the nose points this far left of where it goes
            var up = turn * Vector3.up;
            var spins = Vector3.Dot(Body.angularVelocity, up);
            var wild = Mathf.InverseLerp(BestSlide, 35f, Mathf.Abs(drift));
            if (spins * drift >= 0f)
            {
                // Resist the return swing as the rear tires hook up. Driver
                // steering takes priority. No heading or velocity is imposed.
                if(Lever && !handbrake && Mathf.Abs(steer)<.1f)
                    HandlingYaw(up, -spins*4f*Mathf.InverseLerp(1f,8f,Mathf.Abs(drift)));
                return;
            }
            float damping = wild * 7f;
            if(Assisted)
            {
                var slide=Mathf.Abs(drift);
                float gain=(OnColliders ? tune.stability : Setup.stability)*Mathf.InverseLerp(1.8f,6f,slide);
                damping += gain*Mathf.InverseLerp(5f,10f,going.z);
                // Relax the ordinary stability damping as the rear wheels lock.
                damping *= 1f - Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.15f,.75f,HandPressure));
                if (Lever && (RearLocked || brakeRecovery>0f) && wheels[2].down && wheels[3].down)
                {
                    // Only oppose yaw that is increasing sideslip. A small amount
                    // during breakaway leaves full steering for a sustained pull.
                    float onset=Mathf.InverseLerp(3f,11f,slide);
                    float held=1.20f*onset*(1f-Mathf.InverseLerp(14f,26f,slide));
                    // Catch the residual yaw while the rear wheels spin back up.
                    // Fade for countersteer and when the slide is already broadside.
                    float catchGain=8.5f*Mathf.InverseLerp(1.5f,7f,slide)
                        * Mathf.SmoothStep(0f,1f,brakeRecovery/RecoveryTime)
                        * (1f-Mathf.InverseLerp(50f,80f,slide));
                    float input=1f-.65f*Mathf.Clamp01(steer*Mathf.Sign(drift));
                    damping+=(RearLocked ? held : catchGain)*input*Mathf.InverseLerp(5f,10f,going.z);
                }
            }
            HandlingYaw(up, -spins * damping);
        }

        /// <summary>
        /// The nose follows your hands at once instead of waiting for the tires to bring the weight around, into a bend and out of it. It never asks
        /// for more than the tires can hold, and in a slide it leaves you alone.
        /// </summary>
        void TurnIn(Quaternion turn, Vector3 velocity)
        {
            var up = turn * Vector3.up;
            var going = Quaternion.Inverse(turn) * velocity;
            if (going.z < 3f)
                return;
            var most = Holds * Setup.nose * G / going.z;
            var want = Mathf.Clamp(going.z * Mathf.Tan(Turned * Mathf.Deg2Rad) / wheelbase, -most, most);
            var now = Vector3.Dot(Body.angularVelocity, up);
            var drift = Mathf.Abs(Mathf.Atan2(going.x, going.z)) * Mathf.Rad2Deg;
            var eager = Agile * Mathf.InverseLerp(3f, 7f, going.z) * (1f - Mathf.InverseLerp(9f, 16f, drift));
            HandlingYaw(up, (want - now) * eager);
        }

        /// <summary>The tail comes around, towards the side you steer: with the handbrake while you drive, or in a burnout on the spot.</summary>
        void Swing(Quaternion turn, float fast = HandTurn, float hard = HandPush)
        {
            var up = turn * Vector3.up;
            var want = wheelSteer * (Burning ? BurnTurn : fast * Mathf.InverseLerp(2f, 8f, Velocity.magnitude) * Mathf.InverseLerp(-0.5f, 0.5f, Vector3.Dot(Velocity.normalized, turn * Vector3.forward)));
            var now = Vector3.Dot(Body.angularVelocity, up);
            if (Mathf.Abs(wheelSteer) > 0.1f && (want - now) * want > 0f)
                HandlingYaw(up, (want - now) * hard);
        }

        /// <summary>
        /// A car that leans too far next to the ground is pushed back onto its wheels, as GTA's are: its curbs and parked cars don't throw you over
        /// either. After a real jump you can still land on your roof, and once it lies on its side this doesn't lift it.
        /// </summary>
        void StayUp(Quaternion turn)
        {
            var up = turn * Vector3.up;
            if (up.y < 0.35f)
                return;
            var road = Vector3.zero;                    // on a hill, upright is what the road says
            foreach (var w in wheels)
                if (w.down)
                    road += w.normal;
            road = Down >= 3 ? road.normalized : Vector3.up;
            var ahead = turn * Vector3.forward;
            var leans = Vector3.SignedAngle(up, Vector3.ProjectOnPlane(road, ahead), ahead);           // this far it has to turn back
            var over = Mathf.Sign(leans) * Mathf.Max(0f, Mathf.Abs(leans) - MayLean) * Mathf.Deg2Rad;
            var rolls = Vector3.Dot(Body.angularVelocity, ahead);
            var slow = over != 0f ? rolls : Mathf.Sign(rolls) * Mathf.Max(0f, Mathf.Abs(rolls) - RollsFast);
            Body.AddTorque(ahead * Mathf.Clamp(over * Upright - slow * UprightBrake, -60f, 60f), ForceMode.Acceleration);
        }

        void LockedRear(Wheel w, Vector3 up, float friction, float brake, float dt)
        {
            // Sliding friction opposes the velocity of each individual contact
            // patch. In a turn that includes rotation and lateral body motion.
            w.spin=0f;
            w.slides=0f;
            if(!w.down || w.press<=0f) return;
            Vector3 velocity=Vector3.ProjectOnPlane(Body.GetPointVelocity(w.at),w.normal);
            w.slides=velocity.magnitude;
            float load=Mathf.Min(w.press,w.share*kind.mass*G*2.6f);
            float high=Vector3.Dot(Body.worldCenterOfMass-w.at,up)*LeansFrom;
            // Muzz: the brakes have to bite with the handbrake pulled too. Straight ahead that is, a slide stays a slide.
            float straight=Mathf.Abs(Vector3.Dot(velocity.normalized,transform.forward));
            friction*=Setup.corner*Mathf.Lerp(1f,Mathf.Max(1f,Setup.stopping/Setup.corner),brake*straight*straight);
            // Limit the impulse at walking pace to avoid overshooting rest.
            Vector3 resist=Vector3.ClampMagnitude(-velocity*(load/G*.62f/dt),load*friction*.78f);
            Body.AddForceAtPosition(resist,w.at+up*high);
        }

        void Tire(Wheel w, Quaternion turn, Vector3 up, float torque, float stop, float hold, float cornering, float sideBoost, float bite, float dt)
        {
            var heavy = E30 && !w.front ? Mathf.Lerp(.98f,1.8f,clutch) : kind.front > 0f || !w.front ? 1.8f : 1.1f;                                // the engine turns along
            var free = w.spin + torque * dt / heavy;
            var can = stop * dt / heavy;
            var spin = Mathf.MoveTowards(free, 0f, can);
            can -= Mathf.Abs(free - spin);
            if (!w.down || w.press <= 0f)
            {
                w.spin = Mathf.Clamp(spin * (1f - 0.15f * dt), -160f, 220f);
                w.slides = 0f;
                return;
            }
            var ahead = Vector3.ProjectOnPlane(Quaternion.AngleAxis(w.front ? Turned : 0f, up) * (turn * Vector3.forward), w.normal).normalized;
            var right = Vector3.Cross(w.normal, ahead);
            var v = Body.GetPointVelocity(w.at);
            float along = Vector3.Dot(v, ahead), across = Vector3.Dot(v, right);
            var mass = w.press / G;
            var grip = hold * Mathf.Min(w.press, w.share * kind.mass * G * 2.6f);

            // sideways: nothing at first, best at a small slide, less in a big one
            var slide = Mathf.Atan2(Mathf.Abs(across), Mathf.Max(Mathf.Abs(along), 2.5f)) * Mathf.Rad2Deg;
            var peak = Mathf.Lerp(BestSlide, w.front ? Setup.frontPeak : Setup.rearPeak, cornering);
            if (!w.front && Setup.rearBonus > 0f)
                grip *= 1f + Setup.rearBonus * cornering * Mathf.InverseLerp(1.5f,5f,slide);
            // The road tires can take more side load in a bend. Blend this out
            // near straight ahead, under handbrake and at parking speeds.
            if (sideBoost>0f)
                grip *= 1f + sideBoost * Mathf.InverseLerp(1f,5f,slide);
            var cling = Burning ? 1f : Gripping ? Setup.corner * Setup.hold : w.front && handbrake ? Mathf.Lerp(1f, Setup.corner, RearLocked ? 0.5f : 1f) : Mathf.Lerp(1f, Setup.corner, cornerGrip);       // more of it sideways, so it still spins its wheels as before
            var good = slide < peak ? Mathf.Sin(slide / peak * Mathf.PI / 2f) : Mathf.Lerp(1f, Setup.sliding, (slide - peak) / (WorstSlide - peak));
            if (torque != 0f && !handbrake && !Burning)             // a careful foot: only what the bend leaves over, or you'd spin around on every corner
            {
                var left = Mathf.Sqrt(1f - 0.85f * good * good) * grip * w.radius;
                var less = Mathf.Clamp(torque, -left, left);
                spin += (less - torque) * dt / heavy;
            }
            var side = Mathf.Min(good * grip * cling, mass * Mathf.Abs(across) * 0.7f / dt) * -Mathf.Sign(across);
            var slow = new Vector2(along, across).magnitude < 1.2f;
            if (slow)                                   // standing on a slope, it doesn't creep
                side = -mass * (across * 0.5f / dt + Vector3.Dot(Physics.gravity, right));

            // forward and back: whatever makes the wheel turn as fast as the road goes by
            var push = heavy * (spin - along / w.radius) / (dt * w.radius);
            if (spin == 0f && can > 0f)                 // locked: the whole car hangs on it
                push = Mathf.Clamp(-mass * (along * 0.5f / dt + (slow ? Vector3.Dot(Physics.gravity, ahead) : 0f)), -stop / w.radius, stop / w.radius);
            var both = new Vector2(push / bite, side / cling).magnitude;
            if (both > grip)
            {
                var left = grip * (both > grip * 1.25f ? Setup.sliding : 1f) / both;
                push *= left;
                side *= left;
            }
            if (Setup.tail <= 0f && Assisted && (handbrake || (E30 && clutch<1f)) && !w.front && !slow)
            {
                // A locked tire skids along the road rather than cornering like
                // a rolling tire. Blend toward friction opposite contact slip.
                float slip = along - w.spin*w.radius;
                float skid = Mathf.InverseLerp(.12f,.85f,Mathf.Abs(slip)/Mathf.Max(2f,Mathf.Abs(along)));
                if (skid > 0f)
                {
                    float drag = Setup.sliding*grip/Mathf.Sqrt(slip*slip+across*across);
                    push = Mathf.Lerp(push,-slip*drag,skid);
                    side = Mathf.Lerp(side,-across*drag,skid);
                }
            }
            w.spin = Mathf.Clamp(Mathf.MoveTowards(spin - push * w.radius * dt / heavy, 0f, can), -160f, 220f);
            w.slides = new Vector2(w.spin * w.radius - along, across).magnitude;
            var high = Vector3.Dot(Body.worldCenterOfMass - w.at, up) * LeansFrom;
            Body.AddForceAtPosition(ahead * (push * (Burning && !w.front ? BurnPush : 1f)) + right * side, w.at + up * high);
        }

        // ================================================================= in the air
        void InTheAir(Vector3 velocity, float dt)
        {
            if (Down == 0 && Time.time - touched > 0.06f)
            {
                AirTime += dt;
                fell = velocity.y;
                return;
            }
            if (AirTime > 0.3f && Down > 0)
                Landed?.Invoke(Mathf.Abs(fell));
            AirTime = 0f;
        }

        /// <summary>
        /// You turn the car while it flies, as in GTA 5. W: nose down, S: nose up, A and D: roll over to that side, or spin around with
        /// the handbrake. Let go and it calms down, and helps you a little to land on your wheels. On its roof A and D roll it back.
        /// </summary>
        void Tumble(Quaternion turn, float dt)
        {
            var up = turn * Vector3.up;
            flipped = Down < 2 && AirTime <= 0f && up.y < 0.6f && Body.linearVelocity.magnitude < 5f ? flipped + dt : 0f;
            var now = Quaternion.Inverse(turn) * Body.angularVelocity;
            if (flipped > 0.3f)
            {
                if (Mathf.Abs(now.z) < 3.2f)
                    Body.AddTorque(turn * Vector3.back * (lean.x * RollOver), ForceMode.Acceleration);
                return;
            }
            if (!Flying)
                return;
            var want = new Vector3(lean.y * PitchPush, handbrake ? lean.x * YawPush : 0f, handbrake ? 0f : -lean.x * RollPush);
            // which way it would have to turn to be upright: only when it's not too far gone
            var back = up.y > 0.25f ? Quaternion.Inverse(turn) * Vector3.Cross(up, Vector3.up) * Righting : Vector3.zero;
            var push = Vector3.zero;
            for (var i = 0; i < 3; i++)
                push[i] = Mathf.Abs(want[i]) > 0.05f ? want[i] - now[i] * AirDrag : -now[i] * AirStop + (i == 1 ? 0f : back[i]);
            Body.AddTorque(turn * push, ForceMode.Acceleration);
        }

        // ================================================================= hitting things
        float touched = -9f, crashed;

        /// <summary>A traffic cone or something else as light as that doesn't dent a car.</summary>
        static bool Light(Collision c) => c.rigidbody && c.rigidbody.TryGetComponent<KnockOver>(out _);

        void OnCollisionStay(Collision c)
        {
            if (!Light(c))
                touched = Time.time;
        }

        void OnCollisionEnter(Collision c)
        {
            if (Light(c))
                return;
            touched = Time.time;
            if (remote || Parked || c.contactCount == 0)
                return;
            var spot = c.GetContact(0);
            var hard = 0f;
            for (var i = 0; i < c.contactCount; i++)
                if (Mathf.Abs(Vector3.Dot(c.relativeVelocity, c.GetContact(i).normal)) is var h && h > hard)
                    (spot, hard) = (c.GetContact(i), h);
            if (hard < 1.5f || Time.time - crashed < 0.15f)
                return;
            crashed = Time.time;
            Crashed?.Invoke(hard, spot.point, spot.normal);
        }

        // ================================================================= somebody else drives it, on another computer
        public struct Report
        {
            public Vector3 at, velocity, spin;
            public Quaternion turn;
            public float steer, revs, push;
            public bool handbrake, burning, turbo;

            public Msg Put(Msg m)
            {
                var sign = turn.w < 0f ? -1f : 1f;
                return m.Put(at).Small(turn.x * sign, -1f, 1f).Small(turn.y * sign, -1f, 1f).Small(turn.z * sign, -1f, 1f).Small(velocity.x, -90f, 90f).Small(velocity.y, -90f, 90f).Small(velocity.z, -90f, 90f)
                    .Small(spin.x, -10f, 10f).Small(spin.y, -10f, 10f).Small(spin.z, -10f, 10f).Small(steer, -Lock, Lock).Put((byte)(Mathf.Clamp01(revs) * 255f)).Put((byte)(Mathf.Clamp01(push) * 255f)).Put((byte)((handbrake ? 1 : 0) | (burning ? 2 : 0) | (turbo ? 4 : 0)));
            }

            public static Report Read(Msg m)
            {
                var r = new Report { at = m.Vector() };
                float x = m.Small(-1f, 1f), y = m.Small(-1f, 1f), z = m.Small(-1f, 1f);
                r.turn = new Quaternion(x, y, z, Mathf.Sqrt(Mathf.Max(0f, 1f - x * x - y * y - z * z))).normalized;
                r.velocity = new Vector3(m.Small(-90f, 90f), m.Small(-90f, 90f), m.Small(-90f, 90f));
                r.spin = new Vector3(m.Small(-10f, 10f), m.Small(-10f, 10f), m.Small(-10f, 10f));
                r.steer = m.Small(-Lock, Lock);
                r.revs = m.Byte() / 255f;
                r.push = m.Byte() / 255f;
                var feet = m.Byte();
                (r.handbrake, r.burning, r.turbo) = ((feet & 1) != 0, (feet & 2) != 0, (feet & 4) != 0);
                return r;
            }
        }

        bool remote;
        Report heard;
        float heardAt;

        /// <summary>Another computer moves it.</summary>
        public bool Remote => remote;
        public float Silent => Time.time - heardAt;

        public Report Now() => new Report
        {
            at = Body.position, turn = Body.rotation, velocity = Velocity, spin = Parked || remote ? Vector3.zero : Body.angularVelocity,
            steer = Turned, revs = Revs, push = Push, handbrake = handbrake, burning = Burning, turbo = Boost > 0.3f,
        };

        public void Hear(Report r)
        {
            if (!remote)
            {
                ResetTurbo();
                ReleaseBrake();
                remote = true;
                Parked = true;
                Hold();
            }
            if ((transform.position - r.at).magnitude > 8f)
                transform.SetPositionAndRotation(r.at, r.turn);
            heard = r;
            heardAt = Time.time;
            (handbrake, Burning, Revs, Push, Turned, Boost) = (r.handbrake, r.burning, r.revs, r.push, r.steer, r.turbo ? 1f : 0f);
        }

        /// <summary>Whoever drove it has left it there.</summary>
        public void StopHearing(Report r)
        {
            remote = false;
            Place(r.at, r.turn);
            Turned = Boost = 0f;
            Burning = false;
        }

        void Update()
        {
            if (!remote)
                return;
            // where it must be by now, and smoothly towards that
            var ago = Mathf.Min(Silent, 0.25f);
            var at = heard.at + heard.velocity * ago;
            var turn = heard.turn;
            if (heard.spin.magnitude > 0.01f)
                turn = Quaternion.AngleAxis(heard.spin.magnitude * ago * Mathf.Rad2Deg, heard.spin.normalized) * turn;
            var k = Calc.Toward(14f, Time.deltaTime);
            var step = heard.velocity * (Silent < 0.25f ? Time.deltaTime : 0f);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position + step, at, k), Quaternion.Slerp(transform.rotation, turn, k));
        }
    }
}
