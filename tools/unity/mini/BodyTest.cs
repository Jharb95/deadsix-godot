// Your own body: at the wheel of every car, with its hands going around with the steering wheel, and at home with the gun in its hands.
using System;
using System.Linq;
using DeadSix;
using UnityEngine;
using UnityEngine.InputSystem;

static partial class Program
{
    static void HomeWith(params string[] cars)
    {
        FreshHome("body");
        Profile.Me.cars = cars;
        Profile.Me.kit.worn[0] = Stack.Loaded("m4");
        Profile.Me.Save();
        StartHome();
        if (!Controls.enabled)
            Click("Got it");
        Wait(0.3f);
    }

    static Transform BoneOf(Soldier s, string name) => SoldierLooks.Bones(s.Model)[name];

    /// <summary>How far a hand is from the rim of the steering wheel: the middle of its closed fingers.</summary>
    static float OffRim(Soldier me, Car car, string side)
    {
        var fist = (BoneOf(me, "finger3-2" + side).position + BoneOf(me, "finger3-1" + side).position + BoneOf(me, "finger3-3" + side).position) / 3f;
        var wheel = Looks.Part(car.transform, "Steering");
        var p = wheel.InverseTransformPoint(fist);
        return Mathf.Sqrt(Mathf.Pow(new Vector2(p.x, p.y).magnitude - 0.185f, 2f) + p.z * p.z);
    }

    /// <summary>Where on the rim that is, in degrees. It must not change when the wheel turns.</summary>
    static float AngleOnRim(Soldier me, Car car, string side)
    {
        var p = Looks.Part(car.transform, "Steering").InverseTransformPoint(BoneOf(me, "finger3-2" + side).position);
        return Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg;
    }

    static GameObject CarriedGun(OwnBody body)
    {
        foreach (Transform t in body.Me.Model)
            if (WeaponData.All.Any(w => w.id == t.name) && t.gameObject.activeInHierarchy)
                return t.gameObject;
        return null;
    }

    /// <summary>However you look around or walk or run: both hands stay on a long gun, and the right one on a pistol.</summary>
    static void CarriedGuns(Player p, OwnBody body)
    {
        foreach (var w in WeaponData.All)
        {
            p.guns.Carry(w.id);
            p.move.pitch = 0f;
            Wait(0.6f);
            var gun = CarriedGun(body);
            Expect(gun, $"{w.id}: you carry it");
            var ruler = new GunModel(w, body.Me.Model, 0);      // only to measure
            var offset = -ruler.offset;
            UnityEngine.Object.Destroy(ruler.root);
            float right = 0f, left = 0f, slid = 0f, least = 1f;
            var from = p.move.yaw;
            for (var i = 0; i < 150; i++)
            {
                p.move.pitch = -44f + 44f * Mathf.Cos(i * 0.13f);
                p.move.yaw = from + 120f * Mathf.Sin(i * 0.09f);
                Keyboard.current[Key.W].Set(i > 75);
                Keyboard.current[Key.LeftShift].Set(i > 110);         // and running
                Mini.Frame(Frame);
                Vector3 InGun(string bone) => Axes.Flip(gun.transform.InverseTransformPoint(BoneOf(body.Me, bone).position)) + offset;
                right = Mathf.Max(right, Vector3.Distance(InGun("wrist.R"), Grips.Get(w.id, "R").wrist.at));
                if (SoldierBody.LongGun(w.id))
                {
                    var off = InGun("wrist.L") - Grips.Get(w.id, "L").wrist.at;
                    slid = Mathf.Max(slid, off.z);
                    off.z = Mathf.Min(off.z, 0f);
                    left = Mathf.Max(left, off.magnitude);
                }
                else if (i <= 110)
                {
                    var barrel = (Looks.Part(gun.transform, "Muzzle").position - gun.transform.position).normalized;
                    least = Mathf.Min(least, -barrel.y);
                }
            }
            Keyboard.current[Key.W].Set(false);
            Keyboard.current[Key.LeftShift].Set(false);
            p.move.yaw = from;
            Debug.Log($"{w.id}: right hand {right * 100f:0.0} cm off, left {left * 100f:0.0} cm off and slid back {slid * 100f:0.0} cm, the barrel at least {Mathf.Asin(least) * Mathf.Rad2Deg:0} degrees down");
            // a long gun carried low: the gun hand relaxes about its knuckles, so its wrist is lower than the grip has it (SoldierBody.CarryWrist)
            var relaxed = SoldierBody.LongGun(w.id) ? 0.075f : 0.01f;
            Expect(right < relaxed && left < 0.01f && slid < 0.135f && least > 0.3f, $"{w.id}: it stays where it's carried");
        }
        p.move.pitch = 0f;
        p.guns.Carry("m4");
        Wait(0.5f);
    }

    static void Body()
    {
        HomeWith("falke", "kaze", "hoshi");
        var p = Only<Player>();
        var body = OwnBody.Now;
        Expect(body && body.Me.Model.gameObject.activeInHierarchy, "at home you have a body");
        var neck = BoneOf(body.Me, "neck01");
        void Behind(string when)
        {
            var off = Quaternion.Inverse(p.transform.rotation) * (neck.position - p.view.transform.position);
            Expect(off.z < -0.05f && off.z > -0.2f && off.y < 0f, $"{when}: your eyes are ahead of the neck: {off}");
            Expect(Mathf.Abs(body.Me.transform.position.y - p.transform.position.y) < 0.02f, $"{when}: it stands on the ground");
        }
        Behind("standing");
        OverShoulder("at home");
        Wait(0.1f);
        Expect(body.Me.Model.gameObject.activeInHierarchy, "and your own body is back");
        Behind("standing again");
        CarriedGuns(p, body);
        var heads = body.Me.Model.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled && r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly).ToArray();
        Expect(heads.Length > 0 && !heads.Any(r => r.name.StartsWith("part1") || r.name.StartsWith("stump")), "you don't see your own head from inside");
        Keyboard.current[Key.W].Set(true);
        for (var i = 0; i < 40; i++)
        {
            Mini.Frame(Frame);
            Behind("walking");
        }
        Keyboard.current[Key.W].Set(false);

        ThroughRedDoor();
        foreach (var k in CarKind.All)
        {
            var car = CarOf(k.id);
            AtDoor(car);
            Press(Key.E);
            Wait(2f);
            Expect(Car.Mine == car && body.Me.ride == car && body.Me.Model.gameObject.activeInHierarchy, $"{k.id}: somebody sits at the wheel");
            var seen = Camera.main;
            Only<GameBase>().FromBehind = true;
            Wait(0.1f);
            Expect(Camera.main == seen && body.Me.Model.gameObject.activeInHierarchy, $"{k.id}: third person leaves the car's own views alone");
            Only<GameBase>().FromBehind = false;
            Wait(0.1f);
            Expect(!CarriedGun(body), $"{k.id}: without the gun");
            var seat = Looks.Part(car.transform, "Driver");
            var head = car.transform.InverseTransformPoint(BoneOf(body.Me, "head").position) - seat.localPosition;
            Expect(Mathf.Abs(head.x) < 0.03f && head.y < 0.12f && head.y > -0.12f && Mathf.Abs(head.z) < 0.3f, $"{k.id}: the head is where the driver's is: {head}");
            foreach (var side in new[] { ".L", ".R" })
                Expect(OffRim(body.Me, car, side) < 0.045f, $"{k.id}: hand {side} holds the wheel: {OffRim(body.Me, car, side)}");
            // all the way, both ways: the hands go around with the wheel, each at its own place on the rim
            float left = AngleOnRim(body.Me, car, ".L"), right = AngleOnRim(body.Me, car, ".R");
            foreach (var key in new[] { Key.D, Key.A })
            {
                Keyboard.current[key].Set(true);
                float off = 0f, slid = 0f, most = 0f;
                for (var i = 0; i < 90; i++)
                {
                    Mini.Frame(Frame);
                    off = Mathf.Max(off, OffRim(body.Me, car, ".L"), OffRim(body.Me, car, ".R"));
                    slid = Mathf.Max(slid, Mathf.Abs(Mathf.DeltaAngle(left, AngleOnRim(body.Me, car, ".L"))), Mathf.Abs(Mathf.DeltaAngle(right, AngleOnRim(body.Me, car, ".R"))));
                    most = Mathf.Max(most, Mathf.Abs(car.WheelAngle));
                }
                Keyboard.current[key].Set(false);
                Debug.Log($"{k.id} {key}: the wheel turns {most:0} degrees, the hands are at most {off * 100f:0.0} cm off the rim and {slid:0} degrees from their place on it");
                Expect(most > 90f && off < 0.05f && slid < 12f, $"{k.id} {key}: the hands turn with the wheel");
            }
            Wait(1.5f);
            Press(Key.E);
            Wait(1.8f);
            Expect(!Car.Mine && body.Me.Model.gameObject.activeInHierarchy && CarriedGun(body), $"{k.id}: out again, with the gun");
            Behind("out of the car");
        }
        Expect(UnityEngine.Object.FindObjectsByType<OwnBody>(FindObjectsInactive.Include).Length == 1, "only one body");
    }

    /// <summary>One stride of running, in moments. start: seconds until it's really running.</summary>
    static void Run(Player p, string folder, string name, float start)
    {
        Keyboard.current[Key.W].Set(true);
        Keyboard.current[Key.LeftShift].Set(true);
        Wait(start);
        for (var i = 1; i <= 6; i++)
        {
            UnityEngine.Picture.Write($"{folder}/{name}{i}.json");
            Wait(0.1f);
        }
        Keyboard.current[Key.W].Set(false);
        Keyboard.current[Key.LeftShift].Set(false);
        Wait(0.5f);
    }

    /// <summary>Running with a pistol where your hands are the first-person ones: zombies mode.</summary>
    static void RunPictures(string folder)
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene("Downtown");
        Until("zombies mode starts", () => Controls.enabled && Only<Player>());
        Only<ZombiesGame>().Rounds.hold = true;
        var p = Only<Player>();
        p.vitals.god = true;
        p.guns.Carry("jericho");
        Wait(1.5f);
        Run(p, folder, "mode-run", 0.7f);
    }

    /// <summary>
    /// How you move, seen from outside: `mini.dll gait-picture FOLDER [gun] [man|woman]` writes eight moments of each way of
    /// moving (jog, sprint, aiming, backwards, sideways, crouched, a jump), from the side and from behind. tools/unity/picture.mjs draws them.
    /// </summary>
    static void GaitPictures(string folder, string gun, string body)
    {
        Prefs.body = body;
        Prefs.outfit = Environment.GetEnvironmentVariable("GAIT_OUTFIT") ?? Prefs.outfit;       // which clothes, or "" for none
        UnityEngine.SceneManagement.SceneManager.LoadScene("Downtown");
        Until("zombies mode starts", () => Controls.enabled && Only<Player>());
        Only<ZombiesGame>().Rounds.hold = true;
        var p = Only<Player>();
        p.vitals.god = true;
        p.guns.Carry(gun);
        Press(Key.P);
        Wait(0.5f);
        var start = p.transform.position;
        var yaw = p.move.yaw;
        var me = Only<ThirdPerson>().Me.transform;
        void Shots(string name, float every, int count = 16)
        {
            for (var i = 0; i < count; i++)
            {
                if (Environment.GetEnvironmentVariable("GAIT_NUMBERS") != null)
                {
                    var soldier = Only<ThirdPerson>().Me;
                    var b = Inside<SoldierBody>(soldier, "body");
                    Vector3 At(string bone) => me.InverseTransformPoint(BoneOf(soldier, bone).position);
                    Console.WriteLine(FormattableString.Invariant($"{name}{i} phase {Inside<float>(b, "phase"):F2} runs {Inside<float>(b, "runs01"):F2} hips {At("upperleg01.L").y:F2} L {At("foot.L").y:F2} {At("foot.L").z:F2} knee {At("lowerleg01.L").y:F2} {At("lowerleg01.L").z:F2} R {At("foot.R").y:F2} {At("foot.R").z:F2} knee {At("lowerleg01.R").y:F2} {At("lowerleg01.R").z:F2} toes down L {(At("foot.L").y - At("toe2-1.L").y) * 100:F0} R {(At("foot.R").y - At("toe2-1.R").y) * 100:F0} cm"));
                }
                UnityEngine.Picture.Write($"{folder}/{name}-side{i}.json", me.TransformPoint(4.6f, 1.0f, 0f), me.TransformPoint(0, 0.95f, 0), 30f);
                UnityEngine.Picture.Write($"{folder}/{name}-back{i}.json", me.TransformPoint(1.6f, 1.7f, -4.2f), me.TransformPoint(0, 0.95f, 0), 30f);
                UnityEngine.Picture.Write($"{folder}/{name}-front{i}.json", me.TransformPoint(0.6f, 1.3f, 4.8f), me.TransformPoint(0, 0.95f, 0), 30f);
                Wait(every);
            }
        }
        void Moving(string name, float every, params Key[] keys)
        {
            p.move.Teleport(start, yaw);
            Wait(0.3f);
            foreach (var k in keys)
                Keyboard.current[k].Set(true);
            Wait(0.8f);
            Console.WriteLine($"{name}: {p.move.Speed:F2} m/s");
            Shots(name, every);
            foreach (var k in keys)
                Keyboard.current[k].Set(false);
            Wait(0.4f);
        }
        Moving("jog", 0.0466f, Key.W);                 // one loop in sixteen moments
        Moving("sprint", 0.0433f, Key.W, Key.LeftShift);
        Moving("back", 0.04f, Key.S);
        Moving("right", 0.0466f, Key.D);
        Moving("left", 0.0466f, Key.A);
        Moving("diagonal", 0.0466f, Key.W, Key.D);
        Moving("backright", 0.04f, Key.S, Key.D);
        Press(Key.C);
        Moving("crouch", 0.15f, Key.W);
        Press(Key.C);
        Mouse.current.rightButton.Set(true);
        Moving("aim", 0.1f, Key.W);
        Mouse.current.rightButton.Set(false);
        // starting, stopping and a jump: one moment every tenth of a second
        p.move.Teleport(start, yaw);
        Wait(0.5f);
        Keyboard.current[Key.W].Set(true);
        Shots("start", 0.0667f);
        Wait(0.5f);
        Keyboard.current[Key.W].Set(false);
        Shots("stop", 0.0667f);
        p.move.Teleport(start, yaw);
        Wait(0.3f);
        Keyboard.current[Key.W].Set(true);
        Wait(0.7f);
        Keyboard.current[Key.Space].Set(true);
        Wait(0.05f);
        Keyboard.current[Key.Space].Set(false);
        Shots("jump", 0.1f);
        Keyboard.current[Key.W].Set(false);
        Wait(0.3f);
    }

    /// <summary>
    /// The same as a film: `mini.dll gait-video FOLDER [gun] [man|woman]` writes 30 moments a second of standing, running,
    /// stopping, then sprinting with a jump, from the side and from behind. Draw them with picture.mjs and join them with ffmpeg.
    /// </summary>
    static void GaitVideo(string folder, string gun, string body)
    {
        Prefs.body = body;
        Prefs.outfit = Environment.GetEnvironmentVariable("GAIT_OUTFIT") ?? Prefs.outfit;       // which clothes, or "" for none
        UnityEngine.SceneManagement.SceneManager.LoadScene("Downtown");
        Until("zombies mode starts", () => Controls.enabled && Only<Player>());
        Only<ZombiesGame>().Rounds.hold = true;
        var p = Only<Player>();
        p.vitals.god = true;
        p.guns.Carry(gun);
        Press(Key.P);
        Wait(0.5f);
        var start = p.transform.position;
        var yaw = p.move.yaw;
        var me = Only<ThirdPerson>().Me.transform;
        var shot = 0;
        void Film(float seconds)
        {
            for (var t = 0f; t < seconds; t += 1f / 30f)
            {
                UnityEngine.Picture.Write($"{folder}/side{shot:D4}.json", me.TransformPoint(5.2f, 1.0f, 0.6f), me.TransformPoint(0, 0.95f, 0.6f), 30f);
                UnityEngine.Picture.Write($"{folder}/back{shot:D4}.json", me.TransformPoint(1.5f, 1.8f, -4.4f), me.TransformPoint(0, 0.95f, 0.4f), 30f);
                shot++;
                Wait(1f / 30f);
            }
        }
        if (Environment.GetEnvironmentVariable("GAIT_STRAFE") != null)
        {
            // every direction in one go: ahead, ahead and right, right, back and right, back, back and left, left
            Film(0.4f);
            foreach (var keys in new[] { new[] { Key.W }, new[] { Key.W, Key.D }, new[] { Key.D }, new[] { Key.S, Key.D }, new[] { Key.S }, new[] { Key.S, Key.A }, new[] { Key.A } })
            {
                foreach (var k in keys)
                    Keyboard.current[k].Set(true);
                Film(1.1f);
                Console.WriteLine($"{string.Join("+", keys)}: {p.move.Speed:F2} m/s");
                foreach (var k in keys)
                    Keyboard.current[k].Set(false);
            }
            Film(0.8f);
            return;
        }
        p.move.Teleport(start, yaw);
        Wait(0.5f);
        Film(0.5f);
        Keyboard.current[Key.W].Set(true);
        Film(2.4f);
        Console.WriteLine($"run: {p.move.Speed:F2} m/s");
        Keyboard.current[Key.W].Set(false);
        Film(1f);
        p.move.Teleport(start, yaw);
        Wait(0.5f);
        Keyboard.current[Key.W].Set(true);
        Keyboard.current[Key.LeftShift].Set(true);
        Film(1.3f);
        Console.WriteLine($"sprint: {p.move.Speed:F2} m/s");
        Keyboard.current[Key.Space].Set(true);
        Film(0.07f);
        Keyboard.current[Key.Space].Set(false);
        Film(1.3f);
        Console.WriteLine($"after the jump: {p.move.Speed:F2} m/s");
        Keyboard.current[Key.W].Set(false);
        Keyboard.current[Key.LeftShift].Set(false);
        Film(1f);
    }

    /// <summary>Your own hands on a pistol, from the hip and down the sights. body: man or woman.</summary>
    static void PistolPictures(string folder, string gun, string body)
    {
        Prefs.body = body;
        UnityEngine.SceneManagement.SceneManager.LoadScene("Downtown");
        Until("zombies mode starts", () => Controls.enabled && Only<Player>());
        Only<ZombiesGame>().Rounds.hold = true;
        var p = Only<Player>();
        p.vitals.god = true;
        // where the game has put every arm bone, in the gun's space: tools/soldier/bare_hands.py draws the arms from it (arm=FILE)
        void Arms(string name)
        {
            var model = GameObject.Find(gun).transform.GetChild(0);
            var places = new System.Collections.Generic.List<string>();
            foreach (var bone in GameObject.Find("Arms").GetComponentsInChildren<Transform>())
                if (bone.name.EndsWith(".R") || bone.name.EndsWith(".L"))
                {
                    var at = DeadSix.Axes.Read(bone, model);
                    places.Add(FormattableString.Invariant($"\"{bone.name}\":[{at.at.x:F5},{at.at.y:F5},{at.at.z:F5},{at.turn.x:F6},{at.turn.y:F6},{at.turn.z:F6},{at.turn.w:F6}]"));
                }
            System.IO.File.WriteAllText($"{folder}/{body}-{gun}-{name}.txt", "{" + string.Join(",\n", places) + "}");
        }
        p.guns.Carry(gun);
        Wait(1.5f);
        UnityEngine.Picture.Write($"{folder}/{body}-{gun}-hip.json");
        Arms("hip");
        Mouse.current.rightButton.Set(true);
        Wait(1f);
        UnityEngine.Picture.Write($"{folder}/{body}-{gun}-aim.json");
        Arms("aim");
        Mouse.current.rightButton.Set(false);
        Wait(0.3f);
    }

    static void BodyPictures(string folder)
    {
        HomeWith("falke", "kaze", "hoshi");
        var p = Only<Player>();
        void At(string name, Vector3 from, Vector3 to, float fov = 45f) => UnityEngine.Picture.Write($"{folder}/{name}.json", from, to, fov);
        void Outside(string name, float side, float ahead)
        {
            var me = OwnBody.Now.Me.transform;
            At(name, me.TransformPoint(side, 1.45f, ahead), me.TransformPoint(0, 1.05f, 0), 48f);
        }
        // seen whole, for the pictures from outside
        void Whole(bool on)
        {
            foreach (var r in OwnBody.Now.Me.Model.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("part"))
                    r.enabled = !on;
                else if (r is SkinnedMeshRenderer)
                    r.shadowCastingMode = on ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        }
        p.move.Teleport(new Vector3(-1f, 0.05f, 0f), 100f);
        foreach (var gun in new[] { "m4", "ak47", "mp5", "m870", "svd", "barrett", "jericho", "glock" })
        {
            p.guns.Carry(gun);
            foreach (var (name, pitch) in new[] { ("ahead", 0f), ("down", -35f), ("feet", -70f), ("under", -88f) })
            {
                if (gun is not ("m4" or "jericho" or "glock") && name is "feet" or "under")
                    continue;
                p.move.pitch = pitch;
                Wait(0.4f);
                UnityEngine.Picture.Write($"{folder}/home-{gun}-{name}.json");
            }
            Whole(true);
            Outside($"home-{gun}-front", 0.35f, 2.4f);
            if (gun is "m4" or "jericho")
            {
                Outside($"home-{gun}-back", 1.3f, -1.9f);
                Outside($"home-{gun}-right", 2.2f, 0.5f);
            }
            if (gun is "jericho" or "glock")
            {
                var hip = OwnBody.Now.Me.transform;
                At($"home-{gun}-hip", hip.TransformPoint(0.75f, 1.2f, 0.25f), hip.TransformPoint(0.12f, 0.95f, 0f), 40f);
                At($"home-{gun}-hipback", hip.TransformPoint(0.6f, 1.25f, -0.6f), hip.TransformPoint(0.12f, 0.95f, 0f), 40f);
            }
            Whole(false);
        }
        p.guns.Carry("m4");
        p.move.pitch = 0f;
        Keyboard.current[Key.W].Set(true);
        Wait(0.35f);
        UnityEngine.Picture.Write($"{folder}/home-walk.json");
        Keyboard.current[Key.W].Set(false);
        Keyboard.current[Key.W].Set(true);
        p.move.Teleport(new Vector3(-3.6f, 0.05f, 0f), 95f);
        p.guns.Carry("jericho");
        Wait(0.6f);
        for (var i = 1; i <= 3; i++)
        {
            Whole(true);
            Outside($"home-walks{i}", 1.9f, 1.3f);
            Wait(0.12f);
        }
        Whole(false);
        Keyboard.current[Key.W].Set(false);
        Wait(0.5f);
        p.move.Teleport(new Vector3(-3.6f, 0.05f, 0f), 95f);
        p.guns.Carry("jericho");
        Wait(0.5f);
        Run(p, folder, "home-run", 0.42f);
        if (folder.EndsWith("home"))            // only the guns, not the cars
            return;
        ThroughRedDoor();
        foreach (var k in CarKind.All)
        {
            var car = CarOf(k.id);
            AtDoor(car);
            Press(Key.E);
            Wait(2.2f);
            var c = car.transform;
            Looks.Part(c, "Far").gameObject.SetActive(false);              // both are drawn in these pictures
            At($"car-{k.id}-side", c.TransformPoint(-2.1f, 1.25f, 0.5f), c.TransformPoint(-0.3f, 0.95f, 0f), 40f);
            At($"car-{k.id}-front", c.TransformPoint(-0.9f, 1.5f, 3f), c.TransformPoint(-0.3f, 1f, 0f), 32f);
            var shut = Looks.Part(c, "Door_FL");
            shut.gameObject.SetActive(false);
            At($"car-{k.id}-open", c.TransformPoint(-1.7f, 1.05f, 0.15f), c.TransformPoint(-0.3f, 0.72f, 0.05f), 50f);
            shut.gameObject.SetActive(true);
            Press(Key.V);
            Wait(0.8f);
            UnityEngine.Picture.Write($"{folder}/car-{k.id}-seat.json");
            if (k.id == "falke")
            {
                Keyboard.current[Key.D].Set(true);
                foreach (var n in new[] { 1, 2, 3, 4 })
                {
                    Wait(0.12f);
                    UnityEngine.Picture.Write($"{folder}/car-falke-turn{n}.json");
                }
                Keyboard.current[Key.D].Set(false);
            }
            Press(Key.V);
            Wait(1f);
            Press(Key.E);
            Wait(1.8f);
        }
    }
}
