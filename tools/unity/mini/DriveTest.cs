// Driving: the real scripts on a real body (World.cs), on a wide floor with a ramp. The numbers it prints are for tuning.
using System;
using System.Linq;
using DeadSix;
using UnityEngine;
using UnityEngine.InputSystem;

static partial class Program
{
    static void Hold(Key key, bool on) => Keyboard.current[key].Set(on);

    static GameObject Block(Vector3 at, Vector3 size, Quaternion turn)
    {
        var go = new GameObject("Block") { layer = Layers.World };
        go.transform.SetPositionAndRotation(at, turn);
        go.AddComponent<BoxCollider>().size = size;
        return go;
    }

    static float Leans(Car c) => Mathf.Asin(Mathf.Clamp(c.transform.right.y, -1f, 1f)) * Mathf.Rad2Deg;
    static float Nose(Car c) => Mathf.Asin(Mathf.Clamp(c.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;

    /// <summary>Holds these keys until it's true, and says how long that took.</summary>
    static float HoldUntil(Key[] keys, Func<bool> done, float most = 30f)
    {
        foreach (var k in keys)
            Hold(k, true);
        var t = 0f;
        for (; t < most && !done(); t += Frame)
            Mini.Frame(Frame);
        foreach (var k in keys)
            Hold(k, false);
        return t;
    }

    static void Drive(string only = null)
    {
        FreshHome("drive");
        StartHome();
        Click("Got it");
        Wait(0.2f);
        var p = Only<Player>();
        var floor = 500f;                                       // high above the house, so there's nothing in the way
        Block(new Vector3(0, floor - 1f, 0), new Vector3(6000f, 2f, 14000f), Quaternion.identity);
        foreach (var kind in CarKind.All.Where(k => only == null || k.id == only))
        {
            var c = Car.Make(kind, new Vector3(0, floor, 0), 0f, null, true);
            p.move.Teleport(new Vector3(-3f, floor, 0f), 90f);
            Mini.Frame(Frame);
            c.GetIn(p);
            Wait(2f);
            DriveOne(p, c, floor);
            UnityEngine.Object.Destroy(c.gameObject);
            Mini.Frame(Frame);
        }
        if (only != null && only != "e30")
            return;
        // ---- the Redline E30 has an engine of its own: how fast both of them are, on the same flat floor
        var e30 = Car.Make(CarKind.Redline, new Vector3(0, floor, 0), 0f, null, true);
        p.move.Teleport(new Vector3(-3f, floor, 0f), 90f);
        Mini.Frame(Frame);
        e30.GetIn(p);
        Wait(2f);
        // Each has two tunes (U): ours, which is the Falke's, and the one its maker gave it. So on ours the numbers have to be the Falke's above.
        var d = e30.Drive;
        Expect(d.Sim.Factory && global::Redline.E30.FactoryChosen, "it starts on the tune its maker gave it");
        var stops = new float[2];
        var slides = new float[2];
        var tops = new float[2];
        foreach (var factory in new[] { false, true })
        foreach (var club in new[] { false, true })
        {
            void Again()
            {
                foreach (var k in new[] { Key.W, Key.S, Key.D, Key.Space })
                    Hold(k, false);
                d.Place(new Vector3(0, floor, 0), Quaternion.identity);
                Wait(1.5f);
            }
            d.Tune(factory, false);
            d.Package(club, false);
            Again();
            var name = $"{d.Model}, {CarDrive.TuneName(factory)}";
            Expect(d.Sim.Factory == factory && d.Sim.Club == club && global::Redline.E30.FactoryChosen == factory, "the tune is the one you picked: " + name);
            Expect(Mathf.Abs(e30.transform.position.y - floor) < 0.06f && d.Down == 4, $"it stands level on either springs: {e30.transform.position.y - floor}");
            var t = HoldUntil(new[] { Key.W }, () => d.Speed > 100f / 3.6f, 20f);
            var far = e30.transform.position.z;
            HoldUntil(new[] { Key.W }, () => false, 25f);
            Console.WriteLine($"  {name}: 0 to 100 km/h in {t:0.0} s and {far:0} m, top speed {d.Speed * 3.6f:0} km/h in gear {d.Sim.Gear} at {d.Sim.Rpm:0} rpm");
            Expect(t > 2.5f && t < 9f && d.Speed > 50f && e30.transform.up.y > 0.95f && Mathf.Abs(e30.transform.position.x) < 3f, "it gets going, straight ahead");
            Expect(d.Sim.Rpm < d.Sim.Limit + 100f && d.Sim.Limit == (factory ? 7300f : 7950f), $"and revs as far as its engine does: {d.Sim.Rpm} of {d.Sim.Limit}");
            if (!club)
                tops[factory ? 1 : 0] = d.Speed;
            HoldUntil(new Key[0], () => d.Speed < 27.8f, 60f);
            var from = e30.transform.position;
            HoldUntil(new[] { Key.S }, () => d.Speed < 0.5f);
            var stop = (e30.transform.position - from).magnitude;
            Again();
            HoldUntil(new[] { Key.W }, () => d.Speed * 3.6f > 100f, 40f);
            float lean = 0f, rise = 0f;
            for (var s2 = 0f; s2 < 4f; s2 += Frame)
            {
                Hold(Key.D, true);
                Hold(Key.W, d.Speed * 3.6f < 100f);
                Mini.Frame(Frame);
                lean = Mathf.Max(lean, Mathf.Abs(Leans(e30)));
                rise = Mathf.Max(rise, e30.transform.position.y - floor);
            }
            Again();
            HoldUntil(new[] { Key.W }, () => d.Speed * 3.6f > 70f);
            var most = 0f;
            HoldUntil(new[] { Key.D, Key.Space }, () => { most = Mathf.Max(most, Vector3.Angle(d.Velocity, e30.transform.forward)); return false; }, 1.2f);
            Console.WriteLine($"  {name}: stops from 100 km/h in {stop:0} m, leans {lean:0.0} degrees and rises {rise * 100f:0.0} cm in a bend at 100 km/h, handbrake slides {most:0} degrees");
            Expect(stop is > 15f and < 40f && lean < 9f && e30.transform.up.y > 0.95f, "it brakes, and stays on its wheels in a bend");
            if (!club)
                (stops[factory ? 1 : 0], slides[factory ? 1 : 0]) = (stop, most);
        }
        Expect(tops[0] > tops[1] + 2f, $"our engine is the stronger one: {tops[0] * 3.6f:0} and {tops[1] * 3.6f:0} km/h");
        Press(Key.U);
        Mini.Frame(Frame);
        Expect(!d.Sim.Factory && !global::Redline.E30.FactoryChosen, "U switches to ours");
        Press(Key.U);
        Mini.Frame(Frame);
        Expect(d.Sim.Factory && global::Redline.E30.FactoryChosen, "and back to his");
        d.Package(false, false);
        UnityEngine.Object.Destroy(e30.gameObject);
        Mini.Frame(Frame);
    }

    /// <summary>What it looks like after a trip over the network.</summary>
    static CarDrive.Report Sent(CarDrive.Report r)
    {
        var bytes = r.Put(new Msg("x")).Bytes;
        return CarDrive.Report.Read(new Msg(0, bytes, 0, bytes.Length));
    }

    static void DriveOne(Player p, Car c, float floor)
    {
        var d = c.Drive;
        void Say(string s) => Console.WriteLine($"  {c.kind.id}: {s}");
        void Again(float high = 0f)
        {
            foreach (var k in new[] { Key.W, Key.A, Key.S, Key.D, Key.Space })
                Hold(k, false);
            d.Place(new Vector3(0, floor + high, 0), Quaternion.identity);
            if (high == 0f)
                Wait(1f);
            else
                Mini.Frame(Frame);
        }
        Vector3 At() => c.transform.position;
        bool Real() => !float.IsNaN(At().x + At().y + At().z + c.transform.rotation.x);

        // ---- standing still
        Wait(1f);
        Expect(Mathf.Abs(At().y - floor) < 0.03f && Mathf.Abs(Leans(c)) < 0.3f && Mathf.Abs(Nose(c)) < 0.6f && d.Down == 4, $"it stands level on its wheels: {At().y - floor} {Leans(c)} {Nose(c)}, {d.Down} down");
        Expect(new Vector2(At().x, At().z).magnitude < 0.05f, $"and doesn't creep: {At()}");
        Say($"stands at {At().y - floor:0.000} m, nose {Nose(c):0.00}, springs {string.Join(" ", d.wheels.Select(w => w.up.ToString("0.000")))}");

        // ---- faster, and stopping
        var squat = 0f;
        var t = HoldUntil(new[] { Key.W }, () => { squat = Mathf.Max(squat, Nose(c)); return d.Speed > 100f / 3.6f; });
        Say($"0 to 100 km/h in {t:0.0} s, nose up {squat:0.0} degrees");
        Expect(t > 3.5f && t < 9f, "that's like the real one");
        Expect(Mathf.Abs(At().x) < 1f, $"straight ahead: {At().x}");
        if (d.HasTurbo)
        {
            Again();
            var boost = 0f;
            var off = t;
            t = HoldUntil(new[] { Key.W, Key.LeftShift }, () => { boost = Mathf.Max(boost, d.Boost); return d.Speed > 100f / 3.6f; });
            Say($"with the turbo in {t:0.0} s");
            Expect(UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Exclude).Any(w => w.text.EndsWith("% POWER")), "the dashboard shows it");
            Expect(boost > 0.95f && t < off - 0.3f && Mathf.Abs(At().x) < 1f, "the turbo makes it faster");
            Hold(Key.W, true);
            Hold(Key.LeftShift, true);
            Mini.Frame(Frame);
            Expect(Sent(d.Now()).turbo, "and friends hear it");
            Hold(Key.LeftShift, false);
            Hold(Key.W, false);
            Wait(0.1f);
            Expect(d.Boost == 0f && !Sent(d.Now()).turbo, "let go and it stops");
        }
        Again();
        HoldUntil(new[] { Key.W }, () => false, 32f);
        Say($"top speed {d.Speed * 3.6f:0} km/h");
        Expect(d.Speed > kindTop(c) * 0.85f && d.Speed < kindTop(c) * 1.02f, "as fast as it should go");
        HoldUntil(new Key[0], () => d.Speed < 27.8f, 60f);
        var from = At();
        var dive = 0f;
        t = HoldUntil(new[] { Key.S }, () => { dive = Mathf.Min(dive, Nose(c)); return d.Speed < 0.5f; });
        Say($"stops from 100 km/h in {(At() - from).magnitude:0} m, {t:0.0} s, nose down {-dive:0.0} degrees");
        Expect((At() - from).magnitude is > 15f and < 27f && dive < -0.4f, "it brakes hard");
        foreach (var keys in new[] { new[] { Key.Space }, new[] { Key.S, Key.Space }, new[] { Key.S, Key.Space, Key.D } })
        {
            Again();
            HoldUntil(new[] { Key.W }, () => d.Speed > 27.8f);
            from = At();
            var turned = 0f;
            var was = c.transform.forward;
            t = HoldUntil(keys, () => { turned += Vector3.SignedAngle(was, c.transform.forward, Vector3.up); was = c.transform.forward; return d.Velocity.magnitude < 1f; });
            Say($"with {string.Join(" + ", keys)}: {(At() - from).magnitude:0} m, {t:0.0} s, turned {turned:0} degrees");
            Expect((At() - from).magnitude < 45f && c.transform.up.y > 0.95f, "the handbrake stops it too");
        }
        Again();
        HoldUntil(new[] { Key.S }, () => false, 5f);
        Say($"backwards {-d.Speed * 3.6f:0} km/h");
        Expect(d.Speed < -7f && d.Speed > -13f, "and then it reverses");

        // ---- around a bend, at a few speeds
        foreach (var kmh in new[] { 30f, 60f, 100f, 150f })
        {
            Again();
            HoldUntil(new[] { Key.W }, () => d.Speed * 3.6f > kmh, 40f);
            float lean = 0f, slide = 0f, side = 0f, rise = 0f;
            var turned = 0f;
            var soon = 0f;
            var was = c.transform.forward;
            for (var s = 0f; s < 4f; s += Frame)
            {
                Hold(Key.D, true);
                Hold(Key.W, d.Speed * 3.6f < kmh);
                var v0 = d.Velocity;
                Mini.Frame(Frame);
                turned += Vector3.SignedAngle(was, c.transform.forward, Vector3.up);
                was = c.transform.forward;
                soon = s < 0.5f ? turned : soon;
                lean = Mathf.Max(lean, Mathf.Abs(Leans(c)));
                rise = Mathf.Max(rise, At().y - floor);
                slide = Mathf.Max(slide, Vector3.Angle(d.Velocity, c.transform.forward));
                if (s > 1.5f)
                    side = Mathf.Max(side, Vector3.ProjectOnPlane(d.Velocity - v0, d.Velocity.normalized).magnitude / Frame);
            }
            Say($"right at {kmh} km/h: {turned:0} degrees in 4 s, {soon:0} in the first half second, {side / 9.81f:0.00} g, leans {lean:0.0} and rises {rise * 100f:0.0} cm, slides {slide:0}, now {d.Speed * 3.6f:0} km/h");
            Expect(turned > 25f && lean < 9f && slide < 50f && c.transform.up.y > 0.9f, "it turns right and stays on its wheels");
        }

        // ---- handbrake
        Again();
        HoldUntil(new[] { Key.W }, () => d.Speed * 3.6f > 70f);
        float most = 0f;
        HoldUntil(new[] { Key.D, Key.Space }, () => { most = Mathf.Max(most, Vector3.Angle(d.Velocity, c.transform.forward)); return false; }, 1.2f);
        Say($"handbrake: slides {most:0} degrees");
        Expect((d.Setup.tail > 0f ? most is > 6f and < 28f : most > 15f) && c.transform.up.y > 0.95f, "the handbrake brings the tail out a little, and it doesn't slide away");

        // ---- how much sharper it turns with the handbrake: until it goes the other way, square to where it went
        foreach (var kmh in new[] { 50f, 80f })
        {
            var times = new float[2];
            var fars = new float[2];
            for (var hand = 0; hand < 2; hand++)
            {
                Again();
                HoldUntil(new[] { Key.W }, () => d.Speed * 3.6f > kmh);
                var began = At();
                var pulled = 0f;
                times[hand] = HoldUntil(hand == 1 ? new[] { Key.D, Key.W, Key.Space } : new[] { Key.D, Key.W }, () =>
                {
                    pulled += Frame;
                    Hold(Key.Space, hand == 1 && Vector3.Angle(c.transform.forward, Vector3.forward) < 75f);
                    return Vector3.Angle(d.Velocity, Vector3.forward) > 88f;
                }, 12f);
                Hold(Key.Space, false);
                fars[hand] = At().z - began.z;
                if (hand == 1)
                {
                    HoldUntil(new[] { Key.W }, () => false, 1f);
                    Expect(Vector3.Angle(d.Velocity, c.transform.forward) < 25f && c.transform.up.y > 0.95f, $"and drives on: {Vector3.Angle(d.Velocity, c.transform.forward)}");
                }
            }
            Say($"a corner at {kmh} km/h: {fars[0]:0} m and {times[0]:0.0} s, with the handbrake {fars[1]:0} m and {times[1]:0.0} s, {d.Speed * 3.6f:0} km/h after");
            Expect(fars[1] < fars[0] * (c.kind.front > 0f ? 1.06f : 0.9f), "the handbrake makes it sharper");       // all four wheels of the Hoshi pull it straight
        }

        // ---- the steering wheel: full left to full right
        Again();
        float fastest = 0f, jump = 0f, was2 = c.WheelAngle, speed2 = 0f, wide = 0f;
        for (var s = 0f; s < 4f; s += Frame)
        {
            Hold(Key.A, s % 1.6f < 0.8f);
            Hold(Key.D, s % 1.6f >= 0.8f);
            Mini.Frame(Frame);
            var v = (c.WheelAngle - was2) / Frame;
            (fastest, jump, wide) = (Mathf.Max(fastest, Mathf.Abs(v)), Mathf.Max(jump, Mathf.Abs(v - speed2)), Mathf.Max(wide, Mathf.Abs(c.WheelAngle)));
            (was2, speed2) = (c.WheelAngle, v);
        }
        Hold(Key.A, false);
        Hold(Key.D, false);
        Say($"steering wheel: {wide:0} degrees at most, {fastest:0} a second");
        Expect(wide > 90f && wide < 113f && fastest < 430f, "it turns like hands do it");
        Wait(1f);
        Expect(Mathf.Abs(c.WheelAngle) < 1f, "and back to the middle");

        // ---- a burnout
        Again();
        HoldUntil(new[] { Key.W, Key.S }, () => false, 3f);
        foreach (var k in new[] { Key.W, Key.S })
            Hold(k, true);
        Mini.Frame(Frame);
        Say($"burnout: moves {At().z:0.00} m in 3 s, rear tires at {d.wheels[2].slides * 3.6f:0} km/h, front {d.wheels[0].slides * 3.6f:0}, revs {d.Revs:0.00}");
        Expect(d.Burning && Mathf.Abs(At().z) < 1.5f && Mathf.Abs(At().x) < 0.5f, $"it stays where it is: {At()}");
        Expect(d.wheels[2].slides > 9f && d.wheels[3].slides > 9f && d.wheels[0].slides < 1f, "only the rear wheels spin");
        Expect(d.Now().burning && Sent(d.Now()).burning, "and friends are told");
        var from2 = At();
        var about = 0f;
        var pointed = c.transform.forward;
        HoldUntil(new[] { Key.W, Key.S, Key.D }, () => { about += Vector3.SignedAngle(pointed, c.transform.forward, Vector3.up); pointed = c.transform.forward; return about > 360f; }, 9f);
        Say($"steering swings it {about:0} degrees around, {(At() - from2).magnitude:0.0} m from there, up {c.transform.up.y:0.00}");
        Expect(about > 350f && (At() - from2).magnitude < 6f && c.transform.up.y > 0.97f, "it turns around its front wheels");
        Again();
        HoldUntil(new[] { Key.W, Key.S }, () => false, 2f);
        t = HoldUntil(new[] { Key.W }, () => d.Speed > 100f / 3.6f);
        Say($"off the brake: 100 km/h in {t:0.0} s, {At().x:0.0} m aside");
        Expect(!d.Burning && t < 9f && Mathf.Abs(At().x) < 3f, "let go of the brake and it shoots off");
        HoldUntil(new[] { Key.W, Key.S }, () => d.Speed < 1f, 8f);
        Expect(d.Speed < 1.5f, "both at high speed: first it brakes");

        // ---- the wheels you see
        Again();
        var wheel = Looks.Part(c.transform, "Wheel_FL");
        var caliper = Looks.Part(c.transform, "Brake_FL");
        var blurs = Looks.Part(c.transform, "Blur_FL").gameObject;
        Expect(!blurs.activeSelf, "standing still there's no blur");
        var wq = wheel.localRotation;
        HoldUntil(new[] { Key.W }, () => d.Speed > 2f);
        Expect(Quaternion.Angle(wq, wheel.localRotation) > 5f && Quaternion.Angle(caliper.localRotation, Quaternion.identity) < 3f, "the wheel rolls, its brake doesn't");
        HoldUntil(new[] { Key.W, Key.D }, () => d.Speed > 14f);
        Expect(blurs.activeSelf && Mathf.DeltaAngle(0, caliper.localEulerAngles.y) > 2f, "fast it blurs, and the brake steers along");

        // ---- a curb, and rough blocks
        Again();
        var curb = Block(new Vector3(0, floor + 0.06f, 25f), new Vector3(30f, 0.12f, 6f), Quaternion.identity);
        HoldUntil(new[] { Key.W }, () => At().z > 34f, 8f);
        Say($"over a curb: at {At().z:0} m, {d.Speed * 3.6f:0} km/h, up {c.transform.up.y:0.000}");
        Expect(At().z > 33f && c.transform.up.y > 0.98f, "it drives over a curb");
        UnityEngine.Object.Destroy(curb);
        Mini.Frame(Frame);

        // ---- jump off a ramp
        Again();
        var ramp = JumpRamp.Make(new Vector3(0, floor, 60f), 0f);       // the one from the debug menu
        var shade = Looks.Part(c.transform, "Shade").gameObject;
        Expect(shade.activeSelf, "there's a soft shadow under it");
        float air = 0f, high = 0f, landed = 0f;
        Action<float> land = h => landed = Mathf.Max(landed, h);
        d.Landed += land;
        HoldUntil(new[] { Key.W }, () => { air = Mathf.Max(air, d.AirTime); high = Mathf.Max(high, At().y - floor); return air > 0.2f; }, 10f);
        Expect(!shade.activeSelf, "and none in the air");
        var took = d.Speed;
        HoldUntil(new Key[0], () => { air = Mathf.Max(air, d.AirTime); high = Mathf.Max(high, At().y - floor); return landed > 0f; }, 5f);
        HoldUntil(new Key[0], () => false, 2f);
        Say($"ramp at {took * 3.6f:0} km/h: {air:0.00} s in the air, {high:0.0} m high, lands at {landed:0.0} m/s, up {c.transform.up.y:0.00}");
        Expect(air > 0.5f && landed > 2f && c.transform.up.y > 0.97f && Real(), "it jumps, and lands on its wheels");
        d.Landed -= land;
        UnityEngine.Object.Destroy(ramp.gameObject);
        Mini.Frame(Frame);

        // ---- turning in the air, compared with GTA 5: a front flip in about 2.3 s, and once around in 1.4 to 1.5 s after a second of rolling
        foreach (var (key, name) in new[] { (Key.W, "nose down"), (Key.S, "nose up"), (Key.A, "roll left"), (Key.D, "roll right") })
        {
            Again(200f);
            d.Body.linearVelocity = Vector3.forward * 25f;
            var around = 0f;
            var full = 0f;
            var own = Vector3.zero;
            HoldUntil(new[] { key }, () =>
            {
                own = Quaternion.Inverse(c.transform.rotation) * d.Body.angularVelocity;
                around += own.magnitude * Frame * Mathf.Rad2Deg;
                full += Frame;
                return around > 360f;
            }, 6f);
            Say($"{name}: once around in {full:0.00} s, {own.magnitude:0.0} rad/s at the end");
            Expect(full > 1.6f && full < 2.6f, "as fast as in GTA 5");
            Expect(key == Key.W ? own.x > 1f : key == Key.S ? own.x < -1f : key == Key.A ? own.z > 1f : own.z < -1f, $"the way you press: {own}");
            HoldUntil(new Key[0], () => false, 0.7f);
            Expect(d.Body.angularVelocity.magnitude < own.magnitude * 0.45f, $"let go and it calms down: {d.Body.angularVelocity.magnitude:0.0}");
        }
        Again(200f);
        HoldUntil(new[] { Key.D, Key.Space }, () => false, 1f);
        Expect((Quaternion.Inverse(c.transform.rotation) * d.Body.angularVelocity).y > 1f, "with the handbrake it spins around instead");
        var pad = Gamepad.current = new Gamepad();
        Again(200f);
        pad.leftStick.v = new Vector2(0, 1f);
        Wait(0.6f);
        Expect((Quaternion.Inverse(c.transform.rotation) * d.Body.angularVelocity).x > 1f, "the left stick does the same");
        pad.leftStick.v = default;
        Gamepad.current = null;

        // ---- on its roof
        d.Place(new Vector3(0, floor + 2f, 0), Quaternion.Euler(0, 0, 180f));
        Wait(2.5f);
        Say($"on its roof: up {c.transform.up.y:0.00}, {d.Down} wheels down");
        Expect(c.transform.up.y < -0.8f, "it lies on its roof");
        Expect(Says(p) == "Press E to get out", "and you can get out: " + Says(p));
        t = HoldUntil(new[] { Key.D }, () => c.transform.up.y > 0.7f, 8f);
        Wait(1.5f);
        Say($"rolled back on its wheels in {t:0.0} s, up {c.transform.up.y:0.00}");
        Expect(c.transform.up.y > 0.97f && d.Down == 4, "D rolls it back on its wheels");

        // ---- a wall
        Again();
        var wall = Block(new Vector3(0, floor + 1f, 45f), new Vector3(30f, 6f, 1f), Quaternion.identity);
        var hit = 0f;
        Action<float, Vector3, Vector3> crash = (h, a, n) => hit = Mathf.Max(hit, h);
        d.Crashed += crash;
        HoldUntil(new[] { Key.W }, () => hit > 0f, 8f);
        Wait(1f);
        Say($"into a wall at {hit * 3.6f:0} km/h: stops at {At().z + c.kind.size.z / 2f - 44.5f:0.00} m from it, up {c.transform.up.y:0.00}");
        Expect(hit > 8f && At().z + c.kind.size.z / 2f < 44.7f && c.transform.up.y > 0.9f && Real(), "a wall stops it");
        d.Crashed -= crash;
        UnityEngine.Object.Destroy(wall);
        Mini.Frame(Frame);

        // ---- the camera
        Again();
        HoldUntil(new[] { Key.W }, () => d.Speed > 15f);
        Wait(0.5f);
        var eye = c.transform.InverseTransformPoint(p.view.transform.position);
        Expect(eye.z < -4f && eye.z > -9f && eye.y > 1f && eye.y < 3.5f && Mathf.Abs(eye.x) < 0.5f, $"you see it from behind: {eye}");
        Expect(Vector3.Angle(p.view.transform.forward, c.transform.forward) < 15f, "looking ahead");
        Expect(Says(p) == "", "you can't get out while it drives: " + Says(p));
        Press(Key.V);
        Wait(1f);
        eye = p.view.transform.position - Looks.Part(c.transform, "Driver").position;
        Expect(eye.magnitude < 0.6f, $"V puts you in the seat: {eye}");
        Press(Key.V);
        Wait(1f);
        HoldUntil(new[] { Key.S }, () => d.Speed < 0.5f);
        HoldUntil(new[] { Key.Space }, () => false, 0.5f);
        Expect(Says(p) == "Press E to get out", "standing still you can: " + Says(p));

        // ---- getting out while it still rolls a little
        HoldUntil(new[] { Key.W }, () => d.Speed > 2f);
        Press(Key.E);
        Wait(2f);
        Expect(!Car.Mine && !p.move.seat, "you're out");
        Wait(3f);
        Expect(d.Parked && c.transform.up.y > 0.99f, "and the car has stopped by itself");
        Expect(Mathf.Abs(p.transform.position.y - floor) < 0.1f && (p.transform.position - At()).magnitude < 12f, $"you stand next to it: {p.transform.position - At()}");
    }

    static float kindTop(Car c) => c.kind.topSpeed;
}
