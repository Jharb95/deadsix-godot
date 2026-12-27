using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DeadSix.Editing
{
    /// <summary>
    /// What you bump into used to be a separate group in Downtown, "Solid shapes": a copied street light had no solid shape, and a
    /// deleted one left it behind. This puts every solid shape on the thing it belongs to, once, in the scene as it is now: whatever
    /// you moved, copied or deleted stays that way. The ground and the edge of the map stay in the group, under a new name, which is
    /// also how it knows that it's done.
    /// </summary>
    static class OwnShapes
    {
        public const string Before = "Solid shapes", First = "Solid ground and map edge", After = "Ground and map edge";
        const float Close = 0.05f;                  // metres: what counts as the same shape

        // The first version of this script left these out: you walked through them. A map it already worked on only still needs these
        static readonly string[] small =
        {
            "Prop_Bollard", "Prop_Drain", "Prop_ManholeCover", "TrafficCone_1", "TrafficCone_2", "TrashBag_1", "TrashBag_2", "CinderBlock",
            "Pallet", "Pallet_Broken",
        };

        static readonly Bounds[] pole = { new Bounds(new Vector3(0, 2f, 0), new Vector3(0.3f, 4f, 0.3f)) };     // not the arm and the lamps

        static readonly Dictionary<string, Bounds[]> special = new Dictionary<string, Bounds[]>
        {
            ["TrafficLight_2"] = pole,
            ["StreetLights"] = pole,
            // the road, and the pavement beside it, one curb higher
            ["Street_4Lane"] = new[] { Slab(0, 0, 6, 12, -0.15f), Slab(0, 7.5f, 6, 3, 0), Slab(0, -7.5f, 6, 3, 0) },
            ["Street_4WayIntersection"] = new[]
            {
                Slab(0, 0, 18, 18, -0.15f), Slab(7.5f, 7.5f, 3, 3, 0), Slab(-7.5f, 7.5f, 3, 3, 0), Slab(7.5f, -7.5f, 3, 3, 0), Slab(-7.5f, -7.5f, 3, 3, 0),
            },
        };

        static Bounds Slab(float x, float z, float wide, float deep, float top) =>
            new Bounds(new Vector3(x, top - 0.075f, z), new Vector3(wide, 0.15f, deep));

        /// <summary>One solid box in the world. Turning by a quarter makes no difference, so the sizes are sorted.</summary>
        readonly struct Block
        {
            readonly Vector3 at, size;

            public Block(Vector3 at, Vector3 size)
            {
                var s = new[] { Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z) };
                Array.Sort(s);
                this.at = at;
                this.size = new Vector3(s[0], s[1], s[2]);
            }

            public Block(BoxCollider c) : this(c.transform.TransformPoint(c.center), Vector3.Scale(c.size, c.transform.lossyScale)) { }

            public bool Is(Block b) => (at - b.at).magnitude < Close && (size - b.size).magnitude < Close;
        }

        /// <summary>For the scene that is open. Gives back whether there was anything to do.</summary>
        public static bool Give(DowntownBuilder.City city)
        {
            var group = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).FirstOrDefault(Due);
            if (!group)
                return false;
            var again = group.name == First;
            var names = new HashSet<string>(city.models.Select(m => m.name));
            var old = group.GetComponentsInChildren<BoxCollider>(true);

            // everything you can see, with the shape it should have. First look, then add: things can be inside each other
            var bare = new List<(GameObject on, Bounds[] shapes)>();
            var seen = new HashSet<GameObject>();
            foreach (var filter in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include))
            {
                var mesh = filter.sharedMesh;
                if (!mesh || filter.transform.IsChildOf(group))
                    continue;
                var file = AssetDatabase.GetAssetPath(mesh);
                var name = Path.GetFileNameWithoutExtension(file);
                var model = file.EndsWith(".gltf") && names.Contains(name);
                if (again && !(model && small.Contains(name)))
                    continue;
                if (!model && !(mesh.name == "Box" && mesh.bounds.size.y > 0.1f))
                    continue;                                   // thin floors lie on solid ground, see Floors
                // a click selects the whole model, so that is what gets copied and deleted
                var whole = model ? PrefabUtility.GetNearestPrefabInstanceRoot(filter.gameObject) : null;
                var on = whole ? whole : filter.gameObject;
                if (!seen.Add(on))
                    continue;
                var shapes = model ? Shapes(name) : new[] { mesh.bounds };
                var has = on.GetComponentsInChildren<Collider>(true)
                    .Where(c => c.gameObject == on || whole && PrefabUtility.GetNearestPrefabInstanceRoot(c.gameObject) == whole).ToArray();
                if (has.Length == 1 && special.ContainsKey(name) && AroundAll(has[0], mesh))
                    Object.DestroyImmediate(has[0]);
                else if (has.Length > 0)
                    continue;                                   // you gave it one yourself
                bare.Add((on, shapes));
            }

            var owned = new List<Block>();                      // the shapes that belong to a thing: where it was at first, and where it is now
            foreach (var t in city.models)
                owned.AddRange(Shapes(t.name).Select(b => AtFirst(t, b.center, Vector3.Scale(b.size, DowntownBuilder.Three(t.scale)))));
            foreach (var t in city.boxes)
                owned.Add(AtFirst(t, Vector3.zero, Vector3.Scale(DowntownBuilder.Three(t.size), DowntownBuilder.Three(t.scale))));
            var given = 0;
            foreach (var (on, shapes) in bare)
            {
                foreach (var b in shapes)
                {
                    var c = on.AddComponent<BoxCollider>();
                    c.center = b.center;
                    c.size = b.size;
                    owned.Add(new Block(c));
                }
                given += shapes.Length > 0 ? 1 : 0;
            }

            var gone = 0;
            foreach (var c in again ? new BoxCollider[0] : old)
            {
                var b = new Block(c);
                if (!owned.Any(b.Is))
                    continue;                                   // the ground, the edge of the map, or one you put there yourself
                Object.DestroyImmediate(c.gameObject);
                gone++;
            }
            group.name = After;
            Debug.Log($"Downtown: {given} things now have their own collision, so it's copied, moved and deleted with them. {gone} loose invisible shapes are gone.");
            return true;
        }

        static bool Due(Transform t) => !t.parent && (t.name == Before || t.name == First);

        static Block AtFirst(DowntownBuilder.Thing t, Vector3 middle, Vector3 size) =>
            new Block(Axes.Flip(DowntownBuilder.Three(t.at)) + Axes.Flip(new Quaternion(t.turn[0], t.turn[1], t.turn[2], t.turn[3])) *
                Vector3.Scale(middle, DowntownBuilder.Three(t.scale)), size);

        /// <summary>The capsule Unity makes when you add one to a street light: around the arm and the lamps too, metres wide.</summary>
        static bool AroundAll(Collider c, Mesh mesh) =>
            c is CapsuleCollider capsule && capsule.radius > 1f && (capsule.center - mesh.bounds.center).magnitude < Close;

        static readonly Dictionary<string, Bounds[]> known = new Dictionary<string, Bounds[]>();

        /// <summary>The solid boxes of a model, seen from the model itself.</summary>
        static Bounds[] Shapes(string name)
        {
            if (special.TryGetValue(name, out var own))
                return own;
            if (known.TryGetValue(name, out var had))
                return had;
            var model = DowntownBuilder.Model(name);
            if (!model)
                return new Bounds[0];
            var top = model.transform;
            Bounds? all = null;
            foreach (var f in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var b = f.sharedMesh.bounds;
                foreach (var corner in new[] { b.min, b.max })
                {
                    var at = top.InverseTransformPoint(f.transform.TransformPoint(corner));
                    var sum = all ?? new Bounds(at, Vector3.zero);
                    sum.Encapsulate(at);
                    all = sum;
                }
            }
            return known[name] = all.HasValue ? new[] { all.Value } : new Bounds[0];
        }

        // ================================================================= Downtown as it is on your computer
        /// <summary>When Downtown is opened, or already open when this script arrives. The old file is kept, just in case.</summary>
        public static void Renew(Scene scene)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.sceneCount != 1 || scene != SceneManager.GetActiveScene() ||
                scene.path != DowntownBuilder.ScenePath)
                return;
            if (Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).All(t => !Due(t)))
                return;
            var unsaved = scene.isDirty;
            Directory.CreateDirectory("Backups");
            var copy = $"Backups/Downtown {DateTime.Now:yyyy-MM-dd HH.mm.ss}.unity";
            File.Copy(scene.path, copy);
            Give(DowntownBuilder.Read());
            EditorSceneManager.MarkSceneDirty(scene);
            if (unsaved)
                Debug.Log("Downtown had changes you hadn't saved yet, so this isn't saved either: press Ctrl+S.");
            else
                EditorSceneManager.SaveScene(scene, scene.path);
            Debug.Log($"Downtown from before this is kept in the folder unity, as {copy}.");
        }
    }
}
