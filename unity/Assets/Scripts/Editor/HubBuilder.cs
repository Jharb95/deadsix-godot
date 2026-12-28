using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static DeadSix.Editing.Pieces;

namespace DeadSix.Editing
{
    /// <summary>
    /// Builds the Lucky Six motel and saves it as Assets/Scenes/Hub.unity: a saloon with tables for poker, blackjack and roulette, a hall
    /// with four empty counters for people to trade with later, and the parking lot in front. Runs by itself when the scene isn't there yet.
    /// After that it's a normal scene to change by hand (building it again throws those changes away). The models come from tools/casino.
    ///
    /// In metres: x along the front, z into the building. The front wall is at z = 0, and the lot in front of it is lower by one step.
    /// </summary>
    static class HubBuilder
    {
        public const string ScenePath = "Assets/Scenes/Hub.unity";
        const float Lot = -0.14f;
        static readonly Color warm = new Color(1f, 0.78f, 0.56f), neon = new Color(1f, 0.20f, 0.12f), pink = new Color(1f, 0.23f, 0.50f);

        static Transform on;

        [MenuItem("Dead Six/Open the motel (poker, blackjack, roulette)")]
        static void Open() => Pieces.Open(ScenePath, Build);

        [MenuItem("Dead Six/Build the motel again")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            CheckModels();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Night();
            Reflections(new Vector3(0, 2.4f, 6.5f));
            Building();
            Tables();
            Bar();
            Hall();
            Outside();

            var game = new GameObject("Game").AddComponent<HubGame>();
            game.start = new GameObject("Start").transform;
            game.start.SetParent(game.transform, false);
            game.start.SetPositionAndRotation(new Vector3(0.6f, Lot + 0.02f, -8.5f), Quaternion.identity);
            // so there is something to see before you press Play; the game turns it off
            var cam = new GameObject("Preview camera", typeof(Camera)).transform;
            cam.SetPositionAndRotation(new Vector3(0.5f, 1.8f, 0.7f), Quaternion.Euler(6, -8, 0));
            Save(scene, ScenePath);
            Debug.Log("The Lucky Six motel is ready. You get there through the door of your home base.");
        }

        static void Night()
        {
            var moon = new GameObject("Moon").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.62f, 0.74f, 1f);
            moon.intensity = 0.30f;
            moon.shadows = LightShadows.Soft;
            moon.transform.rotation = Quaternion.Euler(48, 30, 0);
            RenderSettings.sun = moon;
            RenderSettings.skybox = Material("City sky", "DeadSix/CitySky");
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.115f, 0.115f, 0.135f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(0.10f, 0.13f, 0.24f);
            RenderSettings.fogDensity = 0.004f;
        }

        // ================================================================= rooms and furniture
        static void Building()
        {
            on = new GameObject("Building").transform;
            Exact(Thing("saloon", Vector3.zero));
            Exact(Thing("hall", Vector3.zero));
        }

        static void Tables()
        {
            var all = on = new GameObject("Tables").transform;
            var r = Table<RouletteTable>("Roulette", "roulette_table", new Vector3(-4.6f, 0, 3.7f), 2.15f);
            on = r.transform;
            r.wheel = Thing("roulette_wheel", new Vector3(-0.62f, 0.935f, 0));
            Thing("rug", Vector3.zero);
            foreach (var x in new[] { -0.55f, 0.25f, 1.02f })
                Solid(Thing("stool", new Vector3(x, 0, -0.98f)));

            on = all;
            var b = Table<BlackjackTable>("Blackjack", "blackjack_table", new Vector3(4.6f, 0, 4.6f), 2.15f);
            on = b.transform;
            for (var i = -2; i <= 2; i++)
            {
                var a = i * 34f * Mathf.Deg2Rad;
                Solid(Thing("stool", new Vector3(Mathf.Sin(a) * 1.5f, 0, 0.40f - Mathf.Cos(a) * 1.45f)));
            }

            on = all;
            var p = Table<PokerTable>("Poker", "poker_table", new Vector3(-2.6f, 0, 9.2f), 2.0f);
            on = p.transform;
            foreach (var (x, z, yaw) in new[] { (-0.45f, -0.98f, 0f), (0.45f, -0.98f, 0f), (1.6f, 0f, -90f), (-1.6f, 0f, 90f), (0.72f, 0.98f, 180f), (-0.72f, 0.98f, 180f) })
                Solid(Thing("chair", new Vector3(x, 0, z), yaw));
        }

        static T Table<T>(string name, string model, Vector3 at, float lamp) where T : CasinoTable
        {
            var table = new GameObject(name).AddComponent<T>();
            table.transform.SetParent(on, false);
            table.transform.localPosition = at;
            var before = on;
            on = table.transform;
            Solid(Thing(model, Vector3.zero));
            Thing("lamp_long", new Vector3(0, lamp, 0));
            Light("Light over the table", new Vector3(0, lamp - 0.10f, 0), new Color(1f, 0.86f, 0.67f), 3.8f, 7f, true);
            on = before;
            return table;
        }

        static void Bar()
        {
            on = new GameObject("Bar and stage").transform;
            Exact(Thing("bar", new Vector3(4.6f, 0, 11.68f)));
            Exact(Thing("stage", new Vector3(-9f, 0, 11f)));
            Solid(Thing("atm", new Vector3(8.62f, 0, 10f), 90));
            for (var i = 0; i < 6; i++)
                Solid(Thing("stool", new Vector3(1.6f + i * 1.2f, 0, 10.75f)));
            foreach (var i in new[] { 1, 4 })
            {
                var seat = new GameObject("Guest at the bar").AddComponent<GuestSeat>();
                seat.transform.SetParent(on, false);
                seat.transform.localPosition = new Vector3(1.6f + i * 1.2f, 0, 10.75f);
            }
            Poster("Rules", new Vector3(3.2f, 1.75f, 0.012f), 180);
            Poster("Desert", new Vector3(6.6f, 1.75f, 0.012f), 180);
            Poster("Hands", new Vector3(-8.985f, 1.75f, 6.9f), -90);
            Poster("Music", new Vector3(-8.985f, 1.75f, 4.6f), -90);
            foreach (var x in new[] { 2.6f, 6.6f })
                Light("Light", new Vector3(x, 3.2f, 11f), warm, 5f, 8f, false);
            foreach (var x in new[] { -7.2f, 0f, 7.2f })
                Light("Light", new Vector3(x, 3.4f, 1.6f), warm, 5f, 8f, false);
            Light("Neon", new Vector3(-6.3f, 1.1f, 11f), pink, 3f, 6f, false);
            Light("Stage light", new Vector3(-6.5f, 3.3f, 11f), warm, 4f, 6f, false);
        }

        /// <summary>The space for later: a counter with shelves behind it for each of four traders, and a marker where they'd stand.</summary>
        static void Hall()
        {
            on = new GameObject("Hall for traders").transform;
            var n = 1;
            foreach (var back in new[] { true, false })
                foreach (var x in new[] { 11.2f, 15.2f })
                {
                    Solid(Thing("counter", new Vector3(x, 0, back ? 9.7f : 2.8f), back ? 0 : 180));
                    Solid(Thing("shelves", new Vector3(x, 0, back ? 11.29f : 1.21f), back ? 0 : 180));
                    var spot = new GameObject($"Trader spot {n++} (for later)").transform;
                    spot.SetParent(on, false);
                    spot.localPosition = new Vector3(x, 0, back ? 10.5f : 2f);
                    spot.localRotation = Quaternion.Euler(0, back ? 180 : 0, 0);
                    Light("Light", new Vector3(x, 2.9f, back ? 8.6f : 3.9f), warm, 5f, 8f, false);
                }
        }

        static void Outside()
        {
            on = new GameObject("Outside").transform;
            Exact(Thing("outside", Vector3.zero), "Hills");
            Solid(Thing("terminal", new Vector3(2.6f, Lot, -4.4f))).gameObject.AddComponent<ParkingTerminal>();
            foreach (var x in new[] { -24f, -17f, -10f, -3.5f, 3.5f, 10f, 15f })
                Light("Porch light", new Vector3(x, 2.3f, -1.6f), warm, 4f, 8f, false);
            Light("Sign light", new Vector3(0, 4.2f, -2.4f), neon, 4f, 9f, false);
            Light("Tall sign light", new Vector3(11.5f, 5f, -18.5f), new Color(1f, 0.38f, 0.25f), 9f, 14f, false);
            // you can see over the fence, but not climb it
            Wall("West", new Vector3(-29.1f, 6, -12), new Vector3(0.6f, 14, 26));
            Wall("East", new Vector3(20.4f, 6, -12), new Vector3(0.6f, 14, 26));
            Wall("South", new Vector3(-4.4f, 6, -24.3f), new Vector3(50, 14, 0.6f));
            Wall("North east", new Vector3(18.8f, 6, 0.4f), new Vector3(3.4f, 14, 0.6f));
            Wall("Roof", new Vector3(-4.4f, 9.6f, 0.4f), new Vector3(50, 13, 0.6f));
        }

        static void Wall(string name, Vector3 at, Vector3 size)
        {
            var w = new GameObject("Edge " + name).AddComponent<BoxCollider>();
            w.transform.SetParent(on, false);
            w.transform.localPosition = at;
            w.size = size;
        }

        // ================================================================= pieces
        /// <summary>A model of the motel, with its lamps and neon in materials that glow.</summary>
        static Transform Thing(string model, Vector3 at, float yaw = 0f)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Resources.Load<GameObject>("Hub/hub_" + model));
            go.name = model.Replace('_', ' ');
            go.transform.SetParent(on, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                if (r.sharedMaterials.Any(m => m && m.name.StartsWith("glow_")))
                {
                    r.sharedMaterials = r.sharedMaterials.Select(m => m && m.name.StartsWith("glow_") ? Glow(m.name) : m).ToArray();
                    r.shadowCastingMode = r.sharedMaterials.Length == 1 ? ShadowCastingMode.Off : r.shadowCastingMode;
                }
            if (model.StartsWith("lamp"))                       // the light is inside the shade
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                    r.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        static Material Glow(string name)
        {
            var c = name.StartsWith("glow_pink") ? new Color(1f, 0.16f, 0.48f) : name.StartsWith("glow_red") ? new Color(1f, 0.10f, 0.05f) : name.StartsWith("glow_blue") ? new Color(0.10f, 0.50f, 1f)
                : name.StartsWith("glow_green") ? new Color(0.15f, 1f, 0.35f) : new Color(1f, 0.72f, 0.42f);
            var m = Plain("Motel " + name.Split(' ')[0].Replace('_', ' '), c * 0.6f, 0f, 0.4f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * 3.2f);
            return m;
        }

        /// <summary>One box around it that you bump into.</summary>
        static Transform Solid(Transform t)
        {
            var box = Looks.Size(t, t);
            var c = t.gameObject.AddComponent<BoxCollider>();
            (c.center, c.size) = (box.center, box.size);
            return t;
        }

        /// <summary>Solid exactly as it looks: for rooms, and things you walk around in.</summary>
        static void Exact(Transform t, string except = null)
        {
            foreach (var f in t.GetComponentsInChildren<MeshFilter>(true))
                if (except == null || f.name != except && f.transform.parent.name != except)
                    f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
        }

        static void Poster(string name, Vector3 at, float yaw)
        {
            var all = Thing("posters", at, yaw);
            all.name = "Poster " + name;
            foreach (var other in new[] { "Desert", "Music", "Rules", "Hands" })
                if (other != name)
                    Looks.Part(all, other).gameObject.SetActive(false);
        }

        static void Light(string name, Vector3 at, Color color, float bright, float reach, bool shadows)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(on, false);
            l.transform.localPosition = at;
            l.type = LightType.Point;
            l.color = color;
            l.intensity = bright;
            l.range = reach;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        }
    }
}
