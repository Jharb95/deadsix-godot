using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static DeadSix.Editing.Pieces;
using Object = UnityEngine.Object;

namespace DeadSix.Editing
{
    /// <summary>
    /// Builds the Downtown map for zombies mode and saves it as Assets/Scenes/Downtown.unity, from Assets/Downtown/map.json.
    /// That file comes from the Godot version's map (tools/unity/dump_map.gd). It runs by itself the first time the project is
    /// opened, and again from the menu Dead Six. After that it's a normal scene you can change by hand (building it again
    /// throws those changes away).
    /// </summary>
    static class DowntownBuilder
    {
        public const string ScenePath = "Assets/Scenes/Downtown.unity";
        const string Map = "Assets/Downtown/map.json";
        const float LampPower = 2.5f;               // Unity's lamps fade faster with distance than Godot's

        // how map.json is written. Everything in it is in Godot's directions, see Axes
        [Serializable]
        internal class City
        {
            public Thing[] models, boxes, solids, lamps, spots;
        }

        [Serializable]
        internal class Thing
        {
            public string name, look, what;
            public float[] at, turn, scale, size, points, color;
            public float power, reach;
            public int cost;
        }

        /// <summary>So the corners don't flicker while you edit the map either. The game does the same when it starts.</summary>
        [InitializeOnLoadMethod]
        static void Corner()
        {
            EditorSceneManager.sceneOpened += (scene, mode) =>
            {
                EditorApplication.delayCall += () => OwnShapes.Renew(scene);        // it saves, and that's not allowed while it's still opening
                Tidy(scene);
            };
            EditorApplication.delayCall += () =>
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                OwnShapes.Renew(scene);
                Tidy(scene);
            };
        }

        static void Tidy(UnityEngine.SceneManagement.Scene scene)
        {
            if (scene.path == ScenePath && !EditorApplication.isPlayingOrWillChangePlaymode)
                Corners.Fix();
        }

        [MenuItem("Dead Six/Open zombies mode (Downtown)")]
        static void Open() => Pieces.Open(ScenePath, Build);

        [MenuItem("Dead Six/Build Downtown again")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            CheckModels();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var city = Read();
            Light();
            Models(city, Group("Models"));
            Boxes(city, Group("Walls and floors"));
            Solids(city, Group(OwnShapes.Before));
            OwnShapes.Give(city);
            Lamps(city, Group("Lamps"));
            Spots(city);
            Save(scene, ScenePath);
            Debug.Log("Zombies mode is ready. Press Play at the top of the window.");
        }

        internal static City Read() => JsonUtility.FromJson<City>(File.ReadAllText(Map));

        internal static Transform Group(string name) => new GameObject(name).transform;

        internal static Vector3 Three(float[] v) => new Vector3(v[0], v[1], v[2]);

        static Transform Put(Transform what, Thing t, Transform parent)
        {
            what.SetParent(parent, false);
            Axes.Put(what, new Place(Three(t.at), new Quaternion(t.turn[0], t.turn[1], t.turn[2], t.turn[3])));
            return what;
        }

        // ================================================================= sky and light: the sun is almost down
        static void Light()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.76f, 0.54f);
            sun.intensity = 2.1f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.LookRotation(new Vector3(-0.723f, -0.469f, 0.506f));

            var sky = Material("Evening sky", "DeadSix/EveningSky");
            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.36f, 0.38f, 0.50f);
            RenderSettings.ambientEquatorColor = new Color(0.50f, 0.40f, 0.34f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.19f, 0.16f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(0.78f, 0.6f, 0.5f);
            RenderSettings.fogDensity = 0.006f;
            Reflections(new Vector3(0, 3f, 0));
        }

        // ================================================================= the city
        internal static GameObject Model(string name)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Downtown/Models/{name}.gltf");
            return model ? model : AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Resources/Props/{name}.gltf");
        }

        internal static void Models(City city, Transform parent)
        {
            var found = new Dictionary<string, GameObject>();
            foreach (var t in city.models)
            {
                if (!found.TryGetValue(t.name, out var model))
                {
                    found[t.name] = model = Model(t.name);
                    if (!model)
                        Debug.LogError($"Downtown needs a model called {t.name}, but it isn't there.");
                }
                if (!model)
                    continue;
                var holder = Put(new GameObject(t.name).transform, t, parent);
                holder.localScale = Three(t.scale);
                PrefabUtility.InstantiatePrefab(model, holder);
            }
        }

        internal static void Boxes(City city, Transform parent)
        {
            var looks = new Dictionary<string, (Material look, float tile)>
            {
                ["brick"] = (Surface("Downtown brick", "brick", 0.15f), 2.03f),
                ["marble"] = (Surface("Downtown tiles", "tiles", 0.45f), 2f),
                ["asphalt"] = (Surface("Downtown asphalt", "asphalt", 0.2f), 2.7f),
                ["concrete"] = (Surface("Downtown concrete", "concrete", 0.2f), 4f),
            };
            foreach (var t in city.boxes)
            {
                var (look, tile) = looks[t.look];
                var size = Vector3.Scale(Three(t.size), Three(t.scale));
                var go = new GameObject(t.name, typeof(MeshFilter), typeof(MeshRenderer));
                Put(go.transform, t, parent);
                go.GetComponent<MeshFilter>().sharedMesh = Shapes.Box(size, tile);
                go.GetComponent<MeshRenderer>().sharedMaterial = look;
            }
        }

        /// <summary>
        /// What you, the zombies and bullets bump into. Simple shapes you can't see, so it costs little. OwnShapes puts them on the
        /// things they belong to; only the ground and the edge of the map stay here.
        /// </summary>
        internal static void Solids(City city, Transform parent)
        {
            foreach (var t in city.solids)
            {
                var go = new GameObject(t.name);
                Put(go.transform, t, parent);
                if (t.points == null || t.points.Length == 0)
                {
                    go.AddComponent<BoxCollider>().size = Vector3.Scale(Three(t.size), Three(t.scale));
                    continue;
                }
                var c = go.AddComponent<MeshCollider>();
                c.convex = true;
                c.sharedMesh = Around(t.points);
            }
        }

        /// <summary>
        /// A mesh for a convex collider. Unity wraps the shape around the corners itself, so the triangles only have to touch
        /// them all.
        /// </summary>
        static Mesh Around(float[] points)
        {
            var corners = new Vector3[points.Length / 3];
            for (var i = 0; i < corners.Length; i++)
                corners[i] = Axes.Flip(new Vector3(points[i * 3], points[i * 3 + 1], points[i * 3 + 2]));
            var faces = new List<int>();
            for (var i = 2; i < corners.Length; i++)
                faces.AddRange(new[] { 0, i - 1, i });
            var mesh = new Mesh { name = "Block", vertices = corners, triangles = faces.ToArray() };
            mesh.RecalculateBounds();
            return mesh;
        }

        static void Lamps(City city, Transform parent)
        {
            foreach (var t in city.lamps)
            {
                var l = Put(new GameObject(t.name).transform, t, parent).gameObject.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(t.color[0], t.color[1], t.color[2]);
                l.intensity = t.power * LampPower;
                l.range = t.reach;
                l.shadows = LightShadows.None;
            }
        }

        // ================================================================= the game
        static void Spots(City city)
        {
            var game = new GameObject("Game").AddComponent<ZombiesGame>();
            var shop = Group("Things to buy");
            List<Transform> zombies = new List<Transform>(), boxes = new List<Transform>();
            foreach (var t in city.spots)
            {
                var name = string.IsNullOrEmpty(t.what) ? t.name : $"{t.name} {t.what}";
                var go = new GameObject(name);
                Put(go.transform, t, t.name == "zombie" || t.name == "PlayerStart" ? game.transform : shop);
                switch (t.name)
                {
                    case "PlayerStart":
                        go.transform.Rotate(0, 180, 0);             // in Godot you look along -z
                        game.start = go.transform;
                        break;
                    case "zombie":
                        zombies.Add(go.transform);
                        break;
                    case "box":
                        boxes.Add(go.transform);
                        break;
                    case "gun":
                    case "armor":
                        var buy = go.AddComponent<WallBuy>();
                        buy.item = t.what;
                        buy.cost = t.cost;
                        break;
                    case "perk":
                        go.AddComponent<PerkMachine>().perk = t.what;
                        break;
                    case "press":
                        go.AddComponent<GunPress>();
                        break;
                    default:
                        Debug.LogError($"map.json has a spot called {t.name}, and nobody knows what that is.");
                        break;
                }
            }
            game.zombieSpots = zombies.ToArray();
            var box = new GameObject("Mystery Box").AddComponent<MysteryBox>();
            box.transform.SetParent(shop, false);
            box.spots = boxes.ToArray();

            // so there is something to see before you press Play; the game turns it off
            var cam = new GameObject("Preview camera", typeof(Camera)).transform;
            cam.SetPositionAndRotation(new Vector3(0, 6, 14), Quaternion.Euler(12, 180, 0));
        }
    }
}
