using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// The black stripes tires leave on the road. All of them are one mesh, so they cost one draw call. It has room for so many pieces, and then the oldest
    /// ones are used again.
    /// </summary>
    public class Rubber : MonoBehaviour
    {
        const int Most = 1500;                          // pieces, each four corners
        const float Long = 0.22f, Wide = 0.105f;        // metres: a piece, and half a tire
        const float Above = 0.012f;                     // metres over the road
        const float Darkest = 0.72f;

        static Rubber me;

        readonly Vector3[] points = new Vector3[Most * 4];
        readonly Color[] colors = new Color[Most * 4];
        readonly Vector3[] middles = new Vector3[Most];         // where the piece began
        readonly float[] dark = new float[Most];
        readonly int[] number = new int[Most];                  // a wheel that comes back to a piece that isn't its own any more starts another
        Mesh mesh;
        int next, count;
        bool changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => me = null;

        /// <summary>
        /// A tire slides here. piece: what this gave you the last time, or -1. Standing still it only gets darker; further on the stripe grows.
        /// </summary>
        public static int Draw(int piece, Vector3 at, Vector3 normal, Vector3 right, float much, float dt)
        {
            if (!me)
            {
                if (much <= 0f)
                    return -1;
                me = new GameObject("Rubber").AddComponent<Rubber>();
            }
            return me.Go(piece, at, normal, right, much, dt);
        }

        void Awake()
        {
            mesh = new Mesh { name = "Rubber", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.MarkDynamic();
            var uv = new Vector2[Most * 4];
            var faces = new int[Most * 6];
            for (var i = 0; i < Most; i++)
            {
                for (var k = 0; k < 4; k++)
                    uv[i * 4 + k] = new Vector2(k % 2, 0.5f);
                var f = new[] { 0, 2, 1, 1, 2, 3 };
                for (var k = 0; k < 6; k++)
                    faces[i * 6 + k] = i * 4 + f[k];
            }
            mesh.vertices = points;
            mesh.uv = uv;
            mesh.colors = colors;
            mesh.triangles = faces;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4000f);
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = Looks.Rubber;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        void OnDestroy()
        {
            Destroy(mesh);
            if (me == this)
                me = null;
        }

        // the number a wheel keeps: which piece, and how often it had been used by then
        int Name(int i) => number[i] * Most + i;

        int Go(int piece, Vector3 at, Vector3 normal, Vector3 right, float much, float dt)
        {
            at += normal * Above;
            var i = piece < 0 ? -1 : piece % Most;
            if (i >= 0 && Name(i) != piece)
                i = -1;
            var way = i < 0 ? Vector3.zero : at - middles[i];
            if (i >= 0 && way.magnitude > 2.5f)
                i = -1;                                 // it was put somewhere else
            if (i < 0)
            {
                i = New(at);
                dark[i] = much * 0.25f;
                var ahead = Vector3.Cross(right, normal).normalized * (Long / 2f);
                Edge(i, 0, at - ahead, right);
                Edge(i, 1, at + ahead, right);
                Shade(i, 0f, dark[i]);
                return Name(i);
            }
            dark[i] = Mathf.Min(Darkest, Mathf.Max(dark[i], much * 0.45f) + much * dt * 0.35f);
            if (way.magnitude < Long)
            {
                Shade(i, colors[i * 4].a, dark[i]);
                return Name(i);
            }
            var side = Vector3.Cross(normal, way).normalized;
            var last = i;
            i = New(at);
            dark[i] = much * 0.6f;
            for (var k = 0; k < 2; k++)                 // it goes on where the last one ends
                points[i * 4 + k] = points[last * 4 + 2 + k];
            // the tire can slide any way: across, its stripe is as wide as the tire is long on the road
            Edge(i, 1, at, side);
            Shade(i, dark[last], dark[i]);
            return Name(i);
        }

        int New(Vector3 at)
        {
            var i = next;
            next = (next + 1) % Most;
            number[i] = (number[i] + 1) % 100000;
            middles[i] = at;
            return i;
        }

        void Edge(int i, int end, Vector3 at, Vector3 right)
        {
            points[i * 4 + end * 2] = at - right * Wide;
            points[i * 4 + end * 2 + 1] = at + right * Wide;
        }

        void Shade(int i, float from, float to)
        {
            for (var k = 0; k < 4; k++)
                colors[i * 4 + k] = new Color(1f, 1f, 1f, k < 2 ? from : to);
            changed = true;
        }

        void LateUpdate()
        {
            if (!changed)
                return;
            changed = false;
            mesh.vertices = points;
            mesh.colors = colors;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4000f);
        }
    }
}
