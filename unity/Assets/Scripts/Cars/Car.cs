using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// A car made of loose parts. Car.Make puts one anywhere: in the garage, on a stand, on the street. If it's yours (`open`) you
    /// can get in and out with E, and drive it: CarDrive is the physics, this file what you see of it and how you sit in it, CarSound what you hear.
    ///
    /// The model, Resources/Cars/[id].gltf, stands on the ground around its middle, with its front to +z, and has these parts:
    ///   Near    everything below, for up close
    ///     Body, Door_FL, Door_FR (Door_RL, Door_RR)      doors turn around their own middle, which is the hinge
    ///     Wheel_FL, Wheel_FR, Wheel_RL, Wheel_RR         turn around their axle (x), the front ones also around y
    ///     Brake_FL ..                                    the calipers: they go along with the wheels, but don't roll
    ///     Blur_FL ..                                     what the spokes look like when they turn too fast to see
    ///     Shade (in Far: ShadeFar)                       the soft shadow under it, which stays on the road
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
        const float MostWheel = 110f, FrontMost = 36f;  // degrees the steering wheel turns: as far as hands go that stay on it. And the front wheels
        const float WheelTime = 0.13f, WheelFast = 420f;     // seconds it's behind them, and degrees a second: nobody turns it faster
        const float MostUp = 0.055f;                    // metres: higher, and a wheel would come through the fender
        const float BlurFrom = 16f, BlurTo = 48f, MostBlur = 0.9f;          // radians a second: the spokes fade into a blur
        const float ExitSpeed = 3f;                     // metres a second: faster, and you stay in
        const float LooksSide = 115f;                   // how far you can turn your head

        /// <summary>The line of keys on the screen while you're in one.</summary>
        public static string Keys => Mine && Mine.Passenger ?
            "PASSENGER     V cockpit     C views     E get out when stopped" : Mine && Mine.Drive && Mine.Drive.Sim ?
            "W S drive and brake     A D steer     SPACE handbrake     V cockpit     C views     E exit\n" + (!Net.CanUseClub ? "Classic / Stage 2     " : "B Classic / Club     SHIFT Club nitrous     ") + "U tune     L lights     G assists     J transmission     [ ] shift" : "W S drive and brake     A D steer     SPACE handbrake     W + S burnout     " + (Mine && Mine.Drive && Mine.Drive.HasTurbo ? "SHIFT turbo     " : "") + "V camera     E get out when you stand still\nIn the air:  W nose down     S nose up     A D roll     SPACE + A D spin";

        /// <summary>The car you're sitting in, or null.</summary>
        public static Car Mine { get; private set; }
        public bool Passenger { get; private set; }
        public bool DrivingHere => Mine == this && !Passenger;
        public Vector3 RightDoor => transform.TransformPoint(kind.size.x / 2f + 0.06f, kind.belt - 0.08f, driver.localPosition.z - 0.1f);
        int DoorIndex => Passenger ? 1 : 0;
        Vector3 EyeLocal(bool right) => right ? Vector3.Scale(driver.localPosition, new Vector3(-1,1,1)) : driver.localPosition;
        public Vector3 HeadAt(bool right) => Mine == this && Passenger == right && anchor ? anchor.position : transform.TransformPoint(EyeLocal(right));

        public CarKind kind;
        public CarDrive Drive { get; private set; }     // null if nobody can drive it
        /// <summary>Somebody else is in it, on another computer.</summary>
        [System.NonSerialized] public bool taken;

        /// <summary>In a raid: who brought it. Nobody else can drive it. "": anybody can.</summary>
        [System.NonSerialized] public string whose = "";

        bool opened;
        /// <summary>You may get in, and drive it.</summary>
        public bool open
        {
            get => opened;
            set
            {
                opened = value;
                if (!value || Drive)
                    return;
                Drive = gameObject.AddComponent<CarDrive>();
                Drive.Build(this, System.Array.ConvertAll(wheels.ToArray(), w => w.at));
                if (kind == CarKind.Redline) {
                    // Retain the seat, player hooks, shadows and collision rig. The
                    // generated R6 body and spinning hubs replace both Falke LODs.
                    foreach (var part in new[]{"Near","Far"})
                        foreach (var r in Looks.Part(transform,part).GetComponentsInChildren<Renderer>(true))
                            if (!r.transform.name.StartsWith("Shade")) r.forceRenderingOff = true;
                    driver.localPosition = new Vector3(-.365f,1.166f,-.055f);
                    steering.localPosition = new Vector3(-.365f,.94f,.35f);
                    Drive.InstallRedline();
                }
                gameObject.AddComponent<CarSound>().Build(this);
            }
        }

        class Door
        {
            public Transform part;
            public Quaternion shut;
            public float side, now, want;               // 0 shut .. 1 open
        }

        class Wheel
        {
            public Transform part, brake, blur;
            public Quaternion rest;
            public Vector3 at, brakeAt;
            public bool front;
            public float radius, rolled, up;
            public int mark = -1;                       // the piece of its black stripe on the road that it's drawing
            public Material smear;
        }

        readonly List<Door> doors = new List<Door>();
        readonly List<Wheel> wheels = new List<Wheel>();
        readonly SoldierBody.Seat sits = new SoldierBody.Seat();
        Transform[] shades;
        Transform steering, driver, anchor;             // anchor: where your eyes are now
        Quaternion steeringRest;
        float turned;                                  // degrees of the front wheels, to the right
        float wheelGoes;                               // degrees a second
        /// <summary>Degrees the steering wheel is turned, to the right.</summary>
        public float WheelAngle { get; private set; }
        CarCamera behind;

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
            car.Build(paint ?? kind.paint);
            car.open = open;
            DeadSixGraphics.WorldLook.FinishCar(car);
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
                Transform part = Looks.Part(transform, name), brake = Looks.Part(transform, "Brake" + name.Substring(5)), blur = Looks.Part(transform, "Blur" + name.Substring(5));
                var w = new Wheel { part = part, brake = brake, blur = blur, rest = part.localRotation, at = part.localPosition, brakeAt = brake.localPosition, front = name[6] == 'F', radius = Mathf.Max(part.localPosition.y, 0.2f) };
                var r = blur.GetComponentInChildren<Renderer>(true);
                r.sharedMaterial = w.smear = new Material(r.sharedMaterial) { name = "Blur" };
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                blur.gameObject.SetActive(false);
                wheels.Add(w);
            }
            steering = Looks.Part(transform, "Steering");
            steeringRest = steering.localRotation;
            driver = Looks.Part(transform, "Driver");
            shades = new[] { Looks.Part(transform, "Shade"), Looks.Part(transform, "ShadeFar") };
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
            // the bumpers are higher than the belly, so it can roll up a curb or a ramp. And the belly is narrow and a bit higher than it looks:
            // sliding sideways the wheels get onto the curb first, or its edge would catch the car and throw it over
            var clear = kind.under + 0.2f;
            Solid(clear, kind.belt, -half, half, kind.size.x);
            Solid(kind.under + 0.06f, clear, wheels[2].at.z + wheels[2].radius, wheels[0].at.z - wheels[0].radius, kind.size.x * 0.5f);
            Solid(kind.belt, kind.size.y, kind.cabinBack, kind.cabinFront, kind.size.x * 0.76f);
            CarGlass.On(gameObject, kind.id, false);        // what those boxes are to a bullet: windows let it through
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
            foreach (var w in wheels)
                Destroy(w.smear);
        }

        // ================================================================= whoever drives it
        /// <summary>You're in the seat, not on your way through the door.</summary>
        public bool Seated => doing == Doing.Sitting || doing == Doing.GettingIn && (anchor.localPosition - toAt).magnitude < 0.35f || doing == Doing.GettingOut && (anchor.localPosition - fromAt).magnitude < 0.35f;

        /// <summary>The driver's head and chest, for whoever aims at them.</summary>
        public Vector3 Head => HeadAt(false);
        public Vector3 Chest => Head - transform.up * 0.42f;

        /// <summary>You look at it from behind, not from the seat.</summary>
        public bool SeenFromBehind => behind != null && behind.Outside > 0.3f;

        /// <summary>Where the driver sits and what they hold on to. size: how big they are. The wheel is read from what you see, so the hands follow it whatever turns it.</summary>
        readonly SoldierBody.Seat passengerPose = new SoldierBody.Seat();
        public SoldierBody.Seat Seat(float size, bool right = false)
        {
            var pose = right ? passengerPose : sits;
            pose.passenger = right;
            var x = -EyeLocal(right).x;
            var turn = Axes.Flip(Quaternion.Inverse(steeringRest) * steering.localRotation);
            pose.hip = new Vector3(x, kind.seatHigh, kind.seatBack) / size;
            pose.wheel = new Place(Axes.Flip(transform.InverseTransformPoint(steering.position)) / size, Axes.Flip(steeringRest));
            pose.turned = -2f * Mathf.Atan2(turn.z, turn.w);
            pose.rim = 0.185f / size;
            pose.own = Mine == this && Passenger == right && !SeenFromBehind;
            pose.pedals = new Vector3(x, kind.floor, kind.dash) / size;
            return pose;
        }

        // ================================================================= the parts that move
        /// <summary>Turns the front wheels, by this many degrees to the right.</summary>
        public void Steer(float degrees) => turned = degrees;

        /// <summary>
        /// The steering wheel, the way hands turn it: it starts and stops gently and is never faster than an arm. Keys go from nothing to
        /// everything at once, and the front wheels nearly do too. At high speed they turn only a few degrees, so it shows small ones larger.
        /// </summary>
        void TurnWheel(float dt)
        {
            var want = Mathf.Sign(turned) * Mathf.Pow(Mathf.Clamp01(Mathf.Abs(turned) / FrontMost), 0.7f) * MostWheel;
            for (var left = Mathf.Min(dt, 0.1f); left > 0f; left -= 0.01f)
            {
                var step = Mathf.Min(left, 0.01f);
                var k = 2f / WheelTime;
                wheelGoes = Mathf.Clamp(wheelGoes + ((want - WheelAngle) * k * k - 2f * k * wheelGoes) * step, -WheelFast, WheelFast);
                WheelAngle += wheelGoes * step;
            }
            steering.localRotation = steeringRest * Quaternion.Euler(0, 0, -WheelAngle);
        }

        /// <summary>Every wheel where the physics has it: up or down on its spring, turned, and rolling as fast as it does.</summary>
        void MoveWheels(float dt)
        {
            Steer(Drive.Turned);
            TurnWheel(dt);
            for (var i = 0; i < wheels.Count; i++)
            {
                var (w, now) = (wheels[i], Drive.wheels[i]);
                w.up = Mathf.Lerp(w.up, Mathf.Clamp(now.up, -kind.droop, MostUp), Calc.Toward(28f, dt));
                // spokes that go by faster than the screen shows seem to stand still or to turn backwards. So they never go further
                // than most of the way to the next one, and by then you mostly see the blur
                var most = 0.4f * Calc.Tau / kind.spokes;
                w.rolled = Mathf.Repeat(w.rolled + Mathf.Clamp(now.spin * dt, -most, most), Calc.Tau);
                var lift = Vector3.up * w.up;
                var aside = Quaternion.Euler(0, w.front ? turned : 0f, 0);
                w.part.localPosition = w.at + lift;
                w.part.localRotation = aside * w.rest * Quaternion.Euler(w.rolled * Mathf.Rad2Deg, 0, 0);
                w.brake.localPosition = w.at + lift + aside * (w.brakeAt - w.at);
                w.brake.localRotation = aside * w.rest;
                w.blur.localPosition = w.at + lift;
                w.blur.localRotation = aside * w.rest;
                var blur = Mathf.InverseLerp(BlurFrom, BlurTo, Mathf.Abs(now.spin)) * MostBlur;
                if (w.blur.gameObject.activeSelf != blur > 0.01f)
                    w.blur.gameObject.SetActive(blur > 0.01f);
                w.smear.SetColor(w.smear.HasColor("baseColorFactor") ? "baseColorFactor" : "_BaseColor", new Color(1, 1, 1, blur));
                if (now.down && Drive.Burning && !now.front)
                    Fx.Burnout(now.at, -transform.forward, Mathf.InverseLerp(4f, 14f, now.slides), dt);
                else if (now.down && now.slides > 4f && Random.value < dt * 26f)
                    Fx.TireSmoke(now.at, Drive.Velocity, Mathf.Clamp01(now.slides / 12f));
                w.mark = now.down && now.slides > 3f ? Rubber.Draw(w.mark, now.at, now.normal, transform.right, Mathf.InverseLerp(2f, 9f, now.slides), dt) : -1;
            }
        }

        /// <summary>The soft shadow lies on the road, however the car leans on its springs. In the air there's none.</summary>
        void MoveShade()
        {
            float left = wheels[0].up + wheels[2].up, right = wheels[1].up + wheels[3].up, front = wheels[0].up + wheels[1].up, rear = wheels[2].up + wheels[3].up;
            var lean = Mathf.Atan2((right - left) / 2f, wheels[1].at.x - wheels[0].at.x) * Mathf.Rad2Deg;
            var dive = Mathf.Atan2((front - rear) / 2f, wheels[0].at.z - wheels[2].at.z) * Mathf.Rad2Deg;
            foreach (var s in shades)
            {
                if (s.gameObject.activeSelf != Drive.Down >= 2)
                    s.gameObject.SetActive(Drive.Down >= 2);
                s.localPosition = Vector3.up * ((left + right) / 4f);
                s.localRotation = Quaternion.Euler(-dive, 0, lean);
            }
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

        bool ClubReserved => !Net.CanUseClub && Drive && Drive.Sim && Drive.Sim.Club;
        public override string Prompt(Player p)
        {
            if (Mine == this)
                return doing == Doing.Sitting && MayGetOut ? "Press E to get out" : "";
            if (!open || Mine) return "";
            if (ClubReserved) return "Private Club   /   Use the right door to ride along";
            if (taken) return Net.PrivateRaid ? "Use the right door to ride along" : "";
            if (whose != "") return $"This is {whose}'s car";
            return Fallen ? "Press E to turn it back on its wheels" : $"Press E to get in the {kind.name}";
        }

        public override void Use(Player p)
        {
            if (Mine == this)
                GetOut();
            else if (!open || Mine || taken || ClubReserved || whose != "")
                return;
            else if (!Fallen)
                GetIn(p);
            else if (Drive.Velocity.magnitude < 1f)
                TurnBack();
        }

        bool Fallen => transform.up.y < 0.3f;

        /// <summary>From its side or roof back on its wheels, a bit above the ground so it drops onto its springs.</summary>
        void TurnBack()
        {
            var middle = transform.TransformPoint(0, kind.size.y / 2f, 0);
            Drive.Place(middle + Vector3.up * (0.3f - kind.size.y / 2f), Level);
            Drive.Wake();
            Sfx.PlayAt("car_land", middle, -4f);
        }

        /// <summary>The way it points, seen from above.</summary>
        Quaternion Level
        {
            get
            {
                var flat = Mathf.Abs(transform.forward.y) < 0.9f ? transform.forward : transform.up;
                return Quaternion.LookRotation(new Vector3(flat.x, 0, flat.z));
            }
        }

        /// <summary>You're in it from the beginning, without opening a door.</summary>
        public void StartIn(Player p)
        {
            if (ClubReserved) return;
            p.move.Teleport(transform.position, transform.eulerAngles.y);
            GetIn(p, false);
            anchor.localPosition = driver.localPosition;
            (p.move.seatLook, p.move.pitch) = (0f, -4f);
            doing = Doing.Sitting;
        }

        bool MayGetOut => Drive.Velocity.magnitude < (Passenger ? 1f : ExitSpeed) && (Drive.Remote || Drive.AirTime < 0.1f);

        public void GetIn(Player p, bool throughDoor = true, bool passenger = false)
        {
            if (!passenger && ClubReserved) return;
            Passenger = passenger;
            Mine = this;
            player = p;
            var eye = p.view.transform;
            if (!anchor)
            {
                anchor = new GameObject("Eyes").transform;
                anchor.SetParent(transform, false);
            }
            anchor.SetPositionAndRotation(p.head.position, transform.rotation);
            (fromAt, toAt) = (anchor.localPosition, EyeLocal(Passenger));
            (doing, t) = (Doing.GettingIn, 0f);
            p.move.Sit(anchor, LooksSide);
            (fromYaw, fromPitch) = (p.move.seatLook, p.move.pitch);
            behind = new CarCamera(this, p);
            OwnBody.Of(p);
            if (throughDoor)
                OpenDoor(DoorIndex, true);
        }

        public void GetOut()
        {
            if (doing != Doing.Sitting || !MayGetOut)
                return;
            (doing, t) = (Doing.GettingOut, 0f);
            behind.Inside(player);
            LetGo();
            (fromAt, toAt) = (EyeLocal(Passenger), transform.InverseTransformPoint(Outside(out _) + Vector3.up * PlayerMove.EyeStand));
            OpenDoor(DoorIndex, true);
        }

        /// <summary>A free place next to the car to stand on: your own door first.</summary>
        Vector3 Outside(out bool found)
        {
            float side = kind.size.x / 2f + 0.62f, end = kind.size.z / 2f + 0.7f, z = driver.localPosition.z;
            // seen from above: the car may lie on its side or its roof
            if (Passenger) side = -side;
            var turn = Level;
            var core = transform.TransformPoint(0, kind.size.y / 2f, 0);
            var feetHigh = core - Vector3.up * (kind.size.y / 2f);
            foreach (var spot in new[] { new Vector3(-side, 0, z - 0.25f), new Vector3(-side, 0, z + 0.9f), new Vector3(-side, 0, z - 1.2f), new Vector3(side, 0, z), new Vector3(0, 0, -end), new Vector3(0, 0, end) })
            {
                var at = feetHigh + turn * spot + Vector3.up * 0.8f;
                var middle = feetHigh + Vector3.up * (kind.size.y + 0.2f);
                if (Physics.Linecast(middle, at + Vector3.up * 0.6f, 1 << Layers.World) || !Physics.Raycast(at, Vector3.down, out var ground, 2.5f, 1 << Layers.World))
                    continue;                   // a wall in between, or nothing to stand on
                var feet = ground.point + Vector3.up * 0.05f;
                if (Physics.CheckCapsule(feet + Vector3.up * 0.45f, feet + Vector3.up * 1.4f, 0.33f, 1 << Layers.World))
                    continue;
                found = true;
                return feet;
            }
            found = false;                      // walled in on all sides: onto the roof
            return feetHigh + Vector3.up * (kind.size.y + 0.1f);
        }

        /// <summary>Not in it any more. walk: you step out next to it. Otherwise something else has already put you somewhere.</summary>
        void Leave(bool walk)
        {
            var p = player;
            Mine = null;
            player = null;
            if (doing != Doing.GettingOut)
                behind?.Inside(p);
            behind = null;
            doing = Doing.Nothing;
            LetGo();
            Passenger = false;
            foreach (var d in doors)
                d.want = 0f;
            if (!p || !p.move.seat)
                return;
            var (at, yaw, pitch) = (Outside(out _), p.move.yaw, p.move.pitch);
            p.move.Teleport(at, yaw);
            p.move.pitch = walk ? pitch : 0f;
        }

        /// <summary>Somebody else turned out to be in it already.</summary>
        public void ThrowOut() => Leave(false);

        /// <summary>Nobody has their hands on it: it rolls out and stops.</summary>
        void LetGo()
        {
            if (!Drive || Passenger)
                return;
            if (Drive.Sim && Drive.driven) Drive.Sim.SetIgnition(false);
            Drive.driven = Drive.handbrake = Drive.both = Drive.turboRequested = false;
            Drive.gas = Drive.steer = 0f;
            Drive.lean = Vector2.zero;
        }

        /// <summary>Called for the player who sits in it, after their eyes have been put in place.</summary>
        public void PlaceCamera(Camera cam, float dt) => behind?.Place(cam, dt, doing == Doing.Sitting);

        void Steering()
        {
            Drive.Wake();
            if (Drive.Sim && !Drive.driven) Drive.Sim.SetIgnition(true);
            Drive.driven = true;
            Drive.gas = Controls.Gas;
            Drive.both = Controls.Burnout;
            Drive.lean = Controls.Lean;
            Drive.steer = Drive.lean.x;
            Drive.handbrake = Controls.Handbrake;
            Drive.turboRequested = Controls.Turbo;
            if (Controls.CarView) behind.Switch();
            if (Drive.Sim && Controls.enabled) {
                if (Controls.Pressed(UnityEngine.InputSystem.Key.C)) behind.NextView();
                Drive.RedlineKeys();
            }
        }

        void Update()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f)
                return;
            MoveDoors(dt);
            if (Drive)
            {
                MoveWheels(dt);
                MoveShade();
            }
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
                if (!Passenger) Steering();
                else if (Controls.enabled)
                {
                    if (Controls.CarView) behind.Switch();
                    if (Controls.Pressed(UnityEngine.InputSystem.Key.C)) behind.NextView();
                }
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
                player.move.seatLook = Mathf.LerpAngle(fromYaw, 0f, s);
                player.move.pitch = Mathf.Lerp(fromPitch, -4f, s);
            }
            if (k < 1f)
                return;
            if (doing == Doing.GettingIn)
            {
                OpenDoor(DoorIndex, false);
                doing = Doing.Sitting;
            }
            else
            {
                OpenDoor(DoorIndex, false);
                Leave(true);
            }
        }
    }
}
