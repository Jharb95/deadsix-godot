using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// The two knife attacks: miss, and it's a slash from left to right; hit, and it's a stab that stays in for a moment and
    /// is torn out. The same numbers as the Godot version's knife_moves.gd, which came from studying footage frame by frame.
    /// </summary>
    public static class KnifeMoves
    {
        public const float Slash = 0.60f, Stab = 0.75f;     // seconds until you can shoot again
        public const float Hits = 0.13f;                    // when the blade is in: blood, sound, damage
        public const float Again = 0.55f;                   // the next attack can start this long after the last
        public const float Damage = 150f, Reach = 1.9f;

        /// <summary>
        /// When, where the fist is, which way the blade points and which way the forearm points (elbow to hand).
        /// Seen from the eyes: x right, y up, -z forward. A smooth curve runs through them.
        /// </summary>
        readonly struct Key
        {
            public readonly float t;
            public readonly Vector3 fist, blade, arm;

            public Key(float t, float a, float b, float c, float d, float e, float f, float g, float h, float i)
            {
                this.t = t;
                fist = new Vector3(a, b, c);
                blade = new Vector3(d, e, f);
                arm = new Vector3(g, h, i);
            }

            public Vector3 Part(int which) => which == 0 ? fist : which == 1 ? blade : arm;
        }

        static readonly Key[] slash =
        {
            new Key(0.00f, -0.30f, -0.36f, -0.30f, -0.90f, 0.10f, -0.40f, 0.60f, 0.45f, -0.65f),
            new Key(0.09f, -0.42f, -0.15f, -0.35f, -0.95f, 0.10f, -0.25f, 0.65f, 0.40f, -0.65f),    // wound up, off the left edge
            new Key(0.15f, -0.19f, -0.06f, -0.42f, -0.95f, 0.20f, -0.30f, 0.75f, 0.30f, -0.60f),
            new Key(0.19f, 0.01f, -0.065f, -0.45f, -0.80f, 0.42f, -0.42f, 0.88f, 0.20f, -0.45f),    // fastest here
            new Key(0.24f, 0.18f, -0.09f, -0.44f, -0.62f, 0.62f, -0.48f, 0.94f, 0.10f, -0.35f),
            new Key(0.32f, 0.32f, -0.17f, -0.40f, -0.50f, 0.76f, -0.42f, 0.95f, 0.05f, -0.30f),
            new Key(0.43f, 0.38f, -0.38f, -0.34f, -0.45f, 0.82f, -0.35f, 0.95f, 0.00f, -0.30f),     // sinks off the screen
            new Key(0.60f, 0.20f, -0.52f, -0.30f, -0.45f, 0.82f, -0.35f, 0.90f, 0.10f, -0.40f),
        };
        static readonly Key[] stab =
        {
            new Key(0.00f, -0.02f, -0.38f, -0.28f, -0.65f, 0.50f, -0.60f, 0.85f, 0.35f, -0.40f),
            new Key(0.07f, 0.20f, -0.19f, -0.32f, -0.60f, 0.50f, -0.62f, 0.94f, 0.18f, -0.30f),     // drawn back on the right
            new Key(0.13f, 0.07f, -0.045f, -0.50f, -0.30f, -0.12f, -0.94f, 0.90f, 0.28f, -0.33f),   // in
            new Key(0.19f, 0.035f, -0.035f, -0.525f, -0.28f, -0.22f, -0.93f, 0.88f, 0.30f, -0.36f),
            new Key(0.36f, 0.075f, -0.005f, -0.50f, -0.36f, -0.14f, -0.92f, 0.90f, 0.30f, -0.30f),  // held, still drifting
            new Key(0.44f, 0.19f, 0.035f, -0.44f, -0.75f, 0.10f, -0.65f, 0.93f, 0.28f, -0.20f),     // torn out
            new Key(0.52f, 0.35f, 0.00f, -0.39f, -0.90f, 0.22f, -0.38f, 0.96f, 0.20f, -0.20f),
            new Key(0.61f, 0.42f, -0.20f, -0.34f, -0.80f, 0.50f, -0.35f, 0.96f, 0.08f, -0.25f),
            new Key(0.75f, 0.22f, -0.50f, -0.30f, -0.60f, 0.70f, -0.40f, 0.90f, 0.10f, -0.40f),
        };

        public const float Handle = 0.051f;                                             // its middle, along the knife
        static readonly Vector3 handle = new Vector3(0, 0, Handle);
        static readonly Vector3 forearm = new Vector3(0.0969f, -0.799f, 0.5935f);       // elbow to hand in the knife's space, with a straight wrist

        public static float Length(bool hit) => hit ? Stab : Slash;

        static float Drawn(bool hit) => hit ? 0.06f : 0.09f;
        static float Gone(bool hit) => hit ? 0.61f : 0.43f;

        /// <summary>Where the knife is, seen from the eyes. sec: seconds into the attack.</summary>
        public static Place At(float sec, bool hit)
        {
            var keys = hit ? stab : slash;
            sec = Mathf.Clamp(sec, 0f, Length(hit));
            var i = 0;
            while (i < keys.Length - 2 && sec > keys[i + 1].t)
                i++;
            Key a = keys[i], b = keys[i + 1], before = keys[Mathf.Max(i - 1, 0)], after = keys[Mathf.Min(i + 2, keys.Length - 1)];
            var k = (sec - a.t) / (b.t - a.t);
            Vector3 On(int which) => Curve(before, a, b, after, which, k);
            var turn = Frame(On(1), On(2)) * Quaternion.Inverse(Frame(new Vector3(0, 0, -1), forearm));
            return new Place(On(0) - turn * handle, turn);
        }

        /// <summary>How far the left hand has gone from the gun to the knife, 0..1.</summary>
        public static float InHand(float sec, bool hit) =>
            Calc.Smooth(0f, Drawn(hit), sec) * (1f - Calc.Smooth(Gone(hit), Length(hit), sec));

        /// <summary>The knife is only there while the hand is all the way on it. Both ends are off the screen.</summary>
        public static bool Seen(float sec, bool hit) => sec >= Drawn(hit) * 0.7f && sec <= Gone(hit) + 0.03f;

        /// <summary>How far the gun is lowered out of the way, 0..1.</summary>
        public static float GunAway(float sec, bool hit) =>
            Calc.Smooth(0f, 0.10f, sec) * (1f - Calc.Smooth(Gone(hit) - 0.08f, Length(hit), sec));

        /// <summary>A cubic through a and b that leaves each at the speed it arrives with.</summary>
        static Vector3 Curve(Key before, Key a, Key b, Key after, int which, float k)
        {
            var span = b.t - a.t;
            var leaves = Speed(before, a, b, which) * span;
            var arrives = Speed(a, b, after, which) * span;
            float k2 = k * k, k3 = k2 * k;
            return a.Part(which) * (2f * k3 - 3f * k2 + 1f) + leaves * (k3 - 2f * k2 + k) + b.Part(which) * (3f * k2 - 2f * k3) + arrives * (k3 - k2);
        }

        /// <summary>The speed at b: between the speeds on either side, closer to the one of the shorter step.</summary>
        static Vector3 Speed(Key a, Key b, Key c, int which)
        {
            float t0 = b.t - a.t, t1 = c.t - b.t;
            if (t0 <= 0f)
                return (c.Part(which) - b.Part(which)) / t1;
            if (t1 <= 0f)
                return (b.Part(which) - a.Part(which)) / t0;
            return ((b.Part(which) - a.Part(which)) / t0 * t1 + (c.Part(which) - b.Part(which)) / t1 * t0) / (t0 + t1);
        }

        static Quaternion Frame(Vector3 blade, Vector3 arm)
        {
            var z = -blade.normalized;
            var y = (arm - z * Vector3.Dot(arm, z)).normalized;
            return Calc.FromAxes(Vector3.Cross(y, z), y, z);
        }
    }
}
