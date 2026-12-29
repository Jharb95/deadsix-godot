// Solid shapes, rays, the walking capsule, and finding the way. Simple versions: no rag dolls (those are in Dolls.cs), one floor to walk on.
using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityEngine
{
    public enum QueryTriggerInteraction { UseGlobal, Ignore, Collide }
    public enum CollisionFlags { None = 0, Sides = 1, Above = 2, Below = 4 }
    public enum CollisionDetectionMode { Discrete, Continuous, ContinuousDynamic, ContinuousSpeculative }
    public enum RigidbodyInterpolation { None, Interpolate, Extrapolate }
    [Flags] public enum RigidbodyConstraints { None = 0, FreezeRotation = 112, FreezeAll = 126 }

    public struct RaycastHit
    {
        public Vector3 point { get; set; }
        public Vector3 normal { get; set; }
        public float distance { get; set; }
        public Collider collider { get; internal set; }
        public Transform transform => collider.transform;
        public Rigidbody rigidbody => collider.GetComponentInParent<Rigidbody>();
    }

    /// <summary>Everything is a convex shape: a list of planes in its own space.</summary>
    public abstract class Collider : Component
    {
        public bool enabled { get; set; } = true;
        public bool isTrigger { get; set; }
        public PhysicsMaterial sharedMaterial { get; set; }
        public PhysicsMaterial material { get; set; }
        public Bounds bounds { get { Refresh(); return new Bounds(middle, Vector3.one * (radius * 2f)); } }

        internal Vector3 middle;
        internal float radius;
        int seen = -1;
        internal override void Added() => Physics.All.Add(this);
        internal override void Kill() { Physics.Forget(this); base.Kill(); }
        internal int asked;

        /// <summary>In its own space: the middle, and how far it reaches at most.</summary>
        internal abstract (Vector3, float) Reach();
        /// <summary>In its own space (not scaled): where a line enters it, 0..1, or -1.</summary>
        internal abstract float Enter(Vector3 a, Vector3 b, out Vector3 normal);
        /// <summary>How far this point is outside it (less than 0: inside), and which way is out.</summary>
        internal abstract float Outside(Vector3 p, out Vector3 way);

        internal void Refresh()
        {
            var t = gameObject.transform;
            if (t.Version == seen)
                return;
            seen = t.Version;
            var (c, r) = Reach();
            middle = t.TransformPoint(c);
            var s = t.lossyScale;
            radius = r * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
        }

        protected void Changed() => seen = -1;

        internal bool Ray(Vector3 a, Vector3 dir, float far, out RaycastHit hit)
        {
            hit = default;
            Refresh();
            var to = middle - a;
            var along = Vector3.Dot(to, dir);
            if (along < -radius || along > far + radius || (to - dir * along).sqrMagnitude > radius * radius)
                return false;
            var t = gameObject.transform;
            var k = Enter(t.InverseTransformPoint(a), t.InverseTransformPoint(a + dir * far), out var n);
            if (k < 0f)
                return false;
            hit = new RaycastHit { distance = k * far, point = a + dir * (k * far), normal = (t.rotation * n).normalized, collider = this };
            return true;
        }

        internal bool Touches(Vector3 p, float r, out Vector3 push)
        {
            push = default;
            Refresh();
            if ((p - middle).magnitude > radius + r)
                return false;
            var t = gameObject.transform;
            var d = Outside(t.InverseTransformPoint(p), out var way) * Mathf.Abs(t.lossyScale.x);
            if (d >= r)
                return false;
            push = t.rotation * way * (r - d);
            return true;
        }

        protected static float EnterPlanes(IEnumerable<(Vector3 n, float d)> planes, Vector3 a, Vector3 b, out Vector3 normal)
        {
            float from = -1f, to = 1f;
            normal = Vector3.up;
            foreach (var (n, d) in planes)
            {
                float x = Vector3.Dot(n, a) - d, y = Vector3.Dot(n, b) - d;
                if (x > 0f && y > 0f)
                    return -1f;
                if (x > 0f)
                {
                    var k = x / (x - y);
                    if (k > from)
                        (from, normal) = (k, n);
                }
                else if (y > 0f)
                    to = MathF.Min(to, x / (x - y));
            }
            return from >= 0f && from <= to ? from : -1f;       // a ray that starts inside doesn't hit, as in Unity
        }

        protected static float OutsidePlanes(IEnumerable<(Vector3 n, float d)> planes, Vector3 p, out Vector3 way)
        {
            var most = float.MinValue;
            way = Vector3.up;
            foreach (var (n, d) in planes)
                if (Vector3.Dot(n, p) - d > most)
                    (most, way) = (Vector3.Dot(n, p) - d, n);
            return most;
        }
    }

    public class BoxCollider : Collider, ICopied
    {
        void ICopied.CopyTo(ICopied to) { var b = (BoxCollider)to; b.center = c; b.size = s; }
        Vector3 c, s = Vector3.one;
        (Vector3, float)[] planes;
        public Vector3 center { get => c; set { c = value; planes = null; Changed(); } }
        public Vector3 size { get => s; set { s = value; planes = null; Changed(); } }
        internal override (Vector3, float) Reach() => (c, s.magnitude * 0.5f);
        (Vector3, float)[] Planes => planes ??= new[]
        {
            (Vector3.right, c.x + s.x / 2), (Vector3.left, s.x / 2 - c.x), (Vector3.up, c.y + s.y / 2), (Vector3.down, s.y / 2 - c.y),
            (Vector3.forward, c.z + s.z / 2), (Vector3.back, s.z / 2 - c.z),
        };
        internal override float Enter(Vector3 a, Vector3 b, out Vector3 n) => EnterPlanes(Planes, a, b, out n);
        internal override float Outside(Vector3 p, out Vector3 way) => OutsidePlanes(Planes, p, out way);
    }

    public class SphereCollider : Collider
    {
        Vector3 c;
        float r = 0.5f;
        public Vector3 center { get => c; set { c = value; Changed(); } }
        public new float radius { get => r; set { r = value; Changed(); } }
        internal override (Vector3, float) Reach() => (c, r);
        internal override float Enter(Vector3 a, Vector3 b, out Vector3 n)
        {
            var d = b - a;
            var f = a - c;
            float A = Vector3.Dot(d, d), B = 2f * Vector3.Dot(f, d), C = Vector3.Dot(f, f) - r * r, q = B * B - 4f * A * C;
            n = Vector3.up;
            if (q < 0f || C < 0f)
                return -1f;
            var k = (-B - MathF.Sqrt(q)) / (2f * A);
            n = (a + d * k - c).normalized;
            return k >= 0f && k <= 1f ? k : -1f;
        }
        internal override float Outside(Vector3 p, out Vector3 way) { way = (p - c).normalized; return (p - c).magnitude - r; }
    }

    public class CapsuleCollider : Collider
    {
        Vector3 c;
        float r = 0.5f, h = 2f;
        public Vector3 center { get => c; set { c = value; Changed(); } }
        public new float radius { get => r; set { r = value; Changed(); } }
        public float height { get => h; set { h = value; Changed(); } }
        public int direction { get; set; } = 1;
        internal override (Vector3, float) Reach() => (c, h * 0.5f);
        internal override float Enter(Vector3 a, Vector3 b, out Vector3 n)
        {
            n = Vector3.up;
            for (var i = 0; i <= 200; i++)
                if (Outside(Vector3.Lerp(a, b, i / 200f), out n) < 0f)
                    return i == 0 ? -1f : i / 200f;
            return -1f;
        }
        internal override float Outside(Vector3 p, out Vector3 way)
        {
            var on = c + Vector3.up * Mathf.Clamp(p.y - c.y, r - h * 0.5f, h * 0.5f - r);
            way = (p - on).normalized;
            return (p - on).magnitude - r;
        }
    }

    public class MeshCollider : Collider
    {
        Mesh m;
        public bool convex { get; set; }
        public Mesh sharedMesh { get => m; set { m = value; Changed(); } }
        internal override (Vector3, float) Reach() => (m.bounds.center, m.bounds.extents.magnitude);
        internal override float Enter(Vector3 a, Vector3 b, out Vector3 n) => convex ? EnterPlanes(m.Hull, a, b, out n) : EnterFaces(a, b, out n);
        internal override float Outside(Vector3 p, out Vector3 way) => convex ? OutsidePlanes(m.Hull, p, out way) : OutsideFaces(p, out way);

        // loose triangles, in squares of 4 metres so we only look at a few
        const float Square = 4f;
        Dictionary<(int, int), List<int>> faces;

        IEnumerable<int> Near(Vector3 low, Vector3 high)
        {
            static int In(float v) => Mathf.FloorToInt(v / Square);
            if (m.triangles == null)
                yield break;                            // from a model: those are only measured, not read
            if (faces == null)
            {
                var all = new Dictionary<(int, int), List<int>>();
                for (var i = 0; i < m.triangles.Length; i += 3)
                {
                    Vector3 a = m.points[m.triangles[i]], b = m.points[m.triangles[i + 1]], c = m.points[m.triangles[i + 2]];
                    Vector3 l = Vector3.Min(a, Vector3.Min(b, c)), h = Vector3.Max(a, Vector3.Max(b, c));
                    for (var x = In(l.x); x <= In(h.x); x++)
                        for (var z = In(l.z); z <= In(h.z); z++)
                            (all.TryGetValue((x, z), out var list) ? list : all[(x, z)] = new List<int>()).Add(i);
                }
                faces = all;
            }
            for (var x = In(low.x); x <= In(high.x); x++)
                for (var z = In(low.z); z <= In(high.z); z++)
                    if (faces.TryGetValue((x, z), out var list))
                        foreach (var i in list)
                            yield return i;
        }

        float EnterFaces(Vector3 from, Vector3 to, out Vector3 n)
        {
            var first = 2f;
            n = Vector3.up;
            var way = to - from;
            // in steps, so a long ray doesn't look at everything around it
            var steps = Mathf.Max(1, Mathf.CeilToInt(new Vector2(way.x, way.z).magnitude / Square));
            for (var s = 0; s < steps && first > 1f; s++)
            {
                Vector3 p = from + way * (s / (float)steps), q = from + way * ((s + 1f) / steps);
                foreach (var i in Near(Vector3.Min(p, q), Vector3.Max(p, q)))
                {
                    Vector3 a = m.points[m.triangles[i]], ab = m.points[m.triangles[i + 1]] - a, ac = m.points[m.triangles[i + 2]] - a;
                    var side = Vector3.Cross(ab, ac);
                    var by = Vector3.Dot(side, way);
                    if (by > -1e-9f)
                        continue;                           // from behind, as in Unity
                    var k = Vector3.Dot(side, a - from) / by;
                    if (k < 0f || k > 1f || k >= first)
                        continue;
                    var at = from + way * k - a;
                    float u = Vector3.Dot(Vector3.Cross(at, ac), side) / side.sqrMagnitude, v = Vector3.Dot(Vector3.Cross(ab, at), side) / side.sqrMagnitude;
                    if (u >= -1e-4f && v >= -1e-4f && u + v <= 1.0001f)
                        (first, n) = (k, side.normalized);
                }
            }
            return first <= 1f ? first : -1f;
        }

        float OutsideFaces(Vector3 p, out Vector3 way)
        {
            const float most = 1f;
            var best = 99f;
            way = Vector3.up;
            foreach (var i in Near(p - Vector3.one * most, p + Vector3.one * most))
            {
                var on = Closest(p, m.points[m.triangles[i]], m.points[m.triangles[i + 1]], m.points[m.triangles[i + 2]]);
                var d = (p - on).magnitude;
                if (d < best && d > 1e-6f)
                    (best, way) = (d, (p - on) / d);
            }
            return best;
        }

        static Vector3 Closest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, side = Vector3.Cross(ab, ac);
            var big = side.sqrMagnitude;
            if (big > 1e-12f)
            {
                float u = Vector3.Dot(Vector3.Cross(p - a, ac), side) / big, v = Vector3.Dot(Vector3.Cross(ab, p - a), side) / big;
                if (u >= 0f && v >= 0f && u + v <= 1f)
                    return a + ab * u + ac * v;
            }
            Vector3 On(Vector3 s, Vector3 e) => Vector3.Lerp(s, e, Vector3.Dot(p - s, e - s) / Mathf.Max((e - s).sqrMagnitude, 1e-9f));
            return new[] { On(a, b), On(b, c), On(c, a) }.OrderBy(q => (q - p).sqrMagnitude).First();
        }
    }

    public struct LayerMask { public int value; public static implicit operator int(LayerMask m) => m.value; public static implicit operator LayerMask(int v) => new LayerMask { value = v }; }
    public enum PhysicsMaterialCombine { Average, Multiply, Minimum, Maximum }
    public class PhysicsMaterial : Object
    {
        public PhysicsMaterial(string name = "") { this.name = name; }
        public PhysicsMaterialCombine frictionCombine { get; set; }
        public float dynamicFriction { get; set; }
        public float staticFriction { get; set; }
        public float bounciness { get; set; }
    }

    public struct ContactPoint { public Vector3 point { get; internal set; } public Vector3 normal { get; internal set; } public Collider otherCollider { get; internal set; } }

    public class Collision
    {
        internal readonly List<ContactPoint> all = new List<ContactPoint>();
        public int contactCount => all.Count;
        public ContactPoint GetContact(int i) => all[i];
        public Vector3 relativeVelocity { get; internal set; }
        public Collider collider => all[0].otherCollider;
        public Rigidbody rigidbody => collider.GetComponentInParent<Rigidbody>();
        public Transform transform => collider.transform;
        public GameObject gameObject => collider.gameObject;
    }

    /// <summary>
    /// Falls until it's on the ground. Joints do nothing, unless a test has real physics for them (Dolls.cs). One that was told how hard it is to turn (inertiaTensor), like a car, is a real
    /// body: forces turn it, and the corners of its boxes bump into things, slide, and tell the scripts.
    /// </summary>
    public class Rigidbody : Component
    {
        bool still;
        public bool isKinematic { get => still; set { still = value; if (value) linear = turns = push = twist = Vector3.zero; } }
        public bool useGravity { get; set; } = true;
        public float sleepThreshold { get; set; } = 0.005f;
        public bool detectCollisions { get; set; } = true;
        public float mass { get; set; } = 1f;
        public float linearDamping { get; set; }
        public float angularDamping { get; set; }
        public float maxAngularVelocity { get; set; }
        public float maxDepenetrationVelocity { get; set; } = 7f;
        public void ResetCenterOfMass() { }
        public int solverIterations { get; set; }
        public int solverVelocityIterations { get; set; }
        Vector3 linear, turns, push, twist, hard;       // push and twist: the forces since the last step
        public Vector3 linearVelocity { get => linear; set { Moves(); linear = value; told = true; } }
        public Vector3 angularVelocity { get => turns; set { Moves(); turns = value; told = true; } }
        void Moves() { if (still && Real) Debug.LogError("Setting the speed of a kinematic body, Unity doesn't allow that"); }
        public Vector3 position { get => transform.position; set => transform.position = value; }
        public Quaternion rotation { get => transform.rotation; set => transform.rotation = value; }
        public Vector3 centerOfMass { get; set; }
        public Vector3 worldCenterOfMass => centerOfMass == Vector3.zero && !Real && GetComponentInChildren<MeshCollider>() is MeshCollider c ? c.bounds.center : transform.position + transform.rotation * centerOfMass;
        public Vector3 inertiaTensor { get => hard; set => hard = value; }
        public Quaternion inertiaTensorRotation { get; set; } = Quaternion.identity;
        public CollisionDetectionMode collisionDetectionMode { get; set; }
        public RigidbodyInterpolation interpolation { get; set; }
        public RigidbodyConstraints constraints { get; set; }
        public LayerMask excludeLayers { get; set; }
        /// <summary>For Dolls.cs, which moves it if it has it: what the scripts did to it since the last step.</summary>
        internal int held;
        internal bool told, asleep;
        internal readonly List<(Vector3 f, Vector3? at, bool turn, ForceMode how)> pushes = new List<(Vector3, Vector3?, bool, ForceMode)>();
        internal void Now(Vector3 v, Vector3 w, bool sleeps) { (linear, turns, asleep) = (v, w, sleeps); told = false; }
        internal bool Real => hard != Vector3.zero;

        static float Share(ForceMode how, float mass) => how == ForceMode.Force ? 0.02f / mass : how == ForceMode.Impulse ? 1f / mass : how == ForceMode.Acceleration ? 0.02f : 1f;

        public void AddForce(Vector3 f, ForceMode how = ForceMode.Force)
        {
            if (held > 0)
                pushes.Add((f, null, false, how));
            else if (!Real)
                linear += f * Share(how, mass);
            else if (!still)
                push += f * Share(how, mass);
        }

        public void AddTorque(Vector3 f, ForceMode how = ForceMode.Force)
        {
            if (held > 0)
                pushes.Add((f, null, true, how));
            else if (Real && !still)
                twist += how == ForceMode.Force ? Turn(f) * 0.02f : how == ForceMode.Impulse ? Turn(f) : f * (how == ForceMode.Acceleration ? 0.02f : 1f);
        }

        public void AddForceAtPosition(Vector3 f, Vector3 at, ForceMode how = ForceMode.Force)
        {
            if (held > 0)
            {
                pushes.Add((f, at, false, how));
                return;
            }
            AddForce(f, how);
            AddTorque(Vector3.Cross(at - worldCenterOfMass, f), how);
        }

        public Vector3 GetPointVelocity(Vector3 at) => linear + Vector3.Cross(turns, at - worldCenterOfMass);
        public void MovePosition(Vector3 p) => transform.position = p;
        public bool IsSleeping() => held > 0 ? asleep : linear.magnitude < 0.05f;
        public void Sleep() => linear = Vector3.zero;

        internal void Step(float dt)
        {
            if (still || Real || held > 0 || dt <= 0f)
                return;
            var v = linear + (useGravity ? Physics.gravity * dt : Vector3.zero);
            var p = transform.position;
            if (v.y < 0f && Physics.Raycast(p + Vector3.up * 0.1f, Vector3.down, out var hit, 0.15f - v.y * dt, 1))
            {
                p.y = hit.point.y + 0.05f;
                v = Vector3.zero;
            }
            transform.position = p + v * dt;
            linear = v;
        }

        /// <summary>How fast this makes it turn.</summary>
        Vector3 Turn(Vector3 by)
        {
            var q = rotation * inertiaTensorRotation;
            var own = Quaternion.Inverse(q) * by;
            return q * new Vector3(own.x / hard.x, own.y / hard.y, own.z / hard.z);
        }

        readonly HashSet<Collider> touching = new HashSet<Collider>();

        internal void RealStep(float dt)
        {
            if (still || !Real)
                return;
            linear = (linear + push + (useGravity ? Physics.gravity * dt : Vector3.zero)) * (1f - linearDamping * dt);
            turns = Vector3.ClampMagnitude((turns + twist) * (1f - angularDamping * dt), maxAngularVelocity);
            push = twist = Vector3.zero;

            const float skin = 0.01f;
            var middle = worldCenterOfMass;
            var found = new List<(Vector3 at, Vector3 n, float deep, Collider other, float hold)>();
            foreach (var box in GetComponents<BoxCollider>())
                for (var i = 0; i < 27; i++)
                {
                    var spot = new Vector3(i % 3 - 1, i / 3 % 3 - 1, i / 9 - 1);
                    if (i == 13)
                        continue;
                    var at = transform.TransformPoint(box.center + Vector3.Scale(box.size * 0.5f, spot));
                    foreach (var (other, out_) in Physics.Touching(at, skin, this))
                    {
                        if (other.gameObject.layer == 9)                // Layers.Loose: cones, too light to matter here
                            continue;
                        var hold = box.sharedMaterial?.frictionCombine == PhysicsMaterialCombine.Minimum ? box.sharedMaterial.dynamicFriction : ((box.sharedMaterial?.dynamicFriction ?? 0.6f) + (other.sharedMaterial?.dynamicFriction ?? 0.6f)) / 2f;
                        found.Add((at, out_.normalized, out_.magnitude - skin, other, hold));
                    }
                }
            var before = found.Select(c => GetPointVelocity(c.at)).ToArray();
            var given = new float[found.Count];
            for (var round = 0; round < 10; round++)
                for (var i = 0; i < found.Count; i++)
                {
                    var (at, n, _, _, hold) = found[i];
                    var arm = at - middle;
                    float Eases(Vector3 way) => 1f / mass + Vector3.Dot(way, Vector3.Cross(Turn(Vector3.Cross(arm, way)), arm));
                    void Hit(Vector3 with) { linear += with / mass; turns += Turn(Vector3.Cross(arm, with)); }
                    var more = Mathf.Max(given[i] - Vector3.Dot(GetPointVelocity(at), n) / Eases(n), 0f) - given[i];
                    given[i] += more;
                    Hit(n * more);
                    var slip = Vector3.ProjectOnPlane(GetPointVelocity(at), n);
                    if (slip.magnitude > 1e-4f && given[i] > 0f)
                        Hit(-slip.normalized * Mathf.Min(slip.magnitude / Eases(slip.normalized), hold * given[i] / 10f));
                }
            middle += linear * dt;
            if (found.Count > 0)
            {
                var worst = found.OrderByDescending(c => c.deep).First();
                middle += worst.n * Mathf.Clamp(worst.deep * 0.3f, 0f, 0.1f);
            }
            if (turns.magnitude > 1e-6f)
                rotation = (Quaternion.AngleAxis(turns.magnitude * dt * Mathf.Rad2Deg, turns.normalized) * rotation).normalized;
            position = middle - rotation * centerOfMass;

            var now = found.Select(c => c.other).Distinct().ToArray();
            foreach (var other in now)
            {
                var c = new Collision();
                for (var i = 0; i < found.Count; i++)
                    if (found[i].other == other)
                    {
                        if (c.all.Count == 0)
                            c.relativeVelocity = -before[i];
                        c.all.Add(new ContactPoint { point = found[i].at, normal = found[i].n, otherCollider = other });
                    }
                foreach (var m in GetComponents<MonoBehaviour>())
                    Mini.Tell(m, touching.Contains(other) ? "OnCollisionStay" : "OnCollisionEnter", c);
            }
            touching.Clear();
            touching.UnionWith(now);
        }
    }

    public enum ForceMode { Force, Impulse, VelocityChange, Acceleration }

    public abstract class Joint : Component
    {
        Rigidbody to;
        public Rigidbody connectedBody { get => to; set { to = value; there = to.transform.InverseTransformPoint(transform.position); turned = Quaternion.Inverse(to.rotation) * transform.rotation; } }
        internal Vector3 there;                 // how it was when it was made: limits count from there
        internal Quaternion turned;
        public Vector3 anchor { get; set; }
        public Vector3 axis { get; set; }
        public Vector3 connectedAnchor { get; set; }
        public bool autoConfigureConnectedAnchor { get; set; } = true;
        public bool enableCollision { get; set; }
        public bool enablePreprocessing { get; set; } = true;
        public float massScale { get; set; } = 1f;
    }

    public struct SoftJointLimit { public float limit { get; set; } public float bounciness { get; set; } public float contactDistance { get; set; } }
    public struct SoftJointLimitSpring { public float spring { get; set; } public float damper { get; set; } }

    public class CharacterJoint : Joint
    {
        public Vector3 swingAxis { get; set; }
        public SoftJointLimit lowTwistLimit { get; set; }
        public SoftJointLimit highTwistLimit { get; set; }
        public SoftJointLimit swing1Limit { get; set; }
        public SoftJointLimit swing2Limit { get; set; }
        public SoftJointLimitSpring twistLimitSpring { get; set; }
        public SoftJointLimitSpring swingLimitSpring { get; set; }
        public bool enableProjection { get; set; }
        public float projectionDistance { get; set; }
        public float projectionAngle { get; set; }
    }

    public struct JointLimits { public float min { get; set; } public float max { get; set; } }
    public class HingeJoint : Joint { public JointLimits limits { get; set; } public bool useLimits { get; set; } }

    public static class Physics
    {
        internal static readonly List<Collider> All = new List<Collider>();
        public static Vector3 gravity { get; set; } = new Vector3(0, -9.81f, 0);
        public static int defaultSolverIterations { get; set; }
        public static void SyncTransforms() { }
        public static void IgnoreLayerCollision(int a, int b, bool ignore = true) { }
        public static void IgnoreCollision(Collider a, Collider b, bool ignore = true) { }

        // The walls and floors stay where they are, so once the way through them is worked out they go in squares: with
        // thousands of them you'd look at every one for every bullet.
        const float Square = 8f;
        static readonly Dictionary<(int, int), List<Collider>> still = new Dictionary<(int, int), List<Collider>>();
        static int query;

        static int In(float v) => Mathf.FloorToInt(v / Square);

        internal static void Settle(List<Collider> solid)
        {
            foreach (var c in solid)
            {
                c.Refresh();
                Vector3 low = c.middle - Vector3.one * c.radius, high = c.middle + Vector3.one * c.radius;
                if (c is BoxCollider box)
                {
                    (low, high) = (Vector3.positiveInfinity, Vector3.negativeInfinity);
                    for (var i = 0; i < 8; i++)
                    {
                        var p = c.transform.TransformPoint(box.center + Vector3.Scale(box.size * 0.5f, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                        (low, high) = (Vector3.Min(low, p), Vector3.Max(high, p));
                    }
                }
                for (var x = In(low.x); x <= In(high.x); x++)
                    for (var z = In(low.z); z <= In(high.z); z++)
                        (still.TryGetValue((x, z), out var list) ? list : still[(x, z)] = new List<Collider>()).Add(c);
                c.asked = -1;
            }
            All.RemoveAll(c => c.asked == -1);
        }

        internal static void Forget(Collider c)
        {
            if (!All.Remove(c) && c.asked != 0)
                foreach (var list in still.Values)
                    list.Remove(c);
        }

        static List<Collider> Take(List<Collider> into, int x, int z)
        {
            if (still.TryGetValue((x, z), out var list))
                foreach (var c in list)
                    if (c.asked != query)
                    {
                        c.asked = query;
                        into.Add(c);
                    }
            return into;
        }

        /// <summary>Everything that could be this close to a point.</summary>
        static List<Collider> Around(Vector3 p, float r)
        {
            query++;
            var near = new List<Collider>(All);
            for (var x = In(p.x - r); x <= In(p.x + r); x++)
                for (var z = In(p.z - r); z <= In(p.z + r); z++)
                    Take(near, x, z);
            return near;
        }

        /// <summary>Everything a line could hit.</summary>
        static List<Collider> Along(Vector3 a, Vector3 way)
        {
            query++;
            var near = new List<Collider>(All);
            if (still.Count == 0)
                return near;
            var steps = Mathf.CeilToInt(new Vector2(way.x, way.z).magnitude / Square) + 1;
            for (var i = 0; i < steps; i++)
            {
                Vector3 p = a + way * (i / (float)steps), q = a + way * ((i + 1f) / steps);
                for (var x = In(Mathf.Min(p.x, q.x)); x <= In(Mathf.Max(p.x, q.x)); x++)
                    for (var z = In(Mathf.Min(p.z, q.z)); z <= In(Mathf.Max(p.z, q.z)); z++)
                        Take(near, x, z);
            }
            return near;
        }

        static bool Counts(Collider c, int mask) => c.enabled && !c.isTrigger && (mask & 1 << c.gameObject.layer) != 0 && !c.gone && c.gameObject.activeInHierarchy;

        public static int RaycastNonAlloc(Vector3 from, Vector3 dir, RaycastHit[] into, float far, int mask, QueryTriggerInteraction t = 0)
        {
            var n = 0;
            dir = dir.normalized;
            foreach (var c in Along(from, dir * far))
                if (n < into.Length && (mask & 1 << c.gameObject.layer) != 0 && c.Ray(from, dir, far, out var h) && Counts(c, mask))
                    into[n++] = h;
            return n;
        }

        static readonly RaycastHit[] some = new RaycastHit[256];

        public static bool Raycast(Vector3 from, Vector3 dir, out RaycastHit hit, float far = 1000f, int mask = ~0, QueryTriggerInteraction t = 0)
        {
            hit = default;
            far = MathF.Min(far, 2000f);
            var n = RaycastNonAlloc(from, dir, some, far, mask);
            for (var i = 0; i < n; i++)
                if (hit.collider is null || some[i].distance < hit.distance)
                    hit = some[i];
            return n > 0;
        }

        public static RaycastHit[] RaycastAll(Vector3 from, Vector3 dir, float far) => some.Take(RaycastNonAlloc(from, dir, some, far, ~0)).ToArray();
        public static bool Raycast(Vector3 from, Vector3 dir, float far = 1000f, int mask = ~0) => Raycast(from, dir, out _, far, mask);
        public static bool Linecast(Vector3 a, Vector3 b, out RaycastHit hit, int mask = ~0) => Raycast(a, b - a, out hit, (b - a).magnitude, mask);
        public static bool Linecast(Vector3 a, Vector3 b, int mask = ~0) => Linecast(a, b, out _, mask);
        public static bool CheckSphere(Vector3 p, float r, int mask = ~0) => Around(p, r).Any(c => Counts(c, mask) && c.Touches(p, r, out _));
        public static bool CheckCapsule(Vector3 a, Vector3 b, float r, int mask = ~0) => CheckSphere(a, r, mask) || CheckSphere(b, r, mask) || CheckSphere((a + b) / 2, r, mask);
        /// <summary>A box as rows of balls as thick as its thinnest side: close enough to ask whether there's room next to a car.</summary>
        public static bool CheckBox(Vector3 middle, Vector3 half, Quaternion turn, int mask = ~0, QueryTriggerInteraction t = 0)
        {
            var r = Mathf.Min(half.x, Mathf.Min(half.y, half.z));
            int nx = Mathf.CeilToInt(half.x / r), ny = Mathf.CeilToInt(half.y / r), nz = Mathf.CeilToInt(half.z / r);
            for (var x = 0; x < nx; x++)
                for (var y = 0; y < ny; y++)
                    for (var z = 0; z < nz; z++)
                    {
                        var at = new Vector3(nx == 1 ? 0f : Mathf.Lerp(-half.x + r, half.x - r, x / (nx - 1f)), ny == 1 ? 0f : Mathf.Lerp(-half.y + r, half.y - r, y / (ny - 1f)),
                            nz == 1 ? 0f : Mathf.Lerp(-half.z + r, half.z - r, z / (nz - 1f)));
                        if (CheckSphere(middle + turn * at, r, mask))
                            return true;
                    }
            return false;
        }
        public static Collider[] OverlapSphere(Vector3 p, float r, int mask = ~0) => Around(p, r).Where(c => Counts(c, mask) && c.Touches(p, r, out _)).ToArray();

        public static int SphereCastNonAlloc(Vector3 from, float r, Vector3 dir, RaycastHit[] into, float far, int mask, QueryTriggerInteraction t = 0)
        {
            var n = 0;
            dir = dir.normalized;
            foreach (var c in Around(from + dir * (far * 0.5f), far * 0.5f + r))
                for (var d = 0f; d <= far && n < into.Length && Counts(c, mask); d += 0.05f)
                    if (c.Touches(from + dir * d, r, out var push))
                    {
                        into[n++] = new RaycastHit { collider = c, distance = d, point = from + dir * d, normal = push.normalized };
                        break;
                    }
            return n;
        }

        public static bool SphereCast(Vector3 from, float r, Vector3 dir, out RaycastHit hit, float far = 100f, int mask = ~0)
        {
            hit = default;
            dir = dir.normalized;
            var some = Around(from + dir * (far * 0.5f), far * 0.5f + r).ToArray();
            for (var d = 0f; d <= far; d += 0.05f)
                foreach (var c in some)
                    if (Counts(c, mask) && c.Touches(from + dir * d, r, out var push) && d > 0f)
                    {
                        hit = new RaycastHit { collider = c, distance = d, point = from + dir * d, normal = push.normalized };
                        return true;
                    }
            return false;
        }

        internal static void Step(float dt)
        {
            foreach (var r in Mini.Bodies.ToArray())
                if (!r.gone && r.gameObject.activeInHierarchy)
                    r.Step(dt);
        }

        /// <summary>One step of the clock that FixedUpdate runs on.</summary>
        internal static void RealStep(float dt)
        {
            DollStep?.Invoke(dt);
            WheelCollider.StepAll(dt);
            foreach (var r in Mini.Bodies.ToArray())
                if (!r.gone && r.gameObject.activeInHierarchy)
                    r.RealStep(dt);
        }

        /// <summary>Moves the bodies with joints, if a test has real physics for them.</summary>
        internal static Action<float> DollStep;

        internal static IEnumerable<(Collider, Vector3)> Touching(Vector3 p, float r, Rigidbody not)
        {
            foreach (var c in Around(p, r))
                if (c is not CharacterController && Counts(c, 1) && c.gameObject != not.gameObject && c.Touches(p, r, out var push))
                    yield return (c, push);
        }

        internal static Vector3 PushOut(Vector3 p, float r, int mask)
        {
            foreach (var c in Around(p, r + 0.5f))
                if (Counts(c, mask) && c.Touches(p, r, out var push))
                    p += push;
            return p;
        }
    }

    public class CharacterController : Collider
    {
        public float height { get; set; } = 2f;
        public new float radius { get; set; } = 0.5f;
        public Vector3 center { get; set; }
        public float skinWidth { get; set; }
        public float stepOffset { get; set; }
        public float minMoveDistance { get; set; }
        public float slopeLimit { get; set; }
        public bool isGrounded { get; private set; }
        public Vector3 velocity { get; private set; }
        internal override (Vector3, float) Reach() => (center, height * 0.5f);
        internal override float Enter(Vector3 a, Vector3 b, out Vector3 n) { n = Vector3.up; return -1f; }
        internal override float Outside(Vector3 p, out Vector3 way) { way = Vector3.up; return 99f; }

        public CollisionFlags Move(Vector3 by)
        {
            if (!enabled)
                return CollisionFlags.None;
            var p = transform.position;
            var flags = CollisionFlags.None;
            var steps = Mathf.Max(1, Mathf.CeilToInt(by.magnitude / 0.1f));
            for (var i = 0; i < steps; i++)
            {
                p += new Vector3(by.x, 0, by.z) / steps;
                foreach (var y in new[] { stepOffset + radius + 0.02f, Mathf.Max(height - radius, stepOffset + radius + 0.02f) })
                {
                    var at = p + Vector3.up * y;
                    var free = Physics.PushOut(at, radius, 1 | 1 << 12);       // the world, and Layers.Glass
                    if (free != at)
                        flags |= CollisionFlags.Sides;
                    p += new Vector3(free.x - at.x, 0, free.z - at.z);
                }
            }
            if (by.y > 0f && Physics.Raycast(p + Vector3.up * (height * 0.5f), Vector3.up, height * 0.5f + by.y, 1))
                flags |= CollisionFlags.Above;
            else
                p.y += by.y;
            isGrounded = false;
            if (by.y <= 0f && Physics.Raycast(p + Vector3.up * (stepOffset + 0.1f - by.y), Vector3.down, out var ground, stepOffset + 0.1f - by.y + (velocity.y > -3f ? 0.05f : 0f), 1))
            {
                p.y = ground.point.y;
                isGrounded = true;
                flags |= CollisionFlags.Below;
            }
            velocity = by / Mathf.Max(Time.deltaTime, 1e-4f);
            transform.position = p;
            return flags;
        }
    }
}

namespace UnityEngine.AI
{
    public enum NavMeshPathStatus { PathComplete, PathPartial, PathInvalid }
    public enum NavMeshCollectGeometry { RenderMeshes, PhysicsColliders }
    public enum ObstacleAvoidanceType { NoObstacleAvoidance, LowQualityObstacleAvoidance }
    public enum NavMeshObstacleShape { Capsule, Box }

    public class NavMeshPath
    {
        public Vector3[] corners { get; internal set; } = new Vector3[0];
        public NavMeshPathStatus status { get; internal set; } = NavMeshPathStatus.PathInvalid;
        public int GetCornersNonAlloc(Vector3[] into) { var n = Math.Min(into.Length, corners.Length); Array.Copy(corners, into, n); return n; }
        public void ClearCorners() => corners = new Vector3[0];
    }

    public struct NavMeshHit { public Vector3 position { get; set; } public Vector3 normal { get; set; } public float distance { get; set; } public bool hit { get; set; } public int mask { get; set; } }
    public struct NavMeshBuildSource { }
    public struct NavMeshBuildMarkup { public Transform root; public bool ignoreFromBuild; public bool overrideArea; public int area; }
    public struct NavMeshBuildSettings { public float agentRadius, agentHeight, agentClimb, agentSlope; public int agentTypeID; }
    public class NavMeshData : Object { public NavMeshData() { } public NavMeshData(int agentTypeID) { } }
    public struct NavMeshDataInstance { public bool valid; public void Remove() { } }
    public struct NavMeshTriangulation { public Vector3[] vertices; public int[] indices, areas; }
    public class NavMeshObstacle : Behaviour { public bool carving { get; set; } public Vector3 size { get; set; } public Vector3 center { get; set; } public NavMeshObstacleShape shape { get; set; } public bool carveOnlyStationary { get; set; } }

    public static class NavMeshBuilder
    {
        public static void CollectSources(Bounds all, int mask, NavMeshCollectGeometry g, int area, List<NavMeshBuildMarkup> not, List<NavMeshBuildSource> into) { }
        public static AsyncOperation UpdateNavMeshDataAsync(NavMeshData data, NavMeshBuildSettings s, List<NavMeshBuildSource> from, Bounds all)
        {
            NavMesh.Build(s.agentRadius);
            return new AsyncOperation();
        }

        public static NavMeshData BuildNavMeshData(NavMeshBuildSettings s, List<NavMeshBuildSource> from, Bounds all, Vector3 at, Quaternion turn)
        {
            NavMesh.Build(s.agentRadius);
            return new NavMeshData();
        }
    }

    /// <summary>Squares of half a metre you can stand on, on every floor.</summary>
    public static class NavMesh
    {
        public const int AllAreas = -1;
        const float Cell = 0.5f;
        static int wide, deep;
        static float x0, z0;
        static (int x, int z, float y)[] spots;     // where you can stand, square by square: more than one where there's an upstairs
        static int[] first;                         // the first spot of every square, and the end
        static int[] patch;                         // squares with the same number are connected

        public static NavMeshDataInstance AddNavMeshData(NavMeshData d) => new NavMeshDataInstance { valid = true };
        public static NavMeshBuildSettings GetSettingsByIndex(int i) => new NavMeshBuildSettings();

        internal static void Build(float r)
        {
            var solid = Physics.All.Where(c => (c.gameObject.layer == 0 || c.gameObject.layer == 12) && c.enabled && !(c is CharacterController) && c.gameObject.activeInHierarchy).ToList();
            var all = new Bounds();
            foreach (var c in solid)
                if (c.bounds.size.x < 150f)
                    all.Encapsulate(c.bounds);
            var top = Mathf.Min(all.max.y, 14f);
            (x0, z0) = (all.min.x, all.min.z);
            wide = Math.Min((int)(all.size.x / Cell) + 1, 1100);
            deep = Math.Min((int)(all.size.z / Cell) + 1, 1100);
            // only look at the shapes near each square
            var near = new List<Collider>[wide * deep / 64 + wide + deep + 64];
            int Block(int x, int z) => z / 8 * (wide / 8 + 1) + x / 8;
            foreach (var c in solid)
                for (var z = Math.Max(0, (int)((c.middle.z - c.radius - z0) / Cell) - 2); z < Math.Min(deep, (int)((c.middle.z + c.radius - z0) / Cell) + 10); z += 8)
                    for (var x = Math.Max(0, (int)((c.middle.x - c.radius - x0) / Cell) - 2); x < Math.Min(wide, (int)((c.middle.x + c.radius - x0) / Cell) + 10); x += 8)
                        (near[Block(x, z)] ??= new List<Collider>()).Add(c);
            // working that out takes a while for a whole city, so it's kept for the next time
            var kept = System.IO.Path.Combine(AppContext.BaseDirectory, $"floor{Stable(solid, r):x}.bin");
            if (System.IO.File.Exists(kept))
            {
                var bytes = System.IO.File.ReadAllBytes(kept);
                spots = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, (int, int, float)>(bytes).ToArray();
                Connect();
                Physics.Settle(solid);
                return;
            }
            var rows = new List<(int x, float y)>[deep];
            System.Threading.Tasks.Parallel.For(0, deep, z =>
            {
                var row = rows[z] = new List<(int, float)>();
                for (var x = 0; x < wide; x++)
                {
                    var close = near[Block(x, z)];
                    if (close == null)
                        continue;
                    // every floor here, from the top down
                    var p = new Vector3(x0 + x * Cell, top, z0 + z * Cell);
                    for (var storey = 0; storey < 12; storey++)
                    {
                        RaycastHit first = default;
                        foreach (var c in close)
                            if (c.Ray(p, Vector3.down, p.y + 5f, out var h) && (first.collider is null || h.point.y > first.point.y))
                                first = h;
                        if (first.collider is null)
                            break;
                        var y = first.point.y;
                        p.y = y - 0.02f;
                        if (first.normal.y < 0.7f)
                            continue;
                        var free = true;
                        foreach (var up in new[] { 0.4f + r, 1.8f - r })
                            foreach (var c in close)
                                free = free && !c.Touches(new Vector3(p.x, y + up, p.z), r, out _);
                        if (free)
                            row.Add((x, y));
                    }
                }
            });
            spots = rows.SelectMany((row, z) => row.Select(s => (s.x, z, s.y))).ToArray();
            System.IO.File.WriteAllBytes(kept + Environment.ProcessId, System.Runtime.InteropServices.MemoryMarshal.AsBytes(spots.AsSpan()).ToArray());
            System.IO.File.Move(kept + Environment.ProcessId, kept, true);
            Connect();
            Physics.Settle(solid);
        }

        /// <summary>A number for this world that's the same the next time.</summary>
        static ulong Stable(List<Collider> solid, float r)
        {
            var sum = 14695981039346656037UL;
            void Add(float v) => sum = (sum ^ (uint)BitConverter.SingleToInt32Bits(v)) * 1099511628211UL;
            Add(r);
            foreach (var c in solid)
            {
                var (at, turn, size) = (c.middle, c.transform.rotation, c is BoxCollider b ? b.size : Vector3.one * c.radius);
                foreach (var v in new[] { at.x, at.y, at.z, turn.x, turn.y, turn.z, turn.w, size.x, size.y, size.z })
                    Add(v);
            }
            return sum;
        }

        static void Connect()
        {
            first = new int[wide * deep + 1];
            foreach (var s in spots)
                first[s.z * wide + s.x + 1]++;
            for (var i = 1; i < first.Length; i++)
                first[i] += first[i - 1];
            beside = new int[spots.Length * 8];
            System.Threading.Tasks.Parallel.For(0, spots.Length, a =>
            {
                var (x, z, y) = spots[a];
                for (var i = 0; i < 8; i++)
                {
                    var (dx, dz) = ways[i];
                    var b = Step(x + dx, z + dz, y);
                    beside[a * 8 + i] = dx != 0 && dz != 0 && (Step(x + dx, z, y) < 0 || Step(x, z + dz, y) < 0) ? -1 : b;
                }
            });
            (cost, came, asked) = (new float[spots.Length], new int[spots.Length], new int[spots.Length]);
            patch = new int[spots.Length];
            var next = 0;
            var todo = new Stack<int>();
            for (var i = 0; i < spots.Length; i++)
            {
                if (patch[i] != 0)
                    continue;
                patch[i] = ++next;
                todo.Push(i);
                while (todo.Count > 0)
                {
                    var a = todo.Pop();
                    for (var k = 0; k < 8; k++)
                        if (beside[a * 8 + k] is var b && b >= 0 && patch[b] == 0)
                        {
                            patch[b] = next;
                            todo.Push(b);
                        }
                }
            }
            // tabletops and corners you can't get out of aren't places to stand, as in Unity
            var size = new int[next + 1];
            foreach (var n in patch)
                size[n]++;
            if (size.Skip(1).All(n => n >= Smallest))
                return;
            spots = spots.Where((_, i) => size[patch[i]] >= Smallest).ToArray();
            Connect();
        }

        const int Smallest = 60;

        static readonly (int, int)[] ways = { (-1, -1), (0, -1), (1, -1), (-1, 0), (1, 0), (-1, 1), (0, 1), (1, 1) };
        static int[] beside;                        // the eight spots around every spot, or -1
        static float[] cost;                        // for finding the way, with the number of the last time they were used
        static int[] came, asked;
        static int query;

        /// <summary>The spot in this square that you can step to from this height, or -1.</summary>
        static int Step(int x, int z, float y)
        {
            if (x < 0 || z < 0 || x >= wide || z >= deep)
                return -1;
            for (var i = first[z * wide + x]; i < first[z * wide + x + 1]; i++)
                if (MathF.Abs(spots[i].y - y) <= 0.4f)
                    return i;
            return -1;
        }

        static Vector3 At(int i) => new Vector3(x0 + spots[i].x * Cell, spots[i].y, z0 + spots[i].z * Cell);

        static int Nearest(Vector3 p, float reach)
        {
            int cx = Mathf.RoundToInt((p.x - x0) / Cell), cz = Mathf.RoundToInt((p.z - z0) / Cell), n = Mathf.CeilToInt(Mathf.Min(reach, 40f) / Cell);
            var best = -1;
            var far = reach + Cell;
            if (spots == null)
                return -1;
            for (var z = Math.Max(0, cz - n); z <= Math.Min(deep - 1, cz + n); z++)
                for (var x = Math.Max(0, cx - n); x <= Math.Min(wide - 1, cx + n); x++)
                    for (var i = first[z * wide + x]; i < first[z * wide + x + 1]; i++)
                    {
                        var d = (At(i) - p).magnitude;
                        if (d < far)
                            (far, best) = (d, i);
                    }
            return best;
        }

        public static bool SamplePosition(Vector3 p, out NavMeshHit hit, float reach, int areas)
        {
            var i = Nearest(p, reach);
            hit = default;
            if (i < 0)
                return false;
            var at = At(i);
            if (new Vector2(at.x - p.x, at.z - p.z).magnitude < Cell * 0.75f)
                at = new Vector3(p.x, at.y, p.z);
            hit = new NavMeshHit { position = at, distance = (at - p).magnitude, hit = true, normal = Vector3.up };
            return true;
        }

        public static NavMeshTriangulation CalculateTriangulation()
        {
            var on = Enumerable.Range(0, spots.Length).ToArray();
            var v = on.SelectMany(i => new[] { At(i), At(i) + new Vector3(Cell, 0, 0), At(i) + new Vector3(0, 0, Cell) }).ToArray();
            return new NavMeshTriangulation { vertices = v, indices = Enumerable.Range(0, v.Length).ToArray(), areas = new int[on.Length] };
        }

        static bool Straight(Vector3 a, Vector3 b)
        {
            var n = Mathf.CeilToInt((b - a).magnitude / 0.2f);
            var y = a.y;
            for (var i = 0; i <= n; i++)
            {
                var p = Vector3.Lerp(a, b, i / (float)Math.Max(n, 1));
                int x = Mathf.RoundToInt((p.x - x0) / Cell), z = Mathf.RoundToInt((p.z - z0) / Cell);
                var on = Step(x, z, y);
                if (on < 0)
                    return false;
                y = spots[on].y;
            }
            return MathF.Abs(y - b.y) < 0.6f;
        }

        public static bool Raycast(Vector3 a, Vector3 b, out NavMeshHit hit, int areas) { hit = default; return !Straight(a, b); }

        public static bool CalculatePath(Vector3 a, Vector3 b, int areas, NavMeshPath path)
        {
            path.corners = new Vector3[0];
            path.status = NavMeshPathStatus.PathInvalid;
            int from = Nearest(a, 3f), to = Nearest(b, 3f);
            if (from < 0 || to < 0)
                return false;
            if (patch[from] != patch[to])
            {
                path.status = NavMeshPathStatus.PathPartial;
                path.corners = new[] { a };
                return true;
            }
            path.status = NavMeshPathStatus.PathComplete;
            if (Straight(a, b))
            {
                path.corners = new[] { a, new Vector3(b.x, spots[to].y, b.z) };
                return true;
            }
            query++;
            (cost[from], came[from], asked[from]) = (0f, -1, query);
            var open = new PriorityQueue<int, float>();
            open.Enqueue(from, 0f);
            while (open.Count > 0)
            {
                var i = open.Dequeue();
                if (i == to)
                    break;
                for (var k = 0; k < 8; k++)
                {
                    var j = beside[i * 8 + k];
                    if (j < 0)
                        continue;
                    var c = cost[i] + (ways[k].Item1 != 0 && ways[k].Item2 != 0 ? 1.414f : 1f);
                    if (asked[j] == query && cost[j] <= c)
                        continue;
                    (cost[j], came[j], asked[j]) = (c, i, query);
                    open.Enqueue(j, c + (At(j) - At(to)).magnitude / Cell * 1.3f);
                }
            }
            var way = new List<Vector3> { new Vector3(b.x, spots[to].y, b.z) };
            for (var i = came[to]; i >= 0; i = came[i])
                way.Add(At(i));
            way.Reverse();
            var outp = new List<Vector3> { way[0] };
            for (var i = 0; i < way.Count - 1;)
            {
                var j = Math.Min(way.Count - 1, i + 40);
                while (j > i + 1 && !Straight(way[i], way[j]))
                    j--;
                outp.Add(way[j]);
                i = j;
            }
            path.corners = outp.ToArray();
            return true;
        }
    }

    public class NavMeshAgent : MonoBehaviour
    {
        public float radius { get; set; }
        public float height { get; set; }
        public float speed { get; set; }
        public float acceleration { get; set; }
        public float angularSpeed { get; set; }
        public float stoppingDistance { get; set; }
        public bool updateRotation { get; set; }
        public bool updatePosition { get; set; }
        public bool autoBraking { get; set; }
        public bool isStopped { get; set; }
        public bool pathPending => false;
        public ObstacleAvoidanceType obstacleAvoidanceType { get; set; }
        public int avoidancePriority { get; set; }
        public Vector3 velocity { get; set; }
        public Vector3 nextPosition { get => transform.position; set => transform.position = value; }
        public bool isOnNavMesh => enabled && NavMesh.SamplePosition(transform.position, out _, 1f, -1);
        public bool hasPath => way.corners.Length > 0;
        public NavMeshPathStatus pathStatus => way.status;
        public float remainingDistance => (goal - transform.position).magnitude;
        readonly NavMeshPath way = new NavMeshPath();
        Vector3 goal;
        int corner;
        public bool SetDestination(Vector3 to) { goal = to; corner = 1; return NavMesh.CalculatePath(transform.position, to, -1, way); }
        public bool Warp(Vector3 to) { transform.position = to; way.ClearCorners(); return true; }
        public void ResetPath() => way.ClearCorners();
        public void Move(Vector3 by) { if (NavMesh.SamplePosition(transform.position + by, out var hit, 0.6f, -1)) transform.position = hit.position; }
        public bool Raycast(Vector3 to, out NavMeshHit hit) => NavMesh.Raycast(transform.position, to, out hit, -1);
        void Update()
        {
            if (isStopped || corner >= way.corners.Length || (goal - transform.position).magnitude < stoppingDistance)
            {
                velocity = Vector3.MoveTowards(velocity, Vector3.zero, Time.deltaTime * 30f);
                return;
            }
            var to = way.corners[corner] - transform.position;
            if (to.magnitude < 0.2f)
                corner++;
            velocity = to.normalized * speed;
            transform.position += Vector3.ClampMagnitude(velocity * Time.deltaTime, to.magnitude);
        }
    }
}
