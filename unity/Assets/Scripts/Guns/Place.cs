using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// A position and a turn, in the axes of the model files: x right, y up, and -z is where a gun points.
    /// The grips, arms and reloads are all worked out in these axes, with the same numbers as the Godot version.
    /// Unity shows an imported model mirrored left to right; Axes does that flip at the very end.
    /// </summary>
    public struct Place
    {
        public Vector3 at;
        public Quaternion turn;

        public Place(Vector3 at, Quaternion turn)
        {
            this.at = at;
            this.turn = turn;
        }

        public static readonly Place Zero = new Place(Vector3.zero, Quaternion.identity);

        public static Place operator *(Place a, Place b) => new Place(a.at + a.turn * b.at, a.turn * b.turn);

        public static Vector3 operator *(Place a, Vector3 point) => a.at + a.turn * point;

        public Place Inverse()
        {
            var back = Quaternion.Inverse(turn);
            return new Place(back * -at, back);
        }

        public Place Moved(Vector3 by) => new Place(at + by, turn);

        public static Place Between(Place a, Place b, float k) =>
            new Place(Vector3.LerpUnclamped(a.at, b.at, k), Quaternion.Slerp(a.turn, b.turn, k));
    }

    /// <summary>Between the axes of the model files and the axes an imported model has inside Unity.</summary>
    public static class Axes
    {
        public static Vector3 Flip(Vector3 v) => new Vector3(-v.x, v.y, v.z);

        public static Quaternion Flip(Quaternion q) => new Quaternion(q.x, -q.y, -q.z, q.w);

        public static void Put(Transform t, Place p)
        {
            t.localPosition = Flip(p.at);
            t.localRotation = Flip(p.turn);
        }

        /// <summary>Where `t` is, seen from `from`.</summary>
        public static Place Read(Transform t, Transform from) =>
            new Place(Flip(from.InverseTransformPoint(t.position)), Flip(Quaternion.Inverse(from.rotation) * t.rotation));
    }

    /// <summary>The bits of maths used everywhere.</summary>
    public static class Calc
    {
        public const float Tau = Mathf.PI * 2f;

        /// <summary>0 before `from`, 1 after `to`, and an S-shaped curve in between.</summary>
        public static float Smooth(float from, float to, float x)
        {
            var k = Mathf.Clamp01((x - from) / (to - from));
            return k * k * (3f - 2f * k);
        }

        /// <summary>The same angle between -180 and 180 degrees, but in radians.</summary>
        public static float Wrap(float radians) => Mathf.Repeat(radians + Mathf.PI, Tau) - Mathf.PI;

        /// <summary>From one angle to another the short way round, in radians.</summary>
        public static float Swing(float from, float to, float k) => from + Wrap(to - from) * k;

        /// <summary>How far a place is turned about the upright, in radians.</summary>
        public static float Yaw(Quaternion turn) => 2f * Mathf.Atan2(turn.y, turn.w);

        public static float Ease(float k) => k * k * (3f - 2f * k);

        /// <summary>Up and down again once, starting at `at` and taking `length`.</summary>
        public static float Bump(float x, float at, float length) => Mathf.Sin(Mathf.Clamp01((x - at) / length) * Mathf.PI);

        /// <summary>A turn from three angles in radians: first z, then x, then y.</summary>
        public static Quaternion Turn(Vector3 r) =>
            About(Vector3.up, r.y) * About(Vector3.right, r.x) * About(new Vector3(0, 0, 1), r.z);

        public static Quaternion About(Vector3 axis, float radians)
        {
            var s = Mathf.Sin(radians * 0.5f);
            return new Quaternion(axis.x * s, axis.y * s, axis.z * s, Mathf.Cos(radians * 0.5f));
        }

        /// <summary>The shortest turn that brings direction a to direction b.</summary>
        public static Quaternion Arc(Vector3 a, Vector3 b)
        {
            var c = Vector3.Cross(a, b);
            var w = 1f + Vector3.Dot(a, b);
            if (w < 1e-5f)
                return About(Mathf.Abs(a.x) < 0.9f ? Vector3.Cross(a, Vector3.right).normalized : Vector3.Cross(a, Vector3.up).normalized, Mathf.PI);
            return Unit(new Quaternion(c.x, c.y, c.z, w));
        }

        public static Quaternion Unit(Quaternion q)
        {
            var k = 1f / Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            return new Quaternion(q.x * k, q.y * k, q.z * k, q.w * k);
        }

        /// <summary>The turn whose own x, y and z directions are these (each at right angles to the others).</summary>
        public static Quaternion FromAxes(Vector3 x, Vector3 y, Vector3 z)
        {
            var sum = x.x + y.y + z.z;
            Quaternion q;
            if (sum > 0f)
                q = new Quaternion(y.z - z.y, z.x - x.z, x.y - y.x, 1f + sum);
            else if (x.x > y.y && x.x > z.z)
                q = new Quaternion(1f + x.x - y.y - z.z, y.x + x.y, z.x + x.z, y.z - z.y);
            else if (y.y > z.z)
                q = new Quaternion(y.x + x.y, 1f + y.y - x.x - z.z, z.y + y.z, z.x - x.z);
            else
                q = new Quaternion(z.x + x.z, z.y + y.z, 1f + z.z - x.x - y.y, x.y - y.x);
            return Unit(q);
        }

        /// <summary>How far to go towards a goal this frame, the same at any frame rate.</summary>
        public static float Toward(float perSecond, float delta) => 1f - Mathf.Exp(-perSecond * delta);

        public static float Loudness(float decibels) => Mathf.Pow(10f, decibels / 20f);
    }
}
