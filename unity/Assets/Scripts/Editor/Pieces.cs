using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DeadSix.Editing
{
    /// <summary>What the scene builders share: boxes, materials, reflections, and building the scenes the first time.</summary>
    [InitializeOnLoad]
    static class Pieces
    {
        const string Materials = "Assets/Range/Materials";

        static Pieces()
        {
            if (!Application.isBatchMode)
                EditorApplication.update += FirstTime;
        }

        static void FirstTime()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
                return;                     // still busy: look again in a moment
            EditorApplication.update -= FirstTime;
            if (!File.Exists(RangeBuilder.ScenePath))
                RangeBuilder.Build();
            if (!File.Exists(DowntownBuilder.ScenePath))
                DowntownBuilder.Build();
            if (!File.Exists(MenuBuilder.ScenePath))
                MenuBuilder.Build();
        }

        public static void Open(string path, Action build)
        {
            if (!File.Exists(path))
                build();
            else if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(path);
        }

        /// <summary>Saves the scene, and puts it on the list of scenes the game can load. The first one is where a finished copy starts.</summary>
        public static void Save(Scene scene, string path, bool first = false)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            EditorSceneManager.SaveScene(scene, path);
            var scenes = EditorBuildSettings.scenes.ToList();
            if (first || scenes.All(s => s.path != path))
            {
                scenes.RemoveAll(s => s.path == path);
                scenes.Insert(first ? 0 : scenes.Count, new EditorBuildSettingsScene(path, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// On the very first import a model can come in before its pictures. This finds such models and imports them again.
        /// </summary>
        [MenuItem("Dead Six/Check the models")]
        public static void CheckModels()
        {
            var bad = 0;
            var all = Directory.GetFiles("Assets/Resources", "*.gltf", SearchOption.AllDirectories).Concat(Directory.GetFiles("Assets/Downtown/Models", "*.gltf"));
            foreach (var path in all.Select(p => p.Replace('\\', '/')))
            {
                if (Complete(path))
                    continue;
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                if (Complete(path))
                    continue;
                bad++;
                Debug.LogError($"{path} did not import properly. Click it in the Project window to see why.");
            }
            if (bad == 0)
                Debug.Log("All models are fine.");
        }

        static bool Complete(string path)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!model)
                return false;
            var pictures = File.ReadAllText(path).Contains("\"images\"");       // the power-ups are plain gold and have none
            return model.GetComponentsInChildren<Renderer>(true).All(r => r.sharedMaterials.All(m => m)) &&
                (!pictures || model.GetComponentsInChildren<Renderer>(true).Any(r => r.sharedMaterials.Any(HasPicture)));
        }

        static bool HasPicture(Material m) => m.GetTexturePropertyNameIDs().Any(id => m.GetTexture(id));

        /// <summary>What shiny things reflect, photographed once when the game starts, and the finish of the whole picture.</summary>
        public static void Reflections(Vector3 from)
        {
            var probe = new GameObject("Reflections").AddComponent<ReflectionProbe>();
            probe.transform.position = from;
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;        // GameBase takes the picture once, at the start
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = new Vector3(300, 100, 300);
            probe.resolution = 256;
            probe.hdr = true;
            probe.cullingMask = 1 << Layers.World;

            var volume = new GameObject("Picture").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/RangeProfile.asset");
        }

        public static Transform Box(Transform parent, string name, Material look, Vector3 at, Vector3 size, float tile)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.GetComponent<MeshFilter>().sharedMesh = Shapes.Box(size, tile);
            go.GetComponent<MeshRenderer>().sharedMaterial = look;
            go.GetComponent<BoxCollider>().size = size;
            return go.transform;
        }

        public static Material Surface(string name, string picture, float smooth, Color? tint = null, float metal = 0f)
        {
            var m = Plain(name, tint ?? Color.white, metal, smooth);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Range/Surfaces/{picture}_albedo.jpg"));
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Range/Surfaces/{picture}_normal.jpg"));
            m.EnableKeyword("_NORMALMAP");
            return m;
        }

        public static Material Plain(string name, Color color, float metal, float smooth)
        {
            var m = Material(name, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Smoothness", smooth);
            return m;
        }

        /// <summary>The material of this name in the project; made if it isn't there yet.</summary>
        public static Material Material(string name, string shader)
        {
            Directory.CreateDirectory(Materials);
            var path = $"{Materials}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m)
                return m;
            m = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(m, path);
            return m;
        }
    }
}
