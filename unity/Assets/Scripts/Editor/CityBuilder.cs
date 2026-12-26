using System.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static DeadSix.Editing.Pieces;

namespace DeadSix.Editing
{
    /// <summary>
    /// Builds the scene of The Trenches, Assets/Scenes/City.unity: the moon, the sky, and one object for every place with loot.
    /// The buildings themselves aren't in it: CityMap loads those from Resources/City, also while you're editing (CityPreview
    /// below). Runs by itself the first time the project is opened. Building it again throws away what you changed by hand.
    /// </summary>
    static class CityBuilder
    {
        public const string ScenePath = "Assets/Scenes/City.unity";

        [MenuItem("Dead Six/Open extraction: The Trenches")]
        static void Open() => Pieces.Open(ScenePath, Build);

        [MenuItem("Dead Six/Build The Trenches again")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            CheckModels();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Night();
            Reflections(new Vector3(0, 12, 0));
            var file = CityFile.Read(Resources.Load<TextAsset>("City/city").bytes, false);

            var game = new GameObject("Game").AddComponent<RaidGame>();
            game.lootList = CityFile.LootList;
            game.start = new GameObject("Start").transform;
            game.start.SetParent(game.transform, false);
            game.start.SetPositionAndRotation(file.start.at, Quaternion.Euler(0, file.start.yaw, 0));
            new GameObject("City").AddComponent<CityMap>();

            var loot = new GameObject("Loot").transform;
            Transform boxes = Group(loot, "Containers"), shelves = Group(loot, "Shelves");
            foreach (var m in file.loot)
            {
                var spot = new GameObject().AddComponent<LootSpot>();
                spot.Set(m);
                spot.name = spot.holds + (m.needs != "" ? " (" + m.needs + ")" : "");
                spot.transform.SetParent(spot.Looks ? shelves : boxes, true);
            }
            // so there is something to see before you press Play; the game turns it off
            var cam = new GameObject("Preview camera", typeof(Camera)) { tag = "MainCamera" }.transform;
            cam.SetPositionAndRotation(file.start.at + Vector3.up * 14f, Quaternion.Euler(18, file.start.yaw, 0));
            Save(scene, ScenePath);
            CityPreview.Show();
            Debug.Log("The Trenches are ready. Press Play at the top of the window, or start from the home base.");
        }

        static Transform Group(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static void Night()
        {
            var moon = new GameObject("Moon").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.62f, 0.74f, 1f);
            moon.intensity = 0.32f;
            moon.shadows = LightShadows.Soft;
            moon.transform.rotation = Quaternion.Euler(48, 148, 0);
            RenderSettings.sun = moon;
            RenderSettings.skybox = Material("City sky", "DeadSix/CitySky");
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.10f, 0.13f, 0.21f);
            RenderSettings.ambientEquatorColor = new Color(0.09f, 0.11f, 0.18f);
            RenderSettings.ambientGroundColor = new Color(0.05f, 0.06f, 0.10f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(0.13f, 0.18f, 0.32f);
            RenderSettings.fogDensity = 0.0028f;
        }
    }

    /// <summary>
    /// Shows the whole city in the Scene window while you edit it. The buildings aren't part of the scene: they're never saved, and you
    /// can't select them, so clicks go to the furniture (FurnitureEditor) and your own things. Turn it on and off with the menu Dead Six.
    /// </summary>
    [InitializeOnLoad]
    static class CityPreview
    {
        const string Off = "deadSixNoCity", Item = "Dead Six/Show the city while editing";

        static IEnumerator loading;
        static CityMap city;
        static double lookAt;

        static CityPreview()
        {
            if (Application.isBatchMode)
                return;
            EditorApplication.update += Update;
            EditorApplication.playModeStateChanged += to =>
            {
                if (to == PlayModeStateChange.ExitingEditMode)
                {
                    FurnitureEditor.Save();                 // so you can try out what you changed without saving the scene
                    Hide();
                }
                else if (to == PlayModeStateChange.EnteredEditMode)
                    Show();
            };
            EditorSceneManager.sceneClosing += (scene, removing) => Hide();
            EditorSceneManager.sceneOpened += (scene, how) => Show();
            EditorApplication.delayCall += Show;            // the scripts were loaded again
        }

        [MenuItem(Item)]
        static void Switch()
        {
            FurnitureEditor.Save();
            EditorPrefs.SetBool(Off, !EditorPrefs.GetBool(Off, false));
            Again();
        }

        public static void Again()
        {
            Hide();
            Show();
        }

        [MenuItem(Item, true)]
        static bool IsOn()
        {
            Menu.SetChecked(Item, !EditorPrefs.GetBool(Off, false));
            return true;
        }

        public static void Show()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorPrefs.GetBool(Off, false))
                return;
            city = Object.FindFirstObjectByType<CityMap>();
            loading = city ? All(city) : null;
        }

        static IEnumerator All(CityMap city)
        {
            foreach (var part in new[] { city.Load(), FurnitureEditor.Show(city) })
                while (part.MoveNext())
                    yield return null;
            SceneVisibilityManager.instance.DisablePicking(city.gameObject, true);
        }

        static void Hide()
        {
            loading = null;
            FurnitureEditor.Hide();
            if (city)
                city.Clear();
            city = null;
        }

        /// <summary>A piece of the loading at a time, so the editor doesn't freeze. After that: what's near the Scene window's camera.</summary>
        static void Update()
        {
            if (!city || EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (loading != null)
            {
                if (loading.MoveNext())
                    return;
                loading = null;
                SceneView.RepaintAll();
                return;
            }
            var view = SceneView.lastActiveSceneView;
            if (!view || EditorApplication.timeSinceStartup < lookAt)
                return;
            lookAt = EditorApplication.timeSinceStartup + 0.2;
            city.See(view.camera.transform.position);
            FurnitureEditor.Draw(view.camera.transform.position);
        }
    }
}
