// Unity's WheelCollider, roughly: a spring that feels for the ground, and tires that hold by how much they slip. Unity doesn't say how its own works
// inside, so this only shows that the game's code runs and that a car on them drives, brakes and turns. How it feels can only be seen in Unity.
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public struct JointSpring { public float spring, damper, targetPosition; }

    public struct WheelFrictionCurve
    {
        public float extremumSlip { get; set; }
        public float extremumValue { get; set; }
        public float asymptoteSlip { get; set; }
        public float asymptoteValue { get; set; }
        public float stiffness { get; set; }

        internal float At(float slip)
        {
            slip = Mathf.Abs(slip);
            if (slip < extremumSlip)
            {
                var t = slip / Mathf.Max(extremumSlip, 1e-4f);
                return stiffness * extremumValue * (2f * t - t * t);
            }
            return stiffness * Mathf.SmoothStep(extremumValue, asymptoteValue, Mathf.InverseLerp(extremumSlip, Mathf.Max(asymptoteSlip, extremumSlip + 1e-4f), slip));
        }
    }

    public struct WheelHit
    {
        public Vector3 point { get; set; }
        public Vector3 normal { get; set; }
        public Vector3 forwardDir { get; set; }
        public Vector3 sidewaysDir { get; set; }
        public float force { get; set; }
        public float forwardSlip { get; set; }
        public float sidewaysSlip { get; set; }
        public Collider collider { get; set; }
    }

    public class WheelCollider : Component
    {
        internal static readonly List<WheelCollider> All = new List<WheelCollider>();
        internal override void Added() => All.Add(this);
        internal override void Kill() { All.Remove(this); base.Kill(); }

        public bool enabled { get; set; } = true;
        public Vector3 center { get; set; }
        public float radius { get; set; } = 0.5f;
        public float mass { get; set; } = 20f;
        public float wheelDampingRate { get; set; } = 0.25f;
        public float suspensionDistance { get; set; } = 0.3f;
        public float forceAppPointDistance { get; set; }
        public JointSpring suspensionSpring { get; set; } = new JointSpring { spring = 35000f, damper = 4500f, targetPosition = 0.5f };
        public WheelFrictionCurve forwardFriction { get; set; } = new WheelFrictionCurve { extremumSlip = 0.4f, extremumValue = 1f, asymptoteSlip = 0.8f, asymptoteValue = 0.5f, stiffness = 1f };
        public WheelFrictionCurve sidewaysFriction { get; set; } = new WheelFrictionCurve { extremumSlip = 0.2f, extremumValue = 1f, asymptoteSlip = 0.5f, asymptoteValue = 0.75f, stiffness = 1f };
        public float motorTorque { get; set; }
        public float brakeTorque { get; set; }
        public float steerAngle { get; set; }
        public float sprungMass { get; set; }
        public bool isGrounded { get; private set; }
        public float rpm => spin * 30f / Mathf.PI;
        public float rotationSpeed { get => spin * Mathf.Rad2Deg; set => spin = value * Mathf.Deg2Rad; }
        public void ConfigureVehicleSubsteps(float speedThreshold, int stepsBelowThreshold, int stepsAboveThreshold) { }

        float spin, hangs, rolled;
        WheelHit hit;
        static readonly RaycastHit[] hits = new RaycastHit[16];

        Rigidbody Body => gameObject.GetComponentInParent<Rigidbody>();

        /// <summary>Each wheel carries what its place under the car asks for.</summary>
        public void ResetSprungMasses()
        {
            var body = Body;
            if (!body)
                return;
            var wheels = body.gameObject.GetComponentsInChildren<WheelCollider>();
            float front = float.NegativeInfinity, rear = float.PositiveInfinity;
            foreach (var w in wheels)
            {
                var z = body.transform.InverseTransformPoint(w.transform.position).z;
                (front, rear) = (Mathf.Max(front, z), Mathf.Min(rear, z));
            }
            var middle = body.centerOfMass.z;
            foreach (var w in wheels)
            {
                var z = body.transform.InverseTransformPoint(w.transform.position).z;
                var isFront = Mathf.Abs(z - front) < Mathf.Abs(z - rear);
                var n = 0;
                foreach (var o in wheels)
                    if (Mathf.Abs(body.transform.InverseTransformPoint(o.transform.position).z - z) < 0.05f)
                        n++;
                var share = front - rear < 0.01f ? 1f : isFront ? (middle - rear) / (front - rear) : (front - middle) / (front - rear);
                w.sprungMass = body.mass * Mathf.Clamp01(share) / Mathf.Max(n, 1);
            }
        }

        public bool GetGroundHit(out WheelHit h)
        {
            h = hit;
            return isGrounded;
        }

        public void GetWorldPose(out Vector3 at, out Quaternion turn)
        {
            var t = transform;
            at = t.TransformPoint(center) - t.up * hangs;
            turn = t.rotation * Quaternion.Euler(rolled * Mathf.Rad2Deg, steerAngle, 0f);
        }

        internal static void StepAll(float dt)
        {
            foreach (var w in All.ToArray())
                if (!w.gone && w.gameObject.activeInHierarchy)
                    w.Step(dt);
        }

        void Step(float dt)
        {
            isGrounded = false;
            var body = Body;
            if (!enabled || !body || body.isKinematic)
            {
                hangs = suspensionDistance * (1f - suspensionSpring.targetPosition);
                return;
            }
            if (sprungMass <= 0f)
                ResetSprungMasses();
            var t = transform;
            var up = t.up;
            var top = t.TransformPoint(center);
            const float above = 0.3f;
            var far = suspensionDistance + radius + above;
            // what the layer of the wheel touches. The game puts them on one that only touches the world
            var mask = gameObject.layer == 9 ? 1 : ~0;
            RaycastHit best = default;
            var found = false;
            for (var n = Physics.RaycastNonAlloc(top + up * above, -up, hits, far, mask) - 1; n >= 0; n--)
            {
                if (hits[n].collider.GetComponentInParent<Rigidbody>() == body || found && hits[n].distance >= best.distance || Vector3.Dot(hits[n].normal, up) < 0.2f)
                    continue;
                (best, found) = (hits[n], true);
            }
            var inertia = 0.5f * mass * radius * radius;
            var free = spin + motorTorque * dt / inertia;
            var can = brakeTorque * dt / inertia;
            var now = Mathf.MoveTowards(free, 0f, can);
            can -= Mathf.Abs(free - now);
            if (!found)
            {
                hangs = suspensionDistance;
                spin = Mathf.Clamp(now * (1f - wheelDampingRate * dt), -400f, 400f);
                rolled += spin * dt;
                return;
            }
            isGrounded = true;
            hangs = Mathf.Clamp(best.distance - above - radius, 0f, suspensionDistance);
            var pressed = suspensionDistance - (best.distance - above - radius);          // more than all of it: on the stop
            var spring = suspensionSpring;
            var closing = -Vector3.Dot(body.GetPointVelocity(best.point), best.normal);
            var stop = Mathf.Max(0f, pressed - suspensionDistance);
            var press = sprungMass * 9.81f + spring.spring * (Mathf.Min(pressed, suspensionDistance) - spring.targetPosition * suspensionDistance) + spring.spring * 8f * stop + spring.damper * closing;
            press = Mathf.Clamp(press, 0f, sprungMass * 9.81f * 6f);
            var at = best.point + up * forceAppPointDistance;
            body.AddForceAtPosition(best.normal * press, best.point);

            var ahead = Vector3.ProjectOnPlane(Quaternion.AngleAxis(steerAngle, up) * t.forward, best.normal).normalized;
            var right = Vector3.Cross(best.normal, ahead);
            var v = body.GetPointVelocity(best.point);
            float along = Vector3.Dot(v, ahead), across = Vector3.Dot(v, right);
            var load = Mathf.Min(press, sprungMass * 9.81f * 2.6f);
            var carried = press / 9.81f;

            // forward and back: what makes the wheel turn as fast as the road goes by, as far as the tire holds
            var slip = (now * radius - along) / Mathf.Max(Mathf.Abs(along), 1f);
            var grip = forwardFriction.At(Mathf.Max(Mathf.Abs(slip), forwardFriction.extremumSlip)) * load;
            var push = inertia * (now - along / radius) / (dt * radius);
            var slow = new Vector2(along, across).magnitude < 1.2f;
            if (now == 0f && can > 0f)                  // locked: the car hangs on it
                push = -carried * (along * 0.5f / dt + (slow ? Vector3.Dot(Physics.gravity, ahead) : 0f));
            push = Mathf.Clamp(push, -grip, grip);
            spin = Mathf.Clamp(Mathf.MoveTowards(now - push * radius * dt / inertia, 0f, can), -400f, 400f);
            rolled += spin * dt;

            // sideways
            var angle = Mathf.Atan2(Mathf.Abs(across), Mathf.Max(Mathf.Abs(along), 2.5f));
            var side = Mathf.Min(sidewaysFriction.At(angle) * load, carried * Mathf.Abs(across) * 0.7f / dt) * -Mathf.Sign(across);
            if (slow)
                side = Mathf.Clamp(-carried * (across * 0.5f / dt + Vector3.Dot(Physics.gravity, right)), -sidewaysFriction.stiffness * load, sidewaysFriction.stiffness * load);
            body.AddForceAtPosition(ahead * push + right * side, at);
            hit = new WheelHit { point = best.point, normal = best.normal, forwardDir = ahead, sidewaysDir = right, force = press, forwardSlip = slip, sidewaysSlip = angle * Mathf.Sign(across), collider = best.collider };
        }
    }
}
