using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace DeadSix
{
    /// <summary>
    /// Steel cellar doors in the ground, like the ones in the sidewalks of New York, with a shaft under them. C4 throws them open: one slams
    /// over on its hinges, the other is torn off, turns over in the air and lands in front. The model is made by hatch() in
    /// tools/raid/props.py; the shaft is only a picture (Hatch.shader), the ground under it stays solid.
    /// The flight is the same on every computer, so nothing about it has to be sent.
    /// </summary>
    public class Hatch : MonoBehaviour
    {
        /// <summary>Where they are in The Trenches: x, z, and which way is away from the wall behind it. RaidTest checks that nothing is in the way.</summary>
        public static readonly (float x, float z, float yaw)[] places =
        {
            (-28.08f, 61.49f, 269f),                // the alley beside the cafe, in the middle of the city
            (-135.08f, -130.64f, 78.7f),            // behind the houses one block from the bank
            (136.16f, 137.92f, 276.1f),             // behind the houses between the grocery and the strip club
        };

        public const float Top = 0.013f;                                // metres: the doors are this far above the ground
        const float HoleX = 0.511f, HoleZ = 0.661f, Deep = 3.4f;         // half the opening, and the shaft
        const float Hinge = 0.504f, BentAt = 2.496f;                    // from the middle; and where the bent door is in the model
        const float Swing = 0.34f, Flight = 1.02f, Settled = 2.4f, Falls = 9.8f, Shaken = 32f;
        static readonly Vector3 half = new Vector3(0.25f, 0.03f, 0.655f);       // of one door
        static readonly Vector3 lands = new Vector3(-1.0f, 0.045f, 1.75f);      // where the loose one does

        static readonly int smokeId = Shader.PropertyToID("_Smoke");

        public bool open { get; private set; }

        readonly Transform[] whole = new Transform[2], bent = new Transform[2];
        Material shaft;
        Light flash;
        float t = -1f;
        Mesh opening;

        public static Hatch Make(Transform on)
        {
            var h = on.gameObject.AddComponent<Hatch>();
            var model = Instantiate(Resources.Load<GameObject>("Raid/hatch"), on, false).transform;
            var parts = model.GetComponentsInChildren<Transform>(true);
            Transform Part(string name) => parts.First(p => p.name == name);
            for (var i = 0; i < 2; i++)
            {
                h.whole[i] = h.Door(Part("Leaf"), Hinge, i);
                h.bent[i] = h.Door(Part("Bent"), -BentAt, i);
                h.bent[i].gameObject.SetActive(false);
            }
            Destroy(Part("Leaf").gameObject);
            Destroy(Part("Bent").gameObject);
            var hole = new GameObject("Shaft", typeof(MeshFilter), typeof(MeshRenderer));
            hole.transform.SetParent(on, false);
            hole.transform.localPosition = Vector3.up * 0.004f;
            h.opening = new Mesh { name = "Opening" };
            h.opening.vertices = new[] { new Vector3(-HoleX, 0, -HoleZ), new Vector3(-HoleX, 0, HoleZ), new Vector3(HoleX, 0, HoleZ), new Vector3(HoleX, 0, -HoleZ) };
            h.opening.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            h.opening.RecalculateNormals();
            h.opening.RecalculateBounds();
            hole.GetComponent<MeshFilter>().sharedMesh = h.opening;
            h.shaft = new Material(Looks.Shader("Hatch"));
            h.shaft.SetVector("_Half", new Vector4(HoleX, Deep, HoleZ));
            var r = hole.GetComponent<MeshRenderer>();
            r.sharedMaterial = h.shaft;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return h;
        }

        /// <summary>A door that turns around its hinge: that's at 0, 0, 0, and it reaches towards -x. i: 0 the one on the +x side, 1 the other.</summary>
        Transform Door(Transform model, float hinge, int i)
        {
            var pivot = new GameObject("Door").transform;
            pivot.SetParent(transform, false);
            pivot.localPosition = new Vector3(i == 0 ? Hinge : -Hinge, 0f, 0f);
            pivot.localRotation = Quaternion.Euler(0f, i * 180f, 0f);
            var door = Instantiate(model.gameObject, pivot, false).transform;
            door.localPosition = new Vector3(-hinge, 0f, 0f);
            return pivot;
        }

        /// <summary>Somebody whose feet are here falls in.</summary>
        public static bool Over(Transform hatch, Vector3 feet)
        {
            var p = hatch.InverseTransformPoint(feet);
            return Mathf.Abs(p.x) < HoleX - 0.05f && Mathf.Abs(p.z) < HoleZ - 0.05f && p.y > -0.4f && p.y < 0.35f;
        }

        /// <summary>atOnce: for somebody who comes in later, when it has been open for a while.</summary>
        public void Blow(bool atOnce)
        {
            if (open)
                return;
            open = true;
            t = atOnce ? Settled : 0f;
            for (var i = 0; i < 2; i++)
            {
                whole[i].gameObject.SetActive(false);
                bent[i].gameObject.SetActive(true);
            }
            var gap = new GameObject("Gap").AddComponent<NavMeshObstacle>();      // nobody plans a way over it from now on
            gap.transform.SetParent(transform, false);
            gap.center = Vector3.up * 0.5f;
            gap.size = new Vector3(HoleX * 2f, 1f, HoleZ * 2f);
            gap.carving = true;
            Pose();
            Soot();
            if (atOnce)
                return;
            var at = transform.position + Vector3.up * 0.15f;
            Sfx.PlayAt("c4_blast", at + Vector3.up * 0.5f, 9f);
            Fx.Explosion(at, Vector3.up);
            Rubble.Throw(transform, 26, () =>
            {
                // out of the rim of concrete
                var a = Random.value * Calc.Tau;
                var rim = new Vector3(Mathf.Cos(a) * 0.65f, 0.12f, Mathf.Sin(a) * 0.8f);
                return (transform.TransformPoint(rim), transform.TransformVector(new Vector3(rim.x * Random.Range(0.5f, 4f), Random.Range(2f, 7.5f), rim.z * Random.Range(0.5f, 4f))));
            });
            flash = new GameObject("Blast light").AddComponent<Light>();
            flash.transform.SetParent(transform, false);
            flash.transform.localPosition = new Vector3(0f, 1.9f, 0.4f);
            flash.type = LightType.Point;
            flash.range = 24f;
            flash.intensity = 0f;
            flash.shadows = LightShadows.None;
            var player = FindAnyObjectByType<Player>();
            if (!player || !player.alive)
                return;
            var k = 2.6f * Mathf.Clamp01(1f - Vector3.Distance(player.transform.position, at) / Shaken);
            if (k > 0.02f)
                player.guns.Shake(k, Random.value < 0.5f ? k : -k);
        }

        void Pose()
        {
            // over on its hinges, and up once more after it hit the ground
            var k = Mathf.Clamp01(t / Swing);
            var after = Mathf.Max(t - Swing, 0f);
            var angle = Mathf.Lerp(0f, 175f, Mathf.Pow(k, 0.8f)) - 24f * Mathf.Abs(Mathf.Sin(after * 9f)) * Mathf.Exp(-after * 5.5f);
            bent[0].localPosition = new Vector3(Hinge, 0.03f * k, 0f);
            bent[0].localRotation = Quaternion.Euler(0f, 0f, -angle);

            // the loose one turns over one and a half times and slides on a little
            k = Mathf.Clamp01(t / Flight);
            after = Mathf.Max(t - Flight, 0f);
            var slid = 1f - Mathf.Pow(1f - Mathf.Clamp01(after / 0.45f), 2f);
            var way = Quaternion.Euler(0f, 180f + 38f * k + 9f * slid, 0f) * Quaternion.Euler(0f, 0f, -540f * k + 11f * Mathf.Abs(Mathf.Sin(after * 10f)) * Mathf.Exp(-after * 6f));
            var from = new Vector3(-Hinge + half.x, Top, 0f);
            var middle = Vector3.Lerp(from, lands, k) + new Vector3(-0.12f, 0f, 0.24f) * slid;
            middle.y += Falls * 0.5f * Flight * Flight * k * (1f - k);
            var low = 0f;                                               // no corner goes through the ground
            for (var i = 0; i < 4; i++)
                low = Mathf.Max(low, -(way * Vector3.Scale(half, new Vector3(i % 2 * 2 - 1, 0f, i / 2 * 2 - 1))).y);
            middle.y = Mathf.Max(middle.y, low + 0.03f);
            bent[1].localRotation = way;
            bent[1].localPosition = middle - way * new Vector3(-half.x, 0f, 0f);
        }

        /// <summary>What the fire leaves on the ground around it.</summary>
        void Soot()
        {
            foreach (var (x, z, size) in new[] { (0.1f, 1.45f, 1.7f), (-1.25f, 0.2f, 1.6f), (1.3f, -0.1f, 1.7f) })
            {
                var q = Looks.Quad("Soot", Looks.Soot, transform);
                q.transform.localPosition = new Vector3(x, 0.018f, z);
                q.transform.localRotation = Quaternion.Euler(90f, x * 70f, 0f);
                q.transform.localScale = Vector3.one * size;
            }
        }

        void Slam(Transform door, float loud)
        {
            var at = door.TransformPoint(new Vector3(-half.x, 0f, 0f));
            Sfx.PlayAt("boss_clang" + Random.Range(1, 4), at, loud);
            for (var i = 0; i < 12; i++)
            {
                var a = i * Calc.Tau / 12f;
                Fx.Dust(at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.5f, new Vector3(Mathf.Cos(a), 0.25f, Mathf.Sin(a)), 2);
            }
        }

        void Update()
        {
            if (t < 0f || t > 14f)
                return;
            var before = t;
            t += Mathf.Min(Time.deltaTime, 0.05f);
            if (before < Settled)
            {
                Pose();
                if (before < Swing && t >= Swing)
                    Slam(bent[0], 0f);
                if (before < Flight && t >= Flight)
                    Slam(bent[1], 2f);
            }
            shaft.SetFloat(smokeId, 0.9f * Mathf.Clamp01(1f - t / 7f));
            if (!flash)
                return;
            // white at once, yellow while it burns, a red glow at the end
            var up = Mathf.Clamp01(t / 0.12f);
            var down = Mathf.Clamp01((1.1f - t) / 0.85f);
            flash.intensity = 42f * up * down * down * (0.85f + 0.3f * Mathf.PerlinNoise(t * 24f, 3f));
            flash.color = Color.Lerp(new Color(1f, 0.42f, 0.14f), new Color(1f, 0.86f, 0.6f), down);
            flash.enabled = t < 1.1f;
        }

        void OnDestroy()
        {
            Destroy(shaft);
            Destroy(opening);
        }
    }
}
