// Pictures, sound, screens and keys: enough of each for the game to run, but nothing is drawn or heard.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace UnityEngine
{
    public class Shader : Object
    {
        static readonly List<string> names = new List<string>();
        public static int PropertyToID(string n) { if (!names.Contains(n)) names.Add(n); return names.IndexOf(n); }
        public static Shader Find(string n) => new Shader { name = n };
        public static void SetGlobalFloat(string n, float v) { }
        public static void SetGlobalTexture(string n, Texture t) { if (!t) throw new ArgumentNullException(n); }
        public static void SetGlobalVectorArray(string n, Vector4[] v) { }
        public static void SetGlobalVector(int id, Vector4 v) { }
        public static void SetGlobalVector(string n, Vector4 v) { }
        public bool isSupported => true;
    }

    public class Material : Object
    {
        public Shader shader { get; set; }
        readonly Dictionary<int, object> kept = new Dictionary<int, object>();
        internal IEnumerable<object> Values => kept.Values;
        public Material(Shader s) { Mini.Made(this); shader = s; if (!s) throw new ArgumentNullException("shader"); }
        public Material(Material m) { Mini.Made(this); if (!m) throw new MissingReferenceException("UnityEngine.Material"); shader = m.shader; name = m.name; foreach (var k in m.kept) kept[k.Key] = k.Value; }
        public Color color { get; set; }
        public int renderQueue { get; set; }
        public void SetColor(int id, Color v) => kept[id] = v;
        public void SetColor(string n, Color v) => SetColor(Shader.PropertyToID(n), v);
        public Color GetColor(int id) => kept.TryGetValue(id, out var v) ? (Color)v : Color.white;
        public Color GetColor(string n) => GetColor(Shader.PropertyToID(n));
        public bool HasColor(int id) => kept.TryGetValue(id, out var v) && v is Color;
        public bool HasColor(string n) => HasColor(Shader.PropertyToID(n));
        public bool HasProperty(int id) => kept.ContainsKey(id);
        public bool HasTexture(int id) => kept.TryGetValue(id, out var v) && v is Texture;
        public bool HasTexture(string n) => HasTexture(Shader.PropertyToID(n));
        public void SetFloat(int id, float v) { }
        public void SetFloat(string n, float v) { }
        public float GetFloat(int id) => 0f;
        public float GetFloat(string n) => 0f;
        public void SetMatrix(string n, Matrix4x4 m) { }
        public Texture mainTexture { get; set; }
        public void SetVector(string n, Vector4 v) => SetVector(Shader.PropertyToID(n), v);
        public void SetVector(int id, Vector4 v) { }
        public void SetTexture(int id, Texture t) => kept[id] = t;
        public void SetTexture(string n, Texture t) => kept[Shader.PropertyToID(n)] = t;
        public Texture GetTexture(int id) => kept.TryGetValue(id, out var v) ? v as Texture : null;
        public int[] GetTexturePropertyNameIDs() => kept.Where(k => k.Value is Texture).Select(k => k.Key).ToArray();
        public void EnableKeyword(string k) { }
    }

    public class MaterialPropertyBlock { public void SetColor(int id, Color c) { } public void SetFloat(int id, float v) { } public void SetFloat(string n, float v) { } public void Clear() { } }

    public struct BoneWeight
    {
        public int boneIndex0, boneIndex1, boneIndex2, boneIndex3;
        public float weight0, weight1, weight2, weight3;
    }

    public class Mesh : Object
    {
        internal Vector3[] points = new Vector3[0];
        public Mesh() => Mini.Made(this);
        public Bounds bounds { get; set; }
        public BoneWeight[] boneWeights { get; set; } = new BoneWeight[0];
        public Matrix4x4[] bindposes { get; set; } = new Matrix4x4[0];
        public Vector3[] vertices { get => gone ? throw new MissingReferenceException("UnityEngine.Mesh") : points; set => points = value; }
        public Vector3[] normals { get; set; }
        public Vector4[] tangents { get; set; }
        public Color[] colors { get; set; }
        public Rendering.IndexFormat indexFormat { get; set; }
        public void MarkDynamic() { }
        public Vector2[] uv { get => uvs; set => uvs = value; }
        public int[] triangles { get; set; }
        internal string from;           // the model's file, and its number in there
        internal Vector2[] uvs;
        public int vertexCount => points.Length;
        public void SetVertices(List<Vector3> v) => points = v.ToArray();
        public void SetVertices(Vector3[] v) => points = (Vector3[])v.Clone();
        public void SetTriangles(List<int> v, int i, bool bounds) => triangles = v.ToArray();
        public void Clear() => (points, uvs, triangles) = (new Vector3[0], new Vector2[0], new int[0]);
        public void SetNormals(List<Vector3> v) { }
        public void SetTangents(List<Vector4> v) => tangents = v.ToArray();
        public void SetUVs(int i, List<Vector2> v) => uvs = v.ToArray();
        public void SetTriangles(List<int> v, int i) => triangles = v.ToArray();
        public void SetTriangles(int[] v, int i) => triangles = v;
        public void RecalculateNormals() { }
        public int subMeshCount { get; set; }
        public bool isReadable => from == null;         // a model's own mesh has no points here: only its file is known
        public Vector2[] uv2 { get; set; }
        public int[] GetTriangles(int part) => triangles ?? new int[0];
        int size, indices;
        bool closed;
        public int[] kept = new int[0];     // the faces
        public void SetVertexBufferParams(int n, params Rendering.VertexAttributeDescriptor[] each) => size = each.Sum(e => e.size);
        public void SetVertexBufferData<T>(T[] from, int a, int b, int n, int stream, Rendering.MeshUpdateFlags f) where T : struct
        {
            if (System.Runtime.CompilerServices.Unsafe.SizeOf<T>() != size)
                throw new ArgumentException($"a corner is {System.Runtime.CompilerServices.Unsafe.SizeOf<T>()} bytes and not {size}");
        }
        public void SetIndexBufferParams(int n, Rendering.IndexFormat f) 
        {
            indices = n;
            kept = new int[n];
        }
        public void SetIndexBufferData<T>(T[] from, int a, int b, int n, Rendering.MeshUpdateFlags f) where T : struct
        {
            if (closed)
                throw new InvalidOperationException("Not allowed to access vertex data on this mesh: it isn't readable");
            Array.Copy(from, a, kept, b, n);
        }
        public void SetSubMesh(int i, Rendering.SubMeshDescriptor d, Rendering.MeshUpdateFlags f = 0) { if (d.from + d.count > indices) throw new ArgumentException("too many faces"); }
        public void UploadMeshData(bool done) => closed |= done;
        public void RecalculateTangents() { }
        public void RecalculateBounds()
        {
            if (points.Length == 0)
                return;
            var b = new Bounds(points[0], Vector3.zero);
            foreach (var p in points)
                b.Encapsulate(p);
            bounds = b;
        }

        List<(Vector3, float)> hull;
        internal List<(Vector3 n, float d)> Hull
        {
            get
            {
                if (this.hull != null)
                    return this.hull;
                var hull = new List<(Vector3, float)>();
                var p = points.Distinct().ToArray();
                for (var i = 0; i < p.Length; i++)
                    for (var j = i + 1; j < p.Length; j++)
                        for (var k = j + 1; k < p.Length; k++)
                        {
                            var n = Vector3.Cross(p[j] - p[i], p[k] - p[i]);
                            if (n.magnitude < 1e-9f)
                                continue;
                            n /= n.magnitude;
                            foreach (var m in new[] { n, -n })
                            {
                                var d = Vector3.Dot(m, p[i]);
                                if (hull.Any(h => (h.Item1 - m).sqrMagnitude < 1e-5f && MathF.Abs(h.Item2 - d) < 1e-3f) || p.Any(q => Vector3.Dot(m, q) > d + 1e-4f))
                                    continue;
                                hull.Add((m, d));
                            }
                        }
                return this.hull = hull;
            }
        }
    }

    public class MeshFilter : Component, ICopied
    {
        public Mesh sharedMesh { get; set; }
        public Mesh mesh { get => sharedMesh; set => sharedMesh = value; }
        void ICopied.CopyTo(ICopied to) => ((MeshFilter)to).sharedMesh = sharedMesh;
    }

    [AttributeUsage(AttributeTargets.Class)] class NoCopy : Attribute { }

    public class Renderer : Component, ICopied
    {
        public bool forceRenderingOff { get; set; }
        Material[] all = new Material[1];
        public bool enabled { get; set; } = true;
        public bool receiveShadows { get; set; }
        public Rendering.LightProbeUsage lightProbeUsage { get; set; }
        public MotionVectorGenerationMode motionVectorGenerationMode { get; set; }
        public Rendering.ShadowCastingMode shadowCastingMode { get; set; }
        public Material sharedMaterial { get => all.Length > 0 ? all[0] : null; set => all = new[] { value }; }
        public Material material { get => sharedMaterial; set => sharedMaterial = value; }
        public Material[] sharedMaterials { get => all.ToArray(); set => all = value; }
        public int sortingOrder { get; set; }
        public Bounds bounds
        {
            get
            {
                var filter = GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null)
                    return new Bounds(transform.position, Vector3.one);
                var m = filter.sharedMesh.bounds;
                var b = new Bounds(transform.TransformPoint(m.min), Vector3.zero);
                for (var i = 1; i < 8; i++)
                    b.Encapsulate(transform.TransformPoint(new Vector3((i & 1) > 0 ? m.max.x : m.min.x, (i & 2) > 0 ? m.max.y : m.min.y, (i & 4) > 0 ? m.max.z : m.min.z)));
                return b;
            }
        }
        public void SetPropertyBlock(MaterialPropertyBlock b) { }
        void ICopied.CopyTo(ICopied to)
        {
            var r = (Renderer)to;
            r.all = all.ToArray();
            r.enabled = enabled;
            if (this is SkinnedMeshRenderer s)
            {
                var d = (SkinnedMeshRenderer)r;
                (d.sharedMesh, d.bones, d.rootBone) = (s.sharedMesh, s.bones, s.rootBone);
            }
        }
    }

    public class MeshRenderer : Renderer { }
    public class SkinnedMeshRenderer : Renderer
    {
        public Mesh sharedMesh { get; set; }
        public Transform[] bones { get; set; }
        public Transform rootBone { get; set; }
        public bool updateWhenOffscreen { get; set; }
        public Bounds localBounds { get; set; }
    }
    public class LineRenderer : Renderer
    {
        readonly Vector3[] p = new Vector3[16];
        public int positionCount { get; set; }
        public bool useWorldSpace { get; set; }
        public float startWidth { get; set; } = 1f;
        public float endWidth { get; set; } = 1f;
        public void SetPosition(int i, Vector3 v) => p[i] = v;
        public Vector3 GetPosition(int i) => p[i];
    }

    public enum LightType { Spot, Directional, Point }
    public enum LightShadows { None, Hard, Soft }
    public class Light : Behaviour
    {
        public LightType type { get; set; }
        public Color color { get; set; }
        public float intensity { get; set; }
        public float range { get; set; }
        public float spotAngle { get; set; }
        public float innerSpotAngle { get; set; }
        public LightShadows shadows { get; set; }
        public float shadowStrength { get; set; } = 1f;
    }

    public enum CameraClearFlags { Skybox, SolidColor, Depth, Nothing }
    public class Camera : Behaviour
    {
        public float nearClipPlane { get; set; }
        public float farClipPlane { get; set; }
        public float fieldOfView { get; set; } = 60f;
        public int cullingMask { get; set; }
        public float aspect => 16f / 9f;
        public float depth { get; set; }
        public CameraClearFlags clearFlags { get; set; }
        public Color backgroundColor { get; set; }
        public bool orthographic { get; set; }
        public float orthographicSize { get; set; }
        public RenderTexture targetTexture { get; set; }
        public void CopyFrom(Camera c) => (cullingMask, fieldOfView, nearClipPlane, farClipPlane) = (c.cullingMask, c.fieldOfView, c.nearClipPlane, c.farClipPlane);
        public static Camera main => FindObjectsByType<Camera>(FindObjectsInactive.Exclude).FirstOrDefault(c => c.tag == "MainCamera" && c.enabled);
        public Vector3 WorldToViewportPoint(Vector3 p)
        {
            var v = transform.InverseTransformPoint(p);
            var t = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad) * v.z;
            return new Vector3(v.x / (t * aspect) * 0.5f + 0.5f, v.y / t * 0.5f + 0.5f, v.z);
        }
        public Ray ScreenPointToRay(Vector3 p)
        {
            var t = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
            return new Ray(transform.position, transform.TransformDirection(new Vector3((p.x / Screen.width * 2f - 1f) * t * aspect, (p.y / Screen.height * 2f - 1f) * t, 1f)));
        }
        public Vector3 WorldToScreenPoint(Vector3 p) { var v = WorldToViewportPoint(p); return new Vector3(v.x * Screen.width, v.y * Screen.height, v.z); }
    }

    public struct Ray { public Vector3 origin, direction; public Ray(Vector3 o, Vector3 d) => (origin, direction) = (o, d.normalized); }
    public static class Screen { public static Resolution currentResolution => default; public static int width => 1920; public static int height => 1080; public static bool fullScreen { get; set; } }
    public enum CursorLockMode { None, Locked, Confined }
    public static class Cursor { public static CursorLockMode lockState { get; set; } public static bool visible { get; set; } }
    public static class QualitySettings { public static int vSyncCount { get; set; } public static float lodBias { get; set; } public static int globalTextureMipmapLimit { get; set; } }
    public struct FrameTiming { public double gpuFrameTime, cpuMainThreadFrameTime, cpuMainThreadPresentWaitTime, cpuRenderThreadFrameTime; }
    public static class FrameTimingManager { public static void CaptureFrameTimings() { } public static uint GetLatestTimings(uint n, FrameTiming[] t) { t[0].gpuFrameTime = 8; t[0].cpuMainThreadFrameTime = 6; return 1; } }
    public static class SystemInfo { public static string graphicsDeviceName => "Pretend card"; }
    public struct RefreshRate { public double value => 60; }
    public struct Resolution { public RefreshRate refreshRateRatio => default; }
    public static class GUILayout { public static bool Button(string text) => false; }
    public static class GUIUtility { public static string systemCopyBuffer { get; set; } = ""; }
    public class Texture : Object { public Texture() => Mini.Made(this); public static ulong currentTextureMemory => 1ul << 30; public int width { get; set; } public int height { get; set; } public TextureWrapMode wrapMode { get; set; } public FilterMode filterMode { get; set; } public int anisoLevel { get; set; } public int mipmapCount => 1; public Experimental.Rendering.GraphicsFormat graphicsFormat => 0; }
    public enum TextureWrapMode { Repeat, Clamp }
    public enum TextureFormat { RGBA32, RGB24 }
    public class Texture2D : Texture
    {
        internal string from;           // the picture's file
        internal Color[] dots;
        internal string model;          // the model it came with, and the number of its material in there
        public static Texture2D whiteTexture { get; } = Mini.File(() => new Texture2D(4, 4));
        public Texture2D(int w, int h, TextureFormat f = 0, bool mips = true, bool linear = false) { width = w; height = h; }
        public void SetPixels32(Color32[] c) { if (c.Length != width * height) throw new ArgumentException("not the right number of dots"); dots = Array.ConvertAll(c, d => (Color)d); }
        public void SetPixels(Color[] c) => dots = c;
        public void SetPixel(int x, int y, Color c) { }
        public void Apply(bool a = true, bool b = false) { }
    }
    public enum FilterMode { Point, Bilinear, Trilinear }
    public class RenderTexture : Texture
    {
        public RenderTexture(int w, int h, int depth) { width = w; height = h; }
        public bool useMipMap { get; set; } public bool autoGenerateMips { get; set; }
        public void Release() { }
    }
    public class CanvasRenderer : Component { }
    public struct UIVertex { public static UIVertex simpleVert; public Vector3 position; public Color color; }
    public enum SpriteMeshType { FullRect, Tight }
    public class Sprite : Object
    {
        internal Vector4 border;
        public Sprite() => Mini.Made(this);
        public static Sprite Create(Texture2D t, Rect r, Vector2 pivot, float perUnit, uint extrude, SpriteMeshType mesh, Vector4 border) => new Sprite { name = t.name, border = border };
    }
    public class Font : Object { internal string from; }
    public class TextAsset : Object { public string text { get; internal set; } public byte[] bytes { get; internal set; } }

    public class ReflectionProbe : Behaviour { public int importance { get; set; } public Vector3 center { get; set; } public float blendDistance { get; set; } public Rendering.ReflectionProbeRefreshMode refreshMode { get; set; } public Rendering.ReflectionProbeTimeSlicingMode timeSlicingMode { get; set; } public Vector3 size { get; set; } public int resolution { get; set; } public bool hdr { get; set; } public int cullingMask { get; set; } public int RenderProbe() => 0; public Rendering.ReflectionProbeMode mode { get; set; } }

    // ---------------------------------------------------------------- sound
    public class AudioClip : Object { public float length => 1f; public static AudioClip Create(string name, int samples, int channels, int rate, bool stream) => new AudioClip { name = name }; }
    public static class AudioSettings { public static int outputSampleRate => 48000; }
    public enum AudioRolloffMode { Logarithmic, Linear, Custom }
    public class AudioListener : Behaviour { public static bool pause { get; set; } public static float volume { get; set; } }
    public class AudioSource : Behaviour
    {
        float until;
        public AudioClip clip { get; set; }
        public float volume { get; set; }
        public float pitch { get; set; } = 1f;
        public bool loop { get; set; }
        public bool playOnAwake { get; set; }
        public bool ignoreListenerPause { get; set; }
        public float spatialBlend { get; set; }
        public float minDistance { get; set; }
        public float maxDistance { get; set; }
        public float dopplerLevel { get; set; }
        public int priority { get; set; }
        public AudioRolloffMode rolloffMode { get; set; }
        public bool isPlaying => loop || Time.time < until;
        public void Play() => until = Time.time + 0.6f;
        public void Stop() => until = 0f;
    }

    // ---------------------------------------------------------------- particles
    public enum ParticleSystemStopBehavior { StopEmittingAndClear, StopEmitting }
    public enum ParticleSystemSimulationSpace { Local, World }
    public struct GradientColorKey { internal Color c; internal float t; public GradientColorKey(Color c, float t) => (this.c, this.t) = (c, t); }
    public struct GradientAlphaKey { internal float a, t; public GradientAlphaKey(float a, float t) => (this.a, this.t) = (a, t); }
    public enum ParticleSystemShapeType { Sphere, Cone, Box, Circle }
    public struct Keyframe { internal float t, v; public Keyframe(float t, float v) => (this.t, this.v) = (t, v); }
    public class AnimationCurve
    {
        readonly Keyframe[] all;
        public AnimationCurve(params Keyframe[] all) => this.all = all;
        public float Evaluate(float t) => Between.Find(all, k => k.t, t, (a, b, k) => Mathf.Lerp(a.v, b.v, k));
    }
    static class Between
    {
        public static R Find<T, R>(T[] all, Func<T, float> when, float t, Func<T, T, float, R> mix)
        {
            for (var i = 1; i < all.Length; i++)
                if (t < when(all[i]))
                    return mix(all[i - 1], all[i], Mathf.Clamp01((t - when(all[i - 1])) / (when(all[i]) - when(all[i - 1]))));
            return mix(all[^1], all[^1], 1f);
        }
    }
    public class Gradient
    {
        GradientColorKey[] colors;
        GradientAlphaKey[] alphas;
        public void SetKeys(GradientColorKey[] c, GradientAlphaKey[] a) => (colors, alphas) = (c, a);
        public Color Evaluate(float t)
        {
            var c = Between.Find(colors, k => k.t, t, (a, b, k) => Color.Lerp(a.c, b.c, k));
            c.a = Between.Find(alphas, k => k.t, t, (a, b, k) => Mathf.Lerp(a.a, b.a, k));
            return c;
        }
    }
    public enum ParticleSystemRenderMode { Billboard, Stretch }
    public class ParticleSystemRenderer : Renderer { public ParticleSystemRenderMode renderMode { get; set; } public float velocityScale { get; set; } public float lengthScale { get; set; } }
    [RequireComponent(typeof(ParticleSystemRenderer))]
    public class ParticleSystem : Component
    {
        public struct MinMaxCurve { internal float a; internal AnimationCurve curve; public MinMaxCurve(float a, float b) => (this.a, curve) = (b, null); public MinMaxCurve(float a, AnimationCurve b) => (this.a, curve) = (a, b); public static implicit operator MinMaxCurve(float v) => new MinMaxCurve(v, v); }
        public struct MinMaxGradient { internal Gradient g; public static implicit operator MinMaxGradient(Gradient g) => new MinMaxGradient { g = g }; public static implicit operator MinMaxGradient(Color g) => default; }
        public class MainModule { public bool playOnAwake { get; set; } public bool loop { get; set; } public int maxParticles { get; set; } public ParticleSystemSimulationSpace simulationSpace { get; set; } public MinMaxCurve gravityModifier { get; set; } public bool prewarm { get; set; } public MinMaxCurve startLifetime { get; set; } public MinMaxCurve startSpeed { get; set; } public MinMaxCurve startSize { get; set; } public MinMaxCurve startRotation { get; set; } }
        public class EmissionModule { public MinMaxCurve rateOverTime { get; set; } public bool enabled { get; set; } }
        public class ShapeModule { public ParticleSystemShapeType shapeType { get; set; } public float angle { get; set; } public float radius { get; set; } public Vector3 rotation { get; set; } public bool enabled { get; set; } }
        public class ColorOverLifetimeModule { public bool enabled { get; set; } public MinMaxGradient color { get; set; } }
        public struct EmitParams { public Vector3 position { get; set; } public Vector3 velocity { get; set; } public float startSize { get; set; } public float startLifetime { get; set; } public Color32 startColor { get; set; } public float rotation { get; set; } public float angularVelocity { get; set; } }
        public class ForceModule { public bool enabled { get; set; } public ParticleSystemSimulationSpace space { get; set; } public MinMaxCurve x { get; set; } public MinMaxCurve y { get; set; } public MinMaxCurve z { get; set; } }
        public class LimitModule { public bool enabled { get; set; } public MinMaxCurve limit { get; set; } public float dampen { get; set; } }
        public LimitModule limitVelocityOverLifetime { get; } = new LimitModule();
        public class SizeModule { public bool enabled { get; set; } public MinMaxCurve size { get; set; } }
        public ForceModule forceOverLifetime { get; } = new ForceModule();
        public class VelocityModule { public bool enabled { get; set; } public MinMaxCurve radial { get; set; } }
        public VelocityModule velocityOverLifetime { get; } = new VelocityModule();
        public SizeModule sizeOverLifetime { get; } = new SizeModule();
        public void Play() { }
        public MainModule main { get; } = new MainModule();
        public EmissionModule emission { get; } = new EmissionModule();
        public ShapeModule shape { get; } = new ShapeModule();
        public ColorOverLifetimeModule colorOverLifetime { get; } = new ColorOverLifetimeModule();
        public void Stop(bool a, ParticleSystemStopBehavior b) { }
        readonly List<(EmitParams p, float at)> thrown = new List<(EmitParams, float)>();
        public void Emit(EmitParams p, int n)
        {
            thrown.RemoveAll(t => Time.time >= t.at + t.p.startLifetime);
            for (var i = 0; i < n && thrown.Count < main.maxParticles; i++)
                thrown.Add((p, Time.time));
        }

        /// <summary>How many seconds' worth of its first speed something has flown: Unity takes the dampen part off what is over the limit, 30 times a second.</summary>
        float Far(float speed, float s)
        {
            var l = limitVelocityOverLifetime;
            if (!l.enabled || speed <= l.limit.a)
                return s;
            var k = -30f * Mathf.Log(1f - l.dampen);
            return (l.limit.a * s + (speed - l.limit.a) * (1f - Mathf.Exp(-k * s)) / k) / speed;
        }

        /// <summary>For Picture: everything that's in the air now.</summary>
        internal IEnumerable<(Vector3 at, float size, float turn, Color color)> Now()
        {
            foreach (var (p, from) in thrown)
            {
                var s = Time.time - from;
                if (s >= p.startLifetime)
                    continue;
                Color c = p.startColor;
                if (colorOverLifetime.enabled && colorOverLifetime.color.g != null)
                    c *= colorOverLifetime.color.g.Evaluate(s / p.startLifetime);
                yield return (p.position + p.velocity * Far(p.velocity.magnitude, s) + Vector3.down * (4.905f * main.gravityModifier.a * s * s),
                    p.startSize * (sizeOverLifetime.enabled && sizeOverLifetime.size.curve != null ? sizeOverLifetime.size.curve.Evaluate(s / p.startLifetime) : 1f), p.rotation + p.angularVelocity * s, c);
            }
        }
    }

    // ---------------------------------------------------------------- animation: clips only move the bones if AnimationMixerPlayable.Moves is on (it takes time)
    public class AnimationClip : Object
    {
        public float length { get; set; } = 1f;
        internal List<(string bone, bool turns, float[] times, float[] values, bool jumps)> tracks = new List<(string, bool, float[], float[], bool)>();
    }
    public enum AnimatorCullingMode { AlwaysAnimate, CullUpdateTransforms }
    public class Animator : Behaviour { public bool applyRootMotion { get; set; } public AnimatorCullingMode cullingMode { get; set; } }

    // ---------------------------------------------------------------- files
    public static class Resources
    {
        public static string Folder = "";
        static readonly Dictionary<string, Object> kept = new Dictionary<string, Object>();

        public static T Load<T>(string path) where T : Object
        {
            var key = typeof(T).Name + path;
            if (!kept.TryGetValue(key, out var o))
                kept[key] = o = Mini.File(() => Read(typeof(T), Where(path)));
            return (T)o;
        }

        public static void UnloadAsset(Object o) { }

        static string[] others;

        /// <summary>Unity looks in every folder called Resources. Ours is the first; the others (Redline, DeadSixGraphics) are only asked when it isn't there.</summary>
        static string Where(string path)
        {
            var at = Path.Combine(Folder, path);
            if (Directory.Exists(Path.GetDirectoryName(at)) && Directory.GetFiles(Path.GetDirectoryName(at), Path.GetFileName(at) + ".*").Length > 0)
                return at;
            others ??= Directory.GetDirectories(Path.Combine(Folder, ".."), "Resources", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 })
                .Select(Path.GetFullPath).Where(f => f != Path.GetFullPath(Folder)).OrderBy(f => f, StringComparer.Ordinal).ToArray();
            foreach (var f in others)
            {
                var there = Path.Combine(f, path);
                if (Directory.Exists(Path.GetDirectoryName(there)) && Directory.GetFiles(Path.GetDirectoryName(there), Path.GetFileName(there) + ".*").Length > 0)
                    return there;
            }
            return at;
        }

        static readonly string[] Texts = { ".json", ".bytes", ".txt", ".csv", ".xml", ".html", ".hlsl", ".cginc", ".glslinc" };

        static Object Read(Type kind, string at)
        {
            Object o = null;
            if (kind == typeof(TextAsset) && Directory.Exists(Path.GetDirectoryName(at)))
            {
                // Unity doesn't look at capitals or at what comes after the dot, and code for shaders is a TextAsset to it, too
                var same = Directory.GetFiles(Path.GetDirectoryName(at)).Where(f => Texts.Contains(Path.GetExtension(f)) &&
                    string.Equals(Path.GetFileNameWithoutExtension(f), Path.GetFileName(at), StringComparison.OrdinalIgnoreCase)).ToArray();
                if (same.Length > 1)
                    Debug.LogError("Unity can't tell these apart: " + string.Join(", ", same.Select(Path.GetFileName)));
            }
            if (kind == typeof(GameObject) && File.Exists(at + ".gltf"))
                o = Model.Read(at + ".gltf");
            else if (kind == typeof(TextAsset) && File.Exists(at + ".json"))
                o = new TextAsset { text = File.ReadAllText(at + ".json") };
            else if (kind == typeof(TextAsset) && File.Exists(at + ".bytes"))
                o = new TextAsset { bytes = File.ReadAllBytes(at + ".bytes") };
            else if (kind == typeof(Font) && File.Exists(at + ".ttf"))
                o = new Font { from = at + ".ttf" };
            else if (kind == typeof(Material) && File.Exists(at + ".mat"))
                o = new Material(new Shader());
            else if (kind == typeof(Shader) && File.Exists(at + ".shader"))
                o = new Shader();
            else if (typeof(Texture).IsAssignableFrom(kind) && (File.Exists(at + ".png") || File.Exists(at + ".jpg")))
                o = new Texture2D(4, 4) { from = File.Exists(at + ".png") ? at + ".png" : at + ".jpg" };
            if (o is null && (at.Contains("/City/Cars/") || kind == typeof(Redline.E30Profile)))
                return null;                    // the game asks if they're there
            if (o is null && at.Contains("/Characters/") && (at.EndsWith("_parts") || at.EndsWith("_far")))
                return null;                    // and whether a body has pieces to fall into, or a simple version for far away (Limb.Pieces, Far.Body): the base bodies have neither yet
            if (o is null)
                Debug.LogError($"There is no {kind.Name} at {at}");
            else
                o.name = Path.GetFileName(at);
            return o;
        }

        public static T[] LoadAll<T>(string path) where T : Object
        {
            var at = Path.Combine(Folder, path);
            if (typeof(T) == typeof(AudioClip))
                return Directory.GetFiles(at, "*.wav").Select(f => (T)(Object)new AudioClip { name = Path.GetFileNameWithoutExtension(f) }).ToArray();
            if (typeof(T) == typeof(AnimationClip))
                return Mini.File(() => Model.Clips(at + ".gltf").Cast<T>().ToArray());
            throw new NotSupportedException();
        }

        public static T GetBuiltinResource<T>(string name) where T : Object => typeof(T) == typeof(Mesh) ? (T)(Object)new Mesh { name = name } : (T)(Object)new Font { name = name };
    }

    public static class JsonUtility
    {
        static readonly JsonSerializerOptions how = new JsonSerializerOptions { IncludeFields = true, IgnoreReadOnlyProperties = true };
        public static T FromJson<T>(string text)
        {
            try { return JsonSerializer.Deserialize<T>(text, how); }
            catch (JsonException e) { throw new ArgumentException("JSON parse error: " + e.Message); }
        }

        /// <summary>
        /// Like Unity's: it can't write that something is missing, so it writes an empty one, and leaves that behind in the
        /// object itself. Muzz's stash was full of nothing because of it.
        /// </summary>
        public static string ToJson(object o, bool pretty = false)
        {
            Fill(o);
            return Peek(o);
        }

        /// <summary>For tests: the same without changing anything.</summary>
        public static string Peek(object o) => JsonSerializer.Serialize(o, how);

        static void Fill(object o)
        {
            foreach (var f in o.GetType().GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
            {
                if (f.IsNotSerialized || f.IsInitOnly)
                    continue;
                if (f.FieldType == typeof(string))
                    f.SetValue(o, f.GetValue(o) ?? "");
                else if (f.FieldType.IsArray && Ours(f.FieldType.GetElementType()) && f.GetValue(o) is Array all)
                    for (var i = 0; i < all.Length; i++)
                    {
                        if (all.GetValue(i) == null)
                            all.SetValue(Activator.CreateInstance(f.FieldType.GetElementType()), i);
                        Fill(all.GetValue(i));
                    }
                else if (Ours(f.FieldType))
                {
                    if (f.GetValue(o) == null)
                        f.SetValue(o, Activator.CreateInstance(f.FieldType));
                    Fill(f.GetValue(o));
                }
            }
        }

        static bool Ours(Type t) => t.IsClass && t != typeof(string) && !t.IsArray && t.IsSerializable;
    }

    /// <summary>Reads a glTF the way glTFast does: mirrored left to right.</summary>
    static class Model
    {
        public static IEnumerable<AnimationClip> Clips(string path)
        {
            using var d = JsonDocument.Parse(File.ReadAllText(path));
            var r = d.RootElement;
            if (r.TryGetProperty("animations", out var all))
                foreach (var a in all.EnumerateArray())
                {
                    var most = a.GetProperty("samplers").EnumerateArray().Max(s => r.GetProperty("accessors")[s.GetProperty("input").GetInt32()].GetProperty("max")[0].GetSingle());
                    var clip = new AnimationClip { name = a.GetProperty("name").GetString(), length = most };
                    if (Animations.AnimationMixerPlayable.Moves)
                        foreach (var c in a.GetProperty("channels").EnumerateArray())
                        {
                            var to = c.GetProperty("target");
                            var what = to.GetProperty("path").GetString();
                            var s = a.GetProperty("samplers")[c.GetProperty("sampler").GetInt32()];
                            if (what != "scale")
                                clip.tracks.Add((r.GetProperty("nodes")[to.GetProperty("node").GetInt32()].GetProperty("name").GetString(), what == "rotation",
                                    Numbers(path, r, s.GetProperty("input").GetInt32()), Numbers(path, r, s.GetProperty("output").GetInt32()),
                                    s.TryGetProperty("interpolation", out var how) && how.GetString() == "STEP"));
                        }
                    yield return clip;
                }
        }

        static readonly Dictionary<string, byte[]> bins = new Dictionary<string, byte[]>();

        static float[] Numbers(string path, JsonElement r, int which)
        {
            var a = r.GetProperty("accessors")[which];
            var v = r.GetProperty("bufferViews")[a.GetProperty("bufferView").GetInt32()];
            var file = Path.Combine(Path.GetDirectoryName(path), r.GetProperty("buffers")[v.GetProperty("buffer").GetInt32()].GetProperty("uri").GetString());
            if (!bins.TryGetValue(file, out var b))
                bins[file] = b = File.ReadAllBytes(file);
            int Get(JsonElement e, string n, int or) => e.TryGetProperty(n, out var x) ? x.GetInt32() : or;
            var type = a.GetProperty("componentType").GetInt32();
            var (wide, one) = type == 5126 ? (4, 1f) : type == 5122 ? (2, 32767f) : type == 5120 ? (1, 127f) : throw new NotSupportedException();
            var each = a.GetProperty("type").GetString() switch { "SCALAR" => 1, "VEC3" => 3, _ => 4 };
            var from = Get(v, "byteOffset", 0) + Get(a, "byteOffset", 0);
            var step = Get(v, "byteStride", wide * each);
            var all = new float[a.GetProperty("count").GetInt32() * each];
            for (var i = 0; i < all.Length; i++)
            {
                var at = from + i / each * step + i % each * wide;
                all[i] = (type == 5126 ? BitConverter.ToSingle(b, at) : type == 5122 ? BitConverter.ToInt16(b, at) : (sbyte)b[at]) / one;
            }
            return all;
        }

        static Vector3 V(JsonElement e) => new Vector3(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());

        public static GameObject Read(string path)
        {
            using var d = JsonDocument.Parse(File.ReadAllText(path));
            var r = d.RootElement;
            var nodes = r.GetProperty("nodes").EnumerateArray().ToArray();
            var made = nodes.Select(n => new GameObject(n.TryGetProperty("name", out var x) ? x.GetString() : "node")).ToArray();
            var looks = r.TryGetProperty("materials", out var ms) ? ms.EnumerateArray().Select((m, number) =>
            {
                var look = new Material(new Shader()) { name = m.TryGetProperty("name", out var x) ? x.GetString() : "" };
                look.SetColor("baseColorFactor", Color.white);
                if (m.TryGetProperty("pbrMetallicRoughness", out var pbr) && pbr.TryGetProperty("baseColorTexture", out _) || m.TryGetProperty("normalTexture", out _))
                    look.SetTexture("baseColorTexture", new Texture2D(4, 4) { name = "from the model", model = Path.GetFullPath(path) + "#" + number });
                return look;
            }).ToArray() : new Material[0];
            var skinned = new List<SkinnedMeshRenderer>();
            for (var i = 0; i < nodes.Length; i++)
            {
                var n = nodes[i];
                var t = made[i].transform;
                if (n.TryGetProperty("translation", out var p))
                    t.localPosition = new Vector3(-p[0].GetSingle(), p[1].GetSingle(), p[2].GetSingle());
                if (n.TryGetProperty("rotation", out var q))
                    t.localRotation = new Quaternion(q[0].GetSingle(), -q[1].GetSingle(), -q[2].GetSingle(), q[3].GetSingle());
                if (n.TryGetProperty("scale", out var s))
                    t.localScale = V(s);
                if (n.TryGetProperty("matrix", out _))
                    throw new NotSupportedException(path + " has a matrix");
                if (n.TryGetProperty("children", out var c))
                    foreach (var k in c.EnumerateArray())
                        made[k.GetInt32()].transform.SetParent(t, false);
                if (!n.TryGetProperty("mesh", out var mi))
                    continue;
                var mesh = r.GetProperty("meshes")[mi.GetInt32()];
                var shape = new Mesh { from = Path.GetFullPath(path) + "#" + mi.GetInt32(), name = mesh.TryGetProperty("name", out var mn) ? mn.GetString() : "" };
                var first = true;
                var on = new List<Material>();
                foreach (var prim in mesh.GetProperty("primitives").EnumerateArray())
                {
                    var a = r.GetProperty("accessors")[prim.GetProperty("attributes").GetProperty("POSITION").GetInt32()];
                    Vector3 low = V(a.GetProperty("min")), high = V(a.GetProperty("max"));
                    var b = new Bounds((low + high) * 0.5f, high - low);
                    b.center = new Vector3(-b.center.x, b.center.y, b.center.z);
                    if (first)
                        shape.bounds = b;
                    else
                    {
                        var w = shape.bounds;
                        w.Encapsulate(b);
                        shape.bounds = w;
                    }
                    first = false;
                    on.Add(prim.TryGetProperty("material", out var m) ? looks[m.GetInt32()] : new Material(new Shader()));
                }
                Renderer to;
                if (n.TryGetProperty("skin", out var skin))
                {
                    var k = made[i].AddComponent<SkinnedMeshRenderer>();
                    k.sharedMesh = shape;
                    k.bones = r.GetProperty("skins")[skin.GetInt32()].GetProperty("joints").EnumerateArray().Select(j => made[j.GetInt32()].transform).ToArray();
                    to = k;
                    skinned.Add(k);
                }
                else
                {
                    made[i].AddComponent<MeshFilter>().sharedMesh = shape;
                    to = made[i].AddComponent<MeshRenderer>();
                }
                to.sharedMaterials = on.ToArray();
            }
            // models come in as they were made, so that is where each bone was when the skin was hung on it
            foreach (var k in skinned)
                k.sharedMesh.bindposes = k.bones.Select(b => b.worldToLocalMatrix * k.transform.localToWorldMatrix).ToArray();
            // as Unity's importer does: a model with only one part at the top has no object above it, and that part gets the file's name
            var tops = made.Where(g => g.transform.parent is null).ToArray();
            GameObject root;
            if (tops.Length == 1)
            {
                root = tops[0];
                root.name = Path.GetFileNameWithoutExtension(path);
            }
            else
            {
                root = new GameObject(Path.GetFileNameWithoutExtension(path));
                foreach (var g in tops)
                    g.transform.SetParent(root.transform, false);
            }
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                Mini.Everything.Remove(t.gameObject);           // a file, not something in the scene
            return root;
        }
    }
}

namespace UnityEngine.Rendering
{
    public enum ShadowCastingMode { Off, On, TwoSided, ShadowsOnly }
    public enum CompareFunction { Disabled, Never, Less, Equal, LessEqual, Greater, NotEqual, GreaterEqual, Always }
    public enum ReflectionProbeMode { Baked, Realtime, Custom }
    public class RenderPipelineAsset : ScriptableObject { public Material defaultMaterial => null; /* as in a finished game: only the editor has one */ }
    public static class GraphicsSettings { public static RenderPipelineAsset currentRenderPipeline { get; } = new Universal.UniversalRenderPipelineAsset(); }
}

namespace UnityEngine.Rendering.Universal
{
    public enum CameraRenderType { Base, Overlay }
    public class UniversalAdditionalLightData : MonoBehaviour { }
    public class UniversalAdditionalCameraData : MonoBehaviour
    {
        public bool renderPostProcessing { get; set; }
        public CameraRenderType renderType { get; set; }
        public List<Camera> cameraStack { get; } = new List<Camera>();
        public void SetRenderer(int i) { }
    }
    public class ScriptableRendererFeature : ScriptableObject { public bool isActive { get; private set; } = true; public void SetActive(bool a) => isActive = a; }
    public class ScreenSpaceAmbientOcclusion : ScriptableRendererFeature { }
    public class ScriptableRendererData : ScriptableObject
    {
        readonly ScreenSpaceAmbientOcclusion dark = new ScreenSpaceAmbientOcclusion();
        public bool TryGetRendererFeature<T>(out T feature) where T : ScriptableRendererFeature { feature = dark as T; return feature; }
    }
    public class UniversalRenderPipelineAsset : RenderPipelineAsset
    {
        readonly ScriptableRendererData[] all = { new ScriptableRendererData() };
        public ReadOnlySpan<ScriptableRendererData> rendererDataList => all;
        public float renderScale { get; set; } = 1f;
        public float shadowDistance { get; set; }
        public int msaaSampleCount { get; set; }
        public int mainLightShadowmapResolution { get; set; }
        public int shadowCascadeCount { get; set; }
    }
    public static class CameraExtensions
    {
        public static UniversalAdditionalCameraData GetUniversalAdditionalCameraData(this Camera c) =>
            c.TryGetComponent<UniversalAdditionalCameraData>(out var d) ? d : c.gameObject.AddComponent<UniversalAdditionalCameraData>();
    }
}

namespace UnityEngine.Playables
{
    public enum DirectorUpdateMode { DSPClock, GameTime, UnscaledGameTime, Manual }
    public class PlayableGraph
    {
        bool ok = true;
        public static PlayableGraph Create(string name) => new PlayableGraph();
        public void SetTimeUpdateMode(DirectorUpdateMode m) { }
        public void Play() { }
        public void Stop() { }
        public bool IsValid() => ok;
        public void Destroy() => ok = false;
        public void Connect(Animations.AnimationClipPlayable a, int b, Animations.AnimationMixerPlayable c, int d) => c.Take(a, d);        // yes, fully
    }
}

namespace UnityEngine.Animations
{
    using Playables;
    public class AnimationClipPlayable
    {
        internal AnimationClip clip;
        double from;
        float since = Time.time;
        double speed = 1;
        public static AnimationClipPlayable Create(PlayableGraph g, AnimationClip c) => c ? new AnimationClipPlayable { clip = c } : throw new ArgumentNullException("clip");
        public double GetTime() => from + (Time.time - since) * speed;
        public void SetTime(double t) { from = t; since = Time.time; }
        public double GetSpeed() => speed;
        public void SetSpeed(double s) { SetTime(GetTime()); speed = s; }
        public void Destroy() { }
    }
    public class AnimationMixerPlayable
    {
        public static AnimationMixerPlayable Create(PlayableGraph g, int n) => new AnimationMixerPlayable { weights = new float[n], graph = g };
        float[] weights;
        readonly AnimationClipPlayable[] from = new AnimationClipPlayable[8];
        internal Animator body;
        Dictionary<string, Transform> bones;

        /// <summary>Set this before the first animation is loaded, if a test needs to see bodies move.</summary>
        public static bool Moves;

        /// <summary>Between Update and LateUpdate, like Unity.</summary>
        public static void MoveAll()
        {
            if (Moves)
                foreach (var m in all)
                    if (m.graph.IsValid() && m.body && m.body.enabled)
                        m.Move();
        }

        void Move()
        {
            bones ??= body.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            var turns = new Dictionary<Transform, Vector4>();
            var places = new Dictionary<Transform, Vector3>();
            for (var i = 0; i < weights.Length; i++)
            {
                if (weights[i] <= 0f || from[i] == null)
                    continue;
                var time = (float)(from[i].GetTime() % from[i].clip.length);
                foreach (var (name, turn, times, v, jumps) in from[i].clip.tracks)
                {
                    if (!bones.TryGetValue(name, out var bone))
                        continue;
                    var b = Array.BinarySearch(times, time);
                    b = b >= 0 ? b : ~b;
                    int n = Math.Min(b, times.Length - 1), l = Math.Max(0, b - 1);
                    var k = jumps || n == l ? jumps ? 0f : 1f : Mathf.Clamp01((time - times[l]) / (times[n] - times[l]));
                    if (turn)
                    {
                        var q = Quaternion.Slerp(Q(v, l), Q(v, n), k);
                        var w = new Vector4(q.x, q.y, q.z, q.w);
                        turns.TryGetValue(bone, out var sum);
                        var same = sum.x * w.x + sum.y * w.y + sum.z * w.z + sum.w * w.w < 0f ? -weights[i] : weights[i];
                        turns[bone] = new Vector4(sum.x + w.x * same, sum.y + w.y * same, sum.z + w.z * same, sum.w + w.w * same);
                    }
                    else
                    {
                        places.TryGetValue(bone, out var sum);
                        places[bone] = sum + Vector3.Lerp(P(v, l), P(v, n), k) * weights[i];
                    }
                }
            }
            foreach (var (t, q) in turns)
            {
                var one = 1f / MathF.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
                t.localRotation = new Quaternion(q.x * one, q.y * one, q.z * one, q.w * one);
            }
            foreach (var (t, p) in places)
                t.localPosition = p;
        }

        // mirrored left to right, like the model
        static Quaternion Q(float[] v, int i) => new Quaternion(v[i * 4], -v[i * 4 + 1], -v[i * 4 + 2], v[i * 4 + 3]);
        static Vector3 P(float[] v, int i) => new Vector3(-v[i * 3], v[i * 3 + 1], v[i * 3 + 2]);
        PlayableGraph graph;
        static readonly List<AnimationMixerPlayable> all = new List<AnimationMixerPlayable>();
        AnimationMixerPlayable() => all.Add(this);
        public void DisconnectInput(int i) => (weights[i], from[i]) = (0f, null);
        internal void Take(AnimationClipPlayable c, int i) => (weights[i], from[i]) = (1f, c);
        public void SetInputWeight(int i, float w) => weights[i] = w;

        /// <summary>At the end of a frame: more than one whole animation at once makes a body stand too high, less makes it sink.</summary>
        public static void Check()
        {
            all.RemoveAll(m => !m.graph.IsValid());
            foreach (var m in all)
                if (m.weights.Sum() is var sum && sum > 0f && Math.Abs(sum - 1f) > 0.01f)
                    Debug.LogError($"The animations of a body add up to {sum}");
        }
    }
    public class AnimationPlayableOutput
    {
        public static AnimationPlayableOutput Create(PlayableGraph g, string n, Animator a) => new AnimationPlayableOutput { body = a };
        Animator body;
        public void SetSourcePlayable(AnimationMixerPlayable m) => m.body = body;
    }
}

namespace UnityEngine.Events
{
    public class UnityEvent { event Action all; public void AddListener(Action a) => all += a; public void RemoveAllListeners() => all = null; public void Invoke() => all?.Invoke(); }
    public class UnityEvent<T> { event Action<T> all; public void AddListener(Action<T> a) => all += a; public void RemoveAllListeners() => all = null; public void Invoke(T v) => all?.Invoke(v); }
}

namespace UnityEngine.EventSystems
{
    public class EventSystem : MonoBehaviour
    {
        public static EventSystem current { get; private set; }
        public GameObject currentSelectedGameObject { get; private set; }
        public void SetSelectedGameObject(GameObject g) => currentSelectedGameObject = g;
        void Awake() => current = this;
    }
}

namespace UnityEngine
{
    public enum RenderMode { ScreenSpaceOverlay, ScreenSpaceCamera, WorldSpace }
    public enum TextAnchor { UpperLeft, UpperCenter, UpperRight, MiddleLeft, MiddleCenter, MiddleRight, LowerLeft, LowerCenter, LowerRight }
    public enum FontStyle { Normal, Bold, Italic, BoldAndItalic }
    public enum HorizontalWrapMode { Wrap, Overflow }
    public enum VerticalWrapMode { Truncate, Overflow }
    public class Canvas : Behaviour { public RenderMode renderMode { get; set; } public int sortingOrder { get; set; } public Camera worldCamera { get; set; } public float scaleFactor { get; set; } = 1f; }
    public class CanvasGroup : Behaviour { public float alpha { get; set; } = 1f; public bool blocksRaycasts { get; set; } public bool interactable { get; set; } }
}

namespace UnityEngine.UI
{
    using Events;
    public class CanvasScaler : Behaviour { public enum ScaleMode { ConstantPixelSize, ScaleWithScreenSize } public ScaleMode uiScaleMode { get; set; } public Vector2 referenceResolution { get; set; } public float matchWidthOrHeight { get; set; } }
    public class GraphicRaycaster : Behaviour { }
    public class RectMask2D : Behaviour { }
    public class Shadow : Behaviour { public Color effectColor { get; set; } public Vector2 effectDistance { get; set; } }
    public class Outline : Shadow { }
    public class Graphic : Behaviour { public Color color { get; set; } = Color.white; public bool raycastTarget { get; set; } = true; public Material material { get; set; } public RectTransform rectTransform => (RectTransform)transform; }
    public class VertexHelper
    {
        public int currentVertCount { get; private set; }
        internal float[] drawn = new float[0];         // for Picture: x, y, r, g, b, a of every corner of every triangle
        public void Clear() => currentVertCount = 0;
        public void AddUIVertexStream(List<UIVertex> corners, List<int> faces)
        {
            foreach (var f in faces)
                if (f < 0 || f >= corners.Count) throw new ArgumentOutOfRangeException("faces");
            foreach (var c in corners)
                if (float.IsNaN(c.position.x + c.position.y)) throw new ArgumentException("a corner is nowhere");
            currentVertCount += corners.Count;
            drawn = faces.Select(f => corners[f]).SelectMany(c => new[] { c.position.x, c.position.y, c.color.r, c.color.g, c.color.b, c.color.a }).ToArray();
        }
    }
    public class MaskableGraphic : Graphic
    {
        internal VertexHelper mesh = new VertexHelper();
        public void SetVerticesDirty() => OnPopulateMesh(mesh);
        protected virtual void OnPopulateMesh(VertexHelper mesh) { }
    }
    public class Image : Graphic
    {
        public enum Type { Simple, Sliced, Tiled, Filled }
        public Sprite sprite { get; set; }
        public Type type { get; set; }
        public float pixelsPerUnitMultiplier { get; set; } = 1f;
    }
    public class Mask : MonoBehaviour { public bool showMaskGraphic { get; set; } = true; }
    public class RawImage : Graphic { public Texture texture { get; set; } public Rect uvRect { get; set; } = new Rect(0, 0, 1, 1); }
    public class Text : Graphic
    {
        public Font font { get; set; }
        public string text { get; set; } = "";
        public int fontSize { get; set; }
        public FontStyle fontStyle { get; set; }
        public TextAnchor alignment { get; set; }
        public bool resizeTextForBestFit { get; set; }
        public int resizeTextMinSize { get; set; }
        public int resizeTextMaxSize { get; set; }
        public bool supportRichText { get; set; } = true;
        public HorizontalWrapMode horizontalOverflow { get; set; }
        public VerticalWrapMode verticalOverflow { get; set; }
        public float lineSpacing { get; set; }
        public float preferredWidth => text.Length * fontSize * 0.5f;
    }
    public struct Navigation { public enum Mode { None, Automatic } public Mode mode { get; set; } }
    public struct ColorBlock { public Color normalColor { get; set; } public Color highlightedColor { get; set; } public Color pressedColor { get; set; } public Color selectedColor { get; set; } public Color disabledColor { get; set; } public float colorMultiplier { get; set; } public float fadeDuration { get; set; } }
    public class Selectable : Behaviour { public Navigation navigation { get; set; } public Graphic targetGraphic { get; set; } public enum Transition { None, ColorTint } public Transition transition { get; set; } public bool interactable { get; set; } = true; public ColorBlock colors { get; set; } }
    public class Button : Selectable { public UnityEvent onClick { get; } = new UnityEvent(); }
    public class Slider : Selectable
    {
        float v;
        public RectTransform fillRect { get; set; }
        public RectTransform handleRect { get; set; }
        public float minValue { get; set; }
        public float maxValue { get; set; }
        public UnityEvent<float> onValueChanged { get; } = new UnityEvent<float>();
        public float value { get => v; set { SetValueWithoutNotify(value); onValueChanged.Invoke(v); } }

        public void SetValueWithoutNotify(float to)
        {
            v = Mathf.Clamp(to, minValue, maxValue);
            var at = Mathf.InverseLerp(minValue, maxValue, v);
            if (fillRect)
                (fillRect.anchorMin, fillRect.anchorMax) = (Vector2.zero, new Vector2(at, 1));
            if (handleRect)
                (handleRect.anchorMin, handleRect.anchorMax) = (new Vector2(at, 0), new Vector2(at, 1));
        }
    }
    public class ScrollRect : Behaviour { public enum MovementType { Unrestricted, Elastic, Clamped } public RectTransform viewport { get; set; } public RectTransform content { get; set; } public bool horizontal { get; set; } public bool vertical { get; set; } public MovementType movementType { get; set; } public float scrollSensitivity { get; set; } }
    public class InputField : Selectable
    {
        string t = "";
        public Text textComponent { get; set; }
        public Graphic placeholder { get; set; }
        public int characterLimit { get; set; }
        public enum ContentType { Standard, Password }
        public ContentType contentType { get; set; }
        public char asteriskChar { get; set; } = '*';
        public bool isFocused => false;
        public string text { get => t; set { t = value; onValueChanged.Invoke(value); } }
        public void SetTextWithoutNotify(string v) => t = v;
        public UnityEvent<string> onValueChanged { get; } = new UnityEvent<string>();
        public UnityEvent<string> onEndEdit { get; } = new UnityEvent<string>();
        public UnityEvent<string> onSubmit { get; } = new UnityEvent<string>();
    }
}

namespace UnityEngine.InputSystem.UI { public class InputSystemUIInputModule : Behaviour { } }

namespace UnityEngine.InputSystem
{
    public enum Key
    {
        None, Space, Enter, Tab, Backquote, Quote, Semicolon, Comma, Period, Slash, Backslash, LeftBracket, RightBracket, Minus, Equals,
        A, B, C, D, E, F, G, H, I, J, K, L, M, N, O, P, Q, R, S, T, U, V, W, X, Y, Z,
        Digit1, Digit2, Digit3, Digit4, Digit5, Digit6, Digit7, Digit8, Digit9, Digit0,
        LeftShift, RightShift, LeftAlt, RightAlt, LeftCtrl, RightCtrl, Escape, F1, F2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12,
    }

    public class Press
    {
        internal bool held, was;
        public bool isPressed => held;
        public bool wasPressedThisFrame => held && !was;
        public bool wasReleasedThisFrame => !held && was;
        public float ReadValue() => held ? 1f : 0f;
        public void Set(bool on) => held = on;
    }

    public class Value1 : Press { public float v; public new float ReadValue() => v; }

    /// <summary>A controller. Nobody has one until a test plugs it in.</summary>
    public class Gamepad
    {
        public static Gamepad current { get; set; }
        public Value2 leftStick { get; } = new Value2();
        public Value2 rightStick { get; } = new Value2();
        public Value1 leftTrigger { get; } = new Value1();
        public Value1 rightTrigger { get; } = new Value1();
        public Press rightShoulder { get; } = new Press();
        public Press buttonNorth { get; } = new Press();
        public Press buttonSouth { get; } = new Press();
        public Press selectButton { get; } = new Press();
        internal void End() { foreach (var b in new[] { rightShoulder, buttonNorth, buttonSouth, selectButton }) b.was = b.held; }
    }

    public class Value2 { public Vector2 v; public Vector2 ReadValue() => v; }

    public static class InputSystem
    {
        internal static void EndFrame()
        {
            Keyboard.current.End();
            Mouse.current.End();
            Gamepad.current?.End();
        }
    }

    public class Keyboard
    {
        public static Keyboard current { get; } = new Keyboard();
        readonly Dictionary<Key, Press> keys = new Dictionary<Key, Press>();
        public Press this[Key k] => keys.TryGetValue(k, out var p) ? p : keys[k] = new Press();
        internal void End() { foreach (var k in keys.Values) k.was = k.held; }
        public Press ctrlKey => this[Key.LeftCtrl]; public Press altKey => this[Key.LeftAlt]; public Press shiftKey => this[Key.LeftShift];
        public Press spaceKey => this[Key.Space]; public Press tabKey => this[Key.Tab]; public Press escapeKey => this[Key.Escape];
        public Press leftShiftKey => this[Key.LeftShift]; public Press rightShiftKey => this[Key.RightShift]; public Press leftCtrlKey => this[Key.LeftCtrl]; public Press enterKey => this[Key.Enter];
        public Press aKey => this[Key.A]; public Press cKey => this[Key.C]; public Press dKey => this[Key.D]; public Press eKey => this[Key.E]; public Press fKey => this[Key.F];
        public Press gKey => this[Key.G]; public Press pKey => this[Key.P]; public Press qKey => this[Key.Q]; public Press rKey => this[Key.R]; public Press sKey => this[Key.S]; public Press tKey => this[Key.T];
        public Press vKey => this[Key.V]; public Press wKey => this[Key.W]; public Press xKey => this[Key.X]; public Press yKey => this[Key.Y]; public Press zKey => this[Key.Z];
        public Press f3Key => this[Key.F3]; public Press digit1Key => this[Key.Digit1]; public Press digit2Key => this[Key.Digit2]; public Press digit3Key => this[Key.Digit3];
    }

    public class Mouse
    {
        public static Mouse current { get; } = new Mouse();
        public Value2 delta { get; } = new Value2();
        public Value2 scroll { get; } = new Value2();
        public Value2 position { get; } = new Value2();
        public Press leftButton { get; } = new Press();
        public Press rightButton { get; } = new Press();
        public Press middleButton { get; } = new Press();
        internal void End()
        {
            leftButton.was = leftButton.held;
            rightButton.was = rightButton.held;
            middleButton.was = middleButton.held;
            delta.v = scroll.v = default;
        }
    }
}

namespace UnityEngine.Profiling { public static class Profiler { public static long GetTotalReservedMemoryLong() => 1L << 30; } }
