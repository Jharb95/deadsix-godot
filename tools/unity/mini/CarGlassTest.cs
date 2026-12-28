// Car windows: bullets and eyes get through the glass, metal stops them, and the police go after a driver.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DeadSix;
using UnityEngine;

static partial class Program
{
    static void CarWindows()
    {
        // every model: each window lets a bullet in from outside, and nothing else does
        foreach (var (name, shape) in CarPanes.Of)
        {
            var go = new GameObject(name);
            go.transform.SetPositionAndRotation(new Vector3(12f, -300f, 7f), Quaternion.Euler(0, 40f, 0));
            var g = CarGlass.On(go, name, false);
            Vector3 World(Vector3 p) => go.transform.TransformPoint(p);
            Vector3 Dir(Vector3 d) => go.transform.TransformDirection(d).normalized;
            for (var k = 0; k < shape.corners.Length; k++)
            {
                var mid = shape.corners[k].Aggregate(Vector3.zero, (a, b) => a + b) / shape.corners[k].Length;
                var way = g.Path(World(mid + shape.outward[k] * 3f), Dir(-shape.outward[k]));
                Expect(way.through && way.enter == k && Mathf.Abs(way.enterAt - 3f) < 0.08f && way.stop > 3f, $"{name}: a bullet gets in by window {k}: {way.through} {way.enter} {way.enterAt} {way.stop}");
                Expect(!g.Path(World(mid - shape.outward[k] * 0.2f), Dir(-shape.outward[k])).through, $"{name}: from inside nothing comes in by window {k}");
            }
            var (low, room) = (shape.lower, shape.cabin);
            foreach (var side in new[] { -1f, 1f })
            {
                Expect(!g.Path(World(new Vector3(side * 3f, low.center.y, room.center.z)), Dir(new Vector3(-side, 0, 0))).through, $"{name}: a door stops it");
                Expect(!g.Path(World(new Vector3(side * 3f, low.center.y + 0.5f, room.center.z)), Dir(new Vector3(-side, -0.25f, 0))).through, $"{name}: a door stops it from above too");
                Expect(!g.Path(World(new Vector3(side * 0.2f, 0.1f, low.max.z + 3f)), Dir(Vector3.back)).through, $"{name}: the bumper stops it");
                Expect(!g.Path(World(new Vector3(side * 0.3f, low.center.y, low.min.z - 3f)), Dir(Vector3.forward)).through, $"{name}: the back stops it");
                Expect(!g.Path(World(new Vector3(side * (low.extents.x - 0.15f), low.center.y, low.max.z + 2f)), Dir(new Vector3(-side * 0.3f, 0, -1f))).through, $"{name}: a fender stops it");
            }
            // above the roof, where no windshield slopes away under it
            var roofs = Enumerable.Range(0, 40).Select(i => shape.body.min.z + 0.3f + i * 0.1f).Where(z => z < shape.body.max.z - 0.3f &&
                Enumerable.Range(0, shape.corners.Length).All(k => shape.outward[k].y < 0.2f || shape.corners[k].All(c => c.z < z - 0.1f) || shape.corners[k].All(c => c.z > z + 0.1f))).ToArray();
            Expect(roofs.Length > 5 && roofs.All(z => !g.Path(World(new Vector3(0.1f, shape.body.max.y + 2f, z)), Dir(Vector3.down)).through), $"{name}: the roof, the hood and the trunk stop it: {roofs.Length}");
            // straight across at the height of the side windows: in by one, out by the other
            var left = Enumerable.Range(0, shape.corners.Length).Where(k => shape.outward[k].x < -0.8f).ToArray();
            var across = 0;
            foreach (var k in left)
            {
                var mid = shape.corners[k].Aggregate(Vector3.zero, (a, b) => a + b) / shape.corners[k].Length;
                var way = g.Path(World(new Vector3(mid.x - 2f, mid.y, mid.z)), Dir(Vector3.right));
                Expect(way.through && way.enter == k, $"{name}: in by side window {k}");
                if (!way.leaves)
                    continue;
                across++;
                Expect(shape.outward[way.exit].x > 0.8f && way.stop > way.enterAt + 0.8f, $"{name}: and out by the one across: {way.exit} {way.stop}");
            }
            Expect(left.Length > 0 && (across > 0 || name.Contains("van") || name.Contains("ambulance")), $"{name}: you can shoot right through it: {left.Length} {across}");
            // down through a side window: it ends in the seats, not in the street on the other side
            var sideMid = shape.corners[left[0]].Aggregate(Vector3.zero, (a, b) => a + b) / shape.corners[left[0]].Length;
            var down = g.Path(World(sideMid + new Vector3(-2f, 1.2f, 0)), Dir(new Vector3(2f, -1.2f, 0)));
            Expect(down.through && !down.leaves && down.stop < down.enterAt + 1.5f, $"{name}: shot down into the car it stays there: {down.through} {down.leaves} {down.stop - down.enterAt}");
            UnityEngine.Object.Destroy(go);
        }
        Console.WriteLine($"{CarPanes.Of.Count} cars, {CarPanes.Of.Values.Sum(s => s.corners.Length)} windows");

        // in the city, with a car of your own
        FreshHome("car glass");
        StartHome();
        Click("Got it");
        Wait(0.2f);
        Profile.Me.cash = 200000;
        Profile.Me.BuyCar("falke");
        GoIntoTheCity("squad", false);
        Wait(0.5f);
        var car = Car.Mine;
        Expect(car, "you start in your car");
        var glass = car.GetComponent<CarGlass>();
        Expect(glass && glass.Panes == 6, "it has its windows");
        Vector3 right = car.transform.right, ahead = car.transform.forward, head = car.Head;
        Expect(Vector3.Distance(raid.Me.Aim, head) < 0.01f && raid.Me.Ride == car && Vector3.Distance(raid.Me.Chest, car.Chest) < 0.01f, "computer players aim at your head in the seat");
        var beside = head - right * 4f;
        Expect(!Bot.Clear(beside, head), "the car is solid");
        Expect(CarGlass.Sees(beside, head), "but they see you through the side window");
        Expect(CarGlass.Sees(head + ahead * 6f + Vector3.up * 0.2f, head), "and through the windshield");
        Expect(CarGlass.Sees(head + right * 5f, head), "and from the other side");
        var door = CarGlass.Flight(car.transform.position - right * 4f + Vector3.up * 0.6f, car.transform.position + Vector3.up * 0.6f, true);
        Expect(door.hit && door.metal, "the door stops a bullet");
        var hood = CarGlass.Flight(car.transform.position + ahead * 6f + Vector3.up * 0.7f, car.transform.position + Vector3.up * 0.7f, true);
        Expect(hood.hit && hood.metal, "the front stops a bullet");
        var under = car.transform.position + Vector3.up * 0.12f;
        Expect(!CarGlass.Flight(under - right * 3f, under + right * 3f, true).hit, "under the car it flies through");
        Expect(Enumerable.Range(0, 6).All(k => glass.State(k) == 0), "all that broke nothing");

        // the first bullet cracks a window, the second one breaks it
        var broke = new List<int>();
        Action<CarGlass, int, Vector3> hear = (g, k, at) => broke.Add(k);
        CarGlass.Broke += hear;
        Expect(!CarGlass.Flight(beside, head + right * 4f, true).hit, "a bullet goes in by one window and out by the other");
        Expect(broke.Count == 2 && broke.All(k => glass.State(k) == 1), $"both are cracked: {string.Join(" ", broke)}");
        var panes = broke.ToArray();
        var parts = panes.Select(k => car.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Pane_" + k)).ToArray();
        Expect(parts.All(t => t && t.gameObject.activeSelf), "the model has those windows as parts");
        Expect(car.GetComponentsInChildren<Transform>(true).Count(t => t.name == "Crack") == 2, "you see the cracks");
        CarGlass.Flight(beside, head + right * 4f, true);
        Expect(panes.All(k => glass.State(k) == 2) && parts.All(t => !t.gameObject.activeSelf), "the second one shatters them");
        Wait(0.05f);
        Expect(car.GetComponentsInChildren<Transform>(true).Count(t => t.name == "Crack") == 0, "and the cracks go with them");
        CarGlass.Flight(beside, head + right * 4f, true);
        Expect(broke.Count == 4, "what's gone can't break again");
        CarGlass.Broke -= hear;

        // your own bullets do the same
        var guns = Only<Player>().guns;
        var shot = typeof(PlayerGuns).GetMethod("Bullet", BindingFlags.Instance | BindingFlags.NonPublic);
        Vector3 Fire(Vector3 from, Vector3 to) => (Vector3)shot.Invoke(guns, new object[] { from, (to - from).normalized, guns.Current.stats, false, false, false });
        var start = car.transform.position - right * 4f + Vector3.up * 0.6f;
        Expect(Vector3.Distance(Fire(start, car.transform.position + Vector3.up * 0.6f), start) < 3.6f, "your bullet stops at the door");
        Expect(Vector3.Distance(Fire(beside, head + right * 4f), beside) > 7f, "and flies through the two open windows");
        var rear = Fire(head - ahead * 7f + Vector3.up * 0.1f, head + ahead * 7f - Vector3.up * 0.15f);
        Expect(Vector3.Distance(rear, head - ahead * 7f) > 13f || glass.State(1) > 0 && glass.State(2) > 0, $"from behind it goes through the rear window and the windshield: {Vector3.Distance(rear, head - ahead * 7f)}");
        Expect(glass.State(1) == 1 && glass.State(2) == 1, $"which crack: {glass.State(1)} {glass.State(2)}");

        // parked cars
        var stood = 0;
        for (var n = 0; CarGlass.Parked(n) is CarGlass p && stood < 8; n++)
        {
            var shape = CarPanes.Of[CarPanes.Of.Keys.First(k => CarPanes.Of[k].corners.Length == p.Panes && p.name.StartsWith(k))];
            var k = Enumerable.Range(0, p.Panes).First(i => shape.outward[i].x < -0.8f);
            var mid = shape.corners[k].Aggregate(Vector3.zero, (a, b) => a + b) / shape.corners[k].Length;
            Vector3 a = p.transform.TransformPoint(new Vector3(shape.body.min.x - 0.6f, mid.y, mid.z)), b = p.transform.TransformPoint(new Vector3(shape.body.max.x + 0.6f, mid.y, mid.z));
            Vector3 low = Vector3.up * (shape.lower.center.y - mid.y);
            if (!Bot.Clear(a, a + (a - b).normalized * 0.01f) || CarGlass.Flight(a + Vector3.up * 2f, b + Vector3.up * 2f, false).hit)
                continue;                               // something else stands right next to it
            stood++;
            Expect(!Bot.Clear(a, b), $"{p.name} is solid");
            var lowShot = CarGlass.Flight(a + low, b + low, true);
            Expect(lowShot.hit && lowShot.metal, $"{p.name}: its door stops a bullet");
            var through = CarGlass.Flight(a, b, true);
            var went = p.Path(a, (b - a).normalized);
            Expect(went.through && p.State(k) == 1, $"{p.name}: a bullet cracks its window");
            Expect(through.hit != went.leaves, $"{p.name}: and comes out the other side if there's a window: {went.leaves} {through.hit}");
            CarGlass.Flight(a, b, true);
            Expect(p.State(k) == 2 && !p.GetComponentsInChildren<Transform>(true).First(t => t.name == "Pane_" + k).gameObject.activeSelf, $"{p.name}: the second one breaks it");
        }
        Expect(stood >= 3, $"parked cars were tried: {stood}");

        // the police: they see you in the car, tell you to stop, and shoot when you don't
        typeof(RaidGame).GetMethod("MakeWanted", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(raid, new object[] { raid.Me, "test" });
        Wait(3.2f);
        Press(UnityEngine.InputSystem.Key.X);
        Expect(!raid.handsUp, "no hands up behind the wheel");
        var cops = raid.fighters.Where(f => f.team == RaidGame.Cops && f.bot && f.alive).ToArray();
        RaidBot officer = null;
        for (var turn = 0; turn < 360 && !officer; turn += 20)
            if (UnityEngine.AI.NavMesh.SamplePosition(raid.Me.At + Quaternion.Euler(0, turn, 0) * Vector3.forward * 14f, out var spot, 1f, -1) && CarGlass.Sees(spot.position + Vector3.up * 1.5f, raid.Me.Aim))
            {
                officer = (RaidBot)cops[0].body;
                officer.Place(spot.position, turn + 180f);
            }
        Expect(officer, "there's a place from where a cop sees you");
        var other = (RaidBot)cops.Skip(1).OrderBy(f => Vector3.Distance(f.At, raid.Me.At)).First().body;
        for (var far = 60f; far < 190f; far += 10f)
            if (UnityEngine.AI.NavMesh.SamplePosition(Vector3.MoveTowards(raid.Me.At, Vector3.zero, far), out var street, 2f, -1) && !CarGlass.Sees(street.position + Vector3.up * 1.5f, raid.Me.Aim))
            {
                other.Place(street.position, 0f);
                break;
            }
        Console.WriteLine($"the next cop is {Vector3.Distance(other.now.at, raid.Me.At):0} m away");
        foreach (var f in raid.fighters)
            f.shield = f == raid.Me ? 0f : 1e9f;
        Until("the cop sees you in the car", () => Inside<bool>(officer, "sees") && Inside<Fighter>(officer, "enemy") == raid.Me, 6f);
        Until("the others hear where you are", () => Inside<Vector3?>(other, "alarm") is Vector3 at && Vector3.Distance(at, raid.Me.At) < 30f || Inside<bool>(other, "sees"), 6f);
        var health = raid.Me.health;
        var clock = Time.time;
        Until("the cop shoots you in the car", () => raid.Me.health < health || !raid.Me.alive || raid.how != "", 90f);
        Console.WriteLine($"after {Time.time - clock:0.0} s");
        Console.WriteLine($"alive {raid.Me.alive}, how '{raid.how}', armor {Mine.armor}, downed {RaidGame.Downed(raid.Me)}, in the car {(bool)Car.Mine}");
        Console.WriteLine($"shot in the car: health {health} -> {raid.Me.health}, windows {string.Join("", Enumerable.Range(0, 6).Select(k => glass.State(k)))}");
        Console.WriteLine("car windows work");
    }

    /// <summary>A car with one window cracked and one shot out, to look at.</summary>
    static void CarGlassPictures(string folder)
    {
        QuietDowntown();
        var c = Car.Make(CarKind.Get("kaze"), new Vector3(0, 0.02f, 0), 0f, null, true);
        Wait(0.2f);
        var head = c.Head;
        var left = -c.transform.right;
        CarGlass.Flight(head + left * 4f + Vector3.up * 0.9f, head - Vector3.up * 0.2f, true);                          // into the driver's window
        for (var i = 0; i < 2; i++)
            CarGlass.Flight(head + left * 4f - c.transform.forward * 0.9f + Vector3.up * 0.9f, head - c.transform.forward * 0.9f - Vector3.up * 0.2f, true);      // the one behind it, twice
        CarGlass.Flight(head + c.transform.forward * 5f + Vector3.up * 0.6f + left * 0.1f, head, true);                 // and the windshield
        Wait(0.6f);
        foreach (var r in Looks.Part(c.transform, "Far").GetComponentsInChildren<Renderer>())
            r.enabled = false;
        Picture.Write($"{folder}/glass-side.json", c.transform.TransformPoint(new Vector3(-3.6f, 1.5f, 1.6f)), c.transform.TransformPoint(new Vector3(0, 0.9f, -0.3f)), 40f);
        Picture.Write($"{folder}/glass-front.json", c.transform.TransformPoint(new Vector3(-1.6f, 1.6f, 4.6f)), c.transform.TransformPoint(new Vector3(0, 1f, 0.3f)), 36f);
    }
}
