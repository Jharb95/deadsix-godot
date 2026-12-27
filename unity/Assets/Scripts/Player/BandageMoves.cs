using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// Wrapping a bandage round your left forearm: the arm lies across the bottom of your view with the palm up, the right hand
    /// takes the strip over the top, down behind and back up in front, twice round, and then pulls it tight.
    /// Posed and timed after the bandage in Rust, frame by frame: archive.org TheBETRAYALThatCHANGEDEVERYTHINGRust at 110.1 s,
    /// and THEGREATCOUNTERRAIDRust at 494.5 s. As there, the hands sink a little whenever the right one is below the arm: a real
    /// one would let go there and take the strip again on the other side.
    /// Your own arms and other soldiers use the same.
    /// </summary>
    public static class BandageMoves
    {
        /// <summary>The seconds the times below are written in. How long it really takes is in Items; this stretches along.</summary>
        const float Time = 2.2f;

        /// <summary>The strip is pulled round here, as shares of the whole: for the sounds.</summary>
        public static readonly float[] Pulls = { 0.36f / Time, 0.98f / Time, 1.48f / Time, 1.78f / Time };

        readonly struct Key
        {
            public readonly float t;
            public readonly Vector3 to;

            public Key(float t, float x, float y, float z)
            {
                this.t = t / Time;
                to = new Vector3(x, y, z);
            }
        }

        // the left wrist, seen from the eyes
        static readonly Key[] wrist =
        {
            new Key(0.00f, -0.040f, -0.360f, -0.38f),
            new Key(0.30f, 0.000f, -0.142f, -0.42f),
            new Key(0.42f, 0.002f, -0.128f, -0.42f),
            new Key(0.62f, -0.010f, -0.172f, -0.415f),
            new Key(0.84f, 0.000f, -0.138f, -0.42f),
            new Key(0.95f, 0.006f, -0.118f, -0.42f),
            new Key(1.20f, -0.010f, -0.176f, -0.415f),
            new Key(1.42f, 0.006f, -0.120f, -0.42f),
            new Key(1.64f, -0.008f, -0.162f, -0.41f),
            new Key(1.80f, 0.000f, -0.108f, -0.41f),           // tight
            new Key(1.92f, 0.000f, -0.118f, -0.41f),
            new Key(2.20f, -0.050f, -0.430f, -0.36f),
        };

        // which way the left hand points
        static readonly Key[] points =
        {
            new Key(0.00f, 0.75f, 0.50f, -0.45f),
            new Key(0.32f, 0.93f, 0.08f, -0.36f),
            new Key(1.50f, 0.93f, 0.10f, -0.36f),
            new Key(1.80f, 0.86f, 0.26f, -0.42f),
            new Key(2.20f, 0.65f, 0.55f, -0.45f),
        };

        // the right hand, going round the arm: how many times it has been round (0 is on top, 0.25 behind the arm), how far
        // it is from the middle of the arm, and how far from the wrist along it
        static readonly Key[] round =
        {
            new Key(0.00f, -0.12f, 0.110f, 0.04f),
            new Key(0.32f, 0.00f, 0.105f, 0.04f),
            new Key(0.46f, 0.20f, 0.085f, 0.05f),
            new Key(0.62f, 0.52f, 0.095f, 0.05f),
            new Key(0.80f, 0.80f, 0.105f, 0.05f),
            new Key(0.94f, 1.00f, 0.122f, 0.05f),               // pulled up
            new Key(1.08f, 1.22f, 0.085f, 0.06f),
            new Key(1.22f, 1.54f, 0.095f, 0.06f),
            new Key(1.36f, 1.84f, 0.110f, 0.06f),
            new Key(1.45f, 2.00f, 0.122f, 0.07f),               // and again
            new Key(1.56f, 2.20f, 0.085f, 0.07f),
            new Key(1.68f, 2.56f, 0.095f, 0.07f),
            new Key(1.80f, 2.79f, 0.140f, 0.08f),               // tight
            new Key(1.92f, 2.78f, 0.128f, 0.08f),
            new Key(2.20f, 2.78f, 0.115f, 0.08f),
        };

        /// <summary>A curve through all the keys, with the speed carried over from one to the next.</summary>
        static Vector3 Along(Key[] keys, float t)
        {
            var i = 0;
            while (i < keys.Length - 2 && t > keys[i + 1].t)
                i++;
            Key a = keys[i], b = keys[i + 1];
            var long_ = b.t - a.t;
            var k = Mathf.Clamp01((t - a.t) / long_);
            float k2 = k * k, k3 = k2 * k;
            return a.to * (2f * k3 - 3f * k2 + 1f) + b.to * (3f * k2 - 2f * k3)
                + (Speed(keys, i) * (k3 - 2f * k2 + k) + Speed(keys, i + 1) * (k3 - k2)) * long_;
        }

        static Vector3 Speed(Key[] keys, int i) =>
            i == 0 || i == keys.Length - 1 ? Vector3.zero : (keys[i + 1].to - keys[i - 1].to) / (keys[i + 1].t - keys[i - 1].t);

        // ================================================================= the hands
        // the left hand of the model as it was made: which way it points and which way the palm looks. The right one is its mirror image
        static readonly Vector3 madePoint = new Vector3(0.425f, -0.538f, 0.728f), madePalm = new Vector3(-0.776f, -0.631f, -0.013f);
        static readonly Vector3 palmTo = new Vector3(-0.30f, 0.72f, 0.62f);         // up, and a bit towards you
        static readonly Vector3 rightPoints = new Vector3(-0.84f, -0.14f, -0.46f);
        const float Rolls = 0.7f;                                                   // radians the right hand turns along as it goes round

        /// <summary>0: the hands are still on the gun, 1: they're on the bandage.</summary>
        public static float InHands(float t) => Calc.Smooth(0.04f / Time, 0.15f / Time, t) * (1f - Calc.Smooth(2.10f / Time, 1f, t));

        /// <summary>How far the gun is out of the way.</summary>
        public static float GunAway(float t) => Calc.Smooth(0f, 0.12f / Time, t);

        static Quaternion Frame(Vector3 along, Vector3 across)
        {
            along = along.normalized;
            across = (across - along * Vector3.Dot(across, along)).normalized;
            return Calc.FromAxes(along, across, Vector3.Cross(along, across));
        }

        /// <summary>The left hand. Pose that arm first: the right hand and the strip go round where it ends up.</summary>
        public static Hand Left(float t, Arm arm, Place eyes)
        {
            var turn = Frame(Along(points, t), palmTo) * Quaternion.Inverse(Frame(madePoint, madePalm)) * arm.rests[4].turn;
            var fist = Grips.Get("knife", "L").fingers;
            // open, a little bent, and clenched when it gets tight
            var open = 0.80f - 0.55f * Calc.Smooth(1.60f / Time, 1.78f / Time, t) + 0.05f * Mathf.Sin(t * 19f);
            return new Hand(eyes * new Place(Along(wrist, t), turn), Grips.Open(fist, open));
        }

        /// <summary>The left forearm, with the strip going round it.</summary>
        readonly struct Limb
        {
            public readonly Vector3 end, along, top, back;          // the wrist; from the elbow to the hand; up; away from you
            readonly Vector3 palm, side;
            readonly float[] sizes;

            // the palm's side of the forearm as it was made
            static readonly Vector3 made = new Vector3(-0.7291f, -0.682f, 0.0576f);

            public Limb(Arm arm, Place eyes, string look)
            {
                end = arm.pose[4].at;
                along = (end - arm.pose[2].at).normalized;
                var up = eyes.turn * Vector3.up;
                top = (up - along * Vector3.Dot(up, along)).normalized;
                back = Vector3.Cross(top, along);
                var p = arm.pose[3].turn * Quaternion.Inverse(arm.rests[3].turn) * made;
                palm = (p - along * Vector3.Dot(p, along)).normalized;
                side = Vector3.Cross(along, palm);
                sizes = SoldierLooks.Get(look).arms == "arms_plo" ? ploSleeve : sleeve;
            }

            public Vector3 Way(float turns) => top * Mathf.Cos(turns * Calc.Tau) + back * Mathf.Sin(turns * Calc.Tau);

            /// <summary>How thick the sleeve is in this direction, so far from the wrist.</summary>
            public float Size(Vector3 way, float from)
            {
                var a = Mathf.Repeat(Mathf.Atan2(Vector3.Dot(way, side), Vector3.Dot(way, palm)) / Calc.Tau, 1f) * Around;
                var b = Mathf.Clamp(from / Step, 0f, sizes.Length / Around - 1.001f);
                int i = (int)a % Around, j = (int)b, next = (i + 1) % Around;
                float u = a - (int)a, v = b - j;
                return Mathf.Lerp(Mathf.Lerp(sizes[j * Around + i], sizes[j * Around + next], u),
                    Mathf.Lerp(sizes[(j + 1) * Around + i], sizes[(j + 1) * Around + next], u), v) * 0.001f;
            }
        }

        // How far the sleeves reach out from the bone in millimetres, measured on the models (arms.gltf, arms_plo.gltf): every
        // 30 degrees round the arm, starting at the palm's side, and every 2 cm from the wrist to the elbow.
        const int Around = 12;
        const float Step = 0.02f;
        static readonly float[] sleeve =
        {
            33, 33, 34, 33, 34, 34, 33, 33, 34, 34, 34, 34,
            33, 33, 33, 33, 33, 33, 33, 32, 33, 33, 33, 33,
            34, 35, 34, 34, 34, 33, 32, 32, 33, 34, 34, 34,
            36, 39, 39, 37, 36, 35, 34, 34, 34, 34, 35, 35,
            40, 44, 44, 41, 39, 38, 37, 37, 36, 36, 37, 38,
            46, 50, 50, 47, 43, 41, 41, 40, 40, 39, 41, 44,
            50, 52, 52, 50, 47, 44, 43, 43, 43, 43, 45, 48,
            54, 52, 52, 51, 49, 46, 45, 45, 46, 46, 48, 51,
        };
        static readonly float[] ploSleeve =
        {
            38, 40, 39, 37, 35, 33, 33, 33, 34, 35, 35, 35,
            40, 44, 44, 39, 35, 34, 34, 34, 35, 36, 36, 36,
            46, 53, 53, 43, 36, 35, 35, 35, 36, 36, 36, 37,
            55, 64, 66, 50, 39, 37, 37, 37, 38, 38, 39, 41,
            65, 78, 77, 58, 43, 41, 41, 41, 41, 41, 41, 46,
            70, 86, 86, 66, 45, 43, 43, 42, 42, 43, 44, 51,
            71, 91, 91, 71, 47, 45, 44, 44, 45, 46, 48, 53,
            73, 92, 91, 73, 51, 47, 46, 47, 48, 49, 51, 55,
        };

        /// <summary>Where the strip goes through the right fist: in on the thumb's side and out by the little finger.</summary>
        static void Fist(float t, Arm left, Place eyes, string look, out Vector3 middle, out Vector3 thumb, out Vector3 point, out Limb limb)
        {
            limb = new Limb(left, eyes, look);
            var r = Along(round, t);
            middle = limb.end - limb.along * r.z + limb.Way(r.x) * r.y;
            point = (eyes.turn * rightPoints).normalized;
            var toYou = -limb.back;
            toYou = (toYou - point * Vector3.Dot(toYou, point)).normalized;
            thumb = Calc.About(point, -Rolls * Mathf.Sin(r.x * Calc.Tau)) * toYou;
        }

        // degrees each joint is bent: cloth is thinner than a handle, so the fingers close all the way, and the thumb lies over them
        static readonly float[] bent = { 14, 34, 42, 62, 88, 48, 68, 92, 50, 72, 92, 50, 74, 90, 48 };
        static Quaternion[] fist;

        static Quaternion[] Fist(Quaternion[] onHandle)
        {
            if (fist != null)
                return fist;
            fist = new Quaternion[Grips.Joints];
            for (var i = 0; i < fist.Length; i++)
            {
                var close = Calc.About(new Vector3(0, 0, 1), -bent[i] * Mathf.Deg2Rad);
                fist[i] = i < 3 ? onHandle[i] * close : close;
            }
            return fist;
        }

        /// <summary>The right hand, once the left arm has been posed.</summary>
        public static Hand Right(float t, Arm left, Arm right, Place eyes, string look)
        {
            Fist(t, left, eyes, look, out var middle, out var thumb, out var point, out _);
            // it holds the strip like the handle of the knife
            var grip = Grips.Get("knife", "R");
            var held = Quaternion.Inverse(grip.wrist.turn);
            var made = Quaternion.Inverse(right.rests[4].turn) * new Vector3(-madePoint.x, madePoint.y, madePoint.z);
            var turn = Frame(point, thumb) * Quaternion.Inverse(Frame(made, held * new Vector3(0, 0, -1)));
            var inside = held * (new Vector3(0, 0, KnifeMoves.Handle) - grip.wrist.at);
            return new Hand(new Place(middle - turn * inside, turn), Fist(grip.fingers));
        }

        // ================================================================= the strip
        const float Wide = 0.05f;
        const float Begins = -0.95f;                // it has been round once already when it comes into view
        const float First = 0.030f, Next = 0.017f;  // metres from the wrist, and how much further up each time round
        const float Cloth = 0.0010f;                // each layer lies this much further out
        const float Long = 0.20f;                   // metres of cloth in the picture

        /// <summary>The cloth: round the arm, from there to the fist, and the loose end that hangs out of it.</summary>
        public class Strip
        {
            const int Each = 40, Rounds = 148, Free = 14, Tail = 14, Rows = Rounds + Free + Tail, Columns = 7;
            readonly GameObject root;
            readonly Mesh mesh;
            readonly string look;
            readonly Vector3[] at = new Vector3[Rows * Columns];
            readonly Vector3[] points = new Vector3[Rows * Columns * 2], normals = new Vector3[Rows * Columns * 2];
            readonly Vector4[] tangents = new Vector4[Rows * Columns * 2];
            readonly Vector2[] uv = new Vector2[Rows * Columns * 2];

            /// <param name="space">see Axes; the arms have to be posed in the same one</param>
            public Strip(Transform space, int layer, string look)
            {
                this.look = look;
                root = new GameObject("Bandage", typeof(MeshFilter), typeof(MeshRenderer)) { layer = layer };
                root.transform.SetParent(space, false);
                mesh = new Mesh { name = "Bandage" };
                mesh.MarkDynamic();
                mesh.vertices = points;
                // both sides of the cloth: the second half of the points is the inside
                var faces = new int[(Rows - 1) * (Columns - 1) * 12];
                var n = 0;
                for (var r = 0; r < Rows - 1; r++)
                    for (var c = 0; c < Columns - 1; c++)
                        for (var side = 0; side < 2; side++)
                        {
                            int a = r * Columns + c + side * at.Length, b = a + 1, d = a + Columns, e = d + 1;
                            foreach (var i in side == 0 ? new[] { a, b, d, b, e, d } : new[] { a, d, b, b, d, e })
                                faces[n++] = i;
                        }
                mesh.triangles = faces;
                root.GetComponent<MeshFilter>().sharedMesh = mesh;
                root.GetComponent<MeshRenderer>().sharedMaterial = Resources.Load<GameObject>("Things/bandage").GetComponentInChildren<MeshRenderer>().sharedMaterial;
                root.SetActive(false);
            }

            public void Hide() => root.SetActive(false);

            /// <summary>For loading everything once: a bit of it somewhere in view.</summary>
            public void ShowSomewhere(Vector3 where)
            {
                for (var i = 0; i < at.Length; i++)
                    at[i] = where + new Vector3(i / Columns * 0.001f, i % Columns * 0.005f, 0);
                Finish();
            }

            public void Remove()
            {
                Object.Destroy(mesh);
                Object.Destroy(root);
            }

            public void Show(float t, Arm left, Place eyes)
            {
                Fist(t, left, eyes, look, out var fist, out var thumb, out _, out var limb);
                var r = Along(round, t);
                // it leaves the arm where a straight line to the fist just touches it
                var leaves = r.x - 0.16f;
                var into = fist + thumb * 0.035f;
                for (var again = 0; again < 3; again++)
                {
                    var from = into - (limb.end - limb.along * From(leaves));
                    from -= limb.along * Vector3.Dot(from, limb.along);
                    var hand = Mathf.Atan2(Vector3.Dot(from, limb.back), Vector3.Dot(from, limb.top)) / Calc.Tau;
                    hand += Mathf.Round(r.x - hand);
                    leaves = hand - Mathf.Acos(Mathf.Clamp(Out(limb, leaves, 0f) / from.magnitude, 0f, 1f)) / Calc.Tau;
                }
                leaves = Mathf.Clamp(leaves, Begins + 0.1f, Begins + (Rounds - 1f) / Each);

                var length = 0f;                    // of cloth, up to this row
                for (var i = 0; i < Rounds; i++)
                {
                    var turns = Mathf.Min(Begins + (float)i / Each, leaves);
                    var way = limb.Way(turns);
                    for (var c = 0; c < Columns; c++)
                    {
                        var across = (c / (Columns - 1f) - 0.5f) * Wide;
                        at[i * Columns + c] = limb.end - limb.along * (From(turns) + across) + way * Out(limb, turns, across);
                    }
                    length = Row(i, length);
                }

                // to the fist, bunched up more and more
                var last = (Rounds - 1) * Columns;
                var starts = at[last + Columns / 2];
                var ahead = (into - starts).normalized;
                var span = (into - starts).magnitude;
                var down = eyes.turn * Vector3.down;
                var slack = 0.16f * Mathf.Clamp01((0.118f - r.y) / 0.04f) * span;
                var flat = Vector3.Cross(limb.along, ahead).normalized;
                var bunch = Vector3.Cross(ahead, thumb).normalized;
                if (Vector3.Dot(bunch, limb.along) > 0f)
                    bunch = -bunch;
                for (var i = 0; i < Free; i++)
                {
                    var k = (i + 1f) / Free;
                    var middle = Vector3.Lerp(starts, into, k) + down * (slack * 4f * k * (1f - k));
                    var across = Vector3.Lerp(-limb.along, bunch, k * k).normalized;
                    Folded(Rounds + i, middle, across, flat, Mathf.Lerp(1f, 0.34f, Calc.Smooth(0.1f, 1f, k)), 0.0045f * k);
                    length = Row(Rounds + i, length);
                }

                // through the fist and out of it, hanging and swinging behind the hand
                Fist(Mathf.Max(0f, t - 0.05f / Time), left, eyes, look, out var before, out _, out _, out _);
                var hangs = Mathf.Lerp(0.23f, 0.07f, Mathf.Clamp01(r.x / 2.6f));
                var exits = fist - thumb * 0.045f;
                var bend = exits - thumb * (0.22f * hangs);
                var tip = bend + (down + (before - fist) * 9f).normalized * (0.8f * hangs);
                for (var i = 0; i < Tail; i++)
                {
                    var k = (i - 3f) / (Tail - 4f);
                    var middle = k < 0f ? Vector3.Lerp(into, exits, (i + 1f) / 4f)
                        : Vector3.Lerp(Vector3.Lerp(exits, bend, k), Vector3.Lerp(bend, tip, k), k);
                    k = Mathf.Max(k, 0f);
                    var twisted = Calc.About(down, 0.9f * k) * Vector3.Lerp(bunch, -limb.along, k).normalized;
                    Folded(Rounds + Free + i, middle, twisted, Vector3.Cross(twisted, thumb + down * k).normalized, Mathf.Lerp(0.30f, 0.85f, k), Mathf.Lerp(0.0045f, 0.003f, k));
                    length = Row(Rounds + Free + i, length);
                }
                Finish();
            }

            static float From(float turns) => First + Next * (turns - Begins);

            /// <summary>How far from the middle of the arm the cloth lies: on the sleeve, and on what's already round it.</summary>
            static float Out(Limb limb, float turns, float across)
            {
                var way = limb.Way(turns);
                var from = From(turns) + across;
                // pulled tight it doesn't follow every fold of the sleeve
                var size = (limb.Size(way, from) * 2f + limb.Size(limb.Way(turns - 0.05f), from) + limb.Size(limb.Way(turns + 0.05f), from)) * 0.25f;
                var crease = Mathf.PerlinNoise(turns * 9f + 20f, across * 90f + 40f) * 0.0009f;
                return size + 0.0025f + Cloth * (turns - Begins) + crease;
            }

            void Folded(int row, Vector3 middle, Vector3 across, Vector3 out_, float wide, float deep)
            {
                for (var c = 0; c < Columns; c++)
                {
                    var k = c / (Columns - 1f) - 0.5f;
                    at[row * Columns + c] = middle + across * (k * Wide * wide) + out_ * ((c % 2 == 0 ? deep : -deep) * 0.5f);
                }
            }

            /// <summary>Which piece of the cloth's picture this row gets. Returns the length so far.</summary>
            float Row(int row, float length)
            {
                if (row > 0)
                    length += Vector3.Distance(at[row * Columns + Columns / 2], at[(row - 1) * Columns + Columns / 2]);
                for (var c = 0; c < Columns; c++)
                    uv[row * Columns + c] = uv[row * Columns + c + at.Length] = new Vector2(length / Long, c / (Columns - 1f));
                return length;
            }

            void Finish()
            {
                var along = Vector3.right;
                for (var row = 0; row < Rows; row++)
                    for (var c = 0; c < Columns; c++)
                    {
                        var i = row * Columns + c;
                        var a = Axes.Flip(at[Mathf.Min(row + 1, Rows - 1) * Columns + c] - at[Mathf.Max(row - 1, 0) * Columns + c]);
                        if (a.sqrMagnitude > 1e-10f)            // the rows it doesn't need yet all lie in the same place
                            along = a.normalized;
                        var across = Axes.Flip(at[row * Columns + Mathf.Min(c + 1, Columns - 1)] - at[row * Columns + Mathf.Max(c - 1, 0)]);
                        var out_ = Vector3.Cross(across, along).normalized;
                        points[i] = Axes.Flip(at[i]) + out_ * 0.0002f;
                        points[i + at.Length] = Axes.Flip(at[i]) - out_ * 0.0002f;
                        normals[i] = out_;
                        normals[i + at.Length] = -out_;
                        // the picture's upright runs across the strip on both sides
                        tangents[i] = new Vector4(along.x, along.y, along.z, Vector3.Dot(Vector3.Cross(out_, along), across) > 0f ? 1f : -1f);
                        tangents[i + at.Length] = new Vector4(along.x, along.y, along.z, -tangents[i].w);
                    }
                mesh.vertices = points;
                mesh.normals = normals;
                mesh.tangents = tangents;
                mesh.uv = uv;
                mesh.RecalculateBounds();
                root.SetActive(true);
            }
        }
    }
}
