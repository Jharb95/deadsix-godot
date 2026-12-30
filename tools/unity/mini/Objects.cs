// Objects, components, transforms, coroutines, scenes and the loop that runs them.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace UnityEngine
{
    public class Object
    {
        internal bool gone;
        public string name { get; set; } = "";
        public HideFlags hideFlags { get; set; }
        public static implicit operator bool(Object o) => !(o is null) && !o.gone;
        public static bool operator ==(Object a, Object b) => a ? ReferenceEquals(a, b) : !(b);
        public static bool operator !=(Object a, Object b) => !(a == b);
        public override bool Equals(object o) => ReferenceEquals(this, o) || o is null && gone;
        public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);

        internal virtual void Kill() => gone = true;

        public static void Destroy(Object o) => Destroy(o, 0f);
        public static void Destroy(Object o, float wait) { if (o) Mini.Doomed.Add((o, Time.time + wait)); }
        public static void DestroyImmediate(Object o) { if (o) o.Kill(); }
        public static void DontDestroyOnLoad(Object o) => ((o as GameObject) ?? ((Component)o).gameObject).stays = true;

        public static T Instantiate<T>(T what) where T : Object => Instantiate(what, null, false);
        public static T Instantiate<T>(T what, Transform parent) where T : Object => Instantiate(what, parent, false);
        public static T Instantiate<T>(T what, Vector3 at, Quaternion turn, Transform parent = null) where T : Object
        {
            var o = Instantiate(what, parent, true);
            ((o as GameObject) ?? ((Component)(Object)o).gameObject).transform.SetPositionAndRotation(at, turn);
            return o;
        }
        public static T Instantiate<T>(T what, Transform parent, bool worldStays) where T : Object
        {
            if (!what)
                throw new ArgumentException("The Object you want to instantiate is null.");
            if (what is GameObject g)
            {
                var copy = g.Copy();
                copy.name += "(Clone)";
                copy.transform.SetParent(parent, worldStays);
                copy.Wake();
                return (T)(Object)copy;
            }
            throw new NotSupportedException("MiniUnity can only copy GameObjects, not " + what.GetType());
        }

        public static T[] FindObjectsByType<T>(FindObjectsInactive inactive) where T : Object => Mini.Everything
            .Where(g => inactive == FindObjectsInactive.Include || g.activeInHierarchy).SelectMany(g => g.parts).OfType<T>().Where(c => c).ToArray();
        public static T[] FindObjectsByType<T>(FindObjectsInactive i, FindObjectsSortMode s) where T : Object => FindObjectsByType<T>(i);
        public static T[] FindObjectsByType<T>(FindObjectsSortMode s) where T : Object => FindObjectsByType<T>(FindObjectsInactive.Exclude);
        public static T FindFirstObjectByType<T>() where T : Object => FindObjectsByType<T>(FindObjectsInactive.Exclude).FirstOrDefault();
        public static T FindAnyObjectByType<T>() where T : Object => FindFirstObjectByType<T>();
        public static T FindAnyObjectByType<T>(FindObjectsInactive how) where T : Object => System.Linq.Enumerable.FirstOrDefault(FindObjectsByType<T>(how));
    }

    public enum FindObjectsInactive { Exclude, Include }
    public enum FindObjectsSortMode { None, InstanceID }
    public class ScriptableObject : Object { }

    public class Component : Object
    {
        public GameObject gameObject { get; internal set; }
        public Transform transform => gone ? throw new MissingReferenceException(GetType().Name) : gameObject.transform;
        public new string name { get => gameObject.name; set => gameObject.name = value; }
        public string tag { get => gameObject.tag; set => gameObject.tag = value; }
        public T GetComponent<T>() => gameObject.GetComponent<T>();
        public bool TryGetComponent<T>(out T c) => gameObject.TryGetComponent(out c);
        public T GetComponentInParent<T>(bool all) => gameObject.GetComponentInParent<T>();
        public T GetComponentInParent<T>() => gameObject.GetComponentInParent<T>();
        public T GetComponentInChildren<T>(bool all = false) => gameObject.GetComponentInChildren<T>(all);
        public T[] GetComponentsInChildren<T>(bool all = false) => gameObject.GetComponentsInChildren<T>(all);
        public T[] GetComponents<T>() => gameObject.GetComponents<T>();
        internal virtual void Added() { }
        internal override void Kill()
        {
            if (gone)
                return;
            (this as MonoBehaviour)?.Ends();
            gone = true;
            gameObject.parts.Remove(this);
        }
    }

    public class MissingComponentException : Exception { public MissingComponentException(string what) : base(what) { } }
    public class MissingReferenceException : Exception { public MissingReferenceException(string what) : base($"The object of type '{what}' has been destroyed but you are still trying to access it.") { } }

    public class Behaviour : Component
    {
        bool on = true;
        public bool enabled
        {
            get => on;
            set
            {
                if (on == value)
                    return;
                on = value;
                (this as MonoBehaviour)?.Switched();
            }
        }
        public bool isActiveAndEnabled => on && gameObject.activeInHierarchy;
    }

    public class YieldInstruction { }
    public class WaitForSeconds : YieldInstruction { internal float s; public WaitForSeconds(float s) => this.s = s; }
    public class WaitForSecondsRealtime : YieldInstruction { internal float s; public WaitForSecondsRealtime(float s) => this.s = s; }
    public class WaitForEndOfFrame : YieldInstruction { }
    public class WaitForFixedUpdate : YieldInstruction { }
    public class AsyncOperation : YieldInstruction { public bool isDone => true; public float progress => 1f; }

    public class Coroutine : YieldInstruction
    {
        internal readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();
        internal float until;
        internal Coroutine waitsFor;
        internal bool done;
    }

    public class MonoBehaviour : Behaviour
    {
        internal bool awake, started, shown;
        internal readonly List<Coroutine> routines = new List<Coroutine>();

        internal void Call(string what) => Mini.Call(this, what);

        internal void Wakes()
        {
            if (Mini.Building || awake || gone || !gameObject.activeInHierarchy)
                return;
            awake = true;
            Call("Awake");
            Switched();
        }

        internal void Switched()
        {
            var now = awake && !gone && isActiveAndEnabled;
            if (now == shown)
                return;
            shown = now;
            Call(now ? "OnEnable" : "OnDisable");
        }

        internal void Ends()
        {
            if (shown)
            {
                shown = false;
                Call("OnDisable");
            }
            routines.Clear();
            if (awake)
                Call("OnDestroy");
        }

        public Coroutine StartCoroutine(IEnumerator e)
        {
            var c = new Coroutine();
            c.stack.Push(e);
            routines.Add(c);
            Advance(c);
            return c;
        }

        public void Invoke(string what, float wait)
        {
            IEnumerator Later() { yield return new WaitForSeconds(wait); Call(what); }
            StartCoroutine(Later());
        }

        public void StopCoroutine(Coroutine c) => routines.Remove(c);
        public void StopAllCoroutines() => routines.Clear();

        internal void Advance(Coroutine c)
        {
            if (c.waitsFor != null && !c.waitsFor.done || Time.time < c.until)
                return;
            c.waitsFor = null;
            while (c.stack.Count > 0)
            {
                var top = c.stack.Peek();
                bool more;
                try
                {
                    more = top.MoveNext();
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    c.stack.Clear();
                    break;
                }
                if (gone)
                    return;
                if (!more)
                {
                    c.stack.Pop();
                    continue;
                }
                if (top.Current is IEnumerator inner)
                {
                    c.stack.Push(inner);
                    continue;
                }
                if (top.Current is WaitForSeconds w)
                    c.until = Time.time + w.s;
                else if (top.Current is Coroutine other)
                    c.waitsFor = other;
                return;
            }
            c.done = true;
            routines.Remove(c);
        }
    }

    public sealed class GameObject : Object
    {
        public Transform transform { get; }
        public string tag = "Untagged";
        public int layer;
        public bool isStatic;
        internal bool stays, on = true, made;
        internal readonly List<Component> parts = new List<Component>();

        public GameObject() : this("New Game Object") { }

        public GameObject(string name, params Type[] kinds)
        {
            this.name = name;
            var t = new RectTransform { gameObject = this };
            transform = t;
            parts.Add(t);
            made = true;
            Mini.Everything.Add(this);
            foreach (var k in kinds)
                if (k != typeof(RectTransform) && k != typeof(Transform))
                    AddComponent(k);
        }

        public bool activeSelf => on;
        public bool activeInHierarchy { get { for (var t = transform; !(t is null); t = t.parent) if (!t.gameObject.on) return false; return !gone; } }

        public void SetActive(bool to)
        {
            if (gone)
                throw new MissingReferenceException("GameObject");
            if (on == to)
                return;
            on = to;
            foreach (var t in GetComponentsInChildren<Transform>(true))
                foreach (var m in t.gameObject.parts.OfType<MonoBehaviour>().ToArray())
                    if (m.awake)
                        m.Switched();
                    else
                        m.Wakes();
        }

        public T AddComponent<T>() where T : Component => (T)AddComponent(typeof(T));

        public Component AddComponent(Type kind)
        {
            if (gone)
                throw new MissingReferenceException("GameObject");
            foreach (RequireComponent need in kind.GetCustomAttributes(typeof(RequireComponent), true))
                if (!parts.Any(p => need.kind.IsInstanceOfType(p)))
                    AddComponent(need.kind);
            Component c;
            Random.forbidden = true;                    // like Unity: not in the first value of a field
            try
            {
                c = (Component)Activator.CreateInstance(kind);
            }
            finally
            {
                Random.forbidden = false;
            }
            c.gameObject = this;
            parts.Add(c);
            c.Added();
            if (c is MonoBehaviour m)
                Mini.Scripts.Add(m);
            if (c is Rigidbody r)
                Mini.Bodies.Add(r);
            (c as MonoBehaviour)?.Wakes();
            return c;
        }

        public T GetComponent<T>() { foreach (var p in parts) if (p is T t) return t; return default; }
        public Component GetComponent(Type kind) => parts.FirstOrDefault(kind.IsInstanceOfType);
        public T[] GetComponents<T>() => parts.OfType<T>().ToArray();
        public bool TryGetComponent<T>(out T c) { c = GetComponent<T>(); return c != null; }
        public SceneManagement.Scene scene => default;
        public T GetComponentInParent<T>(bool all) => GetComponentInParent<T>();
        public T GetComponentInParent<T>() { for (var t = transform; !(t is null); t = t.parent) if (t.gameObject.TryGetComponent<T>(out var c)) return c; return default; }
        public T GetComponentInChildren<T>(bool all = false) => GetComponentsInChildren<T>(all).FirstOrDefault();

        public T[] GetComponentsInChildren<T>(bool all = false)
        {
            var found = new List<T>();
            void Look(Transform t)
            {
                if (!all && !t.gameObject.on)
                    return;
                foreach (var p in t.gameObject.parts)
                    if (p is T c)
                        found.Add(c);
                for (var i = 0; i < t.childCount; i++)
                    Look(t.GetChild(i));
            }
            Look(transform);
            return found.ToArray();
        }

        internal override void Kill()
        {
            if (gone)
                return;
            for (var i = transform.childCount - 1; i >= 0; i--)
                transform.GetChild(i).gameObject.Kill();
            foreach (var p in parts.OfType<MonoBehaviour>().ToArray())
                p.Ends();
            foreach (var p in parts.ToArray())
                p.gone = true;
            transform.Leave();
            gone = true;
            Mini.Everything.Remove(this);
            foreach (var c in parts.OfType<Collider>())
                Physics.Forget(c);
        }

        internal void Wake()
        {
            foreach (var m in GetComponentsInChildren<MonoBehaviour>(true))
                m.Wakes();
        }

        /// <summary>For models: the tree, and what's drawn on it.</summary>
        internal GameObject Copy()
        {
            var twins = new Dictionary<Transform, Transform>();
            GameObject One(GameObject from)
            {
                var g = new GameObject(from.name) { layer = from.layer, tag = from.tag };
                g.on = from.on;
                g.transform.localPosition = from.transform.localPosition;
                g.transform.localRotation = from.transform.localRotation;
                g.transform.localScale = from.transform.localScale;
                twins[from.transform] = g.transform;
                foreach (var p in from.parts)
                    if (p is ICopied c)
                        c.CopyTo((ICopied)g.AddComponent(p.GetType()));
                    else if (!(p is Transform) && !(p is Animator))
                        throw new NotSupportedException("MiniUnity can't copy a " + p.GetType());
                for (var i = 0; i < from.transform.childCount; i++)
                    One(from.transform.GetChild(i).gameObject).transform.SetParent(g.transform, false);
                return g;
            }
            var copy = One(this);
            foreach (var s in copy.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                s.bones = s.bones?.Select(b => twins[b]).ToArray();
                if (s.rootBone)
                    s.rootBone = twins[s.rootBone];
            }
            return copy;
        }

        public static GameObject CreatePrimitive(PrimitiveType what)
        {
            var g = new GameObject(what.ToString(), typeof(MeshFilter), typeof(MeshRenderer));
            g.GetComponent<MeshFilter>().sharedMesh = new Mesh { name = what.ToString(), bounds = new Bounds(Vector3.zero, Vector3.one) };
            g.AddComponent(what == PrimitiveType.Sphere ? typeof(SphereCollider) : typeof(BoxCollider));
            return g;
        }

        public static GameObject Find(string name) => Mini.Everything.FirstOrDefault(g => g.name == name && g.activeInHierarchy);
    }

    internal interface ICopied { void CopyTo(ICopied to); }
    public enum PrimitiveType { Sphere, Capsule, Cylinder, Cube, Plane, Quad }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public class RequireComponent : Attribute { internal Type kind; public RequireComponent(Type kind) => this.kind = kind; }
    public class SerializeField : Attribute { }
    public class HideInInspector : Attribute { }
    public class SelectionBase : Attribute { }
    public class DisallowMultipleComponent : Attribute { }
    public class DefaultExecutionOrder : Attribute { public DefaultExecutionOrder(int order) { } }
    [AttributeUsage(AttributeTargets.Field)] public class RangeAttribute : Attribute { public RangeAttribute(float min, float max) { } }
    public class HeaderAttribute : Attribute { public HeaderAttribute(string words) { } }
    public class TooltipAttribute : Attribute { public TooltipAttribute(string words) { } }
    public enum RuntimeInitializeLoadType { AfterSceneLoad, BeforeSceneLoad, AfterAssembliesLoaded, BeforeSplashScreen, SubsystemRegistration }
    public class RuntimeInitializeOnLoadMethodAttribute : Attribute { public readonly RuntimeInitializeLoadType when; public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType when = 0) => this.when = when; }

    public enum Space { World, Self }
    public class Transform : Component, IEnumerable
    {
        Transform over;
        readonly List<Transform> down = new List<Transform>();
        Vector3 lp, ls = Vector3.one, wp, ws;
        Quaternion lr = Quaternion.identity, wr;
        bool stale = true;
        internal int version;                       // goes over whenever it moves

        internal Transform() { }

        void Stale()
        {
            version++;
            if (stale)
                return;
            stale = true;
            foreach (var c in down)
                c.Stale();
        }

        void Fresh()
        {
            if (!stale)
                return;
            if (over is null)
                (wp, wr, ws) = (lp, lr, ls);
            else
            {
                over.Fresh();
                wp = over.wp + over.wr * Vector3.Scale(over.ws, lp);
                wr = over.wr * lr;
                ws = Vector3.Scale(over.ws, ls);
            }
            stale = false;
        }

        internal int Version { get { Fresh(); return version; } }

        public bool hasChanged { get; set; } = true;             // the tests set it themselves
        public Transform parent { get => over; set => SetParent(value, true); }
        public Transform root => over is null ? this : over.root;
        public int childCount => down.Count;
        public void SetAsFirstSibling() { over?.down.Remove(this); over?.down.Insert(0, this); }
        public Transform GetChild(int i) => down[i];
        public IEnumerator GetEnumerator() => down.ToArray().GetEnumerator();
        public Vector3 localPosition { get => lp; set { Check(value.x + value.y + value.z); lp = value; Stale(); } }
        public Quaternion localRotation { get => lr; set { Check(value.x + value.y + value.z + value.w); lr = value; Stale(); } }
        public Vector3 localScale { get => ls; set { Check(value.x + value.y + value.z); ls = value; Stale(); } }
        public Vector3 lossyScale { get { Fresh(); return ws; } }
        public Vector3 position { get { Fresh(); return wp; } set => localPosition = over is null ? value : over.InverseTransformPoint(value); }
        public Quaternion rotation { get { Fresh(); return wr; } set => localRotation = over is null ? value : Quaternion.Inverse(over.rotation) * value; }
        public Vector3 eulerAngles { get => rotation.eulerAngles; set => rotation = Quaternion.Euler(value); }
        public Vector3 localEulerAngles { get => lr.eulerAngles; set => localRotation = Quaternion.Euler(value); }
        public Vector3 forward { get => rotation * Vector3.forward; set => rotation = Quaternion.LookRotation(value); }
        public Vector3 right => rotation * Vector3.right;
        public Vector3 up { get => rotation * Vector3.up; }

        static void Check(float sum)
        {
            if (float.IsNaN(sum) || float.IsInfinity(sum))
                throw new ArgumentException("a transform was given a number that isn't one");
        }

        public void SetPositionAndRotation(Vector3 p, Quaternion r) { position = p; rotation = r; }
        public void SetLocalPositionAndRotation(Vector3 p, Quaternion r) { localPosition = p; localRotation = r; }
        public Vector3 TransformPoint(float x, float y, float z) => TransformPoint(new Vector3(x, y, z));
        public Vector3 TransformPoint(Vector3 p) { Fresh(); return wp + wr * Vector3.Scale(ws, p); }
        public Vector3 TransformDirection(Vector3 v) => rotation * v;
        public Vector3 TransformVector(Vector3 v) { Fresh(); return wr * Vector3.Scale(ws, v); }
        public Matrix4x4 worldToLocalMatrix => Matrix4x4.TRS(position, rotation, lossyScale).inverse;
        public Matrix4x4 localToWorldMatrix => Matrix4x4.TRS(position, rotation, lossyScale);
        public Vector3 InverseTransformPoint(Vector3 p)
        {
            Fresh();
            var v = Quaternion.Inverse(wr) * (p - wp);
            return new Vector3(ws.x == 0 ? 0 : v.x / ws.x, ws.y == 0 ? 0 : v.y / ws.y, ws.z == 0 ? 0 : v.z / ws.z);
        }
        public Vector3 InverseTransformDirection(Vector3 v) => Quaternion.Inverse(rotation) * v;
        public void Rotate(float x, float y, float z) => localRotation *= Quaternion.Euler(x, y, z);
        public void Rotate(Vector3 v) => Rotate(v.x, v.y, v.z);
        public void Rotate(float x, float y, float z, Space space) => Rotate(new Vector3(x, y, z), space);
        public void Rotate(Vector3 v, Space space) { if (space == Space.World) rotation = Quaternion.Euler(v) * rotation; else Rotate(v); }
        public void Rotate(Vector3 axis, float by) => localRotation *= Quaternion.AngleAxis(by, axis);
        public void Translate(Vector3 v) => position += rotation * v;
        public void LookAt(Vector3 at) => rotation = Quaternion.LookRotation(at - position);
        public bool IsChildOf(Transform t) { for (var a = this; !(a is null); a = a.over) if (ReferenceEquals(a, t)) return true; return false; }

        public void SetParent(Transform to) => SetParent(to, true);

        public void SetParent(Transform to, bool worldStays)
        {
            if (gone)
                throw new MissingReferenceException("Transform");
            var was = gameObject.activeInHierarchy;
            Vector3 p = position, s = lossyScale;
            var r = rotation;
            if (!(over is null))
                over.down.Remove(this);
            over = to ? to : null;
            if (!(over is null))
                over.down.Add(this);
            Stale();
            if (worldStays)
            {
                SetPositionAndRotation(p, r);
                var o = over is null ? Vector3.one : over.lossyScale;
                localScale = new Vector3(s.x / o.x, s.y / o.y, s.z / o.z);
            }
            if (was != gameObject.activeInHierarchy)
                foreach (var m in gameObject.GetComponentsInChildren<MonoBehaviour>(true))
                    if (m.awake) m.Switched(); else m.Wakes();
        }

        internal void Leave() { if (!(over is null)) over.down.Remove(this); }
        public void SetAsLastSibling() => SetSiblingIndex(int.MaxValue);
        public void SetSiblingIndex(int i) { if (over is null) return; over.down.Remove(this); over.down.Insert(Math.Min(i, over.down.Count), this); }
        public int GetSiblingIndex() => over is null ? 0 : over.down.IndexOf(this);
        public Transform Find(string path) { var t = this; foreach (var n in path.Split('/')) { t = t.down.FirstOrDefault(c => c.name == n); if (t is null) return null; } return t; }
    }

    public class RectTransform : Transform
    {
        public Vector2 anchorMin { get; set; } = new Vector2(0.5f, 0.5f);
        public Vector2 anchorMax { get; set; } = new Vector2(0.5f, 0.5f);
        public Vector2 pivot { get; set; } = new Vector2(0.5f, 0.5f);
        public Vector2 anchoredPosition { get; set; }
        public Vector2 sizeDelta { get; set; } = new Vector2(100, 100);
        public Vector2 offsetMin
        {
            get => anchoredPosition - Vector2.Scale(sizeDelta, pivot);
            set { var by = value - offsetMin; sizeDelta -= by; anchoredPosition += Vector2.Scale(by, Vector2.one - pivot); }
        }
        public Vector2 offsetMax
        {
            get => anchoredPosition + Vector2.Scale(sizeDelta, Vector2.one - pivot);
            set { var by = value - offsetMax; sizeDelta += by; anchoredPosition += Vector2.Scale(by, pivot); }
        }
        public Rect rect
        {
            get
            {
                if (!(parent is RectTransform over))
                    return new Rect(0, 0, 1920, 1080);                  // a canvas
                var room = over.rect;
                var size = Vector2.Scale(new Vector2(room.width, room.height), anchorMax - anchorMin) + sizeDelta;
                return new Rect(-size.x * pivot.x, -size.y * pivot.y, size.x, size.y);
            }
        }
    }

    public static class Time
    {
        public static float timeScale { get; set; } = 1f;
        public static float deltaTime { get; internal set; }
        public static float unscaledDeltaTime { get; internal set; }
        public static float fixedDeltaTime { get; set; } = 0.02f;
        public static float time { get; internal set; }
        public static double timeAsDouble => time;
        public static double fixedTimeAsDouble => time;         // the stand-in steps the physics once for every picture
        public static float unscaledTime { get; internal set; }
        public static float realtimeSinceStartup => unscaledTime;
        public static int frameCount { get; internal set; }
    }

    public static class Debug
    {
        public static int Errors;
        public static void Log(object o) => Console.WriteLine("  " + o);
        public static void LogWarning(object o) => Console.WriteLine("  warning: " + o);
        public static void LogError(object o) { Errors++; Console.WriteLine("ERROR: " + o); }
        public static void LogException(Exception e) => LogError(e);
        public static void Assert(bool ok, string words = "") { if (!ok) LogError("Assert: " + words); }
        public static void DrawLine(Vector3 a, Vector3 b, Color c = default, float t = 0) { }
    }

    public enum LogType { Error, Assert, Warning, Log, Exception }

    public static class Application
    {
        public static bool isEditor => true;
        public static string dataPath => System.IO.Path.GetFullPath("Assets");
        public static bool CanStreamedLevelBeLoaded(string name) => true;
        public delegate void LogCallback(string words, string trace, LogType kind);
        public static event LogCallback logMessageReceived;
        public static bool isBatchMode => true;
        public static bool isPlaying { get; set; } = true;
        public static bool isFocused => true;
        public static bool runInBackground { get; set; }
        public static int targetFrameRate { get; set; }
        public static string persistentDataPath { get; set; } = System.IO.Path.GetTempPath();
        public static string version => "mini";
        public static event Action quitting;
        public static void Quit() { Mini.Quit = true; quitting?.Invoke(); }
        public static void OpenURL(string url) { }
    }

    public static class PlayerPrefs
    {
        static readonly Dictionary<string, object> kept = new Dictionary<string, object>();
        public static float GetFloat(string k, float or = 0f) => kept.TryGetValue(k, out var v) ? (float)v : or;
        public static int GetInt(string k, int or = 0) => kept.TryGetValue(k, out var v) ? (int)v : or;
        public static string GetString(string k, string or = "") => kept.TryGetValue(k, out var v) ? (string)v : or;
        public static void SetFloat(string k, float v) => kept[k] = v;
        public static void SetInt(string k, int v) => kept[k] = v;
        public static void SetString(string k, string v) => kept[k] = v;
        public static bool HasKey(string k) => kept.ContainsKey(k);
        public static void DeleteKey(string k) => kept.Remove(k);
        public static void Save() { }
    }

    /// <summary>The loop.</summary>
    public static class Mini
    {
        internal static readonly List<GameObject> Everything = new List<GameObject>();
        internal static readonly List<MonoBehaviour> Scripts = new List<MonoBehaviour>();
        internal static readonly List<Rigidbody> Bodies = new List<Rigidbody>();
        internal static readonly List<(Object what, float when)> Doomed = new List<(Object, float)>();
        internal static string NextScene;
        internal static bool Building;
        public static bool Quit;
        /// <summary>Builds a scene of this name. Set by the test.</summary>
        public static Action<string> MakeScene;
        /// <summary>What happens between frames: the test presses keys here.</summary>
        public static Action Between;

        static readonly Dictionary<(Type, string), MethodInfo> found = new Dictionary<(Type, string), MethodInfo>();

        static MethodInfo Find(Type kind, string what)
        {
            if (found.TryGetValue((kind, what), out var m))
                return m;
            var takes = what == "OnApplicationFocus" ? 1 : 0;
            for (var t = kind; t != null && t != typeof(MonoBehaviour) && m == null; t = t.BaseType)
            {
                // Unity only looks at the name: a Start with parameters hides the real one further down, and then neither runs
                var all = t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly).Where(x => x.Name == what).ToArray();
                if (all.Any(x => x.GetParameters().Length > takes))
                {
                    Debug.LogError($"{t.Name} has a {what} with parameters. Unity takes that for its own {what} and runs neither: call it something else");
                    break;
                }
                m = all.FirstOrDefault();
            }
            return found[(kind, what)] = m;
        }

        internal static void Call(MonoBehaviour on, string what)
        {
            var m = Find(on.GetType(), what);
            if (m == null)
                return;
            try
            {
                if (m.ReturnType == typeof(IEnumerator))
                    on.StartCoroutine((IEnumerator)m.Invoke(on, null));
                else if (m.GetParameters().Length == 1)
                    m.Invoke(on, new object[] { true });
                else
                    m.Invoke(on, null);
            }
            catch (TargetInvocationException e)
            {
                Debug.LogException(e.InnerException);
            }
        }

        /// <summary>What Unity does before the first scene.</summary>
        public static void Begin(params Assembly[] with)
        {
            foreach (var when in new[] { RuntimeInitializeLoadType.SubsystemRegistration, RuntimeInitializeLoadType.BeforeSceneLoad })
                foreach (var a in with)
                    foreach (var t in a.GetTypes())
                        foreach (var m in t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                            if (m.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>()?.when == when)
                                m.Invoke(null, null);
        }

        // what the game makes while it runs, and not what comes out of a file or is kept in a scene
        static readonly List<WeakReference<Object>> made = new List<WeakReference<Object>>();
        static int files;

        internal static void Made(Object o)
        {
            if (files == 0 && !Building)
                lock (made)
                    made.Add(new WeakReference<Object>(o));
        }

        internal static T File<T>(Func<T> read)
        {
            files++;
            try { return read(); }
            finally { files--; }
        }

        /// <summary>
        /// What the editor does when you press Play again: everything the game made is gone, the clock starts over, and whatever
        /// is static in the game's code stays as it was.
        /// </summary>
        public static void PlayAgain(params Assembly[] with)
        {
            foreach (var g in Everything.Where(g => g.transform.parent is null).ToArray())
                g.Kill();
            Everything.RemoveAll(g => g.gone);
            foreach (var m in made)
                if (m.TryGetTarget(out var o))
                    o.Kill();
            made.Clear();
            Doomed.Clear();
            Time.time = Time.unscaledTime = 0f;
            Time.timeScale = 1f;
            Begin(with);
        }

        /// <summary>Things in the scene that are drawn, or stopped by, with something that's gone.</summary>
        public static IEnumerable<string> Stale()
        {
            static bool Gone(Object o) => !(o is null) && o.gone;
            foreach (var g in Everything)
                foreach (var c in g.parts)
                    if (c is MeshFilter f && Gone(f.sharedMesh) || c is MeshCollider s && Gone(s.sharedMesh) || c is Renderer r && r.sharedMaterials.Any(Gone)
                        || c is UI.Image i && Gone(i.sprite) || c is UI.RawImage p && Gone(p.texture) || c is UI.Graphic a && Gone(a.material))
                        yield return $"{c.GetType().Name} of {g.name}";
        }

        static void OpenScene()
        {
            var name = NextScene;
            NextScene = null;
            foreach (var g in Everything.Where(g => g.transform.parent is null && !g.stays).ToArray())
                g.Kill();
            Everything.RemoveAll(g => g.gone);
            SceneManagement.SceneManager.Now = name;
            Building = true;                        // like in Unity, nothing wakes up before the whole scene is there
            MakeScene(name);
            Building = false;
            foreach (var g in Everything.ToArray())
                foreach (var m in g.parts.OfType<MonoBehaviour>().ToArray())
                    m.Wakes();
        }

        static List<MonoBehaviour> Live()
        {
            Scripts.RemoveAll(m => m.gone);
            Bodies.RemoveAll(b => b.gone);
            return Scripts.Where(m => m.isActiveAndEnabled).ToList();
        }

        static float late;                              // how far FixedUpdate is behind

        /// <summary>Something touched it.</summary>
        internal static void Tell(MonoBehaviour m, string what, Collision c)
        {
            var how = m.GetType().GetMethod(what, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            try { how?.Invoke(m, how.GetParameters().Length == 0 ? null : new object[] { c }); }
            catch (TargetInvocationException e) { Debug.LogException(e.InnerException); }
        }

        public static void Frame(float dt)
        {
            if (NextScene != null)
                OpenScene();
            dt = MathF.Min(dt, 0.1f);
            Time.frameCount++;
            Time.unscaledDeltaTime = dt;
            Time.unscaledTime += dt;
            Time.deltaTime = dt * Time.timeScale;
            Time.time += Time.deltaTime;
            Between?.Invoke();
            var live = Live();
            foreach (var m in live)
                if (!m.started && !m.gone && m.isActiveAndEnabled)
                {
                    m.started = true;
                    m.Call("Start");
                }
            for (late += Time.deltaTime; late >= Time.fixedDeltaTime; late -= Time.fixedDeltaTime)
            {
                foreach (var m in live)
                    if (!m.gone && m.started && m.isActiveAndEnabled)
                        m.Call("FixedUpdate");
                Physics.RealStep(Time.fixedDeltaTime);
            }
            Physics.Step(Time.deltaTime);
            foreach (var m in live)
                if (!m.gone && m.started && m.isActiveAndEnabled)
                    m.Call("Update");
            foreach (var m in live)
                foreach (var c in m.routines.ToArray())
                    if (!m.gone && m.gameObject.activeInHierarchy)
                        m.Advance(c);
            Animations.AnimationMixerPlayable.MoveAll();
            foreach (var m in live)
                if (!m.gone && m.started && m.isActiveAndEnabled)
                    m.Call("LateUpdate");
            Animations.AnimationMixerPlayable.Check();
            foreach (var l in Everything.Where(g => !g.gone && g.activeInHierarchy).Select(g => g.GetComponent<LineRenderer>()))
                if (l && l.enabled && l.startWidth > 0.5f)
                    Debug.LogError("A line as wide as a door: nobody said how thin it should be");
            foreach (var d in Doomed.Where(d => d.when <= Time.time).ToArray())
                if (d.what)
                    d.what.Kill();
            Doomed.RemoveAll(d => !d.what);
            InputSystem.InputSystem.EndFrame();
        }

        public static IEnumerable<GameObject> All => Everything;
    }
}

namespace UnityEngine.SceneManagement
{
    public enum LoadSceneMode { Single, Additive }

    public struct Scene { public static bool operator ==(Scene a, Scene b) => a.name == b.name; public static bool operator !=(Scene a, Scene b) => a.name != b.name; public string name; public string path; public bool isLoaded => true; public bool isDirty => false; }

    public static class SceneManager
    {
        internal static string Now = "";
        public static void LoadScene(string name) => Mini.NextScene = name;
        public static AsyncOperation LoadSceneAsync(string name) { LoadScene(name); return new AsyncOperation(); }
        public static int sceneCount => 1;
        public static void MoveGameObjectToScene(GameObject g, Scene s) { }
        public static Scene GetActiveScene() => new Scene { name = Now };
    }
}

namespace Unity.Scripting.LifecycleManagement { public class NoAutoStaticsCleanup : System.Attribute { } }
