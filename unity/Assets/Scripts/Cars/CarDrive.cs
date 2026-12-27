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
    public class CarDrive : MonoBehaviour
    {
        const float G = 9.81f;
        const float Bump = 0.07f;                       // metres a wheel can go up before it hits the stop
        const float Reach = 0.35f;                      // the wheel looks for the ground from this far above its middle
        const float Lock = 36f;                         // degrees the front wheels turn at most
        const float BestSlide = 9f, WorstSlide = 22.5f; // degrees: a tire holds best at the first, and after the second it only slides
        const float Sliding = 0.8f;                     // share of its grip that is left then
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
            public float slides;                        // metres a second between the tire and the road
        }

        public readonly Wheel[] wheels = new Wheel[4];
        public Rigidbody Body { get; private set; }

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
        void OnDisable() => all.Remove(this);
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
            Body.centerOfMass = new Vector3(0, Heavy, middle);
            var s = kind.size;
            // as a box of its size, but slower to roll and to spin around, as GTA does it
            Body.inertiaTensor = kind.mass / 12f * new Vector3(s.y * s.y + s.z * s.z, 1.15f * (s.x * s.x + s.z * s.z), 1.5f * (s.x * s.x + s.y * s.y));
            Body.inertiaTensorRotation = Quaternion.identity;
        }

        // ================================================================= standing still, and starting again
        /// <summary>From now on this computer moves it.</summary>
        public void Wake()
        {
            remote = false;
            still = 0f;
            if (!Parked)
                return;
            Parked = false;
            Body.isKinematic = false;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Body.excludeLayers = 1 << Layers.Body;      // people don't stop a car. Parked, they do bump into it
        }

        /// <summary>It stays where it is, and nothing pushes it.</summary>
        void Park()
        {
            Parked = true;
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
        }

        /// <summary>Puts it somewhere, standing on its wheels.</summary>
        public void Place(Vector3 at, Quaternion turn)
        {
            if (!Parked)
                Park();
            transform.SetPositionAndRotation(at, turn);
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
        void FixedUpdate()
        {
            var dt = Time.fixedDeltaTime;
            if (!Body || Parked && !remote)
                return;
            Vector3 at = Body.position;
            var turn = Body.rotation;
            Down = 0;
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
            TurnWheels(Quaternion.Inverse(turn) * velocity, dt);
            Springs(turn, dt);
            Tires(turn, dt);
            if (Down >= 2 && !handbrake)
                Calm(turn, velocity);
            if (driven && Down >= 2 && (handbrake || Burning))
                Swing(turn);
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
                var brake = (stop > 0f ? 1.1f : closing > 0f ? 0.32f : 0.5f) * soft * closing;
                brake = Mathf.Clamp(brake, -mass * Mathf.Abs(closing) * 0.6f / dt, mass * Mathf.Abs(closing) * 0.6f / dt);
                // the bar between left and right: it leans less
                var bar = (w.up - wheels[i ^ 1].up) * stiff * 0.15f;
                // a curb under one side is soft, as a tire is: otherwise sliding into one throws the car over. Coming down hard, it may push hard
                var hard = Mathf.Lerp(2.2f, 12f, Mathf.InverseLerp(1.2f, 4.5f, closing));
                w.press = Mathf.Clamp(stiff * (w.up + kind.droop) + stiff * 7f * stop + brake + bar, 0f, mass * G * hard);
                Body.AddForceAtPosition(w.normal * w.press, w.at);
            }
        }

        // ================================================================= the engine and the tires
        void TurnWheels(Vector3 going, float dt)
        {
            wheelSteer = Mathf.MoveTowards(wheelSteer, steer, dt * (Mathf.Abs(steer) < 0.1f || steer * wheelSteer < 0f ? 6f : 3.6f));
            var fast = Mathf.Max(going.z * going.z, 1f);
            // as much as the tires can use at this speed: at walking pace all of it, on the highway a few degrees
            var most = Mathf.Min(Lock, Mathf.Atan(wheelbase * kind.grip * G / fast) * Mathf.Rad2Deg + BestSlide * (handbrake ? 1.4f : 0.75f));
            var drift = going.z > 4f ? Mathf.Atan2(going.x, going.z) * Mathf.Rad2Deg : 0f;
            if (Mathf.Abs(drift) > 6f && drift * wheelSteer > 0f)
                most = Mathf.Min(Lock, Mathf.Max(most, Mathf.Abs(drift) + BestSlide));          // steering against a slide: take what you need
            // in a slide the wheels turn into it by themselves, as real ones do
            var caster = Mathf.Abs(drift) > 3f && Down > 0 ? Mathf.Clamp(drift, -Lock, Lock) * 0.55f * (1f - Mathf.Abs(wheelSteer) * 0.6f) : 0f;
            Turned = Mathf.MoveTowards(Turned, Mathf.Clamp(wheelSteer * most + caster, -Lock, Lock), dt * 190f);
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
                (gear, shifting) = (gear + 1, Burning ? 0f : ShiftTime);
            else if (shifting <= 0f && gear > 0 && rolls < gears[gear - 1] * kind.topSpeed * (gas > 0.5f ? 0.8f : 0.6f))
                gear--;
            Push = shifting > 0f ? 0.1f : Mathf.Abs(gas);
            if (gas < 0f)
                return rolls < -Backwards ? 0f : gas * kind.mass * 4.2f;
            if (rolls > top)
                return 0f;                              // it can't turn any faster
            var strength = 0.8f + 0.2f * Mathf.Sin(Mathf.Clamp01(rolls / top) * Mathf.PI);
            return gas * Push * strength * kind.power * 0.92f / top;
        }

        void Tires(Quaternion turn, float dt)
        {
            var speed = Speed;
            float drive = 0f, brake = 0f;
            if (Burning)
                drive = 1f;
            else if (both)
                brake = 1f;                             // too fast for a burnout: first it slows down
            else if (gas > 0f && speed < -1f || gas < 0f && speed > 1f)
                brake = Mathf.Abs(gas);                 // the other way: first it has to stop
            else
                drive = gas;
            Braking = driven && (brake > 0f || handbrake || Burning);
            var front = Burning ? 0f : kind.front;      // the brake holds those
            float rolls = 0f, turning = 0f;
            foreach (var w in wheels)
            {
                var part = (w.front ? front : 1f - front) / 2f;
                rolls += w.spin * w.radius * part;
                turning += part;
            }
            var force = Engine(drive, turning > 0f ? rolls / turning : speed, dt) * (Burning ? 1.3f : 1f);
            var up = turn * Vector3.up;
            foreach (var w in wheels)
            {
                var part = (w.front ? front : 1f - front) / 2f;
                var weight = w.share * kind.mass * G;
                var hold = kind.grip * (w.front ? handbrake && driven ? HandGrip : 1f : kind.rear);
                var torque = force * part * w.radius;
                var stop = brake * hold * weight * w.radius * (w.front ? 1.15f : 0.8f);          // just less than what makes them slide
                if (drive == 0f)
                    stop += kind.mass * G * 0.05f * part * w.radius;                              // the engine slows it down
                if (!driven || handbrake && !w.front || Burning && w.front)
                    stop += hold * weight * w.radius * 1.8f;
                Tire(w, turn, up, torque, stop, hold, dt);
            }
        }

        /// <summary>Keeps the tail behind you, as the stability control of a newer car does. Not with the handbrake: then you want it to come around.</summary>
        void Calm(Quaternion turn, Vector3 velocity)
        {
            var going = Quaternion.Inverse(turn) * velocity;
            if (going.z < 5f)
                return;
            var drift = Mathf.Atan2(going.x, going.z) * Mathf.Rad2Deg;                          // the nose points this far left of where it goes
            var up = turn * Vector3.up;
            var spins = Vector3.Dot(Body.angularVelocity, up);
            var wild = Mathf.InverseLerp(BestSlide, 35f, Mathf.Abs(drift));
            if (spins * drift < 0f)                                                             // and it's still getting further
                Body.AddTorque(up * (-spins * wild * 7f), ForceMode.Acceleration);
        }

        /// <summary>The tail comes around, towards the side you steer: with the handbrake while you drive, or in a burnout on the spot.</summary>
        void Swing(Quaternion turn)
        {
            var up = turn * Vector3.up;
            var want = wheelSteer * (Burning ? BurnTurn : HandTurn * Mathf.InverseLerp(2f, 8f, Velocity.magnitude) * Mathf.InverseLerp(-0.5f, 0.5f, Vector3.Dot(Velocity.normalized, turn * Vector3.forward)));
            var now = Vector3.Dot(Body.angularVelocity, up);
            if (Mathf.Abs(wheelSteer) > 0.1f && (want - now) * want > 0f)
                Body.AddTorque(up * ((want - now) * HandPush), ForceMode.Acceleration);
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

        void Tire(Wheel w, Quaternion turn, Vector3 up, float torque, float stop, float hold, float dt)
        {
            var heavy = kind.front > 0f || !w.front ? 1.8f : 1.1f;                                // the engine turns along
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
            var good = slide < BestSlide ? Mathf.Sin(slide / BestSlide * Mathf.PI / 2f) : Mathf.Lerp(1f, Sliding, (slide - BestSlide) / (WorstSlide - BestSlide));
            if (torque != 0f && !handbrake && !Burning)             // a careful foot: only what the bend leaves over, or you'd spin around on every corner
            {
                var left = Mathf.Sqrt(1f - 0.85f * good * good) * grip * w.radius;
                var less = Mathf.Clamp(torque, -left, left);
                spin += (less - torque) * dt / heavy;
            }
            var side = Mathf.Min(good * grip, mass * Mathf.Abs(across) * 0.7f / dt) * -Mathf.Sign(across);
            var slow = new Vector2(along, across).magnitude < 1.2f;
            if (slow)                                   // standing on a slope, it doesn't creep
                side = -mass * (across * 0.5f / dt + Vector3.Dot(Physics.gravity, right));

            // forward and back: whatever makes the wheel turn as fast as the road goes by
            var push = heavy * (spin - along / w.radius) / (dt * w.radius);
            if (spin == 0f && can > 0f)                 // locked: the whole car hangs on it
                push = Mathf.Clamp(-mass * (along * 0.5f / dt + (slow ? Vector3.Dot(Physics.gravity, ahead) : 0f)), -stop / w.radius, stop / w.radius);
            var both = Mathf.Sqrt(push * push + side * side);
            if (both > grip)
            {
                var left = grip * (both > grip * 1.25f ? Sliding : 1f) / both;
                push *= left;
                side *= left;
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

        void OnCollisionStay(Collision c) => touched = Time.time;

        void OnCollisionEnter(Collision c)
        {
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
            public bool handbrake, burning;

            public Msg Put(Msg m)
            {
                var sign = turn.w < 0f ? -1f : 1f;
                return m.Put(at).Small(turn.x * sign, -1f, 1f).Small(turn.y * sign, -1f, 1f).Small(turn.z * sign, -1f, 1f).Small(velocity.x, -90f, 90f).Small(velocity.y, -90f, 90f).Small(velocity.z, -90f, 90f)
                    .Small(spin.x, -10f, 10f).Small(spin.y, -10f, 10f).Small(spin.z, -10f, 10f).Small(steer, -Lock, Lock).Put((byte)(Mathf.Clamp01(revs) * 255f)).Put((byte)(Mathf.Clamp01(push) * 255f)).Put((byte)((handbrake ? 1 : 0) | (burning ? 2 : 0)));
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
                (r.handbrake, r.burning) = ((feet & 1) != 0, (feet & 2) != 0);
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
            steer = Turned, revs = Revs, push = Push, handbrake = handbrake, burning = Burning,
        };

        public void Hear(Report r)
        {
            if (!remote)
            {
                remote = true;
                Parked = true;
                Hold();
            }
            if ((transform.position - r.at).magnitude > 8f)
                transform.SetPositionAndRotation(r.at, r.turn);
            heard = r;
            heardAt = Time.time;
            (handbrake, Burning, Revs, Push, Turned) = (r.handbrake, r.burning, r.revs, r.push, r.steer);
        }

        /// <summary>Whoever drove it has left it there.</summary>
        public void StopHearing(Report r)
        {
            remote = false;
            Place(r.at, r.turn);
            Turned = 0f;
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
