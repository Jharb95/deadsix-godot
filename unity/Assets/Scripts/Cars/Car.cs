using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// A car made of loose parts. Car.Make puts one anywhere: in the garage, on a stand, on the street. If it's yours (`open`) you
    /// can get in and out with E. It doesn't drive yet: Steer and Roll already move the parts, so what's missing is the physics.
    ///
    /// The model, Resources/Cars/[id].gltf, stands on the ground around its middle, with its front to +z, and has these parts:
    ///   Near    everything below, for up close
    ///     Body, Door_FL, Door_FR (Door_RL, Door_RR)      doors turn around their own middle, which is the hinge
    ///     Wheel_FL, Wheel_FR, Wheel_RL, Wheel_RR         turn around their axle (x), the front ones also around y
    ///     Steering                                       turns around its own z, the steering column
    ///   Far     the whole car in one light piece
    ///   Driver  where the driver's eyes are
    /// Its body paint is a material whose name starts with Paint, in light gray, which takes on the color of the car.
    /// </summary>
    public class Car : Usable
    {
        const string Folder = "Cars/";
        const float Near = 0.16f, Gone = 0.006f;        // share of the screen's height where it changes to Far, and where it goes
        const float DoorOpens = 62f, DoorTime = 0.45f, SeatTime = 0.65f;        // degrees, seconds
        const float MostSteer = 34f, WheelTurns = 13f;  // degrees of the front wheels, and how much further the steering wheel turns
        const float LooksSide = 115f;                   // how far you can turn your head

        /// <summary>The car you're sitting in, or null.</summary>
        public static Car Mine { get; private set; }

        public CarKind kind;
        public bool open;                               // you may get in

        class Door
        {
            public Transform part;
            public Quaternion shut;
            public float side, now, want;               // 0 shut .. 1 open
        }

        class Wheel
        {
            public Transform part;
            public Quaternion rest;
            public bool front;
            public float radius;
        }

        readonly List<Door> doors = new List<Door>();
        readonly List<Wheel> wheels = new List<Wheel>();
        Transform steering, driver, anchor;             // anchor: where your eyes are now
        Quaternion steeringRest;
        float rolled, steer;

        Player player;
        enum Doing { Nothing, GettingIn, Sitting, GettingOut }
        Doing doing;
        float t;
        Vector3 fromAt, toAt;
        float fromYaw, fromPitch;

        /// <summary>Puts a car somewhere, standing on `at`. open: can you get in?</summary>
        public static Car Make(CarKind kind, Vector3 at, float yaw, Transform parent = null, bool open = false, Color? paint = null)
        {
            var go = Instantiate(Resources.Load<GameObject>(Folder + kind.id), parent, false);
            go.name = kind.name;
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            var car = go.AddComponent<Car>();
            car.kind = kind;
            car.open = open;
            car.Build(paint ?? kind.paint);
            return car;
        }

        void Build(Color paint)
        {
            foreach (var (name, side) in new[] { ("Door_FL", 1f), ("Door_FR", -1f), ("Door_RL", 1f), ("Door_RR", -1f) }.Take(kind.doors))
            {
                var part = Looks.Part(transform, name);
                doors.Add(new Door { part = part, shut = part.localRotation, side = side });
            }
            foreach (var name in new[] { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" })
            {
                var part = Looks.Part(transform, name);
                wheels.Add(new Wheel { part = part, rest = part.localRotation, front = name[6] == 'F', radius = Mathf.Max(part.localPosition.y, 0.2f) });
            }
            steering = Looks.Part(transform, "Steering");
            steeringRest = steering.localRotation;
            driver = Looks.Part(transform, "Driver");
            Paint(paint);

            Transform near = Looks.Part(transform, "Near"), far = Looks.Part(transform, "Far");
            gameObject.AddComponent<LODGroup>().SetLODs(new[]
            {
                new LOD(Near, near.GetComponentsInChildren<Renderer>()), new LOD(Gone, far.GetComponentsInChildren<Renderer>()),
            });
            void Solid(float low, float high, float back, float front, float wide)
            {
                var box = gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0, (low + high) / 2f, (back + front) / 2f);
                box.size = new Vector3(wide, high - low, front - back);
            }
            var half = kind.size.z / 2f;
            Solid(kind.under, kind.belt, -half, half, kind.size.x);
            Solid(kind.belt, kind.size.y, kind.cabinBack, kind.cabinFront, kind.size.x * 0.76f);
        }

        readonly List<Material> made = new List<Material>();

        public void Paint(Color color)
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var all = r.sharedMaterials;
                for (var i = 0; i < all.Length; i++)
                {
                    if (!all[i] || !all[i].name.StartsWith("Paint"))
                        continue;
                    var mine = made.Find(m => m.name == all[i].name);
                    if (!mine)
                        made.Add(mine = new Material(all[i]) { name = all[i].name });
                    all[i] = mine;
                }
                r.sharedMaterials = all;
            }
            foreach (var m in made)
                m.SetColor(m.HasColor("baseColorFactor") ? "baseColorFactor" : "_BaseColor", color);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (Mine == this)
                Leave(false);
        }

        void OnDestroy()
        {
            foreach (var m in made)
                Destroy(m);
        }

        // ================================================================= the parts that move
        /// <summary>Turns the steering wheel and the front wheels: -1 is all the way left, 1 all the way right.</summary>
        public void Steer(float to)
        {
            steer = Mathf.Clamp(to, -1f, 1f);
            steering.localRotation = steeringRest * Quaternion.Euler(0, 0, -steer * MostSteer * WheelTurns);
            Turn();
        }

        /// <summary>The wheels roll this many metres forward.</summary>
        public void Roll(float metres)
        {
            rolled += metres;
            Turn();
        }

        void Turn()
        {
            foreach (var w in wheels)
                w.part.localRotation = Quaternion.Euler(0, w.front ? steer * MostSteer : 0f, 0) * w.rest * Quaternion.Euler(rolled / w.radius * Mathf.Rad2Deg % 360f, 0, 0);
        }

        /// <summary>Opens or shuts a door. 0: front left, 1: front right, then the rear ones.</summary>
        public void OpenDoor(int which, bool wide)
        {
            var d = doors[which];
            if (d.want == (wide ? 1f : 0f))
                return;
            d.want = wide ? 1f : 0f;
            Sfx.PlayAt(wide ? "car_door_open" : "car_door_shut", d.part.position, -4f, Random.Range(0.97f, 1.03f));
        }

        void MoveDoors(float dt)
        {
            foreach (var d in doors)
            {
                if (d.now == d.want)
                    continue;
                d.now = Mathf.MoveTowards(d.now, d.want, dt / DoorTime);
                d.part.localRotation = Quaternion.Euler(0, d.side * DoorOpens * Mathf.SmoothStep(0f, 1f, d.now), 0) * d.shut;
            }
        }

        // ================================================================= getting in and out
        Vector3 Handle => transform.TransformPoint(new Vector3(-kind.size.x / 2f, kind.belt - 0.08f, driver.localPosition.z - 0.1f));

        protected override Vector3 Spot => Handle;
        public override Vector3 Dot => Handle - transform.right * 0.06f;

        public override string Prompt(Player p) => Mine == this ? doing == Doing.Sitting ? "Press E to get out" : "" : open && !Mine ? $"Press E to get in the {kind.name}" : "";

        public override void Use(Player p)
        {
            if (Mine == this)
                GetOut();
            else if (open && !Mine)
                GetIn(p);
        }

        public void GetIn(Player p)
        {
            Mine = this;
            player = p;
            var eye = p.view.transform;
            if (!anchor)
            {
                anchor = new GameObject("Eyes").transform;
                anchor.SetParent(transform, false);
            }
            anchor.SetPositionAndRotation(p.head.position, transform.rotation);
            (fromAt, toAt) = (anchor.localPosition, driver.localPosition);
            (fromYaw, fromPitch) = (Mathf.DeltaAngle(transform.eulerAngles.y, p.move.yaw), p.move.pitch);
            (doing, t) = (Doing.GettingIn, 0f);
            p.move.Sit(anchor, LooksSide);
            OpenDoor(0, true);
        }

        public void GetOut()
        {
            if (doing != Doing.Sitting)
                return;
            (doing, t) = (Doing.GettingOut, 0f);
            Steer(0f);
            (fromAt, toAt) = (driver.localPosition, transform.InverseTransformPoint(Outside(out _) + Vector3.up * PlayerMove.EyeStand));
            OpenDoor(0, true);
        }

        /// <summary>A free place next to the car to stand on: your own door first.</summary>
        Vector3 Outside(out bool found)
        {
            float side = kind.size.x / 2f + 0.62f, end = kind.size.z / 2f + 0.7f, z = driver.localPosition.z;
            foreach (var spot in new[] { new Vector3(-side, 0, z - 0.25f), new Vector3(-side, 0, z + 0.9f), new Vector3(-side, 0, z - 1.2f), new Vector3(side, 0, z), new Vector3(0, 0, -end), new Vector3(0, 0, end) })
            {
                var at = transform.TransformPoint(spot) + Vector3.up * 0.8f;
                var middle = transform.TransformPoint(0, kind.size.y + 0.2f, 0);
                if (Physics.Linecast(middle, at + Vector3.up * 0.6f, 1 << Layers.World) || !Physics.Raycast(at, Vector3.down, out var ground, 2.5f, 1 << Layers.World))
                    continue;                   // a wall in between, or nothing to stand on
                var feet = ground.point + Vector3.up * 0.05f;
                if (Physics.CheckCapsule(feet + Vector3.up * 0.45f, feet + Vector3.up * 1.4f, 0.33f, 1 << Layers.World))
                    continue;
                found = true;
                return feet;
            }
            found = false;                      // walled in on all sides: onto the roof
            return transform.TransformPoint(0, kind.size.y + 0.05f, 0);
        }

        /// <summary>Not in it any more. walk: you step out next to it. Otherwise something else has already put you somewhere.</summary>
        void Leave(bool walk)
        {
            var p = player;
            Mine = null;
            player = null;
            doing = Doing.Nothing;
            foreach (var d in doors)
                d.want = 0f;
            if (!p || !p.move.seat)
                return;
            var (at, yaw, pitch) = (Outside(out _), p.move.yaw, p.move.pitch);
            p.move.Teleport(at, yaw);
            p.move.pitch = walk ? pitch : 0f;
        }

        void Update()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f)
                return;
            MoveDoors(dt);
            if (Mine != this)
                return;
            if (!player || player.move.seat != anchor)
            {
                Leave(false);                   // teleported away
                return;
            }
            if (!player.alive || player.move.crawling || player.move.flying)
            {
                Leave(true);
                return;
            }
            t += dt;
            if (doing == Doing.Sitting)
            {
                Steer(Mathf.MoveTowards(steer, Controls.Walk.x, dt * 2.2f));
                return;
            }
            // the door opens, you go through it, and it shuts behind you
            var k = Mathf.Clamp01((t - DoorTime * 0.7f) / SeatTime);
            var s = Mathf.SmoothStep(0f, 1f, k);
            var inside = doing == Doing.GettingIn ? s : 1f - s;
            // over the sill and under the edge of the roof, not through it
            var duck = Mathf.Sin(inside * Mathf.PI) * 0.12f;
            anchor.localPosition = Vector3.Lerp(fromAt, toAt, s) + Vector3.down * duck;
            if (doing == Doing.GettingIn)
            {
                player.move.yaw = transform.eulerAngles.y + Mathf.LerpAngle(fromYaw, 0f, s);
                player.move.pitch = Mathf.Lerp(fromPitch, -4f, s);
            }
            if (k < 1f)
                return;
            if (doing == Doing.GettingIn)
            {
                OpenDoor(0, false);
                doing = Doing.Sitting;
            }
            else
            {
                OpenDoor(0, false);
                Leave(true);
            }
        }
    }
}
