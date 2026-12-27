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

    static void Drive()
    {
        FreshHome("drive");
        StartHome();
        Click("Got it");
        Wait(0.2f);
        var p = Only<Player>();
        var floor = 500f;                                       // high above the house, so there's nothing in the way
        Block(new Vector3(0, floor - 1f, 0), new Vector3(6000f, 2f, 6000f), Quaternion.identity);
        foreach (var kind in CarKind.All)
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
        HoldUntil(new[] { Key.W }, () => false, 25f);
        Say($"top speed {d.Speed * 3.6f:0} km/h");
        Expect(d.Speed > kindTop(c) * 0.85f && d.Speed < kindTop(c) * 1.02f, "as fast as it should go");
        HoldUntil(new Key[0], () => d.Speed < 27.8f, 60f);
        var from = At();
        var dive = 0f;
        t = HoldUntil(new[] { Key.S }, () => { dive = Mathf.Min(dive, Nose(c)); return d.Speed < 0.5f; });
        Say($"stops from 100 km/h in {(At() - from).magnitude:0} m, {t:0.0} s, nose down {-dive:0.0} degrees");
        Expect((At() - from).magnitude is > 25f and < 50f && dive < -0.4f, "it brakes like a real one");
        HoldUntil(new[] { Key.S }, () => false, 5f);
        Say($"backwards {-d.Speed * 3.6f:0} km/h");
        Expect(d.Speed < -7f && d.Speed > -13f, "and then it reverses");

        // ---- around a bend, at a few speeds
        foreach (var kmh in new[] { 30f, 60f, 100f, 150f })
        {
            Again();
            HoldUntil(new[] { Key.W }, () => d.Speed * 3.6f > kmh, 40f);
            float lean = 0f, slide = 0f, side = 0f;
            var turned = 0f;
            var was = c.transform.forward;
            for (var s = 0f; s < 4f; s += Frame)
            {
                Hold(Key.D, true);
                Hold(Key.W, d.Speed * 3.6f < kmh);
                var v0 = d.Velocity;
                Mini.Frame(Frame);
                turned += Vector3.SignedAngle(was, c.transform.forward, Vector3.up);
                was = c.transform.forward;
                lean = Mathf.Max(lean, Mathf.Abs(Leans(c)));
                slide = Mathf.Max(slide, Vector3.Angle(d.Velocity, c.transform.forward));
                if (s > 1.5f)
                    side = Mathf.Max(side, Vector3.ProjectOnPlane(d.Velocity - v0, d.Velocity.normalized).magnitude / Frame);
            }
            Say($"right at {kmh} km/h: {turned:0} degrees in 4 s, {side / 9.81f:0.00} g, leans {lean:0.0}, slides {slide:0}, now {d.Speed * 3.6f:0} km/h");
            Expect(turned > 25f && lean < 9f && slide < 50f && c.transform.up.y > 0.9f, "it turns right and stays on its wheels");
        }

        // ---- handbrake
        Again();
        HoldUntil(new[] { Key.W }, () => d.Speed * 3.6f > 70f);
        float most = 0f;
        HoldUntil(new[] { Key.D, Key.Space }, () => { most = Mathf.Max(most, Vector3.Angle(d.Velocity, c.transform.forward)); return false; }, 1.2f);
        Say($"handbrake: slides {most:0} degrees");
        Expect(most > 30f, "the handbrake makes the tail come around");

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
