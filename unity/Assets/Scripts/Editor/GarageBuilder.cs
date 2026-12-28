using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static DeadSix.Editing.Pieces;

namespace DeadSix.Editing
{
    /// <summary>
    /// Builds the garage onto the hideout, behind the red door. A home base from before gets it by itself the next time the project
    /// is opened: only the piece of wall where the door goes is changed, everything else stays where somebody put it.
    /// All of it is in the scene, under "Garage", to be changed by hand.
    ///
    /// The three garage doors look out to the south, past the hideout's own wall, onto the test track (TrackBuilder).
    /// </summary>
    static class GarageBuilder
    {
        const float Bay = 3.7f, Z = 4.1f, Tall = 3.3f, Thick = 0.3f;    // half the room's depth, in metres
        const float Wall = 5.2f, Outside = 5.5f;                // the hideout's wall is between these
        const float DoorZ = 1.75f, DoorIn = 3f;                 // where the door is, in the hideout and in the garage
        const float Gap = 0.52f, High = 2.10f;                  // the hole in the wall: half as wide as, and as high as. The frame covers its edges
        static float X => CarKind.All.Length * Bay / 2f + 0.5f;

        /// <summary>There is a home base, but from before it had a garage.</summary>
        public static bool Missing => File.Exists(HomeBuilder.ScenePath) && !File.ReadAllText(HomeBuilder.ScenePath).Contains("hasGarage: 1");

        /// <summary>There is a garage, but with the plain gray doors it had at first, or without the test track outside.</summary>
        public static bool Old => File.Exists(HomeBuilder.ScenePath) && File.ReadAllText(HomeBuilder.ScenePath) is string s && s.Contains("hasGarage: 1") && !(s.Contains("panelDoors: 1") && s.Contains("testTrack: 1") && s.Contains("linedDoorway: 1") && s.Contains("tubeLights: 1"));

        /// <summary>The garage doors are imported, with their pictures.</summary>
        public static bool GateIsThere => Imported("Assets/Resources/Raid/gate.gltf");

        /// <summary>The door that swings is imported.</summary>
        public static bool DoorIsThere => Resources.Load<GameObject>("Raid/garage_door") is GameObject d && d && d.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Leaf");

        [MenuItem("Dead Six/Build the garage again")]
        static void Again()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                AddToHome();
        }

        /// <summary>Opens the home base, puts the garage in and saves it. How it was before goes to the folder unity/Backups.</summary>
        public static void AddToHome()
        {
            if (!File.Exists(HomeBuilder.ScenePath))
            {
                HomeBuilder.Build();
                return;
            }
            Change(game =>
            {
                var room = GameObject.Find("Hideout");
                Put(room ? room.transform : null, game);
            });
            Debug.Log("The garage is part of the home base now, behind the red door. The home base from before is in the folder unity/Backups.");
        }

        /// <summary>Puts today's doors where the plain ones are, and the test track outside. Everything else in the scene stays as it is.</summary>
        public static void Renew()
        {
            Change(Renew);
            Debug.Log("The garage doors open now, onto a test track. The home base from before is in the folder unity/Backups.");
        }

        public static void Renew(HomeGame game)
        {
            if (!game.panelDoors)
                ChangeDoors(game);
            if (!game.linedDoorway)
                LineDoorway(game);
            if (!game.tubeLights)
                MoveLights(game);
            if (!game.testTrack)
                AddTrack(game);
        }

        static void Change(System.Action<HomeGame> what)
        {
            Directory.CreateDirectory("Backups");
            File.Copy(HomeBuilder.ScenePath, $"Backups/Home {System.DateTime.Now:yyyy-MM-dd HH.mm.ss}.unity", true);
            var scene = EditorSceneManager.OpenScene(HomeBuilder.ScenePath);
            var game = Object.FindAnyObjectByType<HomeGame>();
            if (!game)
                throw new System.Exception("The scene Home has no Game object any more.");
            what(game);
            EditorSceneManager.MarkSceneDirty(scene);
            Save(scene, HomeBuilder.ScenePath);
        }

        /// <summary>In the scene that's open: every group called "Roller door" gets the new door in place of its slats.</summary>
        public static void ChangeDoors(HomeGame game)
        {
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Where(t => t.name.StartsWith("Roller door")).ToArray())
            {
                foreach (var slat in t.Cast<Transform>().Where(c => c.name.StartsWith("Slat")).ToArray())
                    Object.DestroyImmediate(slat.gameObject);
                t.name = t.name.Replace("Roller door", "Garage door");
                Gate(t);
            }
            game.panelDoors = true;
        }

        /// <summary>Into the scene that's open. One that's there already goes.</summary>
        public static void Put(Transform hideout, HomeGame game)
        {
            foreach (var old in Object.FindObjectsByType<Garage>(FindObjectsInactive.Include))
                Object.DestroyImmediate(old.gameObject);
            var garage = new GameObject("Garage").AddComponent<Garage>();
            var t = garage.transform;
            if (hideout)
                t.SetPositionAndRotation(hideout.position, hideout.rotation);
            t.position = t.TransformPoint(Outside + Thick + X, 0, DoorZ - DoorIn);
            garage.hideout = hideout;
            CutWall(hideout, out var floor, out var brick);
            garage.door = Door(t);
            garage.room = Group(t, "Room");
            Room(garage.room, floor, brick);
            Bays(garage.room);
            Mirror(t);
            game.hasGarage = game.panelDoors = game.tubeLights = true;
            LineDoorway(game);
            AddTrack(game);
        }

        /// <summary>
        /// In the scene that's open: the garage doors open from now on, the wall behind them gets holes, and outside is the test track. A door
        /// that somebody moved away from that wall opens too, but shows the wall behind it.
        /// </summary>
        public static void AddTrack(HomeGame game)
        {
            var garage = Object.FindAnyObjectByType<Garage>(FindObjectsInactive.Include);
            if (!garage)
                return;
            var doors = new List<float>();
            foreach (var t in garage.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Garage door") && t.Find("Door")).ToArray())
            {
                if (!t.TryGetComponent<GarageGate>(out _))
                    t.gameObject.AddComponent<GarageGate>();
                var at = garage.transform.InverseTransformPoint(t.position);
                if (Mathf.Abs(at.z + Z) < 0.1f && Mathf.Abs(at.y) < 0.1f && Quaternion.Angle(t.rotation, garage.transform.rotation) < 1f)
                    doors.Add(at.x);
            }
            const float half = TrackBuilder.Door, high = TrackBuilder.DoorHigh;
            if (!Holes(garage.room, doors.Select(x => (new Vector3(x - half, 0, -Z - Thick), new Vector3(x + half, high, -Z))).ToArray()))
                Debug.LogWarning("The garage's wall isn't where it was, so there are no holes in it behind the garage doors. Make them by hand.");
            TrackBuilder.Put(garage, Z + Thick, doors.ToArray());
            game.testTrack = true;
        }

        static Transform Group(Transform on, string name)
        {
            var g = new GameObject(name).transform;
            g.SetParent(on, false);
            return g;
        }

        // ================================================================= the door
        /// <summary>Takes the piece of the hideout's wall where the door goes out, and finds out what its walls and floor look like.</summary>
        static void CutWall(Transform hideout, out Material floor, out Material brick)
        {
            var all = hideout ? hideout.GetComponentsInChildren<MeshRenderer>(true) : new MeshRenderer[0];
            Material Look(string name) => all.FirstOrDefault(r => r.name == name && r.sharedMaterial)?.sharedMaterial;
            floor = Look("Floor") ?? Surface("Concrete", "concrete", 0.25f);
            brick = Look("Wall") ?? Surface("Downtown brick", "brick", 0.15f);
            if (!hideout)
                return;
            if (Holes(hideout, (new Vector3(Wall, 0, DoorZ - Gap), new Vector3(Outside, High, DoorZ + Gap))))
                return;
            // it may have been cut before; otherwise somebody moved it, and has to make the hole
            var mid = (Wall + Outside) / 2f;
            Physics.SyncTransforms();
            if (Physics.CheckCapsule(hideout.TransformPoint(mid, 0.8f, DoorZ), hideout.TransformPoint(mid, 1.4f, DoorZ), 0.05f))
                Debug.LogWarning("The hideout's wall isn't where it was, so there's no hole in it behind the red door. Move the wall or the garage by hand.");
        }

        /// <summary>Cuts doorways, from one corner to the other, out of the walls right under this. False if one of them isn't in a wall.</summary>
        static bool Holes(Transform on, params (Vector3 lo, Vector3 hi)[] holes)
        {
            var from = new Dictionary<Transform, Vector3>();    // where the pieces were in the wall they come from, so that the bricks go on
            var all = true;
            foreach (var (lo, hi) in holes)
            {
                var mid = (lo + hi) / 2f;
                var side = hi.z - lo.z < hi.x - lo.x ? 0 : 2;                   // the wall runs along x or along z
                var found = false;
                foreach (var t in on.Cast<Transform>().Where(t => t.name == "Wall").ToArray())
                {
                    if (Quaternion.Angle(t.localRotation, Quaternion.identity) > 0.5f || !t.TryGetComponent<MeshRenderer>(out var r) || !t.TryGetComponent<BoxCollider>(out var c))
                        continue;
                    Vector3 at = t.localPosition + Vector3.Scale(c.center, t.localScale), size = Vector3.Scale(c.size, t.localScale);
                    Vector3 min = at - size / 2f, max = at + size / 2f;
                    var thin = 2 - side;
                    if (min[thin] > mid[thin] || max[thin] < mid[thin] || min.y > lo.y + 1f || max.y < hi.y || min[side] > lo[side] || max[side] < hi[side])
                        continue;
                    from.TryGetValue(t, out var before);
                    void Piece(float y0, float s0, float s1)
                    {
                        if (max.y - y0 < 0.01f || s1 - s0 < 0.01f)
                            return;
                        Vector3 p = at, wide = size;
                        (p.y, wide.y) = ((y0 + max.y) / 2f, max.y - y0);
                        (p[side], wide[side]) = ((s0 + s1) / 2f, s1 - s0);
                        from[Box(on, "Wall", r.sharedMaterial, p, wide, 2f, true, before + p - at)] = before + p - at;
                    }
                    Piece(min.y, min[side], lo[side]);
                    Piece(min.y, hi[side], max[side]);
                    Piece(hi.y, lo[side], hi[side]);
                    Object.DestroyImmediate(t.gameObject);
                    found = true;
                    break;
                }
                all &= found;
            }
            return all;
        }

        /// <summary>
        /// Steel around the doorway where it goes through the hideout's wall. That wall isn't there while you're in the garage with the
        /// door shut, and you'd look past the door's frame at the sky. It hangs on the door, so it goes along when somebody moves that.
        /// </summary>
        public static void LineDoorway(HomeGame game)
        {
            foreach (var door in Object.FindObjectsByType<SwingDoor>(FindObjectsInactive.Include))
            {
                if (door.transform.Find("Doorway") is Transform old)
                    Object.DestroyImmediate(old.gameObject);
                var on = Group(door.transform, "Doorway");
                var steel = Plain("Garage steel", new Color(0.16f, 0.17f, 0.18f), 0.5f, 0.4f);
                const float thin = 0.004f, from = -0.02f, to = -0.33f;          // the hideout's wall, seen from the door
                foreach (var side in new[] { -1f, 1f })
                    Box(on, "Side", steel, new Vector3(side * (Gap - thin / 2f), High / 2f, (from + to) / 2f), new Vector3(thin, High, from - to), 1f, false);
                Box(on, "Top", steel, new Vector3(0, High - thin / 2f, (from + to) / 2f), new Vector3(Gap * 2 - thin * 2, thin, from - to), 1f, false);
                Box(on, "Doorstep", steel, new Vector3(0, 0.003f, -0.03f), new Vector3(Gap * 2 - 0.01f, 0.006f, 0.18f), 1f, false);
            }
            game.linedDoorway = true;
        }

        /// <summary>In the scene that's open: every group of garage lamps gets its light in the lamps. Lamps somebody moved keep their place.</summary>
        public static void MoveLights(HomeGame game)
        {
            foreach (var garage in Object.FindObjectsByType<Garage>(FindObjectsInactive.Include))
            {
                var groups = garage.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Lamps ")).ToArray();
                for (var i = 0; i < groups.Length; i++)
                    TubeLights(groups[i], i == groups.Length / 2);
            }
            game.tubeLights = true;
        }

        static SwingDoor Door(Transform garage)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Resources.Load<GameObject>("Raid/garage_door"));
            go.name = "Red door";
            go.transform.SetParent(garage, false);
            go.transform.localPosition = new Vector3(-X - Thick - Outside + Wall - 0.02f, 0, DoorIn);       // the wall starts 2 cm behind its middle
            go.transform.localRotation = Quaternion.Euler(0, -90, 0);
            var door = go.AddComponent<SwingDoor>();
            door.leaf = Looks.Part(go.transform, "Leaf");
            door.wall = Outside - Wall + Thick + 0.02f;
            var c = door.leaf.gameObject.AddComponent<BoxCollider>();
            (c.center, c.size) = (new Vector3(-0.496f, 1.04f, 0.038f), new Vector3(0.98f, 2.06f, 0.052f));
            return door;
        }

        // ================================================================= the room
        static void Room(Transform room, Material floor, Material brick)
        {
            Material steel = Plain("Garage steel", new Color(0.16f, 0.17f, 0.18f), 0.5f, 0.4f);
            Vector3 whole = new Vector3(X * 2 + 2 * Thick, 0.2f, Z * 2 + 2 * Thick);
            Box(room, "Floor", floor, new Vector3(0, -0.1f, 0), whole, 3f);
            Box(room, "Ceiling", floor, new Vector3(0, Tall + 0.1f, 0), whole, 3f);
            foreach (var side in new[] { -1f, 1f })
                Box(room, "Wall", brick, new Vector3(0, Tall / 2, side * (Z + Thick / 2)), new Vector3(whole.x, Tall, Thick), 2f);
            Box(room, "Wall", brick, new Vector3(X + Thick / 2, Tall / 2, 0), new Vector3(Thick, Tall, Z * 2), 2f);
            void Piece(float y0, float z0, float z1)            // the wall with the door in it
            {
                var p = new Vector3(-X - Thick / 2, (y0 + Tall) / 2f, (z0 + z1) / 2f);
                Box(room, "Wall", brick, p, new Vector3(Thick, Tall - y0, z1 - z0), 2f, true, p - new Vector3(p.x, Tall / 2f, 0));
            }
            Piece(0, -Z, DoorIn - Gap);
            Piece(0, DoorIn + Gap, Z);
            Piece(High, DoorIn - Gap, DoorIn + Gap);
            // a steel frame around the hole on this side, and a plate over the seam between the two floors
            var frame = Group(room, "Door frame");
            foreach (var side in new[] { -1f, 1f })
                Box(frame, "Side", steel, new Vector3(-X, (High + 0.07f) / 2f, DoorIn + side * (Gap + 0.025f)), new Vector3(0.03f, High + 0.07f, 0.09f), 1f, false);
            Box(frame, "Top", steel, new Vector3(-X + 0.001f, High + 0.025f, DoorIn), new Vector3(0.034f, 0.092f, Gap * 2 + 0.142f), 1f, false);
            Box(frame, "Doorstep", steel, new Vector3(-X - Thick, 0, DoorIn), new Vector3(0.40f, 0.012f, Gap * 2 - 0.01f), 1f, false);
        }

        static float BayX(int i) => (i - (CarKind.All.Length - 1) / 2f) * Bay - 0.35f;          // more room at the driver's side of the last one

        /// <summary>For every car: where it stands, nose to its own garage door, two long lamps over it, and yellow lines in between.</summary>
        static void Bays(Transform room)
        {
            Material line = Plain("Garage line", new Color(0.75f, 0.58f, 0.08f), 0f, 0.3f),
                housing = Plain("Garage lamp housing", new Color(0.7f, 0.7f, 0.7f), 0.1f, 0.4f), tube = Plain("Garage lamp", new Color(1f, 0.97f, 0.90f), 0f, 0.5f);
            tube.EnableKeyword("_EMISSION");
            tube.SetColor("_EmissionColor", new Color(1f, 0.97f, 0.90f) * 3f);
            for (var i = 0; i < CarKind.All.Length; i++)
            {
                var kind = CarKind.All[i];
                var spot = Group(room, "Parking spot " + kind.name).gameObject.AddComponent<ParkingSpot>();
                spot.car = kind.id;
                spot.transform.localPosition = new Vector3(BayX(i), 0, -Z + 0.65f + kind.size.z / 2f);
                spot.transform.localRotation = Quaternion.Euler(0, 180, 0);

                var door = Group(room, $"Garage door {i + 1}");
                door.localPosition = new Vector3(BayX(i), 0, -Z);
                Gate(door);
                if (i > 0)
                    Box(room, "Line", line, new Vector3(BayX(i) - Bay / 2, 0.003f, -0.9f), new Vector3(0.09f, 0.006f, 5.6f), 1f, false);

                var lamp = Group(room, $"Lamps {i + 1}");       // their reflections show the shape of the body
                lamp.localPosition = new Vector3(BayX(i), Tall, 0);
                foreach (var x in new[] { -0.95f, 0.95f })
                {
                    Box(lamp, "Housing", housing, new Vector3(x, -0.05f, -0.5f), new Vector3(0.20f, 0.06f, 3.6f), 1f, false);
                    Box(lamp, "Tube", tube, new Vector3(x, -0.095f, -0.5f), new Vector3(0.13f, 0.03f, 3.5f), 1f, false);
                }
                TubeLights(lamp, i == 1);
            }
        }

        /// <summary>
        /// The light of the long lamps in this group comes out of the lamps: two wide beams straight down from every tube. One light in
        /// the middle of the group would put its bright spot on the ceiling between them.
        /// </summary>
        static void TubeLights(Transform lamps, bool shadows)
        {
            foreach (var old in lamps.Cast<Transform>().Where(c => c.name == "Light").ToArray())
                Object.DestroyImmediate(old.gameObject);
            foreach (var tube in lamps.Cast<Transform>().Where(c => c.name == "Tube").ToArray())
                foreach (var along in new[] { -0.9f, 0.9f })
                {
                    var l = new GameObject("Light").AddComponent<Light>();
                    l.transform.SetParent(lamps, false);
                    l.transform.localPosition = tube.localPosition + tube.localRotation * new Vector3(0, -0.03f, along);
                    l.transform.localRotation = tube.localRotation * Quaternion.Euler(90, 0, 0);
                    l.type = LightType.Spot;
                    l.spotAngle = 156f;
                    l.innerSpotAngle = 100f;
                    l.color = new Color(1f, 0.95f, 0.87f);
                    l.intensity = 4f;
                    l.range = 7.5f;
                    l.shadows = shadows && along > 0f ? LightShadows.Soft : LightShadows.None;
                    if (l.shadows == LightShadows.None)
                        continue;
                    // small ones: with the door open the hideout's shadows need their room too
                    var own = new SerializedObject(l.gameObject.AddComponent<UniversalAdditionalLightData>());
                    if (own.FindProperty("m_AdditionalLightsShadowResolutionTier") is SerializedProperty tier)
                        tier.intValue = 0;
                    own.ApplyModifiedPropertiesWithoutUndo();
                }
        }

        /// <summary>
        /// A sectional door against the wall behind this spot (tools/raid/gate.py): five sections, one on top of the other, so it can
        /// roll up along its tracks (GarageGate). The panes of the top one are made here.
        /// </summary>
        static void Gate(Transform on)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Resources.Load<GameObject>("Raid/gate"));
            go.name = "Door";
            go.transform.SetParent(on, false);
            go.transform.localPosition = new Vector3(0, 0, 0.05f);           // its frame lies on the wall
            var solid = go.AddComponent<BoxCollider>();
            (solid.center, solid.size) = (new Vector3(0, 1.38f, 0), new Vector3(3.12f, 2.76f, 0.1f));
            const float half = 1.45f, side = 0.09f, between = 0.075f, edge = 0.085f, high = 0.53f;          // SIDE, BETWEEN, EDGE and H in gate.py
            const float wide = (half * 2f - side * 2f - between * 3f) / 4f;
            Material glass = Plain("Garage window", new Color(0.035f, 0.05f, 0.07f), 0.1f, 0.94f);
            var top = Looks.Part(go.transform, "Section_5");
            for (var i = 0; i < 4; i++)
                Box(top, "Pane", glass, new Vector3(-half + side + wide / 2f + i * (wide + between), high / 2f, -0.0225f), new Vector3(wide - 0.01f, high - 2f * edge - 0.01f, 0.006f), 1f, false);
        }

        /// <summary>What the cars reflect. It ends at the garage's own walls: the hideout has another one.</summary>
        static void Mirror(Transform garage)
        {
            var at = new Vector3(0, 1.5f, 2.6f);
            var m = new GameObject("Reflections").AddComponent<ReflectionProbe>();
            m.transform.SetParent(garage, false);
            m.transform.localPosition = at;
            m.mode = ReflectionProbeMode.Realtime;
            m.refreshMode = ReflectionProbeRefreshMode.ViaScripting;    // GameBase takes the picture once, at the start
            m.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            m.center = new Vector3(0, Tall / 2f, 0) - at;
            m.size = new Vector3(X * 2 + 0.2f, Tall + 0.2f, Z * 2 + 0.2f);
            m.blendDistance = 0f;
            m.importance = 10;                          // the hideout's own one reaches this far too
            m.resolution = 256;
            m.hdr = true;
            m.cullingMask = 1 << Layers.World;
        }
    }
}
