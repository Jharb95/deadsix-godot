// What the city, the bags and their screens need on top of the rest. The pictures and the light stay empty.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.Rendering;

namespace UnityEngine
{
    public struct Vector2Int : IEquatable<Vector2Int>
    {
        public int x, y;
        public static Vector2Int zero => default;
        public Vector2Int(int x, int y) { this.x = x; this.y = y; }
        public bool Equals(Vector2Int o) => x == o.x && y == o.y;
        public override bool Equals(object o) => o is Vector2Int v && Equals(v);
        public override int GetHashCode() => HashCode.Combine(x, y);
        public static bool operator ==(Vector2Int a, Vector2Int b) => a.Equals(b);
        public static bool operator !=(Vector2Int a, Vector2Int b) => !a.Equals(b);
        public override string ToString() => $"({x}, {y})";
    }

    public struct Vector3Int { public int x, y, z; public Vector3Int(int x, int y, int z) { this.x = x; this.y = y; this.z = z; } }

    public struct Matrix4x4
    {
        Vector4 a, b, c;                // the rows
        public static Matrix4x4 identity => new Matrix4x4 { a = new Vector4(1, 0), b = new Vector4(0, 1), c = new Vector4(0, 0, 1) };
        public float this[int row, int col]
        {
            get { var r = row == 0 ? a : row == 1 ? b : c; return col == 0 ? r.x : col == 1 ? r.y : col == 2 ? r.z : r.w; }
            set
            {
                ref var r = ref a;
                if (row == 1) r = ref b;
                if (row == 2) r = ref c;
                if (col == 0) r.x = value; else if (col == 1) r.y = value; else if (col == 2) r.z = value; else r.w = value;
            }
        }
        public static Matrix4x4 TRS(Vector3 p, Quaternion q, Vector3 s)
        {
            Vector3 x = q * Vector3.right * s.x, y = q * Vector3.up * s.y, z = q * Vector3.forward * s.z;
            return new Matrix4x4 { a = new Vector4(x.x, y.x, z.x, p.x), b = new Vector4(x.y, y.y, z.y, p.y), c = new Vector4(x.z, y.z, z.z, p.z) };
        }
        public Vector4 GetColumn(int i) => new Vector4(this[0, i], this[1, i], this[2, i], i == 3 ? 1f : 0f);
        public Vector3 MultiplyVector(Vector3 v) => new Vector3(a.x * v.x + a.y * v.y + a.z * v.z, b.x * v.x + b.y * v.y + b.z * v.z, c.x * v.x + c.y * v.y + c.z * v.z);
        public Vector3 MultiplyPoint3x4(Vector3 v) => MultiplyVector(v) + new Vector3(a.w, b.w, c.w);
        public static Matrix4x4 operator *(Matrix4x4 m, Matrix4x4 n)
        {
            var r = identity;
            for (var i = 0; i < 3; i++)
                for (var j = 0; j < 4; j++)
                    r[i, j] = m[i, 0] * n[0, j] + m[i, 1] * n[1, j] + m[i, 2] * n[2, j] + (j == 3 ? m[i, 3] : 0f);
            return r;
        }
        public Matrix4x4 inverse
        {
            get
            {
                var k = 1f / determinant;
                Vector3 x = Vector3.Cross(b, c) * k, y = Vector3.Cross(c, a) * k, z = Vector3.Cross(a, b) * k;      // the columns
                var r = new Matrix4x4 { a = new Vector4(x.x, y.x, z.x), b = new Vector4(x.y, y.y, z.y), c = new Vector4(x.z, y.z, z.z) };
                var to = r.MultiplyVector(new Vector3(a.w, b.w, c.w));
                (r.a.w, r.b.w, r.c.w) = (-to.x, -to.y, -to.z);
                return r;
            }
        }
        Vector3 Column(int i) => new Vector3(this[0, i], this[1, i], this[2, i]);
        public Vector3 lossyScale => new Vector3(Column(0).magnitude * (determinant < 0f ? -1f : 1f), Column(1).magnitude, Column(2).magnitude);
        public Quaternion rotation => Quaternion.LookRotation(Column(2), Column(1));
        public static bool operator ==(Matrix4x4 m, Matrix4x4 n) => m.a.Equals(n.a) && m.b.Equals(n.b) && m.c.Equals(n.c);
        public static bool operator !=(Matrix4x4 m, Matrix4x4 n) => !(m == n);
        public float determinant => Vector3.Dot(a, Vector3.Cross(b, c));
    }

    public class Texture2DArray : Texture
    {
        public Texture2DArray(int w, int h, int depth, Experimental.Rendering.GraphicsFormat f, Experimental.Rendering.TextureCreationFlags how, int mips) { width = w; height = h; }
    }

    public class Texture3D : Texture
    {
        readonly int count;
        public Texture3D(int w, int h, int depth, TextureFormat f, bool mips) { width = w; height = h; count = w * h * depth; }
        public void SetPixels32(Color32[] c) { if (c.Length != count) throw new ArgumentException("not the right number of dots"); }
        public void Apply(bool a = true, bool b = false) { }
    }

    public static class Graphics { public static void CopyTexture(Texture from, int a, Texture to, int b) { } }

    public class LOD { public LOD(float at, Renderer[] all) { } }
    public class LODGroup : Behaviour { public void SetLODs(LOD[] all) { } public Vector3 localReferencePoint; public float size; }
    [Flags] public enum HideFlags { None = 0, HideInHierarchy = 1, DontSaveInEditor = 4, DontSaveInBuild = 16, HideAndDontSave = 61 }
    public enum MotionVectorGenerationMode { Camera, Object, ForceNoMotion }

    public static class Gizmos
    {
        public static Color color { get; set; }
        public static Matrix4x4 matrix { get; set; }
        public static void DrawWireSphere(Vector3 p, float r) { }
        public static void DrawSphere(Vector3 p, float r) { }
        public static void DrawWireCube(Vector3 p, Vector3 s) { }
        public static void DrawCube(Vector3 p, Vector3 s) { }
        public static void DrawLine(Vector3 a, Vector3 b) { }
    }
}

namespace UnityEngine.Experimental.Rendering
{
    public enum GraphicsFormat { None }
    [Flags] public enum TextureCreationFlags { None = 0, MipChain = 1 }
}

namespace UnityEngine.Rendering
{
    public enum VertexAttribute { Position, Normal, Tangent, Color, TexCoord0, TexCoord1 }
    public enum VertexAttributeFormat { Float32, Float16, UNorm8, SNorm8 }
    public struct VertexAttributeDescriptor
    {
        public int size;
        public VertexAttributeDescriptor(VertexAttribute a, VertexAttributeFormat f, int n) => size = n * (f == VertexAttributeFormat.Float32 ? 4 : f == VertexAttributeFormat.Float16 ? 2 : 1);
    }
    public struct SubMeshDescriptor { public int from, count; public SubMeshDescriptor(int from, int count) { this.from = from; this.count = count; } }
    [Flags] public enum MeshUpdateFlags { Default = 0, DontValidateIndices = 1, DontRecalculateBounds = 8 }
    public enum IndexFormat { UInt16, UInt32 }
    public enum LightProbeUsage { Off, BlendProbes }
    public enum BlendMode { Zero, One, SrcAlpha = 5, OneMinusSrcAlpha = 10 }
    public enum CullMode { Off, Front, Back }
    public enum RenderQueue { Background = 1000, Geometry = 2000, AlphaTest = 2450, Transparent = 3000 }
}

namespace UnityEngine.EventSystems
{
    public interface IPointerEnterHandler { void OnPointerEnter(PointerEventData e); }
    public interface IPointerExitHandler { void OnPointerExit(PointerEventData e); }
    public interface IPointerDownHandler { void OnPointerDown(PointerEventData e); }
    public interface IPointerClickHandler { void OnPointerClick(PointerEventData e); }
    public interface IBeginDragHandler { void OnBeginDrag(PointerEventData e); }
    public interface IDragHandler { void OnDrag(PointerEventData e); }
    public interface IEndDragHandler { void OnEndDrag(PointerEventData e); }
    public interface IDropHandler { void OnDrop(PointerEventData e); }
    public struct RaycastResult { public GameObject gameObject; }
    public class PointerEventData
    {
        public enum InputButton { Left, Right, Middle }
        public InputButton button { get; set; }
        public int clickCount { get; set; } = 1;
        public Vector2 position { get; set; }
        public RaycastResult pointerCurrentRaycast { get; set; }
    }
}

namespace UnityEditor
{
    using UnityEngine;
    public enum PlayModeStateChange { EnteredEditMode, ExitingEditMode, EnteredPlayMode, ExitingPlayMode }
    public static class EditorPrefs { public static bool GetBool(string k, bool v) => v; public static void SetBool(string k, bool v) { } }
    public static class Menu { public static void SetChecked(string path, bool on) { } }
    public class SceneView : UnityEngine.Object { public static SceneView lastActiveSceneView => null; public Camera camera => null; public static void RepaintAll() { } }
    public class SceneVisibilityManager { public static SceneVisibilityManager instance { get; } = new SceneVisibilityManager(); public void DisablePicking(GameObject g, bool all) { } }
}
