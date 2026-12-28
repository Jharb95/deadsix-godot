// A hill climb for how the cars steer and brake: change one number, drive the same test again, keep it if the car got better, otherwise put it back.
// "mini.dll tune falke" climbs, "mini.dll tune falke hand" measures handbrake turns, "mini.dll tune falke now" only shows how the numbers in HandlingSetup.cs do,
// "mini.dll tune falke 2" starts from two places instead of four.
using System;
using System.Collections.Generic;
using System.Linq;
using DeadSix;
using UnityEngine;

static partial class Program
{
    /// <summary>One of the numbers it may change, and how far.</summary>
    record Knob(string name, float low, float high, Func<HandlingSetup, float> now);

    static readonly Knob[] knobs =
    {
        new("corner", 1f, 1.6f, h => h.corner), new("agile", 2f, 16f, h => h.agile), new("stopping", 1f, 2.6f, h => h.stopping),
        new("hands", 0.7f, 2f, h => h.hands), new("angle", 0.2f, 1.1f, h => h.angle), new("nose", 0.75f, 1.1f, h => h.nose),
        new("highSpeedSteer", 0.55f, 1f, h => h.highSpeedSteer), new("frontPeak", 6f, 11f, h => h.frontPeak), new("rearPeak", 6f, 11f, h => h.rearPeak),
        new("tail", 5f, 24f, h => h.tail), new("hold", 1f, 1.5f, h => h.hold), new("pull", 0.1f, 1f, h => h.pull),
        new("stability", 1f, 7f, h => h.stability),
    };

    static HandlingSetup With(HandlingSetup b, float[] k) => new HandlingSetup(b.bar, b.damping, b.grip, k[6], b.response, b.useAuthoredCenter, k[7], k[8], b.rearBonus, k[12],
        b.handbrakeSeconds, b.turboGain, b.e30, k[0], k[1], k[2], k[3], k[4], k[5], k[9], k[10], k[11], b.swing, b.ease, b.sliding, b.pitch, b.yaw, b.roll);

    static void Tune(string id, string how)
    {
        FreshHome("tune-" + id);
        StartHome();
        const float floor = 500f;
        Block(new Vector3(0, floor - 1f, 0), new Vector3(6000f, 2f, 14000f), Quaternion.identity);
        var kind = CarKind.Get(id);
        var c = Car.Make(kind, new Vector3(0, floor, 0), 0f, null, true);
        Mini.Frame(Frame);
        var d = c.Drive;
        var b = d.Setup;
        var first = knobs.Select(k => k.now(b)).ToArray();

        var anchor = Lap(d, floor);                             // Muzz likes how it feels otherwise, so it has to keep its character
        Console.WriteLine($"  {id}: now {Cost(anchor, anchor):0.00}   {Show(anchor)}");
        if (how == "hand")
        {
            Hands(d, floor);
            return;
        }
        if (how == "now")
            return;
        var drives = 0;
        float Try(float[] k)
        {
            drives++;
            d.ApplySetup(With(b, k));
            return Cost(Lap(d, floor), anchor);
        }
        var luck = new System.Random(7);
        var top = (cost: Try(first), k: first);
        for (var start = 0; start < (int.TryParse(how, out var starts) ? starts : 4); start++)                  // other starts too: a climb only finds the top of the hill it's on
        {
            var k = start == 0 ? (float[])first.Clone() : knobs.Select((n, i) => Mathf.Lerp(first[i], Mathf.Lerp(n.low, n.high, (float)luck.NextDouble()), 0.6f)).ToArray();
            var best = Try(k);
            var kept = 0;
            for (var step = 0.16f; step > 0.012f;)
            {
                var better = false;
                foreach (var i in Enumerable.Range(0, knobs.Length).OrderBy(_ => luck.Next()))
                    foreach (var way in new[] { 1f, -1f })
                    {
                        var was = k[i];
                        k[i] = Mathf.Clamp(was + way * step * (knobs[i].high - knobs[i].low), knobs[i].low, knobs[i].high);
                        var cost = k[i] == was ? best : Try(k);
                        if (cost < best - 0.002f)
                        {
                            (best, better) = (cost, true);
                            kept++;
                            break;
                        }
                        k[i] = was;
                    }
                if (!better)
                    step *= 0.5f;
            }
            Console.WriteLine($"  {id}: climb {start + 1}: {best:0.00} after {drives} test drives, {kept} changes kept   {string.Join(" ", knobs.Select((n, i) => $"{n.name} {k[i]:0.00}"))}");
            if (best < top.cost)
                top = (best, (float[])k.Clone());
        }
        d.ApplySetup(With(b, top.k));
        var end = Lap(d, floor);
        Console.WriteLine($"  {id}: best {top.cost:0.00}   {Show(end)}");
        Console.WriteLine($"  {id}: {string.Join(", ", knobs.Select((n, i) => $"{n.name}: {top.k[i]:0.00}f"))}");
    }

    /// <summary>Handbrake turns with D at a few speeds: how soon it points and goes 90 degrees to the right, how much room that takes and how far the tail comes out.</summary>
    static void Hands(CarDrive d, float floor)
    {
        var dt = Time.fixedDeltaTime;
        foreach (var (gas, name) in new[] { (0f, "Space"), (1f, "W + Space"), (-1f, "S + Space") })
            foreach (var kmh in new[] { 25f, 40f, 60f, 85f, 110f })
            {
                void Step(float steer, float gas, bool hand)
                {
                    (d.steer, d.gas, d.handbrake) = (steer, gas, hand);
                    Time.time += dt;
                    d.Step(dt);
                    Physics.RealStep(dt);
                }
                (d.steer, d.gas, d.handbrake, d.both, d.driven) = (0f, 0f, false, false, true);
                d.Place(new Vector3(0, floor, 0), Quaternion.identity);
                d.Wake();
                for (var t = 0f; t < 0.3f; t += dt)
                    Step(0f, 0f, false);
                d.Body.linearVelocity = Vector3.forward * (kmh / 3.6f);
                foreach (var w in d.wheels)
                    w.spin = kmh / 3.6f / w.radius;
                for (var t = 0f; t < 1f; t += dt)
                    Step(0f, d.Speed * 3.6f < kmh ? 1f : 0f, false);
                var at = d.transform.position;
                float points = 0f, goes = 0f, worst = 0f, half = 0f, after = 0f;
                var room = Vector3.zero;
                for (var t = dt; t < 4f; t += dt)
                {
                    Step(1f, gas, true);
                    var nose = Vector3.Angle(d.transform.forward, Vector3.forward);
                    var way = Vector3.Angle(d.Velocity, Vector3.forward);
                    worst = Mathf.Max(worst, d.Velocity.magnitude > 2f ? Vector3.Angle(d.Velocity, d.transform.forward) : 0f);
                    half = t <= 0.5f ? nose : half;
                    if (points == 0f && nose > 88f)
                        points = t;
                    if (goes == 0f && d.Velocity.magnitude > 1f && way > 88f)
                        (goes, room, after) = (t, d.transform.position - at, d.Velocity.magnitude * 3.6f);
                    if (goes > 0f || d.Velocity.magnitude < 0.5f)
                        break;
                }
                Console.WriteLine($"  D + {name} at {kmh}: {half:0} degrees in half a second, points right in {points:0.0} s, goes right in {goes:0.0} s, {room.z:0} m ahead, tail out {worst:0}, {after:0} km/h then (nose at {Vector3.Angle(d.transform.forward, Vector3.forward):0}, {(d.transform.position - at).z:0} m)");
            }
    }

    static string Show(Dictionary<string, float> m) => string.Join("  ", m.Select(x => $"{x.Key} {x.Value:0.00}"));

    /// <summary>How far it is from what we want, in all. 0 is perfect.</summary>
    static float Cost(Dictionary<string, float> m, Dictionary<string, float> anchor)
    {
        var sum = 0f;
        void Most(string what, float want, float scale) => sum += Mathf.Pow(Mathf.Max(0f, m[what] - want) / scale, 2f);
        void Least(string what, float want, float scale) => sum += Mathf.Pow(Mathf.Max(0f, want - m[what]) / scale, 2f);
        void Same(string what, float want, float scale) => sum += Mathf.Pow((m[what] - want) / scale, 2f);
        foreach (var v in speeds)
        {
            Most("soon" + v, 0.12f, 0.10f);                      // seconds until the nose really turns
            Most("over" + v, 0.04f, 0.10f);                      // and then it doesn't swing past
            Most("calm" + v, 0.15f, 0.12f);                      // seconds until it goes straight again when you let go
            Most("back" + v, 0.04f, 0.10f);                      // without wagging
            Most("slide" + v, v < 50 ? 10f : 6f, 4f);
            Least("keep" + v, 0.97f, 0.06f);                     // bends don't eat the speed
            Same("g" + v, anchor["g" + v], 0.12f);
        }
        Most("stop", 22f, 2f);
        Least("trail", 24f, 6f);                                // degrees: it still turns while it brakes
        Most("trailslide", 9f, 4f);
        Most("exit", 9f, 4f);                                   // full gas out of a bend
        // Muzz: "when I pop a handbrake to make a left or right turn, I don't want the car to slide and start going flying"
        foreach (var v in pops)
        {
            Same("hand" + v, 13f, 4f);                          // degrees: you see the tail come out, and no more
            Most("far" + v, v == 60 ? 13f : 24f, v == 60 ? 2f : 3f);      // metres it still goes the old way in a right-angle corner
            Most("caught" + v, 5f, 4f);                         // and lets go nicely
        }
        Most("popslide", 14f, 4f);                              // braking and pulling it at once
        Least("popturn", 60f, 10f);
        Most("weave", 9f, 4f);
        return sum;
    }

    static readonly int[] pops = { 60, 85 };
    static readonly int[] speeds = { 35, 60, 90, 130 };

    /// <summary>The test drives, all from the same place. It steps the physics by itself, so a lap takes a moment and not half a minute.</summary>
    static Dictionary<string, float> Lap(CarDrive d, float floor)
    {
        var dt = Time.fixedDeltaTime;
        var m = new Dictionary<string, float>();
        float Slide()                                           // of the tail: in a tight bend at walking pace the middle of a car always moves a bit sideways
        {
            var v = d.Body.GetPointVelocity(d.transform.TransformPoint((d.wheels[2].rest + d.wheels[3].rest) / 2f));
            return v.magnitude < 2f ? 0f : Vector3.Angle(Vector3.ProjectOnPlane(v, Vector3.up), d.transform.forward);
        }
        float Yaw() => d.Body.angularVelocity.y;
        void Step(float steer, float gas, bool hand = false)
        {
            (d.steer, d.gas, d.handbrake) = (steer, gas, hand);
            Time.time += dt;
            d.Step(dt);
            Physics.RealStep(dt);
        }
        void Go(float kmh)
        {
            (d.steer, d.gas, d.handbrake, d.both, d.driven) = (0f, 0f, false, false, true);
            d.Place(new Vector3(0, floor, 0), Quaternion.identity);
            d.Wake();
            for (var t = 0f; t < 0.3f; t += dt)
                Step(0f, 0f);
            d.Body.linearVelocity = Vector3.forward * (kmh / 3.6f);
            d.Body.angularVelocity = Vector3.zero;
            foreach (var w in d.wheels)
                w.spin = kmh / 3.6f / w.radius;
            for (var t = 0f; t < 1f; t += dt)                   // into the right gear
                Step(0f, d.Speed * 3.6f < kmh ? 1f : 0f);
        }
        foreach (var kmh in speeds)
        {
            Go(kmh);
            var from = d.Speed;
            var yaws = new List<float>();
            var slide = 0f;
            for (var t = 0f; t < 1.8f; t += dt)
            {
                Step(1f, d.Speed < from ? 1f : 0f);
                yaws.Add(Yaw());
                slide = Mathf.Max(slide, Slide());
            }
            var steady = yaws.Skip(yaws.Count * 6 / 10).Average();
            m["g" + kmh] = steady * d.Velocity.magnitude / 9.81f;
            m["soon" + kmh] = (yaws.FindIndex(y => y > steady * 0.8f) + 1) * dt;
            m["over" + kmh] = yaws.Max() / steady - 1f;
            m["slide" + kmh] = slide;
            m["keep" + kmh] = d.Velocity.magnitude / from;
            var after = new List<float>();
            for (var t = 0f; t < 1.2f; t += dt)
            {
                Step(0f, 0f);
                after.Add(Yaw());
            }
            m["calm" + kmh] = (after.FindLastIndex(y => Mathf.Abs(y) > steady * 0.15f) + 2) * dt;
            m["back" + kmh] = Mathf.Max(0f, -after.Min() / steady);
        }
        Go(100f);
        var at = d.transform.position;
        for (var t = 0f; t < 8f && d.Speed > 0.5f; t += dt)
            Step(0f, -1f);
        m["stop"] = (d.transform.position - at).magnitude;
        Go(80f);
        float worst = 0f;
        for (var t = 0f; t < 1f; t += dt)
        {
            Step(0.7f, -1f);
            worst = Mathf.Max(worst, d.Speed > 4f ? Slide() : 0f);
        }
        m["trail"] = Vector3.Angle(d.transform.forward, Vector3.forward);
        m["trailslide"] = worst;
        Go(45f);
        worst = 0f;
        for (var t = 0f; t < 2.5f; t += dt)
        {
            Step(1f, 1f);
            worst = Mathf.Max(worst, Slide());
        }
        m["exit"] = worst;
        foreach (var kmh in pops)
        {
            Go(kmh);
            worst = 0f;
            at = d.transform.position;
            for (var t = 0f; t < 5f && Vector3.Angle(d.Velocity, Vector3.forward) < 88f; t += dt)
            {
                var pulled = Vector3.Angle(d.transform.forward, Vector3.forward) < 75f;
                Step(1f, 0f, pulled);
                worst = Mathf.Max(worst, Slide());
            }
            m["hand" + kmh] = worst;
            m["far" + kmh] = d.transform.position.z - at.z;
            for (var t = 0f; t < 0.6f; t += dt)
                Step(0f, 1f);
            m["caught" + kmh] = Slide();
        }
        Go(90f);
        worst = 0f;
        for (var t = 0f; t < 1.6f; t += dt)
        {
            Step(1f, -1f, true);
            worst = Mathf.Max(worst, d.Speed > 4f ? Slide() : 0f);
        }
        m["popslide"] = worst;
        m["popturn"] = Vector3.Angle(d.transform.forward, Vector3.forward);
        Go(75f);
        worst = 0f;
        for (var t = 0f; t < 4.2f; t += dt)
        {
            Step(t % 1.4f < 0.7f ? 1f : -1f, d.Speed * 3.6f < 75f ? 1f : 0f);
            worst = Mathf.Max(worst, Slide());
        }
        m["weave"] = worst;
        if (m.Values.Any(float.IsNaN))
            throw new Exception("the car went to nowhere: " + Show(m));
        return m;
    }
}
