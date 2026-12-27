using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// The garage next to the hideout, where your cars stand. You buy them at the dealership in
    /// The Trenches. It isn't in the scene but made when you come home, so a hideout that somebody built or changed before gets it too.
    /// </summary>
    public class Garage : MonoBehaviour
    {
        /// <summary>Cars are sold at the dealership in The Trenches. With this on, the ones you don't have yet are for sale here too.</summary>
        public static bool sells = false;

        const float Bay = 3.7f, Z = 4.1f, Tall = 3.3f, Thick = 0.3f;
        static readonly Vector3 place = new Vector3(60f, 0f, 0f);          // far enough from the hideout to never meet it
        static readonly Vector3 door = new Vector3(5.18f, 0f, 1.75f);        // in the wall across from the way out

        static float X => CarKind.All.Length * Bay / 2f + 0.5f;

        public readonly List<Car> cars = new List<Car>();
        HomeGame home;
        ReflectionProbe mirror;
        Vector3 back;                                   // where you came from
        float backYaw;

        public static Garage Make(HomeGame home)
        {
            var g = new GameObject("Garage").AddComponent<Garage>();
            g.home = home;
            g.transform.position = place;
            g.Room();
            g.Door("Raid/garage_door", home.transform, door, -90f, HomeSpot.What.Garage);           // red, with its sign above it
            g.Door("Raid/door", g.transform, new Vector3(-X + 0.02f, 0, Z - 1.1f), 90f, HomeSpot.What.Hideout);
            g.Park();
            return g;
        }

        void Door(string model, Transform on, Vector3 at, float yaw, HomeSpot.What what)
        {
            var d = Instantiate(Resources.Load<GameObject>(model), on, false).transform;
            d.localPosition = at;
            d.localRotation = Quaternion.Euler(0, yaw, 0);
            var spot = new GameObject("Use " + what).AddComponent<HomeSpot>();
            spot.transform.SetParent(d, false);
            spot.transform.localPosition = new Vector3(0, 0, 0.18f);
            (spot.what, spot.tall) = (what, 1.2f);
        }

        // ================================================================= the room
        void Room()
        {
            // the same walls and floor as the hideout has
            var look = new Dictionary<string, Material>();
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
                if (r.name == "Floor" || r.name == "Wall")
                    look[r.name] = r.sharedMaterial;
            Material floor = look.TryGetValue("Floor", out var f) ? f : Looks.Solid(new Color(0.30f, 0.30f, 0.29f), 0f, 0.25f);
            Material wall = look.TryGetValue("Wall", out var w) ? w : Looks.Solid(new Color(0.36f, 0.24f, 0.19f), 0f, 0.15f);
            Box("Floor", floor, new Vector3(0, -0.1f, 0), new Vector3(X * 2 + 2 * Thick, 0.2f, Z * 2 + 2 * Thick), 3f);
            Box("Ceiling", floor, new Vector3(0, Tall + 0.1f, 0), new Vector3(X * 2 + 2 * Thick, 0.2f, Z * 2 + 2 * Thick), 3f);
            foreach (var side in new[] { -1f, 1f })
            {
                Box("Wall", wall, new Vector3(0, Tall / 2, side * (Z + Thick / 2)), new Vector3(X * 2 + 2 * Thick, Tall, Thick), 2f);
                Box("Wall", wall, new Vector3(side * (X + Thick / 2), Tall / 2, 0), new Vector3(Thick, Tall, Z * 2), 2f);
            }
            // a roller door behind every car, and yellow lines between them
            Material steel = Looks.Solid(new Color(0.33f, 0.35f, 0.37f), 0.6f, 0.45f), line = Looks.Solid(new Color(0.75f, 0.58f, 0.08f), 0f, 0.3f), housing = Looks.Solid(new Color(0.7f, 0.7f, 0.7f), 0.1f, 0.4f);
            for (var i = 0; i < CarKind.All.Length; i++)
            {
                for (var y = 0; y < 13; y++)
                    Box("Roller door", steel, new Vector3(BayX(i), 0.105f + y * 0.2f, -Z + 0.03f + y % 2 * 0.012f), new Vector3(2.9f, 0.2f, 0.06f), 1f, false);
                if (i > 0)
                    Box("Line", line, new Vector3(BayX(i) - Bay / 2, 0.003f, -0.9f), new Vector3(0.09f, 0.006f, 5.6f), 1f, false);
                // two long lamps over each car: their reflections show the shape of the body
                foreach (var x in new[] { -0.95f, 0.95f })
                {
                    Box("Lamp housing", housing, new Vector3(BayX(i) + x, Tall - 0.05f, -0.5f), new Vector3(0.20f, 0.06f, 3.6f), 1f, false);
                    Box("Lamp", Looks.Sign(new Color(1f, 0.97f, 0.90f)), new Vector3(BayX(i) + x, Tall - 0.095f, -0.5f), new Vector3(0.13f, 0.03f, 3.5f), 1f, false);
                }
                var l = new GameObject("Light").AddComponent<Light>();
                l.transform.SetParent(transform, false);
                l.transform.localPosition = new Vector3(BayX(i), Tall - 0.45f, 0.4f);
                l.type = LightType.Point;
                l.color = new Color(1f, 0.95f, 0.87f);
                l.intensity = 9f;
                l.range = 8.5f;
                l.shadows = i == 1 ? LightShadows.Soft : LightShadows.None;
            }
            mirror = new GameObject("Reflections").AddComponent<ReflectionProbe>();
            mirror.transform.SetParent(transform, false);
            mirror.transform.localPosition = new Vector3(0, 1.5f, 2.6f);
            mirror.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            mirror.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
            mirror.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            mirror.size = new Vector3(X * 2 + 1f, Tall * 2 + 1f, Z * 4f);
            mirror.importance = 10;                     // the hideout's own one reaches this far too
            mirror.resolution = 256;
            mirror.hdr = true;
            mirror.cullingMask = 1 << Layers.World;
        }

        void Box(string name, Material look, Vector3 at, Vector3 size, float tile, bool solid = true)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.transform.localPosition = at;
            var mesh = Shapes.Box(size, tile);
            meshes.Add(mesh);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = look;
            if (solid)
                go.AddComponent<BoxCollider>().size = size;
        }

        readonly List<Mesh> meshes = new List<Mesh>();

        void OnDestroy()
        {
            foreach (var m in meshes)
                Destroy(m);
        }

        static float BayX(int i) => (i - (CarKind.All.Length - 1) / 2f) * Bay + 0.35f;

        // ================================================================= the cars
        static Vector3 Bays(CarKind kind) => new Vector3(BayX(System.Array.IndexOf(CarKind.All, kind)), 0, -Z + 0.65f + kind.size.z / 2f);

        void Park()
        {
            for (var i = 0; i < CarKind.All.Length; i++)
            {
                var kind = CarKind.All[i];
                var yours = Profile.Me.Owns(kind.id);
                if (!yours && !sells)
                    continue;
                var car = Car.Make(kind, Bays(kind), 0f, transform, yours);
                cars.Add(car);
                if (!yours)
                    CarForSale.On(car).Sold = Sold;
            }
        }

        void Sold(CarForSale sale)
        {
            sale.car.open = true;
            Destroy(sale);
            home.Tell($"The {sale.car.kind.name} is yours. Press E at the driver's door to get in.");
        }

        // ================================================================= going there and back
        /// <summary>Only there while you're in it: from the hideout you can't see it, but the graphics card would still draw it.</summary>
        public void Hide() => gameObject.SetActive(false);

        public void Enter(Player p)
        {
            (back, backYaw) = (p.transform.position, p.move.yaw + 180f);
            gameObject.SetActive(true);
            for (var i = 0; i < cars.Count; i++)        // back in its bay, wherever you left it
                if (cars[i].Drive)
                    cars[i].Drive.Place(transform.TransformPoint(Bays(cars[i].kind)), transform.rotation);
            Sfx.Play("car_door_open", -8f, 0.8f);
            p.move.Teleport(transform.TransformPoint(-X + 1.1f, 0.05f, Z - 1.1f), 125f);
            Physics.SyncTransforms();
            mirror.RenderProbe();
            if (cars.Count == 0)
                home.Tell("No cars yet. Harbor City Motors in The Trenches sells them.");
        }

        public void Exit(Player p)
        {
            Sfx.Play("car_door_open", -8f, 0.8f);
            p.move.Teleport(back, backYaw);
            Hide();
        }
    }
}
