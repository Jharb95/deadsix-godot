using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DeadSix.Editing
{
    /// <summary>
    /// Every piece of furniture in The Trenches as an object of its own, to move, turn, copy and delete while you're editing. The
    /// objects are made each time the scene opens and are never saved in it: what's saved is what you changed, in FurnitureChanges.File.
    /// CityPreview shows and hides them together with the city.
    /// </summary>
    [InitializeOnLoad]
    static class FurnitureEditor
    {
        const string Top = "Furniture";
        const HideFlags NotInScene = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
        const float FrameTime = 0.02f, Drawn = 90f;             // seconds, metres

        static CityMap city;
        static int round;                                       // which time they were made; undo can bring back a piece from before
        static bool ready;                                      // everything is there: only then does a missing piece mean that you deleted it
        static readonly Dictionary<string, CityFile.Item> items = new Dictionary<string, CityFile.Item>();
        static readonly Dictionary<(string, int), (Mesh mesh, Material[] with)> shapes = new Dictionary<(string, int), (Mesh, Material[])>();
        static readonly Dictionary<Vector3[], Mesh> hulls = new Dictionary<Vector3[], Mesh>();
        static readonly List<(FurniturePiece piece, Renderer look)> seen = new List<(FurniturePiece, Renderer)>();

        /// <summary>The names of all models there are, for the window that adds them.</summary>
        public static IEnumerable<CityFile.Item> Models => items.Values.GroupBy(t => t.model).Select(g => g.First()).OrderBy(t => t.model);
        public static bool Ready => ready && city;

        static FurnitureEditor()
        {
            if (Application.isBatchMode)
                return;
            EditorSceneManager.sceneSaving += (scene, path) =>
            {
                if (!city || city.gameObject.scene != scene)
                    return;
                Save();
                Flag(NotInScene);
            };
            EditorSceneManager.sceneSaved += scene => Flag(HideFlags.None);
            AssemblyReloadEvents.beforeAssemblyReload += () =>
            {
                Save();
                Hide();
            };
            Undo.undoRedoPerformed += Listen;
            EditorApplication.hierarchyChanged += Listen;
        }

        static FurniturePiece[] All() => Object.FindObjectsByType<FurniturePiece>(FindObjectsInactive.Include);

        static FurniturePiece[] flagged = new FurniturePiece[0];          // Unity doesn't find things that aren't saved, so they're kept here

        static void Flag(HideFlags how)
        {
            if (how != HideFlags.None)
                flagged = All();
            foreach (var p in flagged)
            {
                if (!p)
                    continue;
                p.gameObject.hideFlags = how;
            }
            if (how == HideFlags.None)
                flagged = new FurniturePiece[0];
        }

        // ================================================================= showing it
        public static IEnumerator Show(CityMap of)
        {
            Hide();
            round = (int)(EditorApplication.timeSinceStartup * 10) + 1;
            if (FurnitureChanges.Read() == null)
                yield break;                                    // the file is broken: writing it again would lose what's in it
            city = of;
            var file = city.file;
            var clock = EditorApplication.timeSinceStartup;
            var top = Holder(Top, null);
            var holders = new Dictionary<string, Transform>();
            var made = new List<Transform>();
            var spots = Object.FindObjectsByType<LootSpot>(FindObjectsInactive.Include).ToList();
            foreach (var s in spots)
                s.shown = file.gone.Any(g => g.name == s.Kind && Near(g.at, s));
            foreach (var t in file.items)
            {
                if (!t.copy)
                    items[t.id] = t;
                var house = t.where == "" ? t.model.StartsWith("loot_") ? "Tills, bags and safes" : "Other" : t.where.StartsWith("things_") ? "Street" : Nice(t.where.Split('_')[0]);
                if (!holders.TryGetValue(house, out var holder))
                    holder = holders[house] = Holder(house, top);
                var p = t.away ? null : Make(t, t.now, holder);
                made.Add(p ? p.transform : null);
                if (p && t.loot >= 0)
                {
                    var m = file.loot[t.loot];
                    var spot = t.copy ? null : spots.FirstOrDefault(s => s.Kind == m.name && Near(m.was, s));
                    p.first = spot ? spot.lootable : file.lootOn[t.loot];
                    p.lootable = t.search < 0 ? p.first : t.search == 1;
                }
                if (t.loot >= 0 && !t.copy)
                    foreach (var s in spots.Where(s => s.Kind == file.loot[t.loot].name && Near(file.loot[t.loot].was, s)))
                        s.shown = true;
                if (EditorApplication.timeSinceStartup - clock < FrameTime)
                    continue;
                yield return null;
                clock = EditorApplication.timeSinceStartup;
            }
            foreach (var t in made)
                if (t)
                    t.hasChanged = false;
            Physics.SyncTransforms();
            ready = true;
            SceneView.RepaintAll();
        }

        static bool Near(Vector3 at, LootSpot s) => (at - s.transform.position).sqrMagnitude < 0.01f;

        /// <summary>wall_shelf_1_tools: Wall shelf 1 tools</summary>
        public static string Nice(string name)
        {
            name = name.Replace("loot_", "").Replace('_', ' ').Trim();
            return name == "" ? name : char.ToUpper(name[0]) + name.Substring(1);
        }

        static Transform Holder(string name, Transform under)
        {
            var t = new GameObject(name, typeof(FurniturePiece)).transform;
            t.GetComponent<FurniturePiece>().round = round;
            t.SetParent(under, false);
            if (!under)
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(t.gameObject, city.gameObject.scene);
            return t;
        }

        public static FurniturePiece Make(CityFile.Item t, Matrix4x4 at, Transform under)
        {
            var go = new GameObject(Nice(t.model), typeof(FurniturePiece));
            var p = go.GetComponent<FurniturePiece>();
            (p.id, p.round) = (t.id, round);
            go.transform.SetParent(under, false);
            go.transform.SetPositionAndRotation(at.MultiplyPoint3x4(Vector3.zero), at.rotation);
            go.transform.localScale = at.lossyScale;
            if (t.loot >= 0)
                p.holds = city.file.loot[t.loot].name;
            var (shape, look) = (go.AddComponent<MeshFilter>(), go.AddComponent<MeshRenderer>());
            if (t.things.Count > 0)
                Dress(p, city.file.RoomAt(go.transform.position + Vector3.up * 0.3f));
            else if (Resources.Load<GameObject>("Raid/" + p.holds) is GameObject from && from.GetComponentInChildren<MeshFilter>() is MeshFilter kit)
            {
                // on the piece itself, not under it: then a click always finds it (these models are one mesh at 0, 0, 0)
                shape.sharedMesh = kit.sharedMesh;
                look.sharedMaterials = kit.GetComponent<MeshRenderer>().sharedMaterials;
            }
            var back = t.now.inverse;
            foreach (var s in city.file.SolidsOf(t))            // so that things can be put on it, see Drop
            {
                var box = go.AddComponent<BoxCollider>();
                box.center = back.MultiplyPoint3x4(s.at);
                var size = t.now.lossyScale;
                box.size = new Vector3(s.size.x / size.x, s.size.y / size.y, s.size.z / size.z);
            }
            foreach (var h in t.hulls)
            {
                if (!hulls.TryGetValue(h, out var mesh) || !mesh)
                {
                    hulls[h] = mesh = CityMap.HullOf(h);
                    mesh.hideFlags = HideFlags.HideAndDontSave;
                }
                var c = go.AddComponent<MeshCollider>();
                c.convex = true;
                c.sharedMesh = mesh;
            }
            seen.Add((p, look));
            return p;
        }

        /// <summary>Gives a piece its shape, in the light of the building it's in.</summary>
        static void Dress(FurniturePiece p, int room)
        {
            if (!items.TryGetValue(p.id, out var t) || t.things.Count == 0)
                return;
            var key = (city.file.LookOf(t), room);
            if (!shapes.TryGetValue(key, out var found) || !found.mesh)
            {
                var parts = city.file.Alone(t, room);
                var all = new CityFile.Block { corners = parts.SelectMany(b => b.corners).ToArray(), around = parts[0].around };
                var faces = new List<int>();
                var start = 0;
                foreach (var b in parts)
                {
                    faces.AddRange(b.faces.Select(f => f + start));
                    start += b.corners.Length;
                    all.around.Encapsulate(b.around);
                }
                all.faces = faces.ToArray();
                var mesh = CityMap.MeshOf(all);
                mesh.name = Nice(t.model);
                mesh.hideFlags = HideFlags.HideAndDontSave;
                mesh.subMeshCount = parts.Count;
                start = 0;
                for (var i = 0; i < parts.Count; i++)
                {
                    mesh.SetSubMesh(i, new UnityEngine.Rendering.SubMeshDescriptor(start, parts[i].faces.Length));
                    start += parts[i].faces.Length;
                }
                mesh.bounds = all.around;
                shapes[key] = found = (mesh, parts.Select(b => city.looks[b.kind]).ToArray());
            }
            p.room = room;
            p.GetComponent<MeshFilter>().sharedMesh = found.mesh;
            p.GetComponent<MeshRenderer>().sharedMaterials = found.with;
        }

        /// <summary>Takes it all away. Your own things stay, also the ones you put in here.</summary>
        public static void Hide()
        {
            ready = false;
            var all = All();
            Rescue(all);
            foreach (var p in all)
                if (p)
                    Object.DestroyImmediate(p.gameObject);
            foreach (var s in shapes.Values)
                if (s.mesh)
                    Object.DestroyImmediate(s.mesh);
            foreach (var h in hulls.Values)
                if (h)
                    Object.DestroyImmediate(h);
            shapes.Clear();
            hulls.Clear();
            items.Clear();
            seen.Clear();
            city = null;
        }

        static void Rescue(FurniturePiece[] all)
        {
            foreach (var p in all)
                foreach (var t in p.transform.Cast<Transform>().ToArray())
                    if (!t.GetComponent<FurniturePiece>())
                    {
                        t.SetParent(null, true);
                        EditorSceneManager.MarkSceneDirty(t.gameObject.scene);
                        Debug.Log($"{t.name} is your own, so it was moved out of {p.name}: what's under Furniture isn't saved in the scene.");
                    }
        }

        // ================================================================= keeping what you changed
        static bool changed;

        static void Listen() => changed = true;

        /// <summary>Called a few times a second: draws what's near, and gives moved things the light of where they are.</summary>
        public static void Draw(Vector3 eye)
        {
            if (!Ready)
                return;
            if (flagged.Length > 0)                             // the scene couldn't be saved after all
                Flag(HideFlags.None);
            if (changed)                                        // something was copied, or came back
            {
                changed = false;
                seen.Clear();
                foreach (var p in All())
                {
                    if (!p)
                        continue;
                    if (p.round != round)
                    {
                        Object.DestroyImmediate(p.gameObject);
                        continue;
                    }
                    if (p.id == "")
                        continue;
                    if (p.TryGetComponent<MeshFilter>(out var mesh) && !mesh.sharedMesh)
                        Dress(p, p.room);
                    seen.Add((p, p.GetComponent<Renderer>()));
                }
            }
            foreach (var (p, r) in seen)
            {
                if (!p || !r)
                    continue;
                r.forceRenderingOff = (p.transform.position - eye).sqrMagnitude > Drawn * Drawn;
                if (!p.transform.hasChanged)
                    continue;
                p.transform.hasChanged = false;
                var room = city.file.RoomAt(p.transform.position + Vector3.up * 0.3f);
                if (room != p.room)
                    Dress(p, room);
            }
        }

        public static void Save()
        {
            if (!Ready)
                return;
            var all = All();
            Rescue(all);
            var pieces = all.Where(p => p.id != "" && p.gameObject.activeInHierarchy).ToArray();
            if (pieces.Length == 0)
            {
                Debug.LogWarning("All furniture is gone from the scene, which looks like an accident: your changes to it aren't saved. Undo it with Ctrl+Z, or open the scene again.");
                return;
            }
            var list = new FurnitureChanges();
            foreach (var g in pieces.GroupBy(p => p.id).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                if (!items.TryGetValue(g.Key, out var t))
                    continue;
                var where = t.was.MultiplyPoint3x4(Vector3.zero);
                var first = !t.spare;                            // of several with the same number the nearest is the piece itself, the others are copies
                foreach (var p in g.OrderBy(p => (p.transform.position - where).sqrMagnitude))
                {
                    var c = new FurnitureChange
                    {
                        id = p.id, what = first ? FurnitureChange.Moved : FurnitureChange.Added, at = p.transform.position, turn = p.transform.rotation,
                        size = p.transform.lossyScale, search = p.holds == "" || p.lootable == p.first ? -1 : p.lootable ? 1 : 0,
                    };
                    var same = (c.at - where).sqrMagnitude < 1e-6f && Quaternion.Angle(c.turn, t.was.rotation) < 0.1f && (c.size - t.was.lossyScale).sqrMagnitude < 1e-6f;
                    if (!first || !same || c.search >= 0)
                        list.all.Add(c);
                    first = false;
                }
            }
            var here = pieces.Select(p => p.id).ToHashSet();
            foreach (var id in items.Keys.Where(k => !here.Contains(k) && !items[k].spare).OrderBy(k => k, StringComparer.Ordinal))
                list.all.Add(new FurnitureChange { id = id, what = FurnitureChange.Removed });
            var text = JsonUtility.ToJson(list, true);
            var had = File.Exists(FurnitureChanges.File) ? File.ReadAllText(FurnitureChanges.File) : "";
            if (text == had || had == "" && list.all.Count == 0)
                return;
            File.WriteAllText(FurnitureChanges.File, text);
            AssetDatabase.ImportAsset(FurnitureChanges.File, ImportAssetOptions.ForceUpdate);
            int Of(string what) => list.all.Count(c => c.what == what);
            Debug.Log($"Furniture saved: {Of(FurnitureChange.Moved)} moved, {Of(FurnitureChange.Added)} added, {Of(FurnitureChange.Removed)} deleted.");
        }

        // ================================================================= the menu
        [MenuItem("Dead Six/Furniture/Put what's selected on the floor _END")]
        static void Drop()
        {
            Physics.SyncTransforms();
            foreach (var t in Selection.GetTransforms(SelectionMode.TopLevel | SelectionMode.Editable))
            {
                var looks = t.GetComponentsInChildren<Renderer>();
                if (looks.Length == 0)
                    continue;
                var b = looks[0].bounds;
                foreach (var r in looks)
                    b.Encapsulate(r.bounds);
                if (Floor(new Vector3(b.center.x, b.min.y + 0.5f, b.center.z), t, out var y))
                {
                    Undo.RecordObject(t, "Put on the floor");
                    t.position += Vector3.up * (y - b.min.y);
                }
            }
        }

        /// <summary>Every piece is on its own. This is for moving a whole desk with its computer and phone.</summary>
        [MenuItem("Dead Six/Furniture/Also select what stands on it _HOME")]
        static void SelectOn() => Selection.objects = Selection.gameObjects.Concat(Selection.gameObjects.SelectMany(On)).Distinct().ToArray<Object>();

        public static IEnumerable<GameObject> On(GameObject table)
        {
            if (!table.TryGetComponent<FurniturePiece>(out var me) || me.id == "" || !table.TryGetComponent<MeshFilter>(out var shape) || !shape.sharedMesh)
                yield break;
            var b = shape.sharedMesh.bounds;
            foreach (var p in All())
            {
                if (p == me || p.id == "")
                    continue;
                var at = table.transform.InverseTransformPoint(p.transform.position);
                if (at.x > b.min.x && at.x < b.max.x && at.z > b.min.z && at.z < b.max.z && at.y > b.min.y + 0.06f && at.y < b.max.y + 0.12f)
                    yield return p.gameObject;
            }
        }

        [MenuItem("Dead Six/Furniture/Also select what stands on it _HOME", true)]
        [MenuItem("Dead Six/Furniture/Put what's selected on the floor _END", true)]
        static bool CanDrop() => Selection.activeTransform;

        /// <summary>The highest thing below a spot that isn't part of `not`.</summary>
        static bool Floor(Vector3 from, Transform not, out float y)
        {
            var under = Physics.RaycastAll(from, Vector3.down, 60f).Where(h => !not || !h.transform.IsChildOf(not)).OrderBy(h => h.distance).ToArray();
            y = under.Length > 0 ? under[0].point.y : 0f;
            return under.Length > 0;
        }

        /// <summary>A new piece in the middle of what the Scene window looks at.</summary>
        public static void Add(CityFile.Item t)
        {
            var view = SceneView.lastActiveSceneView;
            if (!Ready || !view)
                return;
            Physics.SyncTransforms();
            var eye = view.camera.transform;
            var at = Physics.Raycast(eye.position, eye.forward, out var hit, 40f) ? hit.point - eye.forward * 0.3f : eye.position + eye.forward * 4f;
            if (Floor(at + Vector3.up * 0.2f, null, out var y))
                at.y = y;
            var top = All().FirstOrDefault(p => p.id == "" && !p.transform.parent);
            var toward = Quaternion.Euler(0, Mathf.Round((eye.eulerAngles.y + 180f) / 90f) * 90f, 0);
            var p = Make(t, Matrix4x4.TRS(at, toward, t.was.lossyScale), top ? top.transform : null);
            if (t.loot >= 0)
                p.lootable = p.first = city.file.lootOn[t.loot];
            Undo.RegisterCreatedObjectUndo(p.gameObject, "Add " + p.name);
            Selection.activeGameObject = p.gameObject;
        }

        [MenuItem("Dead Six/Furniture/Put all furniture back as it was")]
        static void Reset()
        {
            if (!File.Exists(FurnitureChanges.File) && !Ready)
                return;
            if (!EditorUtility.DisplayDialog("Put all furniture back", "This undoes everything you moved, added or deleted. The list of your changes goes to the recycle bin.", "Put it back", "Keep my changes"))
                return;
            Hide();
            AssetDatabase.MoveAssetToTrash(FurnitureChanges.File);
            CityPreview.Again();
        }
    }

    /// <summary>In the Inspector there's only something to choose when the piece can hold loot.</summary>
    [CustomEditor(typeof(FurniturePiece)), CanEditMultipleObjects]
    class FurniturePieceInspector : Editor
    {
        public override void OnInspectorGUI()
        {
            var p = (FurniturePiece)target;
            if (p.id == "")
            {
                EditorGUILayout.HelpBox("Open this to see the furniture in it. Keep your own things out of here: put them next to it in the list.", MessageType.Info);
                return;
            }
            EditorGUILayout.HelpBox("Move it (W), turn it (E), copy it (Ctrl+D) or delete it (Delete). End puts it on the floor. Home also selects what stands on it. Save with Ctrl+S.", MessageType.Info);
            if (targets.All(x => ((FurniturePiece)x).holds != ""))
            {
                serializedObject.Update();
                EditorGUILayout.PropertyField(serializedObject.FindProperty(nameof(FurniturePiece.lootable)));
                serializedObject.ApplyModifiedProperties();
            }
        }
    }

    /// <summary>A list of every kind of furniture there is: a click puts one in front of you.</summary>
    class FurnitureWindow : EditorWindow
    {
        public string search = "";
        Vector2 at;

        [MenuItem("Dead Six/Furniture/Add furniture...")]
        static void Open() => GetWindow<FurnitureWindow>("Add furniture").search = "";

        [MenuItem("Dead Six/Furniture/Add a ramp...")]
        static void Ramps() => GetWindow<FurnitureWindow>("Add furniture").search = "ramp";

        void OnGUI()
        {
            if (!FurnitureEditor.Ready)
            {
                EditorGUILayout.HelpBox("Open The Trenches first (Dead Six, Open extraction: The Trenches) and wait until the furniture is there.", MessageType.Info);
                return;
            }
            EditorGUILayout.HelpBox("Look at a spot on the floor in the Scene window, then click what you want there.", MessageType.None);
            search = EditorGUILayout.TextField("Search", search);
            at = EditorGUILayout.BeginScrollView(at);
            foreach (var t in FurnitureEditor.Models)
            {
                var name = FurnitureEditor.Nice(t.model);
                if (name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 && GUILayout.Button(name))
                    FurnitureEditor.Add(t);
            }
            EditorGUILayout.EndScrollView();
        }

        void OnInspectorUpdate() => Repaint();
    }
}
