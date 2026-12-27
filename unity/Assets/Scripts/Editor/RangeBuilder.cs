using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using static DeadSix.Editing.Pieces;

namespace DeadSix.Editing
{
    /// <summary>
    /// Builds the shooting range and saves it as Assets/Scenes/Range.unity. It runs by itself the first time the
    /// project is opened (see Pieces), and again from the menu Dead Six. After that it's a normal scene you can change by hand
    /// (building it again throws those changes away).
    /// </summary>
    static class RangeBuilder
    {
        public const string ScenePath = "Assets/Scenes/Range.unity";
        const string Name = "Range with Everest";       // the scene has something called this if it's the newest kind
        const float Side = 17f;             // from the middle to the walls
        const float End = 110f;             // how far away the bank at the back is
        const float Back = -10f;            // the wall behind you

        /// <summary>There is a range, but from before the wooden targets and the mountains.</summary>
        public static bool Old => File.Exists(ScenePath) && !File.ReadAllText(ScenePath).Contains(Name);

        /// <summary>Somebody may have changed it by hand: a copy goes to the folder unity/Backups.</summary>
        public static void KeepOld()
        {
            Directory.CreateDirectory("Backups");
            File.Copy(ScenePath, $"Backups/Range {System.DateTime.Now:yyyy-MM-dd HH.mm.ss}.unity");
            Debug.Log("The shooting range is new: wooden targets, and Mount Everest behind it. The old one is in the folder unity/Backups.");
        }

        [MenuItem("Dead Six/Open the shooting range")]
        static void Open() => Pieces.Open(ScenePath, Build);

        [MenuItem("Dead Six/Build the shooting range again")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            CheckModels();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Light();
            var range = new GameObject(Name).transform;
            Ground(range);
            Banks(range);
            FiringLine(range);
            Targets(range);
            Things(range);
            Mountains(range);
            Game();
            Save(scene, ScenePath);
            Debug.Log("The shooting range is ready. Press Play at the top of the window.");
        }

        // ================================================================= sky and light
        static void Light()
        {
            // the light is painted into the mountains too (SUN and SUNLIGHT in tools/range/mountains.py): change them together
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.92f, 0.80f);
            sun.intensity = 2.3f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(31, -60, 0);

            RenderSettings.skybox = Material("Mountain sky", "DeadSix/MountainSky");
            RenderSettings.sun = sun;
            // three plain colors instead of a baked sky: nothing to wait for, and the same on every computer
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.56f, 0.74f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.46f, 0.48f);
            RenderSettings.ambientGroundColor = new Color(0.27f, 0.24f, 0.20f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.50f, 0.64f, 0.84f);
            RenderSettings.fogStartDistance = 50f;
            RenderSettings.fogEndDistance = 900f;
            Reflections(new Vector3(0, 2.2f, 5f));
        }

        /// <summary>Everest and its neighbours: six pictures side by side, 60 degrees each, on a band around the camera.</summary>
        static void Mountains(Transform range)
        {
            const float low = -2f, high = 34f, first = -60f, wide = 60f;       // LOW, HIGH and TILES in mountains.py
            const int steps = 12, rows = 6;
            for (var i = 0; i < 6; i++)
            {
                var points = new List<Vector3>();
                var uvs = new List<Vector2>();
                var faces = new List<int>();
                for (var x = 0; x <= steps; x++)
                    for (var y = 0; y <= rows; y++)
                    {
                        float u = (float)x / steps, v = (float)y / rows;
                        var way = Quaternion.Euler(-Mathf.Lerp(low, high, v), first + wide * (i + u), 0) * Vector3.forward;
                        points.Add(way * 100f);
                        uvs.Add(new Vector2(u, v));
                        if (x == steps || y == rows)
                            continue;
                        var n = points.Count - 1;
                        faces.AddRange(new[] { n, n + 1, n + rows + 1, n + 1, n + rows + 2, n + rows + 1 });
                    }
                var mesh = new Mesh { name = "Mountains" };
                mesh.SetVertices(points);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(faces, 0);
                mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4000f);    // it goes along with the camera, so it's never out of sight
                var look = Material("Everest " + i, "DeadSix/Mountains");
                look.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Range/Everest/everest_{i}.jpg"));
                look.SetTexture("_Edge", AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Range/Everest/everest_{i}_edge.jpg"));
                var go = new GameObject("Mountains " + i, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(range, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = look;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        // ================================================================= the ground, and the earth around it
        static void Ground(Transform range)
        {
            var concrete = Surface("Concrete", "concrete", 0.25f);
            var paint = Plain("Yellow paint", new Color(0.85f, 0.62f, 0.10f), 0f, 0.3f);
            Box(range, "Firing line", concrete, new Vector3(0, -0.25f, (4f + Back - 1f) / 2), new Vector3(Side * 2 + 1, 0.5f, 4f - Back + 1f), 3f);
            Box(range, "Field", Surface("Mountain dirt", "dirt", 0.05f, new Color(0.80f, 0.81f, 0.84f)), new Vector3(0, -0.27f, 4 + (End + 6) / 2), new Vector3(Side * 2 + 1, 0.5f, End + 6), 4f);
            Box(range, "Line", paint, new Vector3(0, 0.004f, 3.7f), new Vector3(Side * 2 - 1, 0.01f, 0.12f), 1f);
        }

        /// <summary>How high the earth outside the range is.</summary>
        static float Height(float x, float z)
        {
            float side = Mathf.Max(Mathf.Abs(x) - Side, Back - z), far = z - End;
            var rough = (Mathf.PerlinNoise(x * 0.23f + 50f, z * 0.23f + 50f) - 0.5f) * 1.1f + (Mathf.PerlinNoise(x * 0.7f + 90f, z * 0.7f + 20f) - 0.5f) * 0.35f;
            var h = 0f;
            if (side > -0.01f)
                h = 1.5f + 2.5f * Mathf.SmoothStep(0f, 1f, side / 6.5f) - Mathf.Max(0f, side - 9f) * 0.25f + rough * Mathf.Clamp01(side / 2.5f);
            if (far > 0f)
            {
                // the big one at the end stops the bullets, and runs out into the ones at the sides
                var top = 11f - 7f * Mathf.SmoothStep(0f, 1f, (Mathf.Abs(x + 2f) - 11f) / 20f) + (Mathf.PerlinNoise(x * 0.09f + 7f, 3f) - 0.5f) * 3.5f;
                h = Mathf.Max(h, top * Mathf.SmoothStep(0f, 1f, far / 12f) + rough * 1.3f * Mathf.Clamp01(far / 3f));
            }
            return h;
        }

        static void Banks(Transform range)
        {
            // rows of points: close together outside, and exactly on the edge of the range
            List<float> Rows(float from, float a, float b, float to)
            {
                var all = new List<float>();
                for (var v = from; v < a - 0.3f; v += 0.9f)
                    all.Add(v);
                var n = Mathf.RoundToInt((b - a) / 1.1f);
                for (var i = 0; i <= n; i++)
                    all.Add(Mathf.Lerp(a, b, (float)i / n));
                for (var v = b + 0.9f; v < to; v += 0.9f)
                    all.Add(v);
                return all;
            }
            List<float> xs = Rows(-Side - 16, -Side - 0.1f, Side + 0.1f, Side + 16), zs = Rows(Back - 14, Back - 0.1f, End, End + 18);
            var points = new List<Vector3>();
            var uvs = new List<Vector2>();
            var faces = new List<int>();
            foreach (var z in zs)
                foreach (var x in xs)
                {
                    points.Add(new Vector3(x, Height(x, z), z));
                    uvs.Add(new Vector2(x, z + points[points.Count - 1].y) / 4f);
                }
            for (var j = 0; j + 1 < zs.Count; j++)
                for (var i = 0; i + 1 < xs.Count; i++)
                {
                    float x = (xs[i] + xs[i + 1]) / 2, z = (zs[j] + zs[j + 1]) / 2;
                    if (Mathf.Abs(x) < Side + 0.1f && z > Back - 0.1f && z < End)
                        continue;                       // the range itself
                    var n = j * xs.Count + i;
                    faces.AddRange(new[] { n, n + xs.Count, n + 1, n + 1, n + xs.Count, n + xs.Count + 1 });
                }
            var mesh = new Mesh { name = "Earth" };
            mesh.SetVertices(points);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            var go = new GameObject("Earth banks", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
            go.transform.SetParent(range, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = Surface("Mountain dirt", "dirt", 0.05f, new Color(0.80f, 0.81f, 0.84f));
            go.GetComponent<MeshCollider>().sharedMesh = mesh;

            // railway sleepers hold it back; one long solid shape for each side
            foreach (var side in new[] { -1, 1 })
            {
                for (var z = Back + 2f; z < End; z += 4f)
                    Thing(range, "wall", side * Side, z, side * -90f, solid: false);
                Solid(range, "Wall", new Vector3(side * (Side + 0.08f), 0.8f, (End + Back) / 2), new Vector3(0.2f, 1.65f, End - Back));
            }
            for (var x = -16f; x <= 16f; x += 4f)
                Thing(range, "wall", x, Back, 0, solid: false);
            Solid(range, "Wall", new Vector3(0, 0.8f, Back - 0.08f), new Vector3(Side * 2 + 2, 1.65f, 0.2f));

            // stones, like everywhere under Everest: many small ones, a few big ones
            var dice = new System.Random(8848);
            float Roll(float a, float b) => a + (float)dice.NextDouble() * (b - a);
            for (var i = 0; i < 110; i++)
            {
                float x, z;
                if (i < 85)
                    (x, z) = (Roll(Side + 0.5f, Side + 9f) * (i % 2 * 2 - 1), Roll(Back, End + 6));
                else
                    (x, z) = (Roll(-Side, Side), Roll(End + 1f, End + 9f));
                var stone = Thing(range, "rocks", x, z, Roll(0, 360), "Rock" + (1 + i % 4), false, Height(x, z) - 0.04f);
                if (!stone)
                    continue;
                var size = Roll(0.25f, 0.7f) + (i % 9 == 0 ? 0.8f : 0f);
                stone.localScale = Vector3.one * size;
                // it lies along the slope, and a little way in the ground
                float dx = Height(x + 0.4f, z) - Height(x - 0.4f, z), dz = Height(x, z + 0.4f) - Height(x, z - 0.4f);
                stone.rotation = Quaternion.FromToRotation(Vector3.up, new Vector3(-dx, 0.8f, -dz).normalized) * stone.rotation;
                stone.position += Vector3.down * 0.1f * size;
            }
            for (var i = 0; i < 26; i++)
            {
                var z = Roll(8f, End);
                var stone = Thing(range, "rocks", Roll(Side - 1.7f, Side - 0.4f) * (i % 2 * 2 - 1), z, Roll(0, 360), "Rock" + (1 + i % 4), true, -0.05f);
                if (stone)
                    stone.localScale = Vector3.one * Roll(0.2f, 0.6f);
            }
        }

        static void FiringLine(Transform range)
        {
            // five bays of roof side by side; the posts at the end belong to the last one
            for (var i = -2; i <= 2; i++)
            {
                var bay = Thing(range, "shelter", i * 5f, -0.9f, 0);
                if (bay && i > -2)
                    Looks.Part(bay, "End").gameObject.SetActive(false);
            }
            // the bay in the middle stays free: that's where you start, and where zombies come in
            foreach (var x in new[] { -10f, -5f, 5f, 10f })
                Thing(range, "bench", x, 1.5f, 180 + x * 0.4f);
            Thing(range, "signs", -15.2f, 2.9f, 168, "Rules");
            Thing(range, "flag", 15.4f, 4.6f, 15);
            Thing(range, "sandbags", -5.4f, 5.6f, 4);
            Thing(range, "sandbags", 5.4f, 5.6f, -5);
        }

        // ================================================================= wooden targets
        static void Targets(Transform range)
        {
            var which = 0;
            foreach (var distance in new[] { 10, 25, 50, 100 })
            {
                // zombies come up the middle, so the targets stand to the sides
                foreach (var x in new[] { -11f, -8.5f, 8.5f, 11f })
                {
                    var model = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Resources/Range/target_{1 + (which + which / 4) % 2}.gltf");
                    which++;
                    if (!model)
                        continue;               // CheckModels has already said so
                    var target = new GameObject("Wooden target " + distance + " m").transform;
                    target.SetParent(range, false);
                    target.SetPositionAndRotation(new Vector3(x, -0.02f, 3.7f + distance), Quaternion.Euler(0, x * 0.35f, 0));
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(model, target);
                    go.transform.localRotation = Quaternion.Euler(0, 180, 0);        // models look along +z, targets towards you
                    target.gameObject.AddComponent<WoodTarget>();
                }
                foreach (var side in new[] { -1, 1 })
                    Thing(range, "signs", side * 14.9f, 3.7f + distance, 180 + side * 14, distance.ToString());
            }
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
            foreach (var x in new[] { -13.4f, 13.4f })
                Prop(range, "TrafficCone_1", x, 3.2f, x * 20);
            Prop(range, "Barrel", -15.5f, 0.2f, 0);
            Prop(range, "Barrel", -14.8f, -0.4f, 80);
            Prop(range, "Barrel", -15.6f, -0.7f, 200);
            Prop(range, "Barrel", 15.4f, -6.5f, 30);
            Prop(range, "Pallet", 15.2f, 1f, 5);
            Prop(range, "Pallet", 15.2f, 1f, 9, 0.135f);
            Prop(range, "Pallet", 15.2f, 1f, 2, 0.27f);
            Prop(range, "Wheels_Stack", 15.6f, -4f, 0);
            Prop(range, "Wheels_Stack", -15.4f, -5f, 70);
        }

        static void Prop(Transform range, string name, float x, float z, float turn, float y = 0f) =>
            Put(range, "Props/" + name, x, z, turn, null, true, y - (z > 4f ? 0.02f : 0f));

        /// <summary>Something made for the range (tools/range/things.py). part: only this part of the model.</summary>
        static Transform Thing(Transform range, string name, float x, float z, float turn, string part = null, bool solid = true, float y = 0f) =>
            Put(range, "Range/" + name, x, z, turn, part, solid, y);

        static Transform Put(Transform range, string file, float x, float z, float turn, string part, bool solid, float y)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Resources/{file}.gltf");
            if (!model)
                return null;                // CheckModels has already said so
            var holder = new GameObject(part ?? Path.GetFileName(file)).transform;
            holder.SetParent(range, false);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, holder);
            foreach (var f in go.GetComponentsInChildren<MeshFilter>())
            {
                if (part != null && f.name != part)
                {
                    f.gameObject.SetActive(false);
                    continue;
                }
                if (part != null)
                {
                    // the parts stand in a row in the file: bring this one to the middle
                    var mid = holder.InverseTransformPoint(f.transform.TransformPoint(f.sharedMesh.bounds.center));
                    go.transform.localPosition -= new Vector3(mid.x, 0, mid.z);
                }
                if (solid)
                    f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
            }
            holder.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(0, turn, 0));
            return holder;
        }

        static void Solid(Transform range, string name, Vector3 at, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(range, false);
            go.transform.localPosition = at;
            go.AddComponent<BoxCollider>().size = size;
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
    }
}
