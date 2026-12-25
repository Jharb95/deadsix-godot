using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace DeadSix.Editing
{
    /// <summary>
    /// Builds the shooting range and saves it as Assets/Scenes/Range.unity. It runs by itself the first time the
    /// project is opened, and again from the menu Dead Six. After that it's a normal scene you can change by hand
    /// (building it again throws those changes away).
    /// </summary>
    [InitializeOnLoad]
    static class RangeBuilder
    {
        const string ScenePath = "Assets/Scenes/Range.unity";
        const string Materials = "Assets/Range/Materials";
        const float Side = 17f;             // from the middle to the walls
        const float End = 112f;             // how far away the bank at the back is

        static RangeBuilder()
        {
            if (!Application.isBatchMode)
                EditorApplication.update += FirstTime;
        }

        static void FirstTime()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
                return;                     // still busy: look again in a moment
            EditorApplication.update -= FirstTime;
            if (!File.Exists(ScenePath))
                Build();
        }

        [MenuItem("Dead Six/Open the shooting range")]
        static void Open()
        {
            if (!File.Exists(ScenePath))
                Build();
            else if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Dead Six/Build the shooting range again")]
        static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            CheckModels();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Light();
            var range = new GameObject("Range").transform;
            Ground(range);
            Targets(range);
            Things(range);
            Game();
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("The shooting range is ready. Press Play at the top of the window.");
        }

        /// <summary>
        /// On the very first import a model can come in before its pictures. This finds such models and imports them again.
        /// </summary>
        [MenuItem("Dead Six/Check the models")]
        static void CheckModels()
        {
            var bad = 0;
            foreach (var path in Directory.GetFiles("Assets/Resources", "*.gltf", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/')))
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
            return model.GetComponentsInChildren<Renderer>(true).All(r => r.sharedMaterials.All(m => m && m.GetTexturePropertyNameIDs().Any(id => m.GetTexture(id))
                || m && r.name == "Lens"));
        }

        // ================================================================= sky and light
        static void Light()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.93f, 0.82f);
            sun.intensity = 2.2f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(42, 35, 0);

            var sky = Material("Sky", "Skybox/Procedural");
            sky.SetFloat("_SunSize", 0.03f);
            sky.SetFloat("_AtmosphereThickness", 0.9f);
            sky.SetColor("_SkyTint", new Color(0.5f, 0.5f, 0.52f));
            sky.SetColor("_GroundColor", new Color(0.38f, 0.35f, 0.31f));
            sky.SetFloat("_Exposure", 1.15f);
            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;
            // three plain colors instead of a baked sky: nothing to wait for, and the same on every computer
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.52f, 0.60f, 0.70f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.45f, 0.44f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.21f, 0.18f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.66f, 0.70f, 0.74f);
            RenderSettings.fogStartDistance = 40f;
            RenderSettings.fogEndDistance = 420f;

            var probe = new GameObject("Reflections").AddComponent<ReflectionProbe>();
            probe.transform.position = new Vector3(0, 2.5f, 0);
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;        // RangeGame takes the picture once, at the start
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = new Vector3(300, 100, 300);
            probe.resolution = 256;
            probe.hdr = true;
            probe.cullingMask = 1 << Layers.World;

            var volume = new GameObject("Picture").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/RangeProfile.asset");
        }

        // ================================================================= the ground and walls
        static void Ground(Transform range)
        {
            var concrete = Surface("Concrete", "concrete", 0.25f);
            var dirt = Surface("Dirt", "dirt", 0.05f);
            var wall = Surface("Walls", "concrete", 0.15f, new Color(0.82f, 0.80f, 0.76f));
            var paint = Plain("Yellow paint", new Color(0.85f, 0.62f, 0.10f), 0f, 0.3f);

            Box(range, "Firing line", concrete, new Vector3(0, -0.25f, -3), new Vector3(Side * 2, 0.5f, 14), 3f);
            Box(range, "Field", dirt, new Vector3(0, -0.27f, 4 + End / 2), new Vector3(Side * 2, 0.5f, End), 4f);
            Box(range, "Line", paint, new Vector3(0, 0.004f, 3.7f), new Vector3(Side * 2 - 1, 0.01f, 0.12f), 1f);
            // walls with a post every few metres
            foreach (var side in new[] { -1, 1 })
            {
                Box(range, "Wall", wall, new Vector3(side * (Side + 0.2f), 1.75f, End / 2 - 3), new Vector3(0.4f, 3.5f, End + 14), 3f);
                for (var z = -8f; z < End; z += 8f)
                    Box(range, "Post", wall, new Vector3(side * (Side - 0.05f), 1.85f, z), new Vector3(0.3f, 3.7f, 0.5f), 3f);
            }
            Box(range, "Back wall", wall, new Vector3(0, 1.75f, -10.2f), new Vector3(Side * 2 + 0.8f, 3.5f, 0.4f), 3f);
            // the bank of earth that stops the bullets
            Box(range, "Bank", dirt, new Vector3(0, 1.5f, End + 6), new Vector3(Side * 2 + 30, 14, 6), 4f).localRotation = Quaternion.Euler(48, 0, 0);
            foreach (var side in new[] { -1, 1 })
                Box(range, "Outside", dirt, new Vector3(side * (Side + 60.4f), -0.3f, 50), new Vector3(120, 0.5f, 300), 4f);
            Box(range, "Outside", dirt, new Vector3(0, -0.6f, -70), new Vector3(300, 0.5f, 120), 4f);
        }

        // ================================================================= steel targets
        static void Targets(Transform range)
        {
            var steel = Plain("White steel", new Color(0.86f, 0.85f, 0.81f), 0f, 0.35f);
            var post = Surface("Dark steel", "steel", 0.4f, new Color(0.35f, 0.35f, 0.36f), 0.8f);
            foreach (var distance in new[] { 10, 25, 50, 100 })
            {
                // zombies come up the middle, so the targets stand to the sides
                foreach (var x in new[] { -11f, -8.5f, 8.5f, 11f })
                {
                    var at = new Vector3(x, 0, 3.7f + distance);
                    Box(range, "Foot", post, at + new Vector3(0, 0.03f, 0.1f), new Vector3(0.7f, 0.1f, 0.6f), 1f);
                    var plate = new GameObject("Steel target " + distance + " m").transform;
                    plate.SetParent(range, false);
                    plate.position = at + new Vector3(0, 0.08f, 0);
                    Box(plate, "Stand", post, new Vector3(0, 0.3f, 0.03f), new Vector3(0.08f, 0.6f, 0.04f), 1f);
                    Box(plate, "Body", steel, new Vector3(0, 0.95f, 0), new Vector3(0.46f, 0.75f, 0.025f), 1f);
                    Box(plate, "Head", steel, new Vector3(0, 1.46f, 0), new Vector3(0.2f, 0.27f, 0.025f), 1f);
                    plate.gameObject.AddComponent<SteelTarget>();
                }
                foreach (var side in new[] { -1, 1 })
                    Sign(range, distance + " m", new Vector3(side * (Side - 0.22f), 2.4f, 3.7f + distance), side);
            }
        }

        static void Sign(Transform range, string words, Vector3 at, int side)
        {
            Box(range, "Sign", Plain("Sign", new Color(0.93f, 0.92f, 0.88f), 0f, 0.3f), at, new Vector3(0.05f, 0.9f, 1.9f), 1f);
            var go = new GameObject("Words", typeof(Canvas), typeof(Text));
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            go.transform.SetParent(range, false);
            var t = go.GetComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = words;
            t.fontSize = 120;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = new Color(0.1f, 0.1f, 0.1f);
            t.rectTransform.sizeDelta = new Vector2(400, 180);
            go.transform.position = at + new Vector3(-side * 0.03f, 0, 0);
            go.transform.rotation = Quaternion.Euler(0, side * 90, 0);          // words are read looking along their own z axis
            go.transform.localScale = Vector3.one * 0.0045f;
        }

        // ================================================================= things standing around
        static void Things(Transform range)
        {
            Prop(range, "Container_Red", -13.5f, 32, 90);
            Prop(range, "Container_Green", 13.6f, 40, 90);
            Prop(range, "Container_Green", -13.6f, 62, 92);
            Prop(range, "Container_Red", 13.5f, 72, 88);
            Prop(range, "TrafficBarrier_1", -4.5f, 22, 8);
            Prop(range, "TrafficBarrier_1", 4.8f, 24, -12);
            Prop(range, "PlasticBarrier", -2.2f, 33, 15);
            Prop(range, "PlasticBarrier", 3f, 36, -8);
            foreach (var x in new[] { -12f, -4f, 4f, 12f })
                Prop(range, "TrafficCone_1", x, 3.2f, x * 20);
            Prop(range, "Barrel", -14.5f, 1.5f, 0);
            Prop(range, "Barrel", -13.8f, 1.2f, 80);
            Prop(range, "Barrel", -14.3f, 0.7f, 200);
            Prop(range, "Barrel", 14.4f, -5f, 30);
            Prop(range, "Pallet", 13.4f, 1f, 5);
            Prop(range, "Pallet", 13.4f, 1f, 9, 0.135f);
            Prop(range, "Pallet", 13.4f, 1f, 2, 0.27f);
            Prop(range, "Wheels_Stack", 14.6f, -3f, 0);
            Prop(range, "Wheels_Stack", -14.4f, -4f, 70);
        }

        static void Prop(Transform range, string name, float x, float z, float turn, float y = 0f)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Resources/Props/{name}.gltf");
            if (!model)
                return;                     // CheckModels has already said so
            var holder = new GameObject(name).transform;
            holder.SetParent(range, false);
            holder.SetPositionAndRotation(new Vector3(x, y - (z > 4f ? 0.02f : 0f), z), Quaternion.Euler(0, turn, 0));
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, holder);
            foreach (var f in go.GetComponentsInChildren<MeshFilter>())
                f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
        }

        static void Game()
        {
            var game = new GameObject("Game").AddComponent<RangeGame>();
            game.start = new GameObject("Start").transform;
            game.start.SetParent(game.transform, false);
            game.start.position = new Vector3(0, 0.05f, 0);
            game.zombieField = new GameObject("Zombies rise here").transform;
            game.zombieField.SetParent(game.transform, false);
            game.zombieField.position = new Vector3(0, 0, 44);
            game.fieldSize = new Vector2(14, 16);

            // so there is something to see before you press Play; the game turns it off
            var cam = new GameObject("Preview camera", typeof(Camera)).GetComponent<Camera>();
            cam.transform.SetPositionAndRotation(new Vector3(-5, 4, -8), Quaternion.Euler(10, 12, 0));
        }

        // ================================================================= pieces
        static Transform Box(Transform parent, string name, Material look, Vector3 at, Vector3 size, float tile)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.GetComponent<MeshFilter>().sharedMesh = Shapes.Box(size, tile);
            go.GetComponent<MeshRenderer>().sharedMaterial = look;
            go.GetComponent<BoxCollider>().size = size;
            return go.transform;
        }

        static Material Surface(string name, string picture, float smooth, Color? tint = null, float metal = 0f)
        {
            var m = Plain(name, tint ?? Color.white, metal, smooth);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Range/Surfaces/{picture}_albedo.jpg"));
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Range/Surfaces/{picture}_normal.jpg"));
            m.EnableKeyword("_NORMALMAP");
            return m;
        }

        static Material Plain(string name, Color color, float metal, float smooth)
        {
            var m = Material(name, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Smoothness", smooth);
            return m;
        }

        /// <summary>The material of this name in the project; made if it isn't there yet.</summary>
        static Material Material(string name, string shader)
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
