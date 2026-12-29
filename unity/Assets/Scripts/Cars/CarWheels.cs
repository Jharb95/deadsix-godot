using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// The numbers of a car that stands on Unity's own wheels (WheelCollider). Muzz, 2026-12-28: "lets try wheel collider as the driving is nowhere
    /// near GTA 5. start with the red E3". They follow GTA 5's Sentinel Classic, the same car (gtacars.net/gta5/sentinel3): 2.25 g of grip and
    /// 1.95 in a slide, brakes as strong as the tires, springs that let it lean.
    /// While the game runs, every wheel can also be changed by hand in Unity: open the car, "Wheel collider 0" to 3.
    /// </summary>
    public class WheelSetup
    {
        // metres a wheel goes up from where it stands, and down. Down was 0.11: the less, the stiffer the springs. On the soft ones the Falke leaned
        // 6.5 degrees in a bend, its outer wheels went up as far as they can and the body was lifted over them. Muzz: "the car looks like it
        // lifts up slightly depending on the turn direction"
        public float bump = 0.08f, droop = 0.06f;
        public float damping = 0.55f;                   // 1: it comes to rest without swinging back once
        public float leansFrom = 0.16f;                 // metres above the road where the tires push. The lower, the more the body leans
        public float side = 1.9f, forward = 2.0f;       // times the weight on a tire: what it holds in a bend, and pulling or braking
        public float rear = 1.04f;                      // the rear tires, times that: a bit more, and the tail stays behind you
        public float sliding = 0.87f;                   // share of it left once it slides (GTA: 1.95 of 2.25)
        public float sideBest = 0.16f, sideGone = 0.45f;            // how far a tire slides sideways when it holds best, and when it only slides
        public float forwardBest = 0.3f, forwardGone = 0.8f;        // the same for spinning and locking
        public float standing = 0.6f;                   // share of the grip sideways while it hardly moves: stiff tires shake a standing car
        public float brakes = 1.9f, frontBrakes = 0.72f;            // how hard it brakes, in g, and the share of the front wheels
        public float handbrake = 0.5f;                  // share of the grip sideways the rear tires keep while you pull it
        public float handTurn = 2.4f, handPush = 0.7f;  // the handbrake turns it this fast (radians a second) towards where you steer, and how hard it is pushed there. 0: only the tires turn it
        public float caught = 0.3f;                     // seconds until they hold again after you let go
        public float agile = 5f, stability = 5f;        // how eagerly the nose follows your hands, and how hard a slide is calmed down

        // Muzz, 2026-12-28: "add the tuning for the e3 to all the cars". So they all stand on the same wheels, with the same handbrake.
        public static WheelSetup For(string id) => new WheelSetup();
    }

    public partial class CarDrive
    {
        WheelCollider[] rolls;                          // nothing: this car feels for the ground itself, see Feel and Tire
        WheelSetup tune;
        readonly float[] locks = { 1f, 1f, 1f, 1f };    // share of the brake each wheel gets: less while it locks
        float loose;                                    // 0..1: how far the handbrake has let the tail go

        /// <summary>It stands on Unity's wheels.</summary>
        public bool OnColliders => rolls != null;
        /// <summary>Times its weight: what the tires hold in a bend.</summary>
        float Holds => OnColliders ? tune.side * (Sim ? RedlineGrip(true) * Sim.Tuning.lateralGrip : 1f) : kind.grip * Setup.grip * Setup.corner;

        void BuildColliders()
        {
            tune = WheelSetup.For(kind.id);
            if (tune == null)
                return;
            rolls = new WheelCollider[4];
            for (var i = 0; i < 4; i++)
            {
                var w = wheels[i];
                // only the world holds a wheel up, as before: not people, not what lies around
                var holder = new GameObject("Wheel collider " + i) { layer = Layers.Loose };
                holder.transform.SetParent(transform, false);
                holder.transform.localPosition = w.rest + Vector3.up * tune.bump;       // as high as the wheel can go. From there it hangs down
                var c = rolls[i] = holder.AddComponent<WheelCollider>();
                var carries = w.share * kind.mass;
                var stiff = carries * G / tune.droop;
                c.radius = w.radius;
                c.mass = 20f;
                c.wheelDampingRate = 0.25f;
                c.suspensionDistance = tune.bump + tune.droop;
                // standing still the spring carries the car at its target, so that is where the wheel was drawn
                c.suspensionSpring = new JointSpring { spring = stiff, damper = 2f * tune.damping * Mathf.Sqrt(stiff * carries), targetPosition = tune.droop / (tune.bump + tune.droop) };
                c.forceAppPointDistance = tune.leansFrom;
                c.forwardFriction = Curve(tune.forwardBest, tune.forwardGone, tune.forward);
                c.sidewaysFriction = Curve(tune.sideBest, tune.sideGone, tune.side);
                c.enabled = false;
            }
        }

        WheelFrictionCurve Curve(float best, float gone, float holds) =>
            new WheelFrictionCurve { extremumSlip = best, extremumValue = 1f, asymptoteSlip = gone, asymptoteValue = tune.sliding, stiffness = holds };

        void WheelsOn(bool on)
        {
            if (rolls == null)
                return;
            foreach (var c in rolls)
                c.enabled = on;
            loose = 0f;
            if (!on)
                return;
            rolls[0].ConfigureVehicleSubsteps(5f, 12, 15);          // more small steps, or strong tires shake
            rolls[0].ResetSprungMasses();
        }

        /// <summary>Where Unity has the wheels now: for how they look and sound, and for everything that asks whether the car stands on the ground.</summary>
        void ReadWheels()
        {
            Down = 0;
            for (var i = 0; i < 4; i++)
            {
                var (c, w) = (rolls[i], wheels[i]);
                c.GetWorldPose(out var middle, out _);
                w.up = transform.InverseTransformPoint(middle).y - w.rest.y;
                w.spin = c.rpm * (Mathf.PI / 30f);
                w.along = w.across = 0f;
                w.down = c.GetGroundHit(out var hit);
                (w.press, w.slides) = (0f, 0f);
                locks[i] = Mathf.MoveTowards(locks[i], 1f, Time.fixedDeltaTime * 6f);
                if (!w.down)
                    continue;
                Down++;
                (w.at, w.normal, w.press) = (hit.point, hit.normal, hit.force);
                var v = Body.GetPointVelocity(hit.point);
                var along = w.along = Vector3.Dot(v, hit.forwardDir);
                w.across = Vector3.Dot(v, hit.sidewaysDir);
                w.slides = new Vector2(w.spin * w.radius - along, w.across).magnitude;
                // a wheel that stands while the road goes by has locked: let the brake go a little, as a real car does
                if (Mathf.Abs(along) > 3f && Mathf.Abs(w.spin * w.radius) < Mathf.Abs(along) * 0.7f)
                    locks[i] = Mathf.MoveTowards(locks[i], 0.35f, Time.fixedDeltaTime * 14f);
            }
        }

        /// <summary>What the driver's feet and hands do to the wheels. Unity's wheels turn that into forces on the car.</summary>
        void Roll(float dt)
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
            var pulled = driven && handbrake && !Burning;
            if (pulled && gas <= 0f && speed > 1f)     // Muzz brakes with Space: pulled straight ahead, the front brakes help
                brake = Mathf.Max(brake, 0.6f * (1f - Mathf.Abs(steer)));
            Braking = driven && (brake > 0f || handbrake || Burning);
            float turns = 0f, parts = 0f;
            foreach (var w in wheels)
            {
                var part = (w.front ? kind.front : 1f - kind.front) / 2f;
                turns += w.spin * w.radius * part;
                parts += part;
            }
            UpdateTurbo(drive, speed, dt);
            var force = E30 && !Burning ? SportEngine(drive, speed, dt) : Engine(drive, parts > 0f ? turns / parts : speed, dt) * (Burning ? 1.3f : 1f);
            if (Boost > 0f)
                force *= 1f + Boost * Setup.turboGain;
            float moving = TireResponse(dt, pulled);
            var resting = driven && drive == 0f && brake == 0f && Mathf.Abs(speed) < 0.6f;
            for (var i = 0; i < 4; i++)
            {
                var (c, w) = (rolls[i], wheels[i]);
                var part = (w.front ? kind.front : 1f - kind.front) / 2f;
                var weight = w.share * kind.mass * G;
                var torque = force * part * w.radius;
                var stop = brake * tune.brakes * kind.mass * G * (w.front ? tune.frontBrakes : 1f - tune.frontBrakes) / 2f * w.radius * locks[i];
                if (drive == 0f)
                    stop += kind.mass * G * 0.05f * part * w.radius;            // the engine slows it down
                ApplyWheel(c, w, w.front ? Turned : 0f, torque, stop, weight, pulled, resting, moving);
            }
        }

        // The Falke and both E30 packages share the same breakaway and
        // recovery times, rear lock, low-speed response and slip curves.
        float TireResponse(float dt, bool pulled)
        {
            loose = Mathf.MoveTowards(loose, pulled ? 1f : 0f, dt / (pulled ? 0.08f : Mathf.Max(tune.caught, 0.02f)));
            return Mathf.InverseLerp(1.5f, 10f, Body.linearVelocity.magnitude);
        }

        void ApplyWheel(WheelCollider c, Wheel w, float steerAngle, float torque, float stop,
            float weight, bool pulled, bool resting, float moving, float grip = 1f, float lateral = 1f)
        {
            if (!driven || resting)
                stop += weight * w.radius * 2f;                             // it stands, on a hill too
            else if (pulled && !w.front)
                (torque, stop) = (0f, stop + weight * w.radius * tune.forward * 2f);        // locked
            else if (Burning && w.front)
                stop += weight * w.radius * tune.forward * 2f;
            c.steerAngle = steerAngle;
            c.motorTorque = torque;
            c.brakeTorque = stop;
            var side = tune.side * grip * lateral * Mathf.Lerp(tune.standing, 1f, moving);
            var ahead = tune.forward * grip;
            if (!w.front)
            {
                side *= tune.rear * Mathf.Lerp(1f, tune.handbrake, loose) * (Burning ? 0.3f : 1f);
                ahead *= Burning ? 0.35f : 1f;      // they spin on the spot
            }
            c.sidewaysFriction = Curve(tune.sideBest, tune.sideGone, side);
            c.forwardFriction = Curve(tune.forwardBest, tune.forwardGone, ahead);
        }
    }
}
