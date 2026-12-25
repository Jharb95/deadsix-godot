using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static DeadSix.Editing.Pieces;

namespace DeadSix.Editing
{
    /// <summary>
    /// Builds the main menu and saves it as Assets/Scenes/Menu.unity: a dark hall with a soldier of each team in it. Runs by
    /// itself the first time the project is opened. The buttons are made in Menu/MenuScreen.cs.
    /// </summary>
    static class MenuBuilder
    {
        public const string ScenePath = "Assets/Scenes/Menu.unity";

        [MenuItem("Dead Six/Open the main menu")]
        static void Open() => Pieces.Open(ScenePath, Build);

        [MenuItem("Dead Six/Build the main menu again")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            CheckModels();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.10f, 0.11f, 0.13f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(0.02f, 0.022f, 0.028f);
            RenderSettings.fogDensity = 0.06f;
            Reflections(new Vector3(0, 2, 0));
            var hall = new GameObject("Hall").transform;
            Box(hall, "Floor", Surface("Concrete", "concrete", 0.25f), new Vector3(0, -0.1f, 0), new Vector3(24, 0.2f, 24), 3f);
            Box(hall, "Wall", Surface("Downtown brick", "brick", 0.15f), new Vector3(0, 3, 5), new Vector3(24, 6, 0.3f), 2f);
            Lamp("Key light", new Vector3(3.2f, 3.6f, -3f), new Vector3(1.3f, 1.2f, 0), new Color(1f, 0.88f, 0.74f), 60f, true);
            Lamp("Blue light", new Vector3(-1.2f, 2.6f, 2.4f), new Vector3(0.7f, 1.3f, 0), new Color(0.45f, 0.65f, 1f), 40f, false);
            Lamp("Red light", new Vector3(4.2f, 2.6f, 2.4f), new Vector3(2f, 1.3f, 0), new Color(1f, 0.42f, 0.34f), 40f, false);

            var menu = new GameObject("Menu screen").AddComponent<MenuScreen>();
            menu.standing = new Transform[2];
            for (var i = 0; i < 2; i++)
            {
                var t = menu.standing[i] = new GameObject("Soldier spot").transform;
                t.SetParent(menu.transform, false);
                t.SetPositionAndRotation(new Vector3(0.75f + i * 1.15f, 0, i * 0.25f), Quaternion.Euler(0, i == 0 ? 168 : 196, 0));
            }
            var eye = new GameObject("Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            eye.transform.SetPositionAndRotation(new Vector3(0.2f, 1.45f, -3.1f), Quaternion.Euler(4, 0, 0));
            var cam = eye.GetComponent<Camera>();
            cam.fieldOfView = 45f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RenderSettings.fogColor;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            Save(scene, ScenePath, true);
        }

        static void Lamp(string name, Vector3 at, Vector3 to, Color color, float power, bool shadows)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.type = LightType.Spot;
            l.transform.SetPositionAndRotation(at, Quaternion.LookRotation(to - at));
            l.color = color;
            l.intensity = power;
            l.range = 14f;
            l.spotAngle = 60f;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        }
    }
}
