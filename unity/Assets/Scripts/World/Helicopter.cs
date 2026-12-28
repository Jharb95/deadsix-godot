using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// The helicopter that comes for the green smoke: flies in, hovers, drops a rope, pulls up whoever holds on to it, and leaves with
    /// them. Where it is follows from the seconds since it was called alone, so it's in the same place on every computer.
    /// The model is made by tools/raid/helicopter.py, the sounds by tools/raid/make_helicopter_sounds.py.
    /// </summary>
    public class Helicopter : MonoBehaviour
    {
        // ---- seconds since it was called
        public const float Arrives = 17f;               // it hangs still over the smoke
        public const float RopeDown = 20f;              // you can take the rope
        public const float Stays = 40f;                 // with nobody on the rope it waits this long, and flies off
        const float Drops = Arrives + 0.9f;             // the rope goes out of the door
        const float Leaving = 14f;                      // after this it's out of sight

        // ---- seconds since somebody took the rope
        public const float Sling = 0.55f;               // the gun is on their back
        public const float Lift = 1.25f;                // it pulls
        const float SwingsIn = 0.5f;                    // they stand in front of it
        const float Flies = 5f;                         // and at the top they fly along this long, before the raid is over for them
        const float UpSpeed = 6.8f, SpeedsUp = 0.45f;   // metres a second, and how long it takes to get there: The Gulag yanks everybody off the ground

        public const int Room = 5;                      // people on the rope
        public const float GripHigh = 1.57f;            // between somebody's hands, above their soles
        public const float GripAhead = 0.31f;           // and this far in front of them
        const float TopGrip = 2.6f, Apart = 2.35f;      // metres below the bar where the first one stops, and between two
        const float Least = 15f;                        // metres from the ground to its belly
        const float Spare = 2.6f;                       // metres of rope that lie on the ground
        const float Thick = 0.0225f;                    // half
        const float Brakes = 4f, BrakeTime = 8.5f, Speed = Brakes * BrakeTime;

        /// <summary>Somebody on the rope.</summary>
        public class Rider
        {
            public int id;
            public Soldier body;                        // or null: that's you
            public float from;                          // when they took it, in the helicopter's time
            public int slot;
            public float yaw;                           // which way they look
            public Vector3 stood;                       // where they were then
            public float t;                             // seconds they've been holding on
            public float up;                            // metres they've been pulled up
            public Vector3 at;                          // their soles
            public Quaternion turn = Quaternion.identity;
            public float tall = 1f;
            public float ends;                          // when they're gone
        }

        public readonly List<Rider> riders = new List<Rider>();
        public float since, leaves;
        public Transform eyes;                          // yours, while you're on the rope
        ExitZone exit;
        Vector3 ground;                                 // where the rope hangs
        Vector3 hover;                                  // its own place then
        Quaternion heading;
        Vector3 ropeAt;                                 // the bar, seen from the helicopter
        Transform rotor, tail;
        readonly List<(Transform lamp, bool blinks)> lamps = new List<(Transform, bool)>();
        Mesh rope;
        AudioSource near, far, winch;
        ParticleSystem dust;
        Vector3 topWas, topSpeed;
        Vector2 lean, leanSpeed;                        // the rope's: metres to the side for every metre down
        bool dropped, landed;

        public bool Ready => since >= RopeDown && since < leaves - 1f && riders.Count < Room;
        /// <summary>Metres from the ground to the bar.</summary>
        public float High => hover.y + ropeAt.y - ground.y;
        float GripAtGround => High - GripHigh;
        float Rise(int slot) => Mathf.Max(GripAtGround - TopGrip - slot * Apart, 1f);
        /// <summary>Seconds from taking the rope to the top.</summary>
        public float Climb(int slot) => Lift + Rise(slot) / UpSpeed + SpeedsUp;
        public float RideTime(int slot) => Climb(slot) + Flies;

        public static Helicopter Make(ExitZone exit)
        {
            var go = new GameObject("Helicopter");
            go.transform.SetParent(exit.transform.parent, false);
            var h = go.AddComponent<Helicopter>();
            h.exit = exit;
            h.ground = exit.RopeSpot;
            h.Build();
            h.Plan();
            h.Call(0f, RopeDown + Stays);
            return h;
        }

        /// <summary>It comes, or somebody just told you that it's already coming.</summary>
        public void Call(float since, float leaves)
        {
            (this.since, this.leaves) = (since, leaves);
            riders.Clear();
            dropped = since > Drops;
            landed = since > RopeDown;
            lean = leanSpeed = Vector2.zero;
            topSpeed = Vector3.zero;
            gameObject.SetActive(true);
            Fly(0f);
            topWas = Bar;
        }

        void Build()
        {
            var model = Instantiate(Resources.Load<GameObject>("Raid/helicopter"), transform, false).transform;
            Layers.Set(model.gameObject, Layers.People);                // not for the map's camera
            rotor = Looks.Part(model, "Rotor");
            tail = Looks.Part(model, "TailRotor");
            var bar = Looks.Part(model, "Rope");
            ropeAt = transform.InverseTransformPoint(bar.position);
            var look = bar.GetComponentInChildren<MeshRenderer>(true);
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
                if (r.sharedMaterials.Length > 0 && r.sharedMaterials[r.sharedMaterials.Length - 1] is Material m && m.name.StartsWith("Blades"))
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var line = new GameObject("Rope", typeof(MeshFilter), typeof(MeshRenderer)) { layer = Layers.People };
            line.transform.SetParent(transform.parent, false);
            line.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            rope = new Mesh { name = "Rope" };
            rope.MarkDynamic();
            line.GetComponent<MeshFilter>().sharedMesh = rope;
            line.GetComponent<MeshRenderer>().sharedMaterial = look.sharedMaterial;
            look.enabled = false;
            this.line = line;

            // the lamps every aircraft has: red on the left, green on the right, white behind, and a red one that blinks above and below
            Lamp(new Color(3f, 0.15f, 0.1f), new Vector3(-2.24f, 0.86f, -8.93f), 0.5f, false);
            Lamp(new Color(0.1f, 2.4f, 0.7f), new Vector3(2.24f, 0.86f, -8.93f), 0.5f, false);
            Lamp(new Color(2f, 2f, 1.8f), new Vector3(0f, 2.2f, -10.2f), 0.4f, false);
            Lamp(new Color(5f, 0.2f, 0.12f), new Vector3(0f, 3.45f, -9.5f), 1.1f, true);
            Lamp(new Color(5f, 0.2f, 0.12f), new Vector3(0f, -0.14f, -4.15f), 1.1f, true);
            var spot = Light(LightType.Spot, new Vector3(-0.32f, -0.16f, 3.95f), new Color(0.92f, 0.96f, 1f), 260f, 60f);
            spot.spotAngle = 34f;
            spot.innerSpotAngle = 12f;
            beam = spot.transform;
            Light(LightType.Point, new Vector3(0f, 1.35f, -0.5f), new Color(1f, 0.22f, 0.12f), 1.4f, 3.2f);

            far = Sfx.Loop(gameObject, "heli_far", 0f, 35f, 520f);
            near = Sfx.Loop(gameObject, "heli_near", 0f, 14f, 130f);
            winch = Sfx.Loop(line, "rope_winch", -10f, 3f, 40f);
            if (winch)
                winch.volume = 0f;
            Wash();
            eyes = new GameObject("Eyes").transform;
            eyes.SetParent(transform.parent, false);
        }

        GameObject line;
        Transform beam;

        void Lamp(Color color, Vector3 at, float size, bool blinks)
        {
            var q = Looks.Quad("Lamp", Looks.Glow(color), transform);
            q.gameObject.layer = Layers.People;
            q.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            q.transform.localPosition = at;
            q.transform.localScale = Vector3.one * size;
            lamps.Add((q.transform, blinks));
        }

        Light Light(LightType type, Vector3 at, Color color, float bright, float reach)
        {
            var l = new GameObject("Light").AddComponent<Light>();
            l.transform.SetParent(transform, false);
            l.transform.localPosition = at;
            l.type = type;
            l.color = color;
            l.intensity = bright;
            l.range = reach;
            l.shadows = LightShadows.None;
            return l;
        }

        void OnDestroy()
        {
            if (line)
                Destroy(line);
            if (eyes)
                Destroy(eyes.gameObject);
            Destroy(rope);
        }

        // ================================================================= where it flies
        /// <summary>The highest thing on this spot of the map.</summary>
        float Roof(Vector3 at) => Physics.Raycast(new Vector3(at.x, ground.y + 150f, at.z), Vector3.down, out var hit, 160f, 1 << Layers.World) ? hit.point.y : ground.y;

        /// <summary>Looks for the way in and out with the lowest roofs, and hangs high enough above everything the rotor could touch.</summary>
        void Plan()
        {
            var best = float.MaxValue;
            for (var yaw = 0; yaw < 360; yaw += 15)
            {
                var turn = Quaternion.Euler(0, yaw, 0);
                var at = ground - turn * new Vector3(ropeAt.x, 0, ropeAt.z);
                var high = ground.y;
                for (var i = 0; i < 12; i++)
                    foreach (var r in new[] { 5f, 10f })
                        high = Mathf.Max(high, Roof(at + Quaternion.Euler(0, i * 30, 0) * new Vector3(0, 0, r)));
                high = Mathf.Max(ground.y + Least, high + 3f);
                var over = 0f;                              // how much a roof on the way sticks up too far
                for (var d = 15f; d <= 150f; d += 9f)
                    foreach (var way in new[] { -1f, 1f })
                        foreach (var side in new[] { -6f, 6f })
                            over = Mathf.Max(over, Roof(at + turn * new Vector3(side, 0, way * d)) + 3f - high - Above(d));
                if (high + over * 1.5f >= best)
                    continue;
                best = high + over * 1.5f;
                heading = turn;
                hover = new Vector3(at.x, high + over, at.z);
            }
        }

        /// <summary>How much higher it is at this distance.</summary>
        static float Above(float d) => 38f * Calc.Smooth(0f, 140f, d);

        /// <summary>Metres still to go when there are this many seconds left.</summary>
        static float ToGo(float left) => left <= 0f ? 0f : left < BrakeTime ? 0.5f * Brakes * left * left : 0.5f * Brakes * BrakeTime * BrakeTime + Speed * (left - BrakeTime);

        void Fly(float dt)
        {
            float d, nose;
            var left = Arrives - since;
            var gone = Mathf.Max(0f, since - leaves);
            if (gone > 0f)
            {
                const float speedsUp = 3.4f, most = 30f;
                var until = most / speedsUp;
                d = gone < until ? 0.5f * speedsUp * gone * gone : 0.5f * most * until + most * (gone - until);
                if (eyes && riders.Exists(r => !r.body))        // with you on the rope it doesn't leave the city: it waits high above it behind the last screen
                    d = 210f * (1f - Mathf.Exp(-d / 210f));
                nose = -11f * Calc.Smooth(0f, 1.8f, gone) * (1f - 0.6f * Calc.Smooth(6f, 14f, gone));
            }
            else
            {
                d = -ToGo(left);
                nose = 13f * Calc.Smooth(0f, 2.2f, left) * (1f - Calc.Smooth(BrakeTime - 1.5f, BrakeTime + 0.8f, left)) - 7f * Calc.Smooth(BrakeTime - 0.5f, BrakeTime + 2f, left);
            }
            // it never hangs quite still
            var t = since;
            var drift = new Vector3(Mathf.Sin(t * 0.61f) + 0.5f * Mathf.Sin(t * 1.37f), 0.6f * Mathf.Sin(t * 0.83f + 1f), Mathf.Sin(t * 0.47f + 2f)) * 0.16f;
            transform.SetPositionAndRotation(hover + heading * new Vector3(0, 0, d) + Vector3.up * (Above(Mathf.Abs(d)) + 1.2f * Calc.Smooth(0f, 2f, gone)) + drift,
                heading * Quaternion.Euler(-nose + 0.7f * Mathf.Sin(t * 0.9f), 0f, 1.1f * Mathf.Sin(t * 0.7f)));
            if (rotor)
                rotor.Rotate(0f, 1548f * dt, 0f, Space.Self);
            if (tail)
                tail.Rotate(0f, 7140f * dt, 0f, Space.Self);
        }

        // ================================================================= the rope
        Vector3 Bar => transform.TransformPoint(ropeAt);

        /// <summary>Metres of it that are out.</summary>
        float Length
        {
            get
            {
                var all = High + Spare;
                if (since < RopeDown)
                {
                    var falls = Mathf.Max(0f, since - Drops);
                    return Mathf.Min(all, 5.2f * falls * falls);
                }
                var wind = Mathf.Max(0f, since - leaves + 1.5f) * 5f;
                var lowest = 1.2f;
                foreach (var r in riders)
                    lowest = Mathf.Max(lowest, Grip(r) + 3.2f);
                return Mathf.Max(all - wind, Mathf.Min(lowest, all));
            }
        }

        /// <summary>How far below the bar this one's hands are.</summary>
        float Grip(Rider r) => GripAtGround - r.up;

        /// <summary>A point of the rope, this many metres below the bar.</summary>
        Vector3 Along(float s)
        {
            var at = Bar + Vector3.down * s + new Vector3(lean.x, 0, lean.y) * s;
            if (since < RopeDown + 1.5f)                    // still uncoiling
            {
                var wild = 1f - Calc.Smooth(Drops, RopeDown + 1.2f, since);
                var a = s * 2.4f - since * 7f;
                at += new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a * 0.8f)) * (0.34f * wild * Mathf.Min(s * 0.3f, 1f));
            }
            var floor = ground.y + Thick;
            if (at.y >= floor || since > leaves + 1f)
                return at;
            // what's left over lies on the ground in loops
            var over = (floor - at.y) / Spare;
            var round = over * 11f;
            return new Vector3(ground.x, floor, ground.z) + new Vector3(Mathf.Cos(round) - 1f, 0, Mathf.Sin(round)) * (0.26f + 0.10f * over) + Vector3.up * (0.035f * Mathf.Max(0f, over - 0.5f));
        }

        const int Rings = 56, Sides = 7;
        readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
        readonly List<Vector4> tangents = new List<Vector4>();
        readonly List<Vector2> uv = new List<Vector2>();
        int[] faces;

        void DrawRope()
        {
            var length = Length;
            line.SetActive(length > 0.1f);
            if (length <= 0.1f)
                return;
            points.Clear();
            normals.Clear();
            tangents.Clear();
            uv.Clear();
            var wound = 0f;
            foreach (var r in riders)
                wound = Mathf.Max(wound, r.up);
            var hangs = Mathf.Min(length, High);
            var side = transform.right;
            var before = Along(0f);
            for (var i = 0; i <= Rings; i++)
            {
                // more pieces for the loops on the ground
                var s = i <= Rings / 2 ? hangs * i / (Rings / 2f) : hangs + (length - hangs) * (i - Rings / 2) / (Rings / 2f);
                var at = Along(s);
                var next = Along(s + 0.05f);
                var way = (next - at).sqrMagnitude > 1e-6f ? (next - at).normalized : (at - before).normalized;
                before = at;
                side = (side - way * Vector3.Dot(side, way)).normalized;
                var other = Vector3.Cross(way, side);
                for (var k = 0; k <= Sides; k++)
                {
                    var a = k * Calc.Tau / Sides;
                    var n = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                    points.Add(at + n * Thick);
                    normals.Add(n);
                    var along = other * Mathf.Cos(a) - side * Mathf.Sin(a);
                    tangents.Add(new Vector4(along.x, along.y, along.z, -1f));
                    uv.Add(new Vector2((float)k / Sides, (s - length - wound) * 4f));
                }
            }
            if (faces == null)
            {
                faces = new int[Rings * Sides * 6];
                var f = 0;
                for (var i = 0; i < Rings; i++)
                    for (var k = 0; k < Sides; k++)
                    {
                        int a = i * (Sides + 1) + k, b = a + Sides + 1;
                        foreach (var p in new[] { a, a + 1, b, b, a + 1, b + 1 })
                            faces[f++] = p;
                    }
            }
            rope.Clear();
            rope.SetVertices(points);
            rope.SetNormals(normals);
            rope.SetTangents(tangents);
            rope.SetUVs(0, uv);
            rope.SetTriangles(faces, 0);
            rope.RecalculateBounds();
        }

        /// <summary>It swings like the pendulum it is, and trails behind when the helicopter flies.</summary>
        void SwingRope(float dt)
        {
            var top = Bar;
            var speed = (top - topWas) / dt;
            topWas = top;
            if ((speed - topSpeed).magnitude > 40f)
                topSpeed = speed;                       // it has just come to life
            var push = (speed - topSpeed) / dt;
            topSpeed = Vector3.Lerp(topSpeed, speed, Calc.Toward(6f, dt));
            var length = Mathf.Max(Length * 0.7f, 5f);
            // with its end on the ground it can't swing much
            var held = since > RopeDown && since < leaves + 1f && riders.Count == 0 ? 3f : 1f;
            var trails = Vector2.ClampMagnitude(new Vector2(speed.x, speed.z) * -0.011f, 0.4f);
            var pull = Vector2.ClampMagnitude(new Vector2(push.x, push.z), 6f);
            leanSpeed += ((trails - lean) * (9.8f * held / length) - pull * (0.10f / length) - leanSpeed * (0.55f * held)) * dt;
            lean = Vector2.ClampMagnitude(lean + leanSpeed * dt, 0.5f);
        }

        // ================================================================= whoever is on it
        /// <param name="body">null: you</param>
        public Rider Take(int id, Soldier body, float from, int slot, Vector3 stood)
        {
            var to = ground - stood;
            var r = new Rider { id = id, body = body, from = from, slot = slot, stood = stood, t = Mathf.Max(0f, since - from), ends = from + RideTime(slot) };
            r.yaw = to.x * to.x + to.z * to.z > 0.04f ? Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg : body ? body.transform.eulerAngles.y : 0f;
            riders.Add(r);
            Hang(r);
            if (body)
                body.rope = r;
            return r;
        }

        public void LetGo(int id)
        {
            foreach (var r in riders)
                if (r.id == id && r.body)
                    r.body.rope = null;
            riders.RemoveAll(r => r.id == id);
        }

        float Up(Rider r)
        {
            var most = Rise(r.slot);
            var t = Mathf.Max(0f, r.t - Lift);
            var end = most / UpSpeed + SpeedsUp;
            if (t >= end)
                return most;
            if (t < SpeedsUp)
                return 0.5f * UpSpeed / SpeedsUp * t * t;
            if (t > end - SpeedsUp)
                return most - 0.5f * UpSpeed / SpeedsUp * (end - t) * (end - t);
            return UpSpeed * (t - SpeedsUp * 0.5f);
        }

        void Hang(Rider r)
        {
            r.up = Up(r);
            var s = Grip(r);
            var hand = Along(s);
            var rope = (Along(s - 0.5f) - Along(s + 0.5f)).normalized;
            var off = Calc.Smooth(Lift, Lift + 1.5f, r.t);
            var yaw = r.yaw + off * (16f * Mathf.Sin((r.t - Lift) * 0.8f) + 5f * Mathf.Sin(r.t * 1.9f));
            r.turn = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, rope), off) * Quaternion.Euler(0, yaw, 0);
            r.at = hand - r.turn * (new Vector3(0, GripHigh, GripAhead) * r.tall);
            if (off <= 0f)
                r.at.y = Mathf.Max(r.at.y, ground.y);
            r.at = Vector3.Lerp(r.stood, r.at, Calc.Smooth(0f, SwingsIn, r.t));
        }

        // ================================================================= the wind under it
        void Wash()
        {
            var go = new GameObject("Dust") { layer = Layers.People };
            go.transform.SetParent(line.transform.parent, false);
            dust = go.AddComponent<ParticleSystem>();
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = dust.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 9f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.6f, 3.4f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Calc.Tau);
            main.maxParticles = 70;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var shape = dust.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 2.5f;
            shape.rotation = new Vector3(90, 0, 0);
            var limit = dust.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 2f;
            limit.dampen = 0.06f;
            var grow = dust.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(1f, 1f)));
            var fade = dust.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            var brown = new Color(0.30f, 0.28f, 0.25f);
            g.SetKeys(new[] { new GradientColorKey(brown, 0f), new GradientColorKey(brown, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.13f, 0.2f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Looks.Smoke;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var emission = dust.emission;
            emission.rateOverTime = 0f;
            go.transform.position = ground + Vector3.up * 0.25f;
            dust.Play();
        }

        /// <summary>0..1: how hard it blows on the ground.</summary>
        public float Wind => Calc.Smooth(Arrives - 5f, Arrives, since) * (1f - Calc.Smooth(leaves + 1f, leaves + 5f, since));

        // ================================================================= every frame
        void Update()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f)
                return;
            since += dt;
            if (since > leaves + Leaving && !riders.Exists(r => !r.body))
            {
                gameObject.SetActive(false);
                return;
            }
            Fly(dt);
            SwingRope(dt);
            var pulls = false;
            riders.RemoveAll(r => r.body is object && !r.body);
            foreach (var r in riders)
            {
                var was = r.t;
                r.t = since - r.from;
                if (was < 0.42f && r.t >= 0.42f)
                    Sfx.PlayAt("rope_grab", r.at + Vector3.up * GripHigh, -3f, Random.Range(0.94f, 1.06f));
                if (was <= 0.02f && r.t > 0f)
                    Sfx.PlayAt("gun_sling", r.at + Vector3.up * 1.3f, -5f, Random.Range(0.95f, 1.05f));
                Hang(r);
                pulls |= r.t > Lift && r.t < Climb(r.slot);
            }
            if (winch)
                winch.volume = Mathf.MoveTowards(winch.volume, pulls ? Calc.Loudness(-9f) : 0f, dt * 1.5f);
            if (!dropped && since > Drops)
            {
                dropped = true;
                Sfx.PlayAt("rope_drop", ground + Vector3.up * 3f, 0f);
            }
            if (!landed && Length >= High)
            {
                landed = true;
                Fx.GroundHit(ground, 0.5f);
            }
            DrawRope();
            var wind = Wind;
            var emission = dust.emission;
            emission.rateOverTime = 34f * wind;
            exit.Blow(wind);
            foreach (var (lamp, blinks) in lamps)
                lamp.gameObject.SetActive(!blinks || Mathf.Repeat(since, 1.25f) < 0.12f);
            var cam = Camera.main;
            if (cam)
                foreach (var (lamp, _) in lamps)
                    lamp.rotation = Quaternion.LookRotation(lamp.position - cam.transform.position);
            beam.rotation = Quaternion.LookRotation(ground + Vector3.up * 0.5f - beam.position);
        }

        void OnDisable()
        {
            if (line)
                line.SetActive(false);
            if (exit)
                exit.Blow(0f);
            if (dust)
            {
                var emission = dust.emission;
                emission.rateOverTime = 0f;
            }
        }
    }
}
