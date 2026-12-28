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
    /// The roller doors look out to the south, past the hideout's own wall: outside them the ground is free for a place to try the cars.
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
            Directory.CreateDirectory("Backups");
            File.Copy(HomeBuilder.ScenePath, $"Backups/Home {System.DateTime.Now:yyyy-MM-dd HH.mm.ss}.unity", true);
            var scene = EditorSceneManager.OpenScene(HomeBuilder.ScenePath);
            var game = Object.FindAnyObjectByType<HomeGame>();
            if (!game)
                throw new System.Exception("The scene Home has no Game object any more.");
            var room = GameObject.Find("Hideout");
            Put(room ? room.transform : null, game);
            EditorSceneManager.MarkSceneDirty(scene);
            Save(scene, HomeBuilder.ScenePath);
            Debug.Log("The garage is part of the home base now, behind the red door. The home base from before is in the folder unity/Backups.");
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
            game.hasGarage = true;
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
            float mid = (Wall + Outside) / 2f, lo = DoorZ - Gap, hi = DoorZ + Gap;
            foreach (var r in all.Where(r => r.name == "Wall"))
            {
                var t = r.transform;
                if (t.parent != hideout || Quaternion.Angle(t.localRotation, Quaternion.identity) > 0.5f || !r.TryGetComponent<BoxCollider>(out var c))
                    continue;
                Vector3 at = t.localPosition + Vector3.Scale(c.center, t.localScale), size = Vector3.Scale(c.size, t.localScale);
                Vector3 min = at - size / 2f, max = at + size / 2f;
                if (min.x > mid || max.x < mid || min.y > 1f || max.y < High || min.z > lo || max.z < hi)
                    continue;
                void Piece(float y0, float z0, float z1)
                {
                    if (max.y - y0 < 0.01f || z1 - z0 < 0.01f)
                        return;
                    var p = new Vector3(at.x, (y0 + max.y) / 2f, (z0 + z1) / 2f);
                    Box(hideout, "Wall", r.sharedMaterial, p, new Vector3(size.x, max.y - y0, z1 - z0), 2f, true, p - at);
                }
                Piece(min.y, min.z, lo);
                Piece(min.y, hi, max.z);
                Piece(High, lo, hi);
                Object.DestroyImmediate(r.gameObject);
                return;
            }
            // it may have been cut before; otherwise somebody moved it, and has to make the hole
            Physics.SyncTransforms();
            if (Physics.CheckCapsule(hideout.TransformPoint(mid, 0.8f, DoorZ), hideout.TransformPoint(mid, 1.4f, DoorZ), 0.05f))
                Debug.LogWarning("The hideout's wall isn't where it was, so there's no hole in it behind the red door. Move the wall or the garage by hand.");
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

        /// <summary>For every car: where it stands, nose to its own roller door, two long lamps over it, and yellow lines in between.</summary>
        static void Bays(Transform room)
        {
            Material gray = Plain("Garage roller door", new Color(0.33f, 0.35f, 0.37f), 0.6f, 0.45f), line = Plain("Garage line", new Color(0.75f, 0.58f, 0.08f), 0f, 0.3f),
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

                var door = Group(room, $"Roller door {i + 1}");
                door.localPosition = new Vector3(BayX(i), 0, -Z);
                for (var y = 0; y < 13; y++)
                    Box(door, "Slat", gray, new Vector3(0, 0.105f + y * 0.2f, 0.03f + y % 2 * 0.012f), new Vector3(2.9f, 0.2f, 0.06f), 1f, false);
                if (i > 0)
                    Box(room, "Line", line, new Vector3(BayX(i) - Bay / 2, 0.003f, -0.9f), new Vector3(0.09f, 0.006f, 5.6f), 1f, false);

                var lamp = Group(room, $"Lamps {i + 1}");       // their reflections show the shape of the body
                lamp.localPosition = new Vector3(BayX(i), Tall, 0);
                foreach (var x in new[] { -0.95f, 0.95f })
                {
                    Box(lamp, "Housing", housing, new Vector3(x, -0.05f, -0.5f), new Vector3(0.20f, 0.06f, 3.6f), 1f, false);
                    Box(lamp, "Tube", tube, new Vector3(x, -0.095f, -0.5f), new Vector3(0.13f, 0.03f, 3.5f), 1f, false);
                }
                var l = new GameObject("Light").AddComponent<Light>();
                l.transform.SetParent(lamp, false);
                l.transform.localPosition = new Vector3(0, -0.45f, 0.4f);
                l.type = LightType.Point;
                l.color = new Color(1f, 0.95f, 0.87f);
                l.intensity = 9f;
                l.range = 8.5f;
                l.shadows = i == 1 ? LightShadows.Soft : LightShadows.None;
                if (i != 1)
                    continue;
                // small ones: with the door open the hideout's shadows need their room too
                var own = new SerializedObject(l.gameObject.AddComponent<UniversalAdditionalLightData>());
                if (own.FindProperty("m_AdditionalLightsShadowResolutionTier") is SerializedProperty tier)
                    tier.intValue = 0;
                own.ApplyModifiedPropertiesWithoutUndo();
            }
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
