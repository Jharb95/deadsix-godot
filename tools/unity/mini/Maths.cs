// A tiny stand-in for the parts of UnityEngine the game uses, so the whole game can run in the cloud without Unity.
// See tools/unity/README.md. The numbers come out the same as in Unity; nothing is drawn and nothing makes a sound.
using System;
using System.Globalization;

namespace UnityEngine
{
    public struct Vector2 : IEquatable<Vector2>
    {
        public static Vector2 Scale(Vector2 a, Vector2 b) => new Vector2(a.x * b.x, a.y * b.y);
        public static Vector2 Min(Vector2 a, Vector2 b) => new Vector2(Math.Min(a.x, b.x), Math.Min(a.y, b.y));
        public static Vector2 Max(Vector2 a, Vector2 b) => new Vector2(Math.Max(a.x, b.x), Math.Max(a.y, b.y));
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => new Vector2(0, 0);
        public static Vector2 one => new Vector2(1, 1);
        public static Vector2 up => new Vector2(0, 1);
        public static Vector2 down => new Vector2(0, -1);
        public static Vector2 right => new Vector2(1, 0);
        public float magnitude => MathF.Sqrt(x * x + y * y);
        public float sqrMagnitude => x * x + y * y;
        public Vector2 normalized => magnitude > 1e-5f ? this / magnitude : zero;
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public static Vector2 operator -(Vector2 a) => new Vector2(-a.x, -a.y);
        public static Vector2 operator *(Vector2 a, float k) => new Vector2(a.x * k, a.y * k);
        public static Vector2 operator *(float k, Vector2 a) => a * k;
        public static Vector2 operator /(Vector2 a, float k) => new Vector2(a.x / k, a.y / k);
        public static bool operator ==(Vector2 a, Vector2 b) => (a - b).sqrMagnitude < 1e-10f;
        public static bool operator !=(Vector2 a, Vector2 b) => !(a == b);
        public bool Equals(Vector2 b) => x == b.x && y == b.y;
        public override bool Equals(object o) => o is Vector2 b && Equals(b);
        public override int GetHashCode() => HashCode.Combine(x, y);
        public static Vector2 Lerp(Vector2 a, Vector2 b, float k) => a + (b - a) * Mathf.Clamp01(k);
        public static float Distance(Vector2 a, Vector2 b) => (a - b).magnitude;
        public static float Dot(Vector2 a, Vector2 b) => a.x * b.x + a.y * b.y;
        public static Vector2 ClampMagnitude(Vector2 a, float most) => a.magnitude > most ? a.normalized * most : a;
        public static Vector2 MoveTowards(Vector2 a, Vector2 b, float by) => (b - a).magnitude <= by ? b : a + (b - a).normalized * by;
        public static implicit operator Vector3(Vector2 v) => new Vector3(v.x, v.y, 0);
        public static implicit operator Vector2(Vector3 v) => new Vector2(v.x, v.y);
        public override string ToString() => FormattableString.Invariant($"({x:0.00}, {y:0.00})");
    }

    public struct Vector3 : IEquatable<Vector3>
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public Vector3(float x, float y) : this(x, y, 0) { }
        public static Vector3 Reflect(Vector3 v, Vector3 n) => v - n * (2f * Dot(v, n));
        public static Vector3 zero => new Vector3(0, 0, 0);
        public static Vector3 one => new Vector3(1, 1, 1);
        public static Vector3 up => new Vector3(0, 1, 0);
        public static Vector3 down => new Vector3(0, -1, 0);
        public static Vector3 left => new Vector3(-1, 0, 0);
        public static Vector3 right => new Vector3(1, 0, 0);
        public static Vector3 forward => new Vector3(0, 0, 1);
        public static Vector3 back => new Vector3(0, 0, -1);
        public static Vector3 negativeInfinity => positiveInfinity * -1f;
        public static Vector3 positiveInfinity => new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
        public static float SignedAngle(Vector3 a, Vector3 b, Vector3 axis) => Angle(a, b) * (Dot(axis, Cross(a, b)) < 0f ? -1f : 1f);
        public float this[int i] { get => i == 0 ? x : i == 1 ? y : z; set { if (i == 0) x = value; else if (i == 1) y = value; else z = value; } }
        public float magnitude => MathF.Sqrt(x * x + y * y + z * z);
        public float sqrMagnitude => x * x + y * y + z * z;
        public Vector3 normalized => magnitude > 1e-5f ? this / magnitude : zero;
        public void Normalize() => this = normalized;
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float k) => new Vector3(a.x * k, a.y * k, a.z * k);
        public static Vector3 operator *(float k, Vector3 a) => a * k;
        public static Vector3 operator /(Vector3 a, float k) => new Vector3(a.x / k, a.y / k, a.z / k);
        public static bool operator ==(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < 1e-10f;
        public static bool operator !=(Vector3 a, Vector3 b) => !(a == b);
        public bool Equals(Vector3 b) => x == b.x && y == b.y && z == b.z;
        public override bool Equals(object o) => o is Vector3 b && Equals(b);
        public override int GetHashCode() => HashCode.Combine(x, y, z);
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude;
        public static Vector3 Lerp(Vector3 a, Vector3 b, float k) => a + (b - a) * Mathf.Clamp01(k);
        public static Vector3 LerpUnclamped(Vector3 a, Vector3 b, float k) => a + (b - a) * k;
        public static Vector3 Scale(Vector3 a, Vector3 b) => new Vector3(a.x * b.x, a.y * b.y, a.z * b.z);
        public static Vector3 Min(Vector3 a, Vector3 b) => new Vector3(MathF.Min(a.x, b.x), MathF.Min(a.y, b.y), MathF.Min(a.z, b.z));
        public static Vector3 Max(Vector3 a, Vector3 b) => new Vector3(MathF.Max(a.x, b.x), MathF.Max(a.y, b.y), MathF.Max(a.z, b.z));
        public static Vector3 ClampMagnitude(Vector3 a, float most) => a.magnitude > most ? a.normalized * most : a;
        public static Vector3 MoveTowards(Vector3 a, Vector3 b, float by) => (b - a).magnitude <= by ? b : a + (b - a).normalized * by;
        public static Vector3 ProjectOnPlane(Vector3 a, Vector3 n) => a - n * (Dot(a, n) / Dot(n, n));
        public static float Angle(Vector3 a, Vector3 b) => MathF.Acos(Mathf.Clamp(Dot(a.normalized, b.normalized), -1f, 1f)) * Mathf.Rad2Deg;
        public override string ToString() => FormattableString.Invariant($"({x:0.00}, {y:0.00}, {z:0.00})");
    }

    public struct Vector4
    { public static Vector4 one => new Vector4(1, 1, 1, 1); public static Vector4 zero => default;
        public float x, y, z, w;
        public Vector4(float x, float y, float z = 0, float w = 0) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Vector4 operator *(Vector4 v, float f) => new Vector4(v.x * f, v.y * f, v.z * f, v.w * f);
        public static implicit operator Vector3(Vector4 v) => new Vector3(v.x, v.y, v.z);
        public static implicit operator Vector4(Vector3 v) => new Vector4(v.x, v.y, v.z);
        public static Vector4 operator /(Vector4 a, float k) => new Vector4(a.x / k, a.y / k, a.z / k, a.w / k);
    }

    public struct Quaternion : IEquatable<Quaternion>
    {
        public float x, y, z, w;
        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity => new Quaternion(0, 0, 0, 1);

        public Quaternion normalized
        {
            get
            {
                var k = MathF.Sqrt(x * x + y * y + z * z + w * w);
                return k < 1e-6f ? identity : new Quaternion(x / k, y / k, z / k, w / k);
            }
        }

        public static Quaternion operator *(Quaternion a, Quaternion b) => new Quaternion(
            a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y, a.w * b.y + a.y * b.w + a.z * b.x - a.x * b.z,
            a.w * b.z + a.z * b.w + a.x * b.y - a.y * b.x, a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);

        public static Vector3 operator *(Quaternion q, Vector3 v)
        {
            var u = new Vector3(q.x, q.y, q.z);
            var t = Vector3.Cross(u, v) * 2f;
            return v + t * q.w + Vector3.Cross(u, t);
        }

        public static bool operator ==(Quaternion a, Quaternion b) => Dot(a, b) > 0.999999f;
        public static bool operator !=(Quaternion a, Quaternion b) => !(a == b);
        public bool Equals(Quaternion b) => x == b.x && y == b.y && z == b.z && w == b.w;
        public override bool Equals(object o) => o is Quaternion b && Equals(b);
        public override int GetHashCode() => HashCode.Combine(x, y, z, w);
        public static float Dot(Quaternion a, Quaternion b) => a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w;
        public static Quaternion Inverse(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w);
        public static float Angle(Quaternion a, Quaternion b) => 2f * MathF.Acos(MathF.Min(MathF.Abs(Dot(a, b)), 1f)) * Mathf.Rad2Deg;

        public static Quaternion AngleAxis(float degrees, Vector3 axis)
        {
            axis = axis.normalized;
            var h = degrees * Mathf.Deg2Rad * 0.5f;
            var s = MathF.Sin(h);
            return new Quaternion(axis.x * s, axis.y * s, axis.z * s, MathF.Cos(h));
        }

        public static Quaternion Euler(float x, float y, float z) => AngleAxis(y, Vector3.up) * AngleAxis(x, Vector3.right) * AngleAxis(z, Vector3.forward);
        public static Quaternion Euler(Vector3 v) => Euler(v.x, v.y, v.z);

        public Vector3 eulerAngles
        {
            get
            {
                var f = this * Vector3.forward;
                var pitch = MathF.Asin(Mathf.Clamp(-f.y, -1f, 1f));
                var yaw = MathF.Abs(f.y) > 0.9999f ? 0f : MathF.Atan2(f.x, f.z);
                var rest = Inverse(Euler(pitch * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg, 0)) * this;
                var r = rest * Vector3.right;
                float Up(float a) => a < -1e-4f ? a + 360f : a;
                return new Vector3(Up(pitch * Mathf.Rad2Deg), Up(yaw * Mathf.Rad2Deg), Up(MathF.Atan2(r.y, r.x) * Mathf.Rad2Deg));
            }
        }

        public static Quaternion Slerp(Quaternion a, Quaternion b, float k) => SlerpUnclamped(a, b, Mathf.Clamp01(k));

        public static Quaternion SlerpUnclamped(Quaternion a, Quaternion b, float k)
        {
            var d = Dot(a, b);
            if (d < 0f)
            {
                d = -d;
                b = new Quaternion(-b.x, -b.y, -b.z, -b.w);
            }
            float p = 1f - k, q = k;
            if (d < 0.9995f)
            {
                var t = MathF.Acos(d);
                p = MathF.Sin((1f - k) * t) / MathF.Sin(t);
                q = MathF.Sin(k * t) / MathF.Sin(t);
            }
            return new Quaternion(a.x * p + b.x * q, a.y * p + b.y * q, a.z * p + b.z * q, a.w * p + b.w * q).normalized;
        }

        public static Quaternion RotateTowards(Quaternion a, Quaternion b, float degrees)
        {
            var all = Angle(a, b);
            return all <= degrees ? b : Slerp(a, b, degrees / all);
        }

        public static Quaternion LookRotation(Vector3 f) => LookRotation(f, Vector3.up);

        public static Quaternion LookRotation(Vector3 f, Vector3 up)
        {
            f = f.normalized;
            if (f == Vector3.zero)
                return identity;
            var r = Vector3.Cross(up, f);
            if (r.magnitude < 1e-5f)
                return FromToRotation(Vector3.forward, f);
            r = r.normalized;
            var u = Vector3.Cross(f, r);
            return FromColumns(r, u, f);
        }

        internal static Quaternion FromColumns(Vector3 r, Vector3 u, Vector3 f)
        {
            var sum = r.x + u.y + f.z;
            Quaternion q;
            if (sum > 0f)
                q = new Quaternion(u.z - f.y, f.x - r.z, r.y - u.x, 1f + sum);
            else if (r.x > u.y && r.x > f.z)
                q = new Quaternion(1f + r.x - u.y - f.z, u.x + r.y, f.x + r.z, u.z - f.y);
            else if (u.y > f.z)
                q = new Quaternion(u.x + r.y, 1f + u.y - r.x - f.z, f.y + u.z, f.x - r.z);
            else
                q = new Quaternion(f.x + r.z, f.y + u.z, 1f + f.z - r.x - u.y, r.y - u.x);
            return q.normalized;
        }

        public static Quaternion FromToRotation(Vector3 a, Vector3 b)
        {
            a = a.normalized;
            b = b.normalized;
            var c = Vector3.Cross(a, b);
            var w = 1f + Vector3.Dot(a, b);
            if (w < 1e-5f)
                return AngleAxis(180f, MathF.Abs(a.x) < 0.9f ? Vector3.Cross(a, Vector3.right) : Vector3.Cross(a, Vector3.up));
            return new Quaternion(c.x, c.y, c.z, w).normalized;
        }

        public override string ToString() => FormattableString.Invariant($"({x:0.000}, {y:0.000}, {z:0.000}, {w:0.000})");
    }

    public struct Bounds
    {
        public Vector3 center, extents;
        public Bounds(Vector3 center, Vector3 size) { this.center = center; extents = size * 0.5f; }
        public Vector3 size { get => extents * 2f; set => extents = value * 0.5f; }
        public void Expand(float by) => extents += Vector3.one * (by * 0.5f);
        public Vector3 min => center - extents;
        public Vector3 max => center + extents;
        public void Encapsulate(Vector3 p)
        {
            Vector3 a = Vector3.Min(min, p), b = Vector3.Max(max, p);
            center = (a + b) * 0.5f;
            extents = (b - a) * 0.5f;
        }
        public void Encapsulate(Bounds b) { Encapsulate(b.min); Encapsulate(b.max); }
        public bool Contains(Vector3 p) => MathF.Abs(p.x - center.x) <= extents.x && MathF.Abs(p.y - center.y) <= extents.y && MathF.Abs(p.z - center.z) <= extents.z;
    }

    public struct Rect
    {
        public float x, y, width, height;
        public float xMin => x; public float xMax => x + width; public float yMin => y; public float yMax => y + height; public Vector2 size => new Vector2(width, height);
        public Rect(float x, float y, float width, float height) { this.x = x; this.y = y; this.width = width; this.height = height; }
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white => new Color(1, 1, 1);
        public static Color black => new Color(0, 0, 0);
        public static Color gray => new Color(0.5f, 0.5f, 0.5f);
        public static implicit operator Color(Vector4 v) => new Color(v.x, v.y, v.z, v.w);
        public static Color clear => new Color(0, 0, 0, 0);
        public Color gamma => new Color(Seen(r), Seen(g), Seen(b), a);
        static float Seen(float v) => v <= 0.0031308f ? v * 12.92f : 1.055f * System.MathF.Pow(v, 1f / 2.4f) - 0.055f;
        public static Color red => new Color(1, 0, 0);
        public static Color operator +(Color a, Color b) => new Color(a.r + b.r, a.g + b.g, a.b + b.b, a.a + b.a);
        public static Color operator *(Color a, float k) => new Color(a.r * k, a.g * k, a.b * k, a.a * k);
        public static Color operator *(Color a, Color b) => new Color(a.r * b.r, a.g * b.g, a.b * b.b, a.a * b.a);
        public static bool operator ==(Color a, Color b) => a.Equals(b);
        public static bool operator !=(Color a, Color b) => !a.Equals(b);
        public override bool Equals(object o) => o is Color c && r == c.r && g == c.g && b == c.b && a == c.a;
        public override int GetHashCode() => HashCode.Combine(r, g, b, a);
        public static Color Lerp(Color a, Color b, float k)
        {
            k = Mathf.Clamp01(k);
            return new Color(a.r + (b.r - a.r) * k, a.g + (b.g - a.g) * k, a.b + (b.b - a.b) * k, a.a + (b.a - a.a) * k);
        }
        public override string ToString() => FormattableString.Invariant($"RGBA({r:0.000}, {g:0.000}, {b:0.000}, {a:0.000})");
    }

    public struct Color32
    {
        public byte r, g, b, a;
        public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color32 Lerp(Color32 a, Color32 b, float t) { t = Mathf.Clamp01(t); return new Color32((byte)(a.r + (b.r - a.r) * t), (byte)(a.g + (b.g - a.g) * t), (byte)(a.b + (b.b - a.b) * t), (byte)(a.a + (b.a - a.a) * t)); }
        public static implicit operator Color32(Color c) => new Color32((byte)(Mathf.Clamp01(c.r) * 255f), (byte)(Mathf.Clamp01(c.g) * 255f), (byte)(Mathf.Clamp01(c.b) * 255f), (byte)(Mathf.Clamp01(c.a) * 255f));
        public static implicit operator Color(Color32 c) => new Color(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f);
    }

    public static class ColorUtility
    {
        public static string ToHtmlStringRGB(Color c)
        {
            static int B(float v) => (int)MathF.Round(Mathf.Clamp01(v) * 255f);
            return $"{B(c.r):X2}{B(c.g):X2}{B(c.b):X2}";
        }
    }

    public static class Mathf
    {
        public const float PI = MathF.PI, Deg2Rad = PI / 180f, Rad2Deg = 180f / PI, Infinity = float.PositiveInfinity;
        public static float Sin(float v) => MathF.Sin(v);
        public static float Cos(float v) => MathF.Cos(v);
        public static float Tan(float v) => MathF.Tan(v);
        public static float Asin(float v) => MathF.Asin(v);
        public static float Acos(float v) => MathF.Acos(v);
        public static float Atan(float v) => MathF.Atan(v);
        public static float Atan2(float y, float x) => MathF.Atan2(y, x);
        public static float Sqrt(float v) => MathF.Sqrt(v);
        public static float Abs(float v) => MathF.Abs(v);
        public static int Abs(int v) => Math.Abs(v);
        public static float Exp(float v) => MathF.Exp(v);
        public static float Log(float v) => MathF.Log(v);
        public static float Log10(float v) => MathF.Log10(v);
        public static float Pow(float a, float b) => MathF.Pow(a, b);
        public static float Floor(float v) => MathF.Floor(v);
        public static int FloorToInt(float v) => (int)MathF.Floor(v);
        public static int CeilToInt(float v) => (int)MathF.Ceiling(v);
        public static int RoundToInt(float v) => (int)MathF.Round(v);
        public static float Round(float v) => MathF.Round(v);
        public static float Sign(float v) => v >= 0f ? 1f : -1f;
        public static float Min(float a, float b) => a < b ? a : b;
        public static float Min(params float[] v) { var m = v[0]; foreach (var x in v) m = Min(m, x); return m; }
        public static int Min(int a, int b) => Math.Min(a, b);
        public static float Max(float a, float b) => a > b ? a : b;
        public static float Max(params float[] v) { var m = v[0]; foreach (var x in v) m = Max(m, x); return m; }
        public static int Max(int a, int b) => Math.Max(a, b);
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        public static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;
        public static float Clamp01(float v) => Clamp(v, 0f, 1f);
        public static float Lerp(float a, float b, float k) => a + (b - a) * Clamp01(k);
        public static float LerpUnclamped(float a, float b, float k) => a + (b - a) * k;
        public static float InverseLerp(float a, float b, float v) => a == b ? 0f : Clamp01((v - a) / (b - a));
        public static float Repeat(float v, float n) => Clamp(v - MathF.Floor(v / n) * n, 0f, n);
        public static float PingPong(float v, float n) => n - Abs(Repeat(v, n * 2f) - n);
        public static float DeltaAngle(float a, float b) { var d = Repeat(b - a, 360f); return d > 180f ? d - 360f : d; }
        public static float LerpAngle(float a, float b, float k) => a + DeltaAngle(a, b) * Clamp01(k);
        public static float MoveTowards(float a, float b, float by) => Abs(b - a) <= by ? b : a + Sign(b - a) * by;
        public static float MoveTowardsAngle(float a, float b, float by) { var d = DeltaAngle(a, b); return Abs(d) <= by ? b : MoveTowards(a, a + d, by); }
        public static float SmoothStep(float a, float b, float k) { k = Clamp01(k); return a + (b - a) * (k * k * (3f - 2f * k)); }
        public static bool Approximately(float a, float b) => Abs(a - b) < 1e-5f;
        public static float PerlinNoise(float x, float y) => 0.5f + 0.25f * (Sin(x * 1.7f + y * 0.9f) + Sin(y * 2.3f - x * 0.6f));
    }

    public static class Random
    {
        static System.Random all = new System.Random(int.Parse(System.Environment.GetEnvironmentVariable("SEED") ?? "1"));
        internal static bool forbidden;
        static System.Random dice { get => forbidden ? throw new System.InvalidOperationException("Random is not allowed to be called from a MonoBehaviour constructor (or instance field initializer)") : all; set => all = value; }
        public static void InitState(int seed) => dice = new System.Random(seed);
        public static float value => (float)dice.NextDouble();
        public static float Range(float a, float b) => a + (b - a) * value;
        public static int Range(int a, int b) => b <= a ? a : dice.Next(a, b);
        public static Quaternion rotation => Quaternion.AngleAxis(Range(0f, 360f), onUnitSphere);
        public static Vector3 onUnitSphere => insideUnitSphere.normalized;
        public static Vector3 insideUnitSphere { get { while (true) { var v = new Vector3(Range(-1f, 1f), Range(-1f, 1f), Range(-1f, 1f)); if (v.magnitude <= 1f && v.magnitude > 0.01f) return v; } } }
        public static Vector2 insideUnitCircle { get { while (true) { var v = new Vector2(Range(-1f, 1f), Range(-1f, 1f)); if (v.magnitude <= 1f) return v; } } }
    }
}
