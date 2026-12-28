// The few things the scene builders use from UnityEditor, so the real scenes can be built here too.
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnityEditor
{
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)] public class MenuItem : Attribute { public MenuItem(string path, bool check = false) { } }
    public class InitializeOnLoadAttribute : Attribute { }
    public class InitializeOnLoadMethodAttribute : Attribute { }
    public static class EditorApplication { public static bool isPlaying { get; set; } public static event Action update, delayCall, hierarchyChanged; public static event Action<PlayModeStateChange> playModeStateChanged; public static double timeSinceStartup => 0; public static bool isCompiling, isUpdating, isPlayingOrWillChangePlaymode; }
    public static class AssemblyReloadEvents { public static event Action beforeAssemblyReload; }
    public static class Undo { public static event Action undoRedoPerformed; public static void RecordObject(Object o, string what) { } public static void RegisterCreatedObjectUndo(Object o, string what) { } }
    [Flags] public enum SelectionMode { TopLevel = 1, Editable = 8 }
    public static class Selection { public static Object[] objects { get; set; } = new Object[0]; public static GameObject[] gameObjects => objects.OfType<GameObject>().ToArray(); public static GameObject activeGameObject { get; set; } public static Transform activeTransform => activeGameObject ? activeGameObject.transform : null; public static Transform[] GetTransforms(SelectionMode how) => activeGameObject ? new[] { activeGameObject.transform } : new Transform[0]; }
    public class CustomEditor : Attribute { public CustomEditor(Type t) { } }
    public class CanEditMultipleObjects : Attribute { }
    public class SerializedProperty { public int intValue; }
    public class SerializedObject { public SerializedObject() { } public SerializedObject(Object o) { } public void ApplyModifiedPropertiesWithoutUndo() { } public void Update() { } public void ApplyModifiedProperties() { } public SerializedProperty FindProperty(string name) => null; }
    public class Editor { public Object target; public Object[] targets; public SerializedObject serializedObject; public virtual void OnInspectorGUI() { } }
    public class EditorWindow { public static T GetWindow<T>(string title) where T : EditorWindow => null; public void Repaint() { } }
    public enum MessageType { None, Info }
    public static class EditorGUILayout
    {
        public static void HelpBox(string text, MessageType kind) { }
        public static void PropertyField(SerializedProperty p) { }
        public static string TextField(string name, string text) => text;
        public static Vector2 BeginScrollView(Vector2 at) => at;
        public static void EndScrollView() { }
    }
    public static class SessionState { public static bool GetBool(string k, bool v) => v; public static void SetBool(string k, bool v) { } public static void EraseBool(string k) { } }
    public static class EditorUtility { public static void RequestScriptReload() { } public static bool DisplayDialog(string title, string text, string yes, string no) => true; }
    public enum ImportAssetOptions { Default, ForceUpdate }
    public class EditorBuildSettingsScene { public string path; public bool enabled; public EditorBuildSettingsScene(string path, bool on) => (this.path, enabled) = (path, on); }
    public class SceneAsset : Object { }
    public static class EditorBuildSettings { public static EditorBuildSettingsScene[] scenes = new EditorBuildSettingsScene[0]; }

    public static class AssetDatabase
    {
        static readonly System.Collections.Generic.Dictionary<string, Object> kept = new System.Collections.Generic.Dictionary<string, Object>();
        public static T LoadAssetAtPath<T>(string path) where T : Object
        {
            if (kept.TryGetValue(path, out var had))
                return had as T;
            var at = Path.Combine(Resources.Folder, "..", "..", path);
            if (typeof(T) == typeof(GameObject))
                return (T)(kept[path] = File.Exists(at) ? Model.Read(at) : null);
            if (typeof(T) == typeof(Texture2D))
                return File.Exists(at) ? (T)(Object)new Texture2D(4, 4) { from = Path.GetFullPath(at) } : null;
            return null;
        }
        public static string GetAssetPath(Object o) => o is Mesh m && m.from != null ? m.from.Substring(m.from.LastIndexOf("/Assets/") + 1).Split('#')[0] : "";
        public static void CreateAsset(Object o, string path) => kept[path] = o;
        public static void ImportAsset(string path, ImportAssetOptions how) { }
        public static void SaveAssets() { }
        public static bool MoveAssetToTrash(string path) { File.Delete(path); return true; }
    }

    public static class PrefabUtility
    {
        static readonly System.Collections.Generic.HashSet<GameObject> made = new System.Collections.Generic.HashSet<GameObject>();
        public static Object InstantiatePrefab(Object o, Transform to = null) { var g = Object.Instantiate((GameObject)o, to, false); made.Add(g); return g; }
        public static GameObject Duplicate(GameObject g) { var c = Object.Instantiate(g, g.transform.parent, false); if (made.Contains(g)) made.Add(c); return c; }     // Ctrl+D
        public static GameObject GetNearestPrefabInstanceRoot(Object o)
        {
            for (var t = ((GameObject)o).transform; t; t = t.parent)
                if (made.Contains(t.gameObject))
                    return t.gameObject;
            return null;
        }
    }
}

namespace UnityEditor.SceneManagement
{
    public enum NewSceneSetup { EmptyScene, DefaultGameObjects }
    public enum NewSceneMode { Single }
    public static class EditorSceneManager
    {
        public static event Action<UnityEngine.SceneManagement.Scene, bool> sceneClosing;
        public static event Action<UnityEngine.SceneManagement.Scene, int> sceneOpened;
        public static event Action<UnityEngine.SceneManagement.Scene, string> sceneSaving;
        public static event Action<UnityEngine.SceneManagement.Scene> sceneSaved;
        public static bool MarkSceneDirty(UnityEngine.SceneManagement.Scene s) => true;
        public static SceneAsset playModeStartScene { get; set; }
        public static bool SaveCurrentModifiedScenesIfUserWantsTo() => true;
        public static UnityEngine.SceneManagement.Scene NewScene(NewSceneSetup a, NewSceneMode b) => default;
        public static UnityEngine.SceneManagement.Scene OpenScene(string path) => default;
        public static bool SaveScene(UnityEngine.SceneManagement.Scene s, string path) => true;
    }
}

namespace UnityEngine.Rendering
{
    public class VolumeProfile : ScriptableObject { }
    public class Volume : MonoBehaviour { public bool isGlobal { get; set; } public VolumeProfile sharedProfile; }
    public enum AmbientMode { Skybox, Trilight, Flat }
    public enum ReflectionProbeRefreshMode { OnAwake, EveryFrame, ViaScripting }
    public enum ReflectionProbeTimeSlicingMode { AllFacesAtOnce, IndividualFaces, NoTimeSlicing }
}

namespace UnityEngine
{
    public enum FogMode { Linear, Exponential }
    public static class RenderSettings
    {
        public static Material skybox { get; set; } public static Light sun { get; set; } public static Rendering.AmbientMode ambientMode { get; set; }
        public static Color ambientSkyColor { get; set; } public static Color ambientEquatorColor { get; set; } public static Color ambientGroundColor { get; set; }
        public static Color ambientLight { get; set; } public static float ambientIntensity { get; set; }
        public static bool fog { get; set; } public static FogMode fogMode { get; set; } public static Color fogColor { get; set; } public static float fogDensity { get; set; } public static float fogStartDistance { get; set; } public static float fogEndDistance { get; set; }
    }
}
