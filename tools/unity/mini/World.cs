// Solid shapes, rays, the walking capsule, and finding the way. Simple versions: no rag dolls, one floor to walk on.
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
        internal override void Kill() { Physics.All.Remove(this); base.Kill(); }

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

    public class BoxCollider : Collider
    {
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
        internal override float Enter(Vector3 a, Vector3 b, out Vector3 n) => EnterPlanes(m.Hull, a, b, out n);
        internal override float Outside(Vector3 p, out Vector3 way) => OutsidePlanes(m.Hull, p, out way);
    }

    public class PhysicsMaterial : Object
    {
        public float dynamicFriction { get; set; }
        public float staticFriction { get; set; }
        public float bounciness { get; set; }
    }

    /// <summary>Falls until it's on the ground. Joints do nothing.</summary>
    public class Rigidbody : Component
    {
        public bool isKinematic { get; set; }
        public bool useGravity { get; set; } = true;
        public bool detectCollisions { get; set; } = true;
        public float mass { get; set; } = 1f;
        public float linearDamping { get; set; }
        public float angularDamping { get; set; }
        public float maxAngularVelocity { get; set; }
        public float maxDepenetrationVelocity { get; set; }
        public int solverIterations { get; set; }
        public int solverVelocityIterations { get; set; }
        public Vector3 linearVelocity { get; set; }
        public Vector3 angularVelocity { get; set; }
        public Vector3 position { get => transform.position; set => transform.position = value; }
        public Quaternion rotation { get => transform.rotation; set => transform.rotation = value; }
        public Vector3 worldCenterOfMass => transform.position;
        public CollisionDetectionMode collisionDetectionMode { get; set; }
        public RigidbodyInterpolation interpolation { get; set; }
        public RigidbodyConstraints constraints { get; set; }
        public void AddForce(Vector3 f, ForceMode how = ForceMode.Force) => linearVelocity += f * (how == ForceMode.Force ? 0.02f / mass : how == ForceMode.Impulse ? 1f / mass : how == ForceMode.Acceleration ? 0.02f : 1f);
        public void AddTorque(Vector3 f, ForceMode how = ForceMode.Force) { }
        public void AddForceAtPosition(Vector3 f, Vector3 at, ForceMode how = ForceMode.Force) => AddForce(f, how);
        public void MovePosition(Vector3 p) => transform.position = p;
        public bool IsSleeping() => linearVelocity.magnitude < 0.05f;
        public void Sleep() => linearVelocity = Vector3.zero;

        internal void Step(float dt)
        {
            if (isKinematic || dt <= 0f)
                return;
            var v = linearVelocity + (useGravity ? Physics.gravity * dt : Vector3.zero);
            var p = transform.position;
            if (v.y < 0f && Physics.Raycast(p + Vector3.up * 0.1f, Vector3.down, out var hit, 0.15f - v.y * dt, 1))
            {
                p.y = hit.point.y + 0.05f;
                v = Vector3.zero;
            }
            transform.position = p + v * dt;
            linearVelocity = v;
        }
    }

    public enum ForceMode { Force, Impulse, VelocityChange, Acceleration }

    public abstract class Joint : Component
    {
        public Rigidbody connectedBody { get; set; }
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

        static bool Counts(Collider c, int mask) => c.enabled && !c.isTrigger && (mask & 1 << c.gameObject.layer) != 0 && !c.gone && c.gameObject.activeInHierarchy;

        public static int RaycastNonAlloc(Vector3 from, Vector3 dir, RaycastHit[] into, float far, int mask, QueryTriggerInteraction t = 0)
        {
            var n = 0;
            dir = dir.normalized;
            foreach (var c in All)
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

        public static bool Raycast(Vector3 from, Vector3 dir, float far = 1000f, int mask = ~0) => Raycast(from, dir, out _, far, mask);
        public static bool Linecast(Vector3 a, Vector3 b, out RaycastHit hit, int mask = ~0) => Raycast(a, b - a, out hit, (b - a).magnitude, mask);
        public static bool Linecast(Vector3 a, Vector3 b, int mask = ~0) => Linecast(a, b, out _, mask);
        public static bool CheckSphere(Vector3 p, float r, int mask = ~0) => All.Any(c => Counts(c, mask) && c.Touches(p, r, out _));
        public static bool CheckCapsule(Vector3 a, Vector3 b, float r, int mask = ~0) => CheckSphere(a, r, mask) || CheckSphere(b, r, mask) || CheckSphere((a + b) / 2, r, mask);
        public static Collider[] OverlapSphere(Vector3 p, float r, int mask = ~0) => All.Where(c => Counts(c, mask) && c.Touches(p, r, out _)).ToArray();

        public static bool SphereCast(Vector3 from, float r, Vector3 dir, out RaycastHit hit, float far = 100f, int mask = ~0)
        {
            hit = default;
            dir = dir.normalized;
            for (var d = 0f; d <= far; d += 0.05f)
                foreach (var c in All)
                    if (Counts(c, mask) && c.Touches(from + dir * d, r, out var push) && d > 0f)
                    {
                        hit = new RaycastHit { collider = c, distance = d, point = from + dir * d, normal = push.normalized };
                        return true;
                    }
            return false;
        }

        internal static void Step(float dt)
        {
            foreach (var g in Mini.Everything.ToArray())
                if (g.activeInHierarchy && g.TryGetComponent<Rigidbody>(out var r))
                    r.Step(dt);
        }

        internal static Vector3 PushOut(Vector3 p, float r, int mask)
        {
            foreach (var c in All)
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
                    var free = Physics.PushOut(at, radius, 1);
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
    public struct NavMeshBuildSettings { public float agentRadius, agentHeight, agentClimb, agentSlope; }
    public class NavMeshData : Object { }
    public struct NavMeshDataInstance { public bool valid; public void Remove() { } }
    public struct NavMeshTriangulation { public Vector3[] vertices; public int[] indices, areas; }
    public class NavMeshObstacle : Behaviour { public bool carving { get; set; } public Vector3 size { get; set; } public Vector3 center { get; set; } public NavMeshObstacleShape shape { get; set; } public bool carveOnlyStationary { get; set; } }

    public static class NavMeshBuilder
    {
        public static void CollectSources(Bounds all, int mask, NavMeshCollectGeometry g, int area, List<NavMeshBuildMarkup> not, List<NavMeshBuildSource> into) { }
        public static NavMeshData BuildNavMeshData(NavMeshBuildSettings s, List<NavMeshBuildSource> from, Bounds all, Vector3 at, Quaternion turn)
        {
            NavMesh.Build(s.agentRadius);
            return new NavMeshData();
        }
    }

    /// <summary>Squares of half a metre you can stand on.</summary>
    public static class NavMesh
    {
        public const int AllAreas = -1;
        const float Cell = 0.5f;
        static int wide, deep;
        static float x0, z0;
        static float[] floor;                       // NaN: you can't stand here
        static int[] patch;                         // squares with the same number are connected

        public static NavMeshDataInstance AddNavMeshData(NavMeshData d) => new NavMeshDataInstance { valid = true };
        public static NavMeshBuildSettings GetSettingsByIndex(int i) => new NavMeshBuildSettings();

        internal static void Build(float r)
        {
            var solid = Physics.All.Where(c => c.gameObject.layer == 0 && c.enabled && !(c is CharacterController) && c.gameObject.activeInHierarchy).ToList();
            var all = new Bounds();
            foreach (var c in solid)
                if (c.bounds.size.x < 150f)
                    all.Encapsulate(c.bounds);
            (x0, z0) = (all.min.x, all.min.z);
            wide = Math.Min((int)(all.size.x / Cell) + 1, 500);
            deep = Math.Min((int)(all.size.z / Cell) + 1, 500);
            floor = new float[wide * deep];
            // only look at the shapes near each square
            var near = new List<Collider>[wide * deep / 64 + wide + deep + 64];
            int Block(int x, int z) => z / 8 * (wide / 8 + 1) + x / 8;
            foreach (var c in solid)
                for (var z = Math.Max(0, (int)((c.middle.z - c.radius - z0) / Cell) - 2); z < Math.Min(deep, (int)((c.middle.z + c.radius - z0) / Cell) + 10); z += 8)
                    for (var x = Math.Max(0, (int)((c.middle.x - c.radius - x0) / Cell) - 2); x < Math.Min(wide, (int)((c.middle.x + c.radius - x0) / Cell) + 10); x += 8)
                        (near[Block(x, z)] ??= new List<Collider>()).Add(c);
            System.Threading.Tasks.Parallel.For(0, deep, z =>
            {
                for (var x = 0; x < wide; x++)
                {
                    var i = z * wide + x;
                    floor[i] = float.NaN;
                    var p = new Vector3(x0 + x * Cell, 1.6f, z0 + z * Cell);
                    var top = float.NaN;
                    var close = near[Block(x, z)];
                    if (close == null)
                        continue;
                    foreach (var c in close)
                        if (c.Ray(p, Vector3.down, 4f, out var h) && h.normal.y > 0.7f && !(h.point.y <= top))
                            top = h.point.y;
                    if (float.IsNaN(top) || top > 0.6f)
                        continue;
                    var free = true;
                    foreach (var up in new[] { 0.4f + r, 1.8f - r })
                        foreach (var c in close)
                            free &= !c.Touches(new Vector3(p.x, top + up, p.z), r, out _);
                    if (free)
                        floor[i] = top;
                }
            });
            patch = new int[floor.Length];
            var next = 0;
            var todo = new Stack<int>();
            for (var i = 0; i < floor.Length; i++)
            {
                if (patch[i] != 0 || float.IsNaN(floor[i]))
                    continue;
                patch[i] = ++next;
                todo.Push(i);
                while (todo.Count > 0)
                {
                    var a = todo.Pop();
                    foreach (var (b, _) in Around(a))
                        if (patch[b] == 0)
                        {
                            patch[b] = next;
                            todo.Push(b);
                        }
                }
            }
        }

        static IEnumerable<(int, float)> Around(int a)
        {
            int x = a % wide, z = a / wide;
            for (var dz = -1; dz <= 1; dz++)
                for (var dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx, nz = z + dz;
                    if (dx == 0 && dz == 0 || nx < 0 || nz < 0 || nx >= wide || nz >= deep)
                        continue;
                    var b = nz * wide + nx;
                    if (float.IsNaN(floor[b]) || MathF.Abs(floor[b] - floor[a]) > 0.4f)
                        continue;
                    if (dx != 0 && dz != 0 && (float.IsNaN(floor[z * wide + nx]) || float.IsNaN(floor[nz * wide + x])))
                        continue;
                    yield return (b, dx != 0 && dz != 0 ? 1.414f : 1f);
                }
        }

        static Vector3 At(int i) => new Vector3(x0 + i % wide * Cell, floor[i], z0 + i / wide * Cell);

        static int Nearest(Vector3 p, float reach)
        {
            int cx = Mathf.RoundToInt((p.x - x0) / Cell), cz = Mathf.RoundToInt((p.z - z0) / Cell), n = Mathf.CeilToInt(Mathf.Min(reach, 40f) / Cell);
            var best = -1;
            var far = reach + Cell;
            if (floor == null)
                return -1;
            for (var z = Math.Max(0, cz - n); z <= Math.Min(deep - 1, cz + n); z++)
                for (var x = Math.Max(0, cx - n); x <= Math.Min(wide - 1, cx + n); x++)
                {
                    var i = z * wide + x;
                    if (float.IsNaN(floor[i]))
                        continue;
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
            var on = Enumerable.Range(0, floor.Length).Where(i => !float.IsNaN(floor[i])).ToArray();
            var v = on.SelectMany(i => new[] { At(i), At(i) + new Vector3(Cell, 0, 0), At(i) + new Vector3(0, 0, Cell) }).ToArray();
            return new NavMeshTriangulation { vertices = v, indices = Enumerable.Range(0, v.Length).ToArray(), areas = new int[on.Length] };
        }

        static bool Straight(Vector3 a, Vector3 b)
        {
            var n = Mathf.CeilToInt((b - a).magnitude / 0.2f);
            for (var i = 0; i <= n; i++)
            {
                var p = Vector3.Lerp(a, b, i / (float)Math.Max(n, 1));
                int x = Mathf.RoundToInt((p.x - x0) / Cell), z = Mathf.RoundToInt((p.z - z0) / Cell);
                if (x < 0 || z < 0 || x >= wide || z >= deep || float.IsNaN(floor[z * wide + x]))
                    return false;
            }
            return true;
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
                path.corners = new[] { a, new Vector3(b.x, floor[to], b.z) };
                return true;
            }
            var cost = new Dictionary<int, float> { [from] = 0f };
            var came = new Dictionary<int, int>();
            var open = new PriorityQueue<int, float>();
            open.Enqueue(from, 0f);
            while (open.Count > 0)
            {
                var i = open.Dequeue();
                if (i == to)
                    break;
                foreach (var (j, step) in Around(i))
                {
                    var c = cost[i] + step;
                    if (cost.TryGetValue(j, out var had) && had <= c)
                        continue;
                    cost[j] = c;
                    came[j] = i;
                    open.Enqueue(j, c + (At(j) - At(to)).magnitude / Cell);
                }
            }
            var way = new List<Vector3> { new Vector3(b.x, floor[to], b.z) };
            for (var i = to; came.TryGetValue(i, out var p); i = p)
                way.Add(At(p));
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
