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
            if (Application.isBatchMode)
                return;
            EditorApplication.update += FirstTime;
        }

        static void FirstTime()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
                return;                     // still busy: look again in a moment
            EditorApplication.update -= FirstTime;
            var all = SessionState.GetBool(Repairing, false);
            SessionState.EraseBool(Repairing);
            var range = all || !File.Exists(RangeBuilder.ScenePath);
            var downtown = all || !File.Exists(DowntownBuilder.ScenePath);
            var menu = all || !File.Exists(MenuBuilder.ScenePath);
            var home = all || !File.Exists(HomeBuilder.ScenePath);
            var city = all || !File.Exists(CityBuilder.ScenePath);
            var hub = all || !File.Exists(HubBuilder.ScenePath);
            if (!range && !downtown && !menu && !home && !city)
            {
                // the range from before gets replaced, and nothing else: the other scenes may have been changed by hand
                // the home base from before stays as it is, and gets its garage. The motel is built if it isn't there
                var oldRange = RangeBuilder.Old && Models().Where(p => p.Contains("/Range/")).All(Complete);
                var noGarage = GarageBuilder.Missing && GarageBuilder.DoorIsThere && GarageBuilder.GateIsThere;
                var oldGarage = GarageBuilder.Old && GarageBuilder.GateIsThere;
                if ((oldRange || noGarage || oldGarage || hub) && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    var open = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
                    if (oldRange)
                    {
                        RangeBuilder.KeepOld();
                        Try("The shooting range", RangeBuilder.Build);
                    }
                    if (noGarage)
                        Try("The garage", GarageBuilder.AddToHome);
                    else if (oldGarage)
                        Try("The garage doors and the test track", GarageBuilder.Renew);
                    if (hub)
                        Try("The motel", HubBuilder.Build);
                    AllScenes();
                    EditorSceneManager.OpenScene(File.Exists(open) ? open : MenuBuilder.ScenePath);
                    return;
                }
                AllScenes();
                OpenMenu();
                return;
            }
            if (!all && Models().Any(p => !Complete(p)))
            {
                Repair();
                return;
            }
            if (range)
                Try("The shooting range", RangeBuilder.Build);
            if (downtown)
                Try("Downtown", DowntownBuilder.Build);
            if (city)
                Try("The Trenches", CityBuilder.Build);
            if (home)
                Try("The home base", HomeBuilder.Build);
            if (hub)
                Try("The motel", HubBuilder.Build);
            if (menu)
                Try("The main menu", MenuBuilder.Build);
            AllScenes();
            if (File.Exists(MenuBuilder.ScenePath))
                EditorSceneManager.OpenScene(MenuBuilder.ScenePath);
        }

        /// <summary>If one scene goes wrong, the others are still built.</summary>
        static void Try(string what, Action build)
        {
            try
            {
                build();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Debug.LogError($"{what} could not be built. The red line above this one says why.");
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);     // throws the half of it away
            }
        }

        /// <summary>
        /// Every scene that's there is on the list of scenes the game can load, the main menu first, because a finished copy starts
        /// in the first one. And Play starts there too, whatever is open, unless that's turned off in the menu Dead Six.
        /// </summary>
        public static void AllScenes()
        {
            var ours = new[] { MenuBuilder.ScenePath, DowntownBuilder.ScenePath, HomeBuilder.ScenePath, CityBuilder.ScenePath, RangeBuilder.ScenePath, HubBuilder.ScenePath };
            var had = EditorBuildSettings.scenes;
            var want = ours.Where(File.Exists).Select(p => new EditorBuildSettingsScene(p, true)).Concat(had.Where(s => !ours.Contains(s.path))).ToArray();
            if (!want.Select(s => s.path).SequenceEqual(had.Select(s => s.path)) || had.Any(s => !s.enabled && ours.Contains(s.path)))
                EditorBuildSettings.scenes = want;
            StartPlace();
        }

        const string PlayHere = "deadSixPlayOpenScene", PlayItem = "Dead Six/Play starts in the main menu";

        static void StartPlace() => EditorSceneManager.playModeStartScene =
            EditorPrefs.GetBool(PlayHere, false) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuBuilder.ScenePath);

        [MenuItem(PlayItem)]
        static void SwitchStart()
        {
            EditorPrefs.SetBool(PlayHere, !EditorPrefs.GetBool(PlayHere, false));
            StartPlace();
        }

        [MenuItem(PlayItem, true)]
        static bool StartsInMenu()
        {
            Menu.SetChecked(PlayItem, !EditorPrefs.GetBool(PlayHere, false));
            return true;
        }

        /// <summary>
        /// Unity sometimes starts with a new, empty scene, and pressing Play there shows nothing. Once each time the project is
        /// opened: if that's what is open, the main menu takes its place.
        /// </summary>
        static void OpenMenu()
        {
            if (SessionState.GetBool(Opened, false))
                return;
            SessionState.SetBool(Opened, true);
            var now = SceneManager.GetActiveScene();
            if (SceneManager.sceneCount == 1 && string.IsNullOrEmpty(now.path) && !now.isDirty)
                EditorSceneManager.OpenScene(MenuBuilder.ScenePath);
        }

        const string Opened = "Dead Six opened", Repairing = "Dead Six repairing";

        /// <summary>
        /// On the very first open, models can be imported before the shader they need. glTFast looks for that shader only once and
        /// remembers that it wasn't there, so importing them again doesn't help until the scripts have been loaded again. This
        /// does that, and then FirstTime imports the broken models again and builds every scene again.
        /// </summary>
        [MenuItem("Dead Six/Repair the models and build everything again")]
        static void Repair()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            Debug.Log("Some models have to be imported again. This takes a few minutes.");
            SessionState.SetBool(Repairing, true);
            EditorUtility.RequestScriptReload();
        }

        static string[] Models() => Directory.GetFiles("Assets/Resources", "*.gltf", SearchOption.AllDirectories)
            .Concat(Directory.GetFiles("Assets/Downtown/Models", "*.gltf")).Select(p => p.Replace('\\', '/')).ToArray();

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
        /// On the very first import a model can come in before its pictures. This finds such models and imports them again. If that
        /// doesn't help, see Repair.
        /// </summary>
        [MenuItem("Dead Six/Check the models")]
        public static void CheckModels()
        {
            var bad = 0;
            foreach (var path in Models())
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
            else
                Debug.LogError($"{bad} models did not import properly. Try the menu Dead Six, Repair the models and build everything again.");
        }

        public static bool Imported(string path) => File.Exists(path) && Complete(path);

        static bool Complete(string path)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!model)
                return false;
            var pictures = File.ReadAllText(path).Contains("\"images\"");       // the power-ups are plain gold and have none
            return model.GetComponentsInChildren<Renderer>(true).All(r => r.sharedMaterials.All(Right)) &&
                (!pictures || model.GetComponentsInChildren<Renderer>(true).Any(r => r.sharedMaterials.Any(HasPicture)));
        }

        /// <summary>There, and made for the renderer this project uses. The importer can get that wrong on the first open, too.</summary>
        static bool Right(Material m) => m && m.shader && !m.shader.name.StartsWith("glTF/");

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

        /// <param name="from">see Shapes.Box</param>
        public static Transform Box(Transform parent, string name, Material look, Vector3 at, Vector3 size, float tile, bool solid = true, Vector3 from = default)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.GetComponent<MeshFilter>().sharedMesh = Shapes.Box(size, tile, from);
            go.GetComponent<MeshRenderer>().sharedMaterial = look;
            if (solid)
                go.AddComponent<BoxCollider>().size = size;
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
