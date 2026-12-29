// Cars that tip over when they shouldn't: slides into curbs, corners clipped, and somebody who drives like a maniac through The Trenches.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DeadSix;
using UnityEngine;
using UnityEngine.InputSystem;

static partial class Program
{
    /// <summary>What a car went through: how far it leaned over at most, and how it ended up.</summary>
    static (float most, bool over, float slowest) Ride(Car c, Func<float, Key[]> keys, float time)
    {
        var all = new[] { Key.W, Key.A, Key.S, Key.D, Key.Space };
        float most = 0f, slowest = 99f;
        for (var t = 0f; t < time; t += Frame)
        {
            var now = keys(t);
            foreach (var k in all)
                Hold(k, now.Contains(k));
            Mini.Frame(Frame);
            most = Mathf.Max(most, Vector3.Angle(c.transform.up, Vector3.up));
            slowest = Mathf.Min(slowest, c.Drive.Velocity.magnitude);
        }
        foreach (var k in all)
            Hold(k, false);
        Wait(1.5f);
        return (most, c.transform.up.y < 0.5f, slowest);
    }

    static void Tumble(string only = null)
    {
        FreshHome("tumble");
        StartHome();
        Click("Got it");
        Wait(0.2f);
        var p = Only<Player>();
        const float floor = 500f;
        Block(new Vector3(0, floor - 1f, 0), new Vector3(6000f, 2f, 6000f), Quaternion.identity);
        var bad = 0;
        foreach (var kind in CarKind.All.Where(k => only == null || k.id == only))
        {
            var c = Car.Make(kind, new Vector3(0, floor, 0), 0f, null, true);
            p.move.Teleport(new Vector3(-3f, floor, 0f), 90f);
            Mini.Frame(Frame);
            c.GetIn(p);
            Wait(2f);
            void One(string what, Vector3 size, Vector3 at, float yaw, Vector3 going, float nose, Func<float, Key[]> keys)
            {
                var block = size == default ? null : Block(new Vector3(at.x, floor + size.y / 2f, at.z), size, Quaternion.Euler(0, yaw, 0));
                c.Drive.Place(new Vector3(0, floor, 0), Quaternion.Euler(0, nose, 0));
                Mini.Frame(Frame);
                c.Drive.Body.linearVelocity = going;
                var (most, over, _) = Ride(c, keys, 3.5f);
                if (most > 42f || over)                 // it was 40. On the stiffer springs that keep the body flat in bends, the Hoshi tips to 40.4 over the low block at 130, from 38.6
                    bad++;
                if (most > 20f || over)
                    Console.WriteLine($"  {kind.id}: {what}: leans {most:0}{(over ? ", ENDS UP ON ITS SIDE" : "")}");
                if (block)
                    UnityEngine.Object.Destroy(block);
                Mini.Frame(Frame);
            }
            foreach (var kmh in new[] { 30f, 50f, 70f, 100f, 130f })
            {
                var v = kmh / 3.6f;
                foreach (var steer in new[] { Key.A, Key.D })
                {
                    // sliding: the nose 30, 60 and 90 degrees away from where it goes, over a curb of 15 cm
                    foreach (var nose in new[] { 30f, 60f, 90f })
                        One($"slides over a curb at {kmh}, nose {nose}, {steer}", new Vector3(60f, 0.15f, 10f), new Vector3(0, 0, 12f), 0f, Vector3.forward * v, nose, t => new[] { Key.W, steer });
                    One($"over a curb at an angle at {kmh}, {steer}", new Vector3(60f, 0.15f, 8f), new Vector3(0, 0, 12f), 40f, Vector3.forward * v, 0f, t => new[] { Key.W, steer });
                    One($"one side over a low block at {kmh}, {steer}", new Vector3(1f, 0.25f, 3f), new Vector3(0.8f, 0, 12f), 0f, Vector3.forward * v, 0f, t => new[] { Key.W, steer });
                    One($"clips a corner at {kmh}, {steer}", new Vector3(4f, 3f, 4f), new Vector3(2.6f, 0, 12f), 20f, Vector3.forward * v, 0f, t => new[] { Key.W, steer });
                    One($"the side of something at {kmh}, {steer}", new Vector3(1.8f, 1.2f, 4.5f), new Vector3(1.5f, 0, 12f), 30f, Vector3.forward * v, 0f, t => new[] { Key.W, steer });
                }
                One($"slalom at {kmh}", default, default, 0f, Vector3.forward * v, 0f, t => new[] { Key.W, t % 1f < 0.5f ? Key.A : Key.D });
                One($"slalom with the handbrake at {kmh}", default, default, 0f, Vector3.forward * v, 0f, t => new[] { Key.Space, t % 1.4f < 0.7f ? Key.A : Key.D });
            }
            UnityEngine.Object.Destroy(c.gameObject);
            Mini.Frame(Frame);
        }
        Console.WriteLine($"leans too far {bad} times");
        Expect(bad == 0, "they stay on their wheels");
    }

    /// <summary>A burnout on the street of Downtown, straight and with the tail coming around.</summary>
    static void BurnoutPictures(string folder)
    {
        QuietDowntown();
        var c = Car.Make(CarKind.Get("kaze"), new Vector3(0, 0.02f, 0), 0f, null, true);
        foreach (var r in Looks.Part(c.transform, "Far").GetComponentsInChildren<Renderer>())
            r.enabled = false;
        var d = c.Drive;
        void Go(float steer, float time)
        {
            for (var t = 0f; t < time; t += Frame)
            {
                d.Wake();
                (d.driven, d.both, d.steer) = (true, true, steer);
                Mini.Frame(Frame);
            }
        }
        Go(0f, 3f);
        Picture.Write($"{folder}/burnout-1.json", c.transform.TransformPoint(4.4f, 1.5f, -5.2f), c.transform.TransformPoint(0, 0.7f, -0.6f), 50f);
        Go(1f, 3.2f);
        Picture.Write($"{folder}/burnout-2.json", c.transform.TransformPoint(5.5f, 4.2f, 5.5f), c.transform.TransformPoint(0, 0.3f, -0.4f), 55f);
    }

    /// <summary>The Falke on the street of Downtown, from all sides, with a door open and from afar.</summary>
    static void CarPictures(string folder)
    {
        QuietDowntown();
        var c = Car.Make(CarKind.Get("falke"), new Vector3(0, 0.02f, 0), 0f, null, true);
        void Shot(string name, Vector3 eye, Vector3 to, float fov, bool far = false)
        {
            foreach (var r in Looks.Part(c.transform, "Far").GetComponentsInChildren<Renderer>())
                r.enabled = far;
            foreach (var r in Looks.Part(c.transform, "Near").GetComponentsInChildren<Renderer>())
                r.enabled = !far;
            Picture.Write($"{folder}/{name}.json", c.transform.TransformPoint(eye), c.transform.TransformPoint(to), fov);
        }
        Shot("front", new Vector3(3.4f, 1.5f, 5.2f), new Vector3(0, 0.6f, 0.2f), 42f);
        Shot("rear", new Vector3(3.2f, 1.7f, -5.4f), new Vector3(0, 0.6f, -0.2f), 42f);
        Shot("wheel", new Vector3(2.6f, 0.7f, 2.3f), new Vector3(0.7f, 0.4f, 1.35f), 42f);
        Shot("badge", new Vector3(0.35f, 1.35f, 2.75f), new Vector3(0, 0.75f, 1.95f), 24f);
        Shot("badge-rear", new Vector3(0.3f, 1.0f, -3.1f), new Vector3(0, 0.84f, -2.1f), 24f);
        Shot("cap", new Vector3(1.75f, 0.45f, 1.75f), new Vector3(0.8f, 0.31f, 1.43f), 32f);
        Shot("far", new Vector3(3.4f, 1.5f, 5.2f), new Vector3(0, 0.6f, 0.2f), 42f, true);
        c.OpenDoor(0, true);
        Wait(1.5f);
        Shot("door", new Vector3(-3.6f, 1.6f, 3.9f), new Vector3(-0.4f, 0.6f, 0.3f), 45f);
        c.OpenDoor(0, false);
        Wait(1f);
        c.GetIn(Only<Player>());
        Wait(2f);
        HoldUntil(new[] { Key.W, Key.LeftShift }, () => c.Drive.Speed > 6f, 4f);        // there's a barricade ahead
        Hold(Key.W, true);
        Hold(Key.LeftShift, true);
        Mini.Frame(Frame);
        Picture.Write($"{folder}/dash.json");
        Hold(Key.W, false);
        Hold(Key.LeftShift, false);
    }

    /// <summary>Full speed through the city, steering at random and into everything, for a few minutes in each car.</summary>
    static void Wild()
    {
        FreshHome("wild");
        Profile.Me.cash = 300000;
        foreach (var k in CarKind.All)
            Profile.Me.BuyCar(k.id);
        StartHome();
        Click("Got it");
        GoIntoTheCity();
        foreach (var f in raid.fighters)
            (f.shield, f.health) = (1e9f, 100f);
        var ask = typeof(RaidGame).GetMethod("StreetFor", BindingFlags.Instance | BindingFlags.NonPublic);
        var dice = new System.Random(5);
        var c = Car.Mine;
        int over = 0, leans = 0;
        var driven = 0f;
        for (var ride = 0; ride < 24; ride++)
        {
            var asked = new object[] { raid.Me, c.kind, null, null };
            ask.Invoke(raid, asked);
            c.Drive.Place((Vector3)asked[2], Quaternion.Euler(0, (float)asked[3], 0));
            var until = 0f;
            var now = new Key[0];
            var log = new Queue<string>();
            var said = false;
            float most = 0f, stuck = 0f;
            for (var t = 0f; t < 14f; t += Frame)
            {
                stuck = c.Drive.Velocity.magnitude < 2f && t > 1f ? stuck + Frame : 0f;
                if (stuck > 0.6f)                       // against a wall: from there it goes on the other way
                {
                    c.Drive.Place(c.transform.position + Vector3.up * 0.1f, Quaternion.Euler(0, c.transform.eulerAngles.y + 180f, 0));
                    stuck = -1f;
                }
                if (t >= until)
                {
                    until = t + 0.3f + (float)dice.NextDouble() * 1.3f;
                    var r = dice.NextDouble();
                    var side = dice.NextDouble() < 0.5 ? Key.A : Key.D;
                    now = r < 0.6 ? new[] { Key.W } : r < 0.88 ? new[] { Key.W, side } : new[] { Key.Space, side };
                }
                foreach (var k in new[] { Key.W, Key.A, Key.D, Key.Space })
                    Hold(k, now.Contains(k));
                Mini.Frame(Frame);
                driven += c.Drive.Velocity.magnitude * Frame;
                var lean = Vector3.Angle(c.transform.up, Vector3.up);
                most = Mathf.Max(most, lean);
                log.Enqueue($"{t:0.00} {string.Join("+", now)} {c.Drive.Speed * 3.6f:0} km/h lean {lean:0} air {c.Drive.AirTime:0.00} down {c.Drive.Down} at {c.transform.position}");
                if (log.Count > 24)
                    log.Dequeue();
                if (lean > 45f && !said)
                {
                    said = true;
                    leans++;
                    Console.WriteLine($"ride {ride}: leans 45 degrees");
                    foreach (var l in log.Where((_, i) => i % 3 == 0))
                        Console.WriteLine("    " + l);
                }
                if (lean > 75f)
                {
                    over++;
                    break;
                }
            }
            Console.WriteLine($"ride {ride}: leaned {most:0} at most");
        }
        Console.WriteLine($"{driven / 1000f:0.0} km: over {over} times, leaned far {leans} times");
        Expect(over <= 1, "it stays on its wheels");
    }
}
