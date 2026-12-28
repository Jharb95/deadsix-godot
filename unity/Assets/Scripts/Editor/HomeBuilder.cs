using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static DeadSix.Editing.Pieces;

namespace DeadSix.Editing
{
    /// <summary>
    /// Builds the home base for extraction and saves it as Assets/Scenes/Home.unity: one room with your stash, the trader and the
    /// door to the city, and the garage next to it (GarageBuilder). Runs by itself the first time the project is opened, and again from the menu Dead Six. After that it's
    /// a normal scene you can change by hand (building it again throws those changes away).
    /// </summary>
    static class HomeBuilder
    {
        public const string ScenePath = "Assets/Scenes/Home.unity";
        const float X = 5.2f, Z = 4f, Tall = 3.1f;          // half the room, and how high it is, in metres

        static Transform room;

        [MenuItem("Dead Six/Open extraction: the home base")]
        static void Open() => Pieces.Open(ScenePath, Build);

        [MenuItem("Dead Six/Build the home base again")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            CheckModels();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.17f, 0.19f, 0.24f);
            RenderSettings.fog = false;
            Reflections(new Vector3(0, 1.6f, 0));
            room = new GameObject("Hideout").transform;
            Walls();
            Things();
            Lamp(new Vector3(1.4f, 2.25f, -2.6f), new Color(1f, 0.80f, 0.56f), 8f, true);
            Lamp(new Vector3(3.6f, 2.25f, -0.9f), new Color(1f, 0.76f, 0.50f), 7f, false);
            Lamp(new Vector3(-2.6f, 2.25f, 1f), new Color(1f, 0.82f, 0.60f), 9f, true);

            var game = new GameObject("Game").AddComponent<HomeGame>();
            game.start = new GameObject("Start").transform;
            game.start.SetParent(game.transform, false);
            game.start.SetPositionAndRotation(new Vector3(-1f, 0, 2f), Quaternion.Euler(0, 160, 0));
            GarageBuilder.Put(room, game);
            // so there is something to see before you press Play; the game turns it off
            var cam = new GameObject("Preview camera", typeof(Camera)).transform;
            cam.SetPositionAndRotation(new Vector3(-4.4f, 1.9f, 3.3f), Quaternion.Euler(10, 128, 0));
            Save(scene, ScenePath);
            Debug.Log("The home base is ready. Press Play at the top of the window.");
        }

        static void Walls()
        {
            Material floor = Surface("Concrete", "concrete", 0.25f), brick = Surface("Downtown brick", "brick", 0.15f);
            Box(room, "Floor", floor, new Vector3(0, -0.1f, 0), new Vector3(X * 2 + 0.6f, 0.2f, Z * 2 + 0.6f), 3f);
            Box(room, "Ceiling", floor, new Vector3(0, Tall + 0.1f, 0), new Vector3(X * 2 + 0.6f, 0.2f, Z * 2 + 0.6f), 3f);
            foreach (var side in new[] { -1f, 1f })
            {
                Box(room, "Wall", brick, new Vector3(0, Tall / 2, side * (Z + 0.15f)), new Vector3(X * 2 + 0.6f, Tall, 0.3f), 2f);
                Box(room, "Wall", brick, new Vector3(side * (X + 0.15f), Tall / 2, 0), new Vector3(0.3f, Tall, Z * 2), 2f);
                Box(room, "Beam", floor, new Vector3(side * 2.6f, Tall - 0.15f, 0), new Vector3(0.3f, 0.3f, Z * 2), 3f);
            }
        }

        static void Things()
        {
            // the stash: shelves full of what you've brought home
            Thing("Raid/rack", X - 0.26f, 0, -2.4f, -90);
            Thing("Raid/rack", X - 0.26f, 0, -1.05f, -90);
            Thing("Raid/crate", X - 0.30f, 0.17f, -2.4f, -88, false);
            Thing("Raid/ammo", X - 0.28f, 0.73f, -2.55f, -94, false);
            Thing("Raid/toolbox", X - 0.28f, 0.73f, -1.05f, -86, false);
            Thing("Raid/duffel", X - 0.28f, 1.29f, -2.4f, -92, false);
            Thing("Raid/ammo", X - 0.28f, 1.29f, -1.05f, -85, false);
            Thing("Raid/duffel", X - 0.30f, 0.17f, -1.05f, -84, false);
            Thing("Raid/safe", X - 0.36f, 0, 0.45f, -90);
            Spot(HomeSpot.What.Stash, X - 0.55f, -1.7f, 1.1f);
            Spot(HomeSpot.What.Stash, X - 0.55f, 0.45f, 0.6f);
            // the trader: a workbench with a till, against the back wall
            Thing("Raid/bench", 1.6f, 0, -Z + 0.40f, 0);
            Thing("Raid/register", 1.2f, 0.86f, -Z + 0.42f, 0, false);
            Thing("Raid/ammo", 2.05f, 0.86f, -Z + 0.36f, -12, false);
            Thing("Raid/drill", 1.65f, 0.86f, -Z + 0.42f, 35, false);
            Thing("Raid/medical", 0.35f, 0, -Z + 0.22f, 0);
            Thing("Raid/crate", -0.75f, 0, -Z + 0.45f, -3);
            Thing("Raid/crate", -0.78f, 0.46f, -Z + 0.42f, 5, false);
            Spot(HomeSpot.What.Trader, 1.5f, -Z + 0.5f, 1f);
            // the way out
            Thing("Raid/door", -X + 0.02f, 0, -1.6f, 90);
            Spot(HomeSpot.What.Door, -X + 0.2f, -1.6f, 1.2f);
            // for later
            Thing("Raid/bench", -3f, 0, Z - 0.42f, 180);
            Thing("Raid/toolbox", -3.5f, 0.86f, Z - 0.42f, -172, false);
            Spot(HomeSpot.What.Workbench, -3f, Z - 0.5f, 0.9f);
            // somebody lives here
            Thing("Props/Couch", 1.9f, 0, Z - 0.75f, 180);
            Thing("Props/Pallet", 1.9f, 0, 1.7f, -4);
            Thing("Raid/ammo", 2.2f, 0.15f, 1.65f, -34, false);
            Thing("Things/box", X - 0.6f, 0, Z - 0.6f, -135);
            Thing("Props/Wheels_Stack", -X + 0.65f, 0, 1.5f, -20);
            Thing("Props/Barrel", -X + 0.55f, 0, -Z + 0.55f, 0);
            Thing("Props/Barrel", -X + 1.25f, 0, -Z + 0.50f, -70);
            Thing("Props/TrashBag_2", -X + 0.7f, 0, Z - 0.6f, -30);
            Thing("Props/TrafficCone_1", -2.4f, 0, -Z + 0.5f, -12);
            Thing("Props/CinderBlock", -1.9f, 0, -Z + 0.35f, -12);
            Thing("Raid/duffel", -0.3f, 0, Z - 0.5f, -200, false);

            var paper = Plain("City poster", Color.white, 0f, 0.12f);
            paper.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Raid/poster.jpg"));
            var poster = new GameObject("Poster", typeof(MeshFilter), typeof(MeshRenderer)).transform;
            poster.SetParent(room, false);
            poster.localPosition = new Vector3(-X + 0.01f, 1.65f, 0.3f);
            poster.localRotation = Quaternion.Euler(0, -90, 0);             // a quad is looked at along its own z axis
            poster.localScale = new Vector3(1.28f, 0.8f, 1f);
            poster.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            poster.GetComponent<MeshRenderer>().sharedMaterial = paper;
        }

        /// <summary>A model from Resources, standing at y with its front to yaw.</summary>
        static void Thing(string model, float x, float y, float z, float yaw, bool solid = true)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Resources.Load<GameObject>(model));
            go.transform.SetParent(room, false);
            go.transform.localPosition = new Vector3(x, y, z);
            go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            if (!solid)
                return;
            var box = Looks.Size(go.transform, go.transform);
            var c = go.AddComponent<BoxCollider>();
            c.center = box.center;
            c.size = box.size;
        }

        static void Spot(HomeSpot.What what, float x, float z, float tall)
        {
            var s = new GameObject("Use " + what).AddComponent<HomeSpot>();
            s.transform.SetParent(room, false);
            s.transform.localPosition = new Vector3(x, 0, z);
            (s.what, s.tall) = (what, tall);
        }

        /// <summary>An enamelled factory lamp on a cord.</summary>
        static void Lamp(Vector3 at, Color color, float reach, bool shadows)
        {
            Material paint = Plain("Lamp shade", new Color(0.06f, 0.10f, 0.08f), 0.3f, 0.65f), hot = Plain("Light bulb", color, 0f, 0.5f);
            paint.SetFloat("_Cull", (float)CullMode.Off);
            hot.EnableKeyword("_EMISSION");
            hot.SetColor("_EmissionColor", color * 5f);
            var lamp = new GameObject("Lamp").transform;
            lamp.SetParent(room, false);
            lamp.localPosition = at;
            void Part(string name, Mesh mesh, Material look, float y)
            {
                var r = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)).GetComponent<MeshRenderer>();
                r.transform.SetParent(lamp, false);
                r.transform.localPosition = Vector3.up * y;
                r.transform.localRotation = Quaternion.Euler(-90, 0, 0);
                r.GetComponent<MeshFilter>().sharedMesh = mesh;
                r.sharedMaterial = look;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            Part("Shade", Shapes.Tube(-0.085f, 0.085f, 0.24f, 0.05f, 24), paint, 0f);
            Part("Bulb", Shapes.Tube(-0.045f, 0.045f, 0.03f, 0.03f, 12), hot, -0.07f);
            Part("Cord", Shapes.Tube(0f, Tall - at.y, 0.008f, 0.008f, 6), paint, 0f);
            var l = new GameObject("Light").AddComponent<Light>();
            l.transform.SetParent(lamp, false);
            l.transform.localPosition = Vector3.down * 0.35f;
            l.type = LightType.Point;
            l.color = color;
            l.intensity = 7f;
            l.range = reach;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        }
    }
}
