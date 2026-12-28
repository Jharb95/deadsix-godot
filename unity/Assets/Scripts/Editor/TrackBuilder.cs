using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static DeadSix.Editing.Pieces;

namespace DeadSix.Editing
{
    /// <summary>
    /// Builds the lot outside the garage doors, to try the cars on: a round with a slalom, bends, gates that jump from side to side and a
    /// box to stop in, a circle in the middle and a ramp. The sizes are those of real cone races (SCCA course design guide): five slalom
    /// cones 18 m apart, bends of 14 m, gates 6.4 m wide, and more than 7.6 m between the course and anything hard.
    ///
    /// Everything stands in the directions of "Test track": z = metres away from the garage's front wall, x to the left when you look at the garage.
    /// </summary>
    static class TrackBuilder
    {
        const float Half = 65f, Deep = 130f, Fence = 3f;        // the lot: half as wide as, as deep as, and how high its wall is
        const float Left = -12f, Right = 22f, High = 6.5f;      // the front of the building
        public const float Door = 1.5f, DoorHigh = 2.7f;        // the holes for the doors: half as wide as, and as high as

        static Transform track;
        static System.Random dice;

        /// <param name="front">how far the garage's front is from its middle, on the outside</param>
        /// <param name="doors">where the doors are, from its middle to the right as you look out of them</param>
        public static void Put(Garage garage, float front, float[] doors)
        {
            foreach (var old in garage.transform.Cast<Transform>().Where(t => t.name == "Test track" || t.name == "Test track ground").ToArray())
                Object.DestroyImmediate(old.gameObject);
            dice = new System.Random(6);
            track = New(garage.transform, "Test track", front);
            garage.track = track.gameObject.AddComponent<TestTrack>();
            Ground(New(garage.transform, "Test track ground", front));
            Lot();
            Front(doors.Select(x => -x).OrderBy(x => x).ToArray());
            Course();
            Around();
            Lamps();
            Mirror();
            if (!RenderSettings.skybox)                         // you can't see it from indoors
                RenderSettings.skybox = Material("City sky", "DeadSix/CitySky");
        }

        static Transform New(Transform on, string name, float front)
        {
            var t = Group(on, name);
            t.localPosition = new Vector3(0, 0, -front);
            t.localRotation = Quaternion.Euler(0, 180, 0);
            return t;
        }

        static Transform Group(Transform on, string name, Vector3 at = default, float yaw = 0f)
        {
            var g = new GameObject(name).transform;
            g.SetParent(on, false);
            g.localPosition = at;
            g.localRotation = Quaternion.Euler(0, yaw, 0);
            return g;
        }

        /// <summary>What you drive on and what keeps you in. Always there, also while the rest isn't: a car may be parked on it.</summary>
        static void Ground(Transform on)
        {
            void Solid(Vector3 at, Vector3 size)
            {
                var c = on.gameObject.AddComponent<BoxCollider>();
                (c.center, c.size) = (at, size);
            }
            const float tall = 60f;
            Solid(new Vector3(0, -0.5f, Deep / 2), new Vector3(Half * 2 + 4, 1f, Deep));
            foreach (var side in new[] { -1f, 1f })
                Solid(new Vector3(side * (Half + 0.5f), tall / 2, Deep / 2), new Vector3(1f, tall, Deep + 2));
            Solid(new Vector3(0, tall / 2, Deep + 0.5f), new Vector3(Half * 2, tall, 1f));
            Solid(new Vector3(0, High + tall / 2, -0.5f), new Vector3(Half * 2, tall, 1f));             // above the building, for cars that fly
        }

        static Material Paint => Plain("Track paint", new Color(0.74f, 0.74f, 0.71f), 0f, 0.35f);
        static Material Yellow => Plain("Garage line", new Color(0.75f, 0.58f, 0.08f), 0f, 0.3f);
        static Material Concrete => Surface("Downtown concrete", "concrete", 0.2f);
        static Material Steel => Plain("Garage steel", new Color(0.16f, 0.17f, 0.18f), 0.5f, 0.4f);

        // ================================================================= the lot
        const float Apron = 5f;

        static void Lot()
        {
            var ground = Group(track, "Lot");
            Material asphalt = Surface("Downtown asphalt", "asphalt", 0.2f), concrete = Concrete;
            void Flat(string name, Material look, float x0, float x1, float z0, float z1, float tile)
            {
                var at = new Vector3((x0 + x1) / 2, -0.1f, (z0 + z1) / 2);
                Box(ground, name, look, at, new Vector3(x1 - x0, 0.2f, z1 - z0), tile, false, at).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            Flat("Concrete", concrete, Left, Right, 0, Apron, 4f);
            Flat("Asphalt", asphalt, -Half, Left, 0, Apron, 2.7f);
            Flat("Asphalt", asphalt, Right, Half, 0, Apron, 2.7f);
            Flat("Asphalt", asphalt, -Half, Half, Apron, Deep, 2.7f);
            // a wall of concrete slabs around it, with posts
            var fence = Group(track, "Wall around it");
            void Slabs(Vector3 from, Vector3 to, bool first = true, bool last = true)
            {
                var along = to - from;
                var n = Mathf.Max(1, Mathf.RoundToInt(along.magnitude / 6.5f));
                var turn = Quaternion.LookRotation(along);
                for (var i = 0; i <= n; i++)
                {
                    if ((i > 0 || first) && (i < n || last))    // the corners already have theirs
                        Box(fence, "Post", concrete, from + along * i / n + Vector3.up * (Fence + 0.1f) / 2, new Vector3(0.36f, Fence + 0.1f, 0.36f), 4f, false).localRotation = turn;
                    if (i == n)
                        break;
                    var slab = Box(fence, "Slab", concrete, from + along * (i + 0.5f) / n + Vector3.up * Fence / 2, new Vector3(0.2f, Fence, along.magnitude / n - 0.36f), 4f, false, new Vector3(0, i * 1.3f, i * 2.1f));
                    slab.localRotation = turn;
                }
            }
            const float mid = Half + 0.12f;
            Slabs(new Vector3(-mid, 0, 0.12f), new Vector3(-mid, 0, Deep + 0.12f));
            Slabs(new Vector3(mid, 0, 0.12f), new Vector3(mid, 0, Deep + 0.12f));
            Slabs(new Vector3(-mid, 0, Deep + 0.12f), new Vector3(mid, 0, Deep + 0.12f), false, false);
            Slabs(new Vector3(-mid, 0, 0.12f), new Vector3(Left - 0.2f, 0, 0.12f), false);
            Slabs(new Vector3(Right + 0.2f, 0, 0.12f), new Vector3(mid, 0, 0.12f), true, false);
            foreach (var (x0, x1) in new[] { (-mid, Left), (Right, mid) })             // what you bump into there; the other sides belong to the ground
            {
                var c = fence.gameObject.AddComponent<BoxCollider>();
                (c.center, c.size) = (new Vector3((x0 + x1) / 2, High / 2, -0.38f), new Vector3(x1 - x0, High, 1f));
            }
        }

        // ================================================================= the building
        /// <summary>The front of the building the garage is in, with a hole for every door, and enough of a roof to hide that there's no more of it.</summary>
        static void Front(float[] doors)
        {
            var on = Group(track, "Front");
            Material brick = Surface("Downtown brick", "brick", 0.15f), concrete = Concrete, steel = Steel;
            const float near = 0.02f, thick = 0.22f, plinth = 0.45f;
            void Wall(string name, Material look, float x0, float x1, float y0, float y1, float out_ = 0f, float tile = 2f)
            {
                if (x1 - x0 < 0.01f)
                    return;
                var at = new Vector3((x0 + x1) / 2, (y0 + y1) / 2, near + (thick + out_) / 2);
                Box(on, name, look, at, new Vector3(x1 - x0, y1 - y0, thick + out_), tile, true, at);
            }
            var x = Left;
            foreach (var d in doors.Where(d => d - Door > Left && d + Door < Right))
            {
                Wall("Plinth", concrete, x, d - Door, 0, plinth, 0.03f, 4f);
                Wall("Wall", brick, x, d - Door, plinth, DoorHigh);
                x = d + Door;
            }
            Wall("Plinth", concrete, x, Right, 0, plinth, 0.03f, 4f);
            Wall("Wall", brick, x, Right, plinth, DoorHigh);
            Wall("Wall", brick, Left, Right, DoorHigh, High);
            Box(on, "Coping", concrete, new Vector3((Left + Right) / 2, High + 0.06f, near + thick / 2), new Vector3(Right - Left + 0.12f, 0.12f, thick + 0.14f), 4f, false);
            Box(on, "Roof", concrete, new Vector3((Left + Right) / 2, High - 0.6f, -7f), new Vector3(Right - Left - 0.4f, 0.2f, 14f), 4f, false);
            foreach (var side in new[] { Left + 0.1f, Right - 0.1f })
                Box(on, "Side", brick, new Vector3(side, High / 2, -7f), new Vector3(0.2f, High, 14f), 2f, false);
            Material glass = Plain("Garage window", new Color(0.035f, 0.05f, 0.07f), 0.1f, 0.94f), lit = Lit("Track lamp", new Color(1f, 0.93f, 0.80f), 6f);
            foreach (var d in doors)
            {
                var hole = Group(on, "Door frame", new Vector3(d, 0, 0));       // steel all the way through the wall
                foreach (var side in new[] { -1f, 1f })
                    Box(hole, "Side", steel, new Vector3(side * (Door - 0.006f), DoorHigh / 2, -0.02f), new Vector3(0.012f, DoorHigh, 0.53f), 1f, false);
                Box(hole, "Top", steel, new Vector3(0, DoorHigh - 0.006f, -0.02f), new Vector3(Door * 2 - 0.024f, 0.012f, 0.53f), 1f, false);
            }
            foreach (var d in doors.Concat(new[] { Left + 2.5f, Right - 2.5f }))
            {
                var lamp = Group(on, "Wall lamp", new Vector3(d, 3.35f, near + thick));
                Box(lamp, "Housing", steel, new Vector3(0, 0, 0.09f), new Vector3(0.34f, 0.20f, 0.18f), 1f, false);
                Box(lamp, "Glass", lit, new Vector3(0, -0.105f, 0.10f), new Vector3(0.28f, 0.012f, 0.13f), 1f, false);
                Shine(lamp, new Vector3(0, -0.3f, 0.75f), Quaternion.identity, new Color(1f, 0.86f, 0.66f), 9f, 13f);
            }
            for (var i = 0; i < 7; i++)                         // the windows of the floor above
            {
                var w = Group(on, "Window", new Vector3(Left + 2.9f + i * (Right - Left - 5.8f) / 6f, 4.75f, near + thick));
                Box(w, "Glass", glass, new Vector3(0, 0, 0.012f), new Vector3(2.5f, 1.5f, 0.02f), 1f, false);
                foreach (var y in new[] { -0.75f, 0f, 0.75f })
                    Box(w, "Bar", steel, new Vector3(0, y, 0.025f), new Vector3(2.58f, 0.055f, 0.05f), 1f, false);
                for (var k = -2; k <= 2; k++)
                    Box(w, "Bar", steel, new Vector3(k * 0.625f, 0, 0.022f), new Vector3(0.045f, 1.5f, 0.04f), 1f, false);
                Box(w, "Sill", concrete, new Vector3(0, -0.83f, 0.06f), new Vector3(2.8f, 0.09f, 0.16f), 4f, false);
            }
        }

        // ================================================================= the course
        static void Course()
        {
            var on = Group(track, "Course");
            var paint = Group(on, "Paint");
            const float lane = 3.2f;                            // half a gate
            void Line(float x, float z, float wide, float deep, float yaw = 0f, Material look = null)
            {
                var b = Box(paint, "Line", look ? look : Paint, new Vector3(x, 0.002f, z), new Vector3(wide, 0.004f, deep), 1f, false);
                b.localRotation = Quaternion.Euler(0, yaw, 0);
                b.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            void Arrow(float x, float z, float yaw)
            {
                var a = Quaternion.Euler(0, yaw, 0);
                void Bit(float px, float pz, float wide, float deep, float turn)
                {
                    var p = a * new Vector3(px, 0, pz);
                    Line(x + p.x, z + p.z, wide, deep, yaw + turn);
                }
                Bit(0, -0.4f, 0.22f, 2.6f, 0);
                Bit(-0.42f, 0.62f, 0.22f, 1.5f, 35);
                Bit(0.42f, 0.62f, 0.22f, 1.5f, -35);
            }
            void Gate(float x, float z, float yaw = 0f)
            {
                var side = Quaternion.Euler(0, yaw, 0) * Vector3.right * lane;
                Cone(on, x - side.x, z - side.z);
                Cone(on, x + side.x, z + side.z);
            }

            // from the doors to the start
            Arrow(12, 12, 90);
            Arrow(28, 12, 90);
            // the start: a checkered line between two short rows of cones
            const float slalom = 45f, back = -45f, start = 14f;
            for (var i = 0; i < 12; i++)
                for (var k = 0; k < 2; k++)
                    if ((i + k) % 2 == 0)
                        Line(slalom - lane + 0.27f + i * 0.533f, start + k * 0.533f, 0.533f, 0.533f);
            foreach (var z in new[] { start - 4f, start, start + 4f })
                Gate(slalom, z);
            // the slalom, with a lying cone at the first one that points to the side where you pass it
            for (var i = 0; i < 5; i++)
                Cone(on, slalom, 32 + i * 18);
            Pointer(on, slalom + 1.1f, 32, -90);
            // two bends of 14 m with a straight in between, along the far wall
            const float bend = 14f, far = 104f;
            foreach (var side in new[] { 1f, -1f })
            {
                var middle = new Vector3(side * (slalom - bend), 0, far);
                Vector3 On(float a, float r) => middle + new Vector3(side * Mathf.Cos(a * Mathf.Deg2Rad), 0, Mathf.Sin(a * Mathf.Deg2Rad)) * r;
                for (var a = 0; a <= 90; a += 15)
                {
                    var p = On(a, bend + lane + 0.4f);
                    Cone(on, p.x, p.z);
                }
                foreach (var a in new[] { 0f, 30f, 60f, 90f })
                {
                    var p = On(a, bend - lane);
                    Cone(on, p.x, p.z);
                }
                foreach (var a in new[] { 15f, 45f, 75f })          // they lie on the inside and point out at the way
                {
                    var p = On(a, bend - lane);
                    Pointer(on, p.x, p.z, Mathf.Atan2(p.x - middle.x, p.z - middle.z) * Mathf.Rad2Deg);
                }
            }
            foreach (var x in new[] { 14f, 0f, -14f })
                Gate(x, far + bend, 90);
            Arrow(7, far + bend, -90);
            // back: from side to side
            foreach (var (x, z) in new[] { (back - 2.6f, 88f), (back + 2.6f, 68f), (back - 2.6f, 48f), (back, 32f) })
                Gate(x, z);
            // and stop in the box
            const float box0 = 12f, box1 = 24f;
            for (var z = box0; z <= box1; z += 3f)
                Gate(back, z);
            foreach (var side in new[] { -1f, 1f })
                Line(back + side * (lane - 0.5f), (box0 + box1) / 2, 0.12f, box1 - box0, 0, Yellow);
            Line(back, box0, lane * 2 - 1.2f, 0.4f);
            Line(back, box1, lane * 2 - 1.2f, 0.12f, 0, Yellow);
            Arrow(-28, 12, 90);

            // the circle: 15 m across inside, and a lane of 6 m around it
            const float cx = 16f, cz = 60f, inner = 7.6f, outer = 13.8f;
            for (var i = 0; i < 14; i++)
            {
                var a = i * Calc.Tau / 14;
                Cone(on, cx + Mathf.Sin(a) * inner, cz + Mathf.Cos(a) * inner);
            }
            for (var i = 0; i < 20; i++)
            {
                if (i == 10 || i == 0)
                    continue;                                   // the way in and out
                var a = i * Calc.Tau / 20;
                Cone(on, cx + Mathf.Sin(a) * outer, cz + Mathf.Cos(a) * outer);
            }
            foreach (var r in new[] { inner + 0.45f, outer - 0.45f })
                Ring(paint, new Vector3(cx, 0.004f, cz), r - 0.05f, r + 0.05f);

            // the jump, with a line every 5 m behind it
            const float jx = -16f, jz = 44f;
            for (var z = 16f; z <= jz - 6f; z += 5.5f)
                Gate(jx, z);
            var ramp = new GameObject("Jump ramp").AddComponent<JumpRamp>().transform;
            ramp.SetParent(on, false);
            ramp.localPosition = new Vector3(jx, 0, jz);
            for (var i = 1; i <= 8; i++)
                Line(jx, jz + JumpRamp.size.z / 2f + i * 5f, i % 2 == 0 ? 6f : 3f, i % 2 == 0 ? 0.2f : 0.12f, 0, i % 2 == 0 ? Paint : Yellow);
        }

        static void Cone(Transform on, float x, float z) => Loose(on, "Props/TrafficCone_1", new Vector3(x, 0, z), Quaternion.Euler(0, (float)dice.NextDouble() * 360f, 0), 3f);

        /// <summary>A cone lying down, its tip to yaw. That's how a cone race shows the way.</summary>
        static void Pointer(Transform on, float x, float z, float yaw) =>
            Loose(on, "Props/TrafficCone_1", new Vector3(x, 0.178f, z) - Quaternion.Euler(0, yaw, 0) * Vector3.forward * 0.35f, Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(101.5f, 0, 0), 3f);

        /// <summary>Something a car sends flying.</summary>
        static void Loose(Transform on, string model, Vector3 at, Quaternion turn, float weight)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Resources.Load<GameObject>(model));
            go.transform.SetParent(on, false);
            go.transform.localPosition = at;
            go.transform.localRotation = turn;
            var all = Looks.Size(go.transform, go.transform).size;
            BoxCollider foot = go.AddComponent<BoxCollider>(), body = go.AddComponent<BoxCollider>();
            (foot.center, foot.size) = (new Vector3(0, 0.03f, 0), new Vector3(all.x, 0.06f, all.z));
            (body.center, body.size) = (new Vector3(0, all.y / 2 + 0.03f, 0), new Vector3(all.x * 0.42f, all.y - 0.06f, all.z * 0.42f));
            var b = go.AddComponent<Rigidbody>();
            b.mass = weight;
            b.angularDamping = 0.6f;
            b.interpolation = RigidbodyInterpolation.Interpolate;
            go.AddComponent<KnockOver>();
            Layers.Set(go, Layers.Loose);
        }

        static void Ring(Transform on, Vector3 at, float inner, float outer)
        {
            const int n = 96;
            var points = new Vector3[n * 2 + 2];
            var normals = new Vector3[points.Length];
            var uvs = new Vector2[points.Length];
            var faces = new List<int>();
            for (var i = 0; i <= n; i++)
            {
                var way = new Vector3(Mathf.Sin(i * Calc.Tau / n), 0, Mathf.Cos(i * Calc.Tau / n));
                (points[i * 2], points[i * 2 + 1]) = (way * inner, way * outer);
                normals[i * 2] = normals[i * 2 + 1] = Vector3.up;
                (uvs[i * 2], uvs[i * 2 + 1]) = (new Vector2(i, 0), new Vector2(i, 1));
                if (i < n)
                    faces.AddRange(new[] { i * 2, i * 2 + 1, i * 2 + 3, i * 2, i * 2 + 3, i * 2 + 2 });
            }
            var mesh = new Mesh { name = "Ring", vertices = points, normals = normals, uv = uvs, triangles = faces.ToArray() };
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            var r = new GameObject("Circle", typeof(MeshFilter), typeof(MeshRenderer)).GetComponent<MeshRenderer>();
            r.transform.SetParent(on, false);
            r.transform.localPosition = at;
            r.GetComponent<MeshFilter>().sharedMesh = mesh;
            r.sharedMaterial = Paint;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ================================================================= what stands around
        static Transform Thing(Transform on, string model, float x, float y, float z, float yaw, bool solid = true)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Resources.Load<GameObject>(model));
            go.transform.SetParent(on, false);
            go.transform.localPosition = new Vector3(x, y, z);
            go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            if (solid)
            {
                var box = Looks.Size(go.transform, go.transform);
                var c = go.AddComponent<BoxCollider>();
                (c.center, c.size) = (box.center, box.size);
            }
            return go.transform;
        }

        static void Around()
        {
            var on = Group(track, "Things");
            const float side = Half - 1.6f;
            Thing(on, "Props/Container_Red", side, 0, 46, 90);
            Thing(on, "Props/Container_Green", side, 0, 52.4f, 91);
            Thing(on, "Props/Container_Green", side, 2.59f, 47, 89);
            Thing(on, "Props/Container_Green", -side, 0, 70, 90);
            Thing(on, "Props/Container_Red", -side, 0, 76.5f, 88);
            Thing(on, "Props/Container_Red", -51, 0, Deep - 1.6f, 1);
            foreach (var x in new[] { -8.6f, -7.8f, -8.1f })       // next to the garage
                Thing(on, "Props/Wheels_Stack", x, 0, x < -8.3f ? 1f : x < -8f ? 1.7f : 0.95f, x * 70f);
            Thing(on, "Props/Barrel", 9.3f, 0, 0.75f, 20);
            Thing(on, "Props/Barrel", 10f, 0, 0.8f, 130);
            Thing(on, "Props/Pallet", 13f, 0, 1.2f, 4);
            Thing(on, "Props/Pallet", 13.03f, 0.13f, 1.18f, -3, false);
            foreach (var x in new[] { -24f, -22.8f, 34f, 35.2f, 36.4f })
                Loose(on, "Props/PlasticBarrier", new Vector3(x, 0, 2.2f), Quaternion.Euler(0, (float)dice.NextDouble() * 8f, 0), 14f);
            for (var i = 0; i < 5; i++)                         // orange and white plastic, where you'd go straight on after the slalom and the far bend
            {
                Loose(on, "Props/PlasticBarrier", new Vector3(41.6f + i * 1.12f, 0, Deep - 3.2f), Quaternion.identity, 14f);
                Loose(on, "Props/PlasticBarrier", new Vector3(-41.6f - i * 1.12f, 0, Deep - 3.2f), Quaternion.identity, 14f);
            }
            // houses behind the wall. You can't get there, so they aren't solid
            var town = Group(track, "Houses behind it");
            void House(string model, float x, float z, float yaw)
            {
                var from = DowntownBuilder.Model(model);
                if (!from)
                    return;
                var h = (GameObject)PrefabUtility.InstantiatePrefab(from);
                h.transform.SetParent(town, false);
                h.transform.localPosition = new Vector3(x, 0, z);
                h.transform.localRotation = Quaternion.Euler(0, yaw, 0);
                foreach (var r in h.GetComponentsInChildren<Renderer>())
                    r.shadowCastingMode = ShadowCastingMode.Off;
            }
            House("Building_Large_2", -52, Deep + 12, 180);
            House("Building_Small_1", -24, Deep + 13, 180);
            House("Building_Medium_2_001", 2, Deep + 12, 180);
            House("Building_Large_2", 28, Deep + 14, 180);
            House("Building_Small_1", 53, Deep + 12, 180);
            House("Building_Medium_2_001", Half + 13, 28, -90);
            House("Building_Large_2", Half + 14, 82, -90);
            House("Building_Large_2", -Half - 14, 36, 90);
            House("Building_Medium_2_001", -Half - 13, 92, 90);
        }

        // ================================================================= light
        static Material Lit(string name, Color color, float bright)
        {
            var m = Plain(name, color, 0f, 0.5f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * bright);
            return m;
        }

        static void Shine(Transform on, Vector3 at, Quaternion way, Color color, float bright, float reach, float angle = 0f)
        {
            var l = new GameObject("Light").AddComponent<Light>();
            l.transform.SetParent(on, false);
            l.transform.localPosition = at;
            l.transform.localRotation = way;
            l.type = angle > 0f ? LightType.Spot : LightType.Point;
            if (angle > 0f)
                (l.spotAngle, l.innerSpotAngle) = (angle, angle * 0.4f);
            l.color = color;
            l.intensity = bright;
            l.range = reach;
            l.shadows = LightShadows.None;
        }

        static void Lamps()
        {
            var on = Group(track, "Lamps");
            // the moon as over The Trenches. It's here so that it doesn't shine into the hideout
            var moon = new GameObject("Moon").AddComponent<Light>();
            moon.transform.SetParent(on, false);
            moon.type = LightType.Directional;
            moon.color = new Color(0.62f, 0.74f, 1f);
            moon.intensity = 0.32f;
            moon.shadows = LightShadows.Soft;
            moon.transform.rotation = Quaternion.Euler(48, 148, 0);
            var warm = new Color(1f, 0.80f, 0.55f);
            void Street(float x, float z, float yaw)
            {
                var pole = Group(on, "Street light", new Vector3(x, 0, z), yaw);
                Thing(pole, "Props/StreetLights", 0, 0, 0, 0, false);
                var c = pole.gameObject.AddComponent<BoxCollider>();
                (c.center, c.size) = (new Vector3(0, 3f, 0), new Vector3(0.24f, 6f, 0.24f));
                Shine(pole, new Vector3(0, 6.3f, 2.4f), Quaternion.Euler(80, 0, 0), warm, 60f, 30f, 150f);
            }
            foreach (var z in new[] { 18f, 45f, 72f, 99f })
            {
                Street(Half - 0.6f, z - 3f, -90);
                Street(-Half + 0.6f, z, 90);
            }
            foreach (var x in new[] { -38f, -13f, 13f, 38f })
                Street(x, Deep - 0.6f, 180);
            // four tall masts light the middle
            Material steel = Plain("Lamp post", new Color(0.42f, 0.44f, 0.46f), 0.7f, 0.45f), lit = Lit("Track floodlight", new Color(0.93f, 0.96f, 1f), 9f);
            foreach (var (x, z, toX, toZ) in new[] { (Half - 1.2f, 5f, 4f, 62f), (-Half + 1.2f, 5f, -4f, 62f), (Half - 1.2f, Deep - 1.2f, 4f, 62f), (-Half + 1.2f, Deep - 1.2f, -4f, 62f) })
            {
                const float tall = 16f;
                var mast = Group(on, "Floodlight", new Vector3(x, 0, z), Mathf.Atan2(toX - x, toZ - z) * Mathf.Rad2Deg);
                var pole = new GameObject("Mast", typeof(MeshFilter), typeof(MeshRenderer)).GetComponent<MeshRenderer>();
                pole.transform.SetParent(mast, false);
                pole.transform.localRotation = Quaternion.Euler(-90, 0, 0);
                pole.GetComponent<MeshFilter>().sharedMesh = Shapes.Tube(0f, tall, 0.19f, 0.09f, 16);
                pole.sharedMaterial = steel;
                Box(mast, "Foot", Concrete, new Vector3(0, 0.2f, 0), new Vector3(0.8f, 0.4f, 0.8f), 4f, false);
                Box(mast, "Beam", steel, new Vector3(0, tall - 0.1f, 0.12f), new Vector3(2.6f, 0.1f, 0.1f), 1f, false);
                for (var i = -1; i <= 1; i++)
                {
                    var head = Group(mast, "Lamp", new Vector3(i * 0.95f, tall + 0.18f, 0.24f));
                    head.localRotation = Quaternion.Euler(24, i * 14f, 0);
                    Box(head, "Housing", steel, Vector3.zero, new Vector3(0.72f, 0.46f, 0.14f), 1f, false);
                    Box(head, "Glass", lit, new Vector3(0, 0, 0.075f), new Vector3(0.64f, 0.38f, 0.012f), 1f, false);
                }
                var c = mast.gameObject.AddComponent<BoxCollider>();
                (c.center, c.size) = (new Vector3(0, tall / 2, 0), new Vector3(0.6f, tall, 0.6f));
                var down = Mathf.Atan2(tall, new Vector2(toX - x, toZ - z).magnitude) * Mathf.Rad2Deg;
                Shine(mast, new Vector3(0, tall + 0.1f, 0.5f), Quaternion.Euler(down, 0, 0), new Color(0.86f, 0.92f, 1f), 8000f, 170f, 66f);
            }
        }

        /// <summary>What the cars reflect out here.</summary>
        static void Mirror()
        {
            var at = new Vector3(0, 3.5f, 14f);
            var m = new GameObject("Reflections").AddComponent<ReflectionProbe>();
            m.transform.SetParent(track, false);
            m.transform.localPosition = at;
            m.mode = ReflectionProbeMode.Realtime;
            m.refreshMode = ReflectionProbeRefreshMode.ViaScripting;    // GameBase takes the picture once, at the start
            m.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            m.center = new Vector3(0, 20f, Deep / 2) - at;
            m.size = new Vector3(Half * 2, 44f, Deep);
            m.blendDistance = 0f;
            m.importance = 5;
            m.resolution = 256;
            m.hdr = true;
            m.cullingMask = 1 << Layers.World;
        }
    }
}
