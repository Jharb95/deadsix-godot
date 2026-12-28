using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace DeadSix
{
    /// <summary>
    /// The two steel doors in front of the bank: always locked, and the only way in. C4 blows them into the hall, the way the vault's
    /// doors go in the prologue of GTA 5. There, watched frame by frame: thin streaks of light out of the gap first, a white ball of fire
    /// as big as the doorway after an eighth of a second, orange by half a second, gone by 0.8, then gray smoke with embers raining out of
    /// it and slabs of wall that come down slowly. The doors are made in tools/city/props.gd (_bank_door), whole and bent.
    /// The flight is the same on every computer, so nothing about it has to be sent.
    /// </summary>
    public class BankDoor : MonoBehaviour
    {
        public const float ChargeHigh = 1.3f;                           // metres above the ground, where the C4 goes
        const float Wide = 2.6f, High = 3f, Thick = 0.1f;               // of the opening
        const float Settled = 2.4f, Shaken = 32f, Falls = 9.8f;         // seconds; metres
        const int Stones = 38;
        const float WindowAside = 1.66f, WindowHigh = 6.625f, WindowWide = 1.35f, WindowTall = 2.25f, Rim = 0.1f;   // the two over the sign, from tools/city/facade.gd

        static readonly Vector3 half = new Vector3(0.64f, 1.48f, 0.03f);    // of one door

        /// <summary>One of the two. Its flight: how far into the hall and to the side it lands, when, how much further it slides, and how it lies.</summary>
        class Leaf
        {
            public Transform whole, bent;
            public Vector3 at, middle;                                  // its hinge, and the middle of the door from there
            public float far, aside, lands, slides, turned;
        }

        class Stone
        {
            public Transform t;
            public Vector3 speed, spin;
            public float size;
            public bool lies;
        }

        public bool open { get; private set; }

        readonly List<Leaf> leaves = new List<Leaf>();
        readonly List<Stone> stones = new List<Stone>();
        readonly List<Light> lights = new List<Light>();
        Matrix4x4 shut;                                                 // 0, 0, 0 is on the ground in the middle, z points to the street
        Quaternion turn;
        GameObject solid;
        float t = -1f;

        /// <summary>Null if this city has no doors for the bank.</summary>
        public static BankDoor Make(List<CityFile.Moving> parts, CityMap city)
        {
            CityFile.Moving Part(string name) => parts.Find(p => p.name == name);
            if (Part("bank_door_l") == null || Part("bank_door_r") == null)
                return null;
            var go = new GameObject("Bank doors");
            go.transform.SetParent(city.transform, false);
            if (!Application.isPlaying)
                go.hideFlags = HideFlags.HideAndDontSave;
            var d = go.AddComponent<BankDoor>();
            Vector3 l = Part("bank_door_l").at, r = Part("bank_door_r").at;
            d.turn = Part("bank_door_l").turn;
            d.shut = Matrix4x4.TRS((l + r) * 0.5f, d.turn, Vector3.one);
            foreach (var side in new[] { "l", "r" })
            {
                var leaf = new Leaf { at = Part("bank_door_" + side).at, whole = city.ShowMoving(Part("bank_door_" + side), true) };
                leaf.whole.SetParent(go.transform, true);
                var x = d.shut.inverse.MultiplyPoint3x4(leaf.at).x;     // which side it's on here; Unity's x is the other way around
                leaf.middle = new Vector3(-Mathf.Sign(x) * (0.016f + half.x), 1.5f, -0.025f);
                // the first one drops early, the other flies further and ends up askew
                (leaf.far, leaf.aside, leaf.lands, leaf.slides, leaf.turned) = side == "l" ? (2.5f, 0.55f, 0.62f, 0.9f, 9f) : (3.9f, 0.45f, 0.74f, 1.15f, -24f);
                (leaf.aside, leaf.turned) = (leaf.aside * Mathf.Sign(x), leaf.turned * Mathf.Sign(x));
                if (Part("bank_door_" + side + "_bent") is CityFile.Moving bent)
                {
                    leaf.bent = city.ShowMoving(bent);
                    leaf.bent.SetParent(go.transform, true);
                    leaf.bent.gameObject.SetActive(false);
                }
                d.leaves.Add(leaf);
            }
            if (!Application.isPlaying)
                return d;                                               // in the editor they're only there to look at
            d.solid = new GameObject("Shut");
            d.solid.transform.SetParent(go.transform, false);
            d.solid.transform.SetPositionAndRotation((l + r) * 0.5f, d.turn);
            var box = d.solid.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, High * 0.5f, -0.025f);
            box.size = new Vector3(Wide, High, Thick);
            var hole = d.solid.AddComponent<NavMeshObstacle>();         // nobody plans a way through it while it's shut
            hole.center = new Vector3(0f, High * 0.5f, 0f);
            hole.size = new Vector3(Wide, High, 0.6f);
            hole.carving = true;
            return d;
        }

        /// <summary>Where you stand to plant it, on the ground in front of the middle, and which way that looks.</summary>
        public Vector3 Place => shut.MultiplyPoint3x4(new Vector3(0f, 0f, 0.008f));
        public float Yaw => turn.eulerAngles.y;

        /// <summary>0, 0, 0 is on the ground in the middle of the doorway, z points to the street and x to the left as you look at the bank.</summary>
        public Matrix4x4 Front => shut;

        /// <summary>The middle of one of the two windows over the sign. side: -1 is the left one from the street, 1 the right one.</summary>
        public Vector3 Window(int side) => shut.MultiplyPoint3x4(new Vector3(-side * WindowAside, WindowHigh, 0f));

        /// <summary>Which of those two windows this is in, its frame included: -1, 1, or 0 for neither.</summary>
        public int WindowAt(Vector3 at)
        {
            var p = shut.inverse.MultiplyPoint3x4(at);
            if (Mathf.Abs(p.z) > 0.35f || Mathf.Abs(p.y - WindowHigh) > WindowTall * 0.5f + Rim || Mathf.Abs(Mathf.Abs(p.x) - WindowAside) > WindowWide * 0.5f + Rim)
                return 0;
            return p.x > 0f ? -1 : 1;
        }

        /// <summary>In the bank, upstairs too.</summary>
        public bool Inside(Vector3 at)
        {
            var p = shut.inverse.MultiplyPoint3x4(at);
            return Mathf.Abs(p.x) < 17.1f && p.y > -0.6f && p.y < 8.6f && p.z > -28f && p.z < -0.1f;
        }

        /// <summary>atOnce: for somebody who comes in later, when they have been on the floor for a while.</summary>
        public void Blow(bool atOnce)
        {
            if (open)
                return;
            open = true;
            t = atOnce ? Settled : 0f;
            Destroy(solid);
            foreach (var l in leaves)
                if (l.bent)
                {
                    l.whole.gameObject.SetActive(false);
                    l.bent.gameObject.SetActive(true);
                }
            Pose();
            Soot();
            if (atOnce)
            {
                Rest();
                return;
            }
            var charge = shut.MultiplyPoint3x4(new Vector3(0f, ChargeHigh, 0f));
            var street = shut.MultiplyVector(Vector3.forward);
            Sfx.PlayAt("c4_blast", charge + street * 0.5f, 9f);
            Fx.Explosion(charge, street);
            Break();
            foreach (var z in new[] { 1.3f, -1.6f })                    // one lights up the street, the other the hall
            {
                var light = new GameObject("Blast light").AddComponent<Light>();
                light.transform.SetParent(transform, false);
                light.transform.position = shut.MultiplyPoint3x4(new Vector3(0f, 1.9f, z));
                light.type = LightType.Point;
                light.range = 26f;
                light.intensity = 0f;
                light.shadows = LightShadows.None;
                lights.Add(light);
            }
            var player = FindAnyObjectByType<Player>();
            if (!player || !player.alive)
                return;
            var k = 2.6f * Mathf.Clamp01(1f - Vector3.Distance(player.transform.position, charge) / Shaken);
            if (k > 0.02f)
                player.guns.Shake(k, Random.value < 0.5f ? k : -k);
        }

        /// <summary>Where both doors are now: thrown by the blast, falling, sliding over the marble until they lie still.</summary>
        void Pose()
        {
            foreach (var l in leaves)
            {
                var door = l.bent ? l.bent : l.whole;
                var k = Mathf.Clamp01(t / l.lands);
                var after = Mathf.Max(t - l.lands, 0f);
                var stops = 2f * l.slides * l.lands / l.far;            // it starts to slide as fast as it flew
                var slid = 1f - Mathf.Clamp01(after / stops);
                var gone = l.far * k + l.slides * (1f - slid * slid);
                // the C4 sat below the middle, so the foot goes first and it lands on its outside. Then the end that's up slaps down once more
                var tips = 90f * Mathf.Pow(k, 0.85f) - 9f * Mathf.Abs(Mathf.Sin(after * 11f)) * Mathf.Exp(-after * 6f);
                var way = turn * Quaternion.Euler(0f, l.turned * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / (l.lands + stops))), 0f) * Quaternion.Euler(tips, 0f, 0f);
                var rises = (0.05f - l.middle.y + Falls * 0.5f * l.lands * l.lands) / l.lands;
                var y = k < 1f ? l.middle.y + rises * t - Falls * 0.5f * t * t : 0f;
                var low = 0f;                                           // no corner goes through the floor
                for (var i = 0; i < 4; i++)
                    low = Mathf.Max(low, -(way * Vector3.Scale(half, new Vector3(i % 2 * 2 - 1, i / 2 * 2 - 1, 0f))).y);
                var hinge = shut.inverse.MultiplyPoint3x4(l.at);
                var middle = shut.MultiplyPoint3x4(new Vector3(hinge.x + l.middle.x + l.aside * gone / (l.far + l.slides), Mathf.Max(y, low + 0.03f), l.middle.z - gone));
                door.SetPositionAndRotation(middle - way * l.middle, way);
            }
        }

        /// <summary>Slabs of stone out of the wall and torn steel, most of it into the hall.</summary>
        void Break()
        {
            var looks = new[] { Looks.Solid(new Color(0.52f, 0.48f, 0.41f), 0f, 0.08f), Looks.Solid(new Color(0.34f, 0.335f, 0.325f), 0f, 0.05f), Looks.Solid(new Color(0.13f, 0.13f, 0.135f), 0.8f, 0.35f) };
            var shapes = new Mesh[4];
            for (var i = 0; i < shapes.Length; i++)
                shapes[i] = Shapes.Lump(1f, 40 + i);
            meshes = shapes;
            for (var i = 0; i < Stones; i++)
            {
                var steel = i % 5 == 4;
                var go = new GameObject("Stone", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = shapes[i % shapes.Length];
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = looks[steel ? 2 : i % 2];
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var size = Random.Range(0.025f, 0.075f) * (i % 6 == 0 ? 1.8f : 1f);
                go.transform.localScale = steel ? new Vector3(size * 1.5f, size * 0.16f, size) : new Vector3(size, size * Random.Range(0.45f, 0.8f), size * Random.Range(0.7f, 1.2f));
                // out of the edge of the doorway: both sides and above it
                var edge = Random.value;
                var from = edge < 0.3f ? new Vector3(Random.Range(-1.2f, 1.2f), 2.85f, 0f) : new Vector3((edge < 0.65f ? -1f : 1f) * Random.Range(0.3f, 1.2f), Random.Range(0.4f, 2.7f), 0f);
                var into = Random.value < 0.62f ? -1f : 1f;
                go.transform.SetPositionAndRotation(shut.MultiplyPoint3x4(from + Vector3.forward * into * 0.3f), Random.rotation);
                var speed = new Vector3(from.x * Random.Range(0.6f, 2.6f) + Random.Range(-1f, 1f), Random.Range(0.8f, 5.2f), into * Random.Range(2.2f, 9f));
                stones.Add(new Stone { t = go.transform, speed = shut.MultiplyVector(speed), spin = Random.onUnitSphere * Random.Range(200f, 900f), size = size });
            }
        }

        Mesh[] meshes;                                                  // of the stones: made here, so taken away here

        void OnDestroy()
        {
            if (meshes != null)
                foreach (var m in meshes)
                    Destroy(m);
        }

        void Roll(float dt)
        {
            for (var i = 0; i < stones.Count; i++)
            {
                var s = stones[i];
                if (s.lies)
                    continue;
                s.speed += Vector3.down * (Falls * dt);
                var step = s.speed * dt;
                if (Physics.Raycast(s.t.position, step.normalized, out var hit, step.magnitude + s.size * 0.4f, 1 << Layers.World, QueryTriggerInteraction.Ignore))
                {
                    s.t.position = hit.point + hit.normal * (s.size * 0.4f);
                    s.speed = Vector3.Reflect(s.speed, hit.normal) * 0.32f;
                    s.spin *= 0.45f;
                    if (hit.normal.y > 0.6f && s.speed.magnitude < 0.9f)
                    {
                        s.lies = true;
                        s.t.rotation = Quaternion.FromToRotation(s.t.up, hit.normal) * s.t.rotation;       // on its flat side
                        s.t.position = hit.point + hit.normal * (s.size * 0.3f);
                    }
                    continue;
                }
                s.t.position += step;
                s.t.Rotate(s.spin * dt, Space.World);
            }
        }

        /// <summary>What the fire leaves: black on the ground on both sides, and on the wall around the doorway.</summary>
        void Soot()
        {
            void Mark(Vector3 at, Vector3 normal, float size)
            {
                var p = shut.MultiplyPoint3x4(at);
                normal = shut.MultiplyVector(normal);
                if (!Physics.Raycast(p + normal * 0.5f, -normal, out var hit, 1f, 1 << Layers.World, QueryTriggerInteraction.Ignore))
                    return;
                var q = Looks.Quad("Soot", Looks.Soot, transform);
                q.transform.SetPositionAndRotation(hit.point + hit.normal * 0.016f, Quaternion.LookRotation(-hit.normal, normal.y > 0.5f ? shut.MultiplyVector(Vector3.forward) : Vector3.up));
                q.transform.localScale = Vector3.one * size;
            }
            Mark(new Vector3(0f, 0f, 1.25f), Vector3.up, 2.3f);
            Mark(new Vector3(0.1f, 0f, -1.6f), Vector3.up, 2.7f);
            foreach (var x in new[] { -1f, 1f })
            {
                Mark(new Vector3(x * 2.25f, 1.7f, 0.17f), Vector3.forward, 1.7f);
                Mark(new Vector3(x * 2.25f, 1.6f, -0.15f), Vector3.back, 1.7f);
            }
            Mark(new Vector3(0f, 3.85f, 0.17f), Vector3.forward, 1.6f);
        }

        /// <summary>They lie still: from now on you step over them.</summary>
        void Rest()
        {
            foreach (var l in leaves)
            {
                var box = (l.bent ? l.bent : l.whole).gameObject.AddComponent<BoxCollider>();
                box.center = l.middle + Vector3.back * 0.03f;
                box.size = new Vector3(half.x * 1.9f, half.y * 1.95f, 0.08f);
            }
        }

        void Update()
        {
            if (t < 0f)
                return;
            var dt = Mathf.Min(Time.deltaTime, 0.05f);
            var before = t;
            t += dt;
            if (before < Settled)
            {
                t = Mathf.Min(t, Settled + dt);
                Pose();
                foreach (var l in leaves)
                    if (before < l.lands && t >= l.lands)               // dust shoots out from under it
                        for (var i = 0; i < 12; i++)
                        {
                            var a = i * Calc.Tau / 12f;
                            var at = (l.bent ? l.bent : l.whole).TransformPoint(l.middle);
                            Fx.Dust(at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.8f, new Vector3(Mathf.Cos(a), 0.25f, Mathf.Sin(a)), 2);
                        }
                if (t >= Settled)
                    Rest();
            }
            Roll(dt);
            foreach (var light in lights)
            {
                // white at once, yellow while it burns, a red glow at the end
                var up = Mathf.Clamp01(t / 0.12f);
                var down = Mathf.Clamp01((1.1f - t) / 0.85f);
                light.intensity = 42f * up * down * down * (0.85f + 0.3f * Mathf.PerlinNoise(t * 24f, 3f));
                light.color = Color.Lerp(new Color(1f, 0.42f, 0.14f), new Color(1f, 0.86f, 0.6f), down);
                light.enabled = t < 1.1f;
            }
            if (t > 14f)
                enabled = false;
        }
    }
}
