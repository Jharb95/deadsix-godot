// The cars you can own: the garage next to the hideout, buying one, getting in, the parts that move, and getting out again.
using System;
using System.Linq;
using DeadSix;
using UnityEngine;
using UnityEngine.InputSystem;

static partial class Program
{
    static CarForSale ForSale(string id) => UnityEngine.Object.FindObjectsByType<CarForSale>(FindObjectsInactive.Exclude).FirstOrDefault(s => s.car.kind.id == id);
    static Car CarOf(string id) => UnityEngine.Object.FindObjectsByType<Car>(FindObjectsInactive.Exclude).FirstOrDefault(c => c.kind.id == id);
    static HomeSpot DoorTo(HomeSpot.What what) => UnityEngine.Object.FindObjectsByType<HomeSpot>(FindObjectsInactive.Exclude).FirstOrDefault(s => s.what == what);

    /// <summary>Stand at a car's driver's door, looking at its handle.</summary>
    static void AtDoor(Car car)
    {
        var p = Only<Player>();
        p.move.Teleport(car.transform.TransformPoint(-car.kind.size.x / 2f - 0.7f, 0.05f, 0f), 0f);
        for (var i = 0; i < 2; i++)
        {
            Mini.Frame(Frame);
            Turn(car.Dot);
        }
    }

    static string Says(Player p) => Usable.InReach(p)?.Prompt(p) ?? "";

    /// <summary>In a raid: the dealership has a car on each podium, and what you buy there waits in your garage.</summary>
    static void Showroom()
    {
        var p = Only<Player>();
        var all = UnityEngine.Object.FindObjectsByType<CarForSale>(FindObjectsInactive.Exclude);
        Expect(all.Length == 6 && CarKind.All.All(k => all.Count(s => s.car.kind == k) == 2), $"six cars for sale: {all.Length}");
        var shop = CityMap.Now.places.First(x => x.name == "dealership");
        foreach (var s in all)
        {
            var at = s.transform.position;
            Expect((at - shop.at).magnitude < 25f && Mathf.Abs(at.y - 0.36f) < 0.02f, $"the {s.car.kind.name} stands on its podium: {at}");
            Expect(!UnityEngine.AI.NavMesh.SamplePosition(at, out _, 0.3f, UnityEngine.AI.NavMesh.AllAreas), "and nobody walks through it");
            Expect(Physics.Raycast(at + Vector3.up * 3f, Vector3.down, out var top, 5f) && top.point.y > at.y + 1f, "it's solid");
        }
        var sale = all.First(s => s.car.kind.id == "kaze");
        var had = Profile.Me.cash;
        AtDoor(sale.car);
        Expect(Usable.InReach(p) == sale && Says(p).Contains("You have"), "you can't afford it: " + Says(p));
        Profile.Me.cash = 50000;
        Mini.Frame(Frame);
        Press(Key.E);
        Expect(Says(p).StartsWith("Press E again"), "it asks once more: " + Says(p));
        Press(Key.E);
        Wait(0.1f);
        Expect(Profile.Me.Owns("kaze") && Profile.Me.cash == 5000 && Says(p).Contains("in your garage"), "bought: " + Says(p));
        Profile.Me.cars = new string[0];
        Profile.Me.cash = had;
    }

    static void Cars()
    {
        FreshHome("cars");
        Garage.sells = true;                                    // off in the game: the dealership sells them (Showroom)
        StartHome();
        Click("Got it");
        Wait(0.2f);
        var p = Only<Player>();
        Expect(!CarOf("falke"), "from the hideout the garage isn't there");
        var spot = DoorTo(HomeSpot.What.Garage);
        GoTo(spot, 1.2f);
        Expect(Usable.InReach(p) == spot, "you can reach the door to the garage");
        var before = p.transform.position;
        Press(Key.E);
        Wait(0.3f);
        Expect(p.transform.position.x > 50f && p.transform.position.y > -0.2f, $"you're in the garage: {p.transform.position}");
        foreach (var k in CarKind.All)
            Expect(ForSale(k.id) && !CarOf(k.id).open, $"the {k.name} is for sale");

        // every model has its parts where Car needs them
        foreach (var k in CarKind.All)
        {
            var c = CarOf(k.id);
            var size = Looks.Size(c.transform, Looks.Part(c.transform, "Body"));
            Expect(Mathf.Abs(size.size.z - 0.56f - k.size.z) < 0.12f && size.size.y - k.size.y > -0.2f && size.size.y - k.size.y < (k.id == "falke" ? 0.5f : 0.2f), $"{k.id} is as big as it should be, with the shade around it and the aerial on the Falke: {size.size}");
            foreach (var (name, left, front) in new[] { ("Wheel_FL", true, true), ("Wheel_FR", false, true), ("Wheel_RL", true, false), ("Wheel_RR", false, false), ("Door_FL", true, true), ("Door_FR", false, true) })
            {
                var at = Looks.Part(c.transform, name).localPosition;
                Expect(at.x < 0f == left && at.z > 0f == front, $"{k.id}: {name} at {at}");
            }
            var eyes = Looks.Part(c.transform, "Driver").localPosition;
            Expect(eyes.x < -0.2f && eyes.y > k.belt && eyes.y < k.size.y - 0.1f, $"{k.id}: the driver sits on the left: {eyes}");
            Expect(Looks.Part(c.transform, "Steering").forward.y < -0.1f, $"{k.id}: the steering column goes down and away from you");
        }

        // not enough money, then enough
        var falke = CarOf("falke");
        AtDoor(falke);
        Expect(Says(p).Contains("You have"), "you can't afford it: " + Says(p));
        Press(Key.E);
        Press(Key.E);
        Expect(!Profile.Me.Owns("falke") && Profile.Me.cash == 2500, "and don't get it");
        Profile.Me.cash = 40000;
        Mini.Frame(Frame);
        Expect(Says(p).StartsWith("Press E to buy"), "now you can: " + Says(p));
        Press(Key.E);
        Expect(!Profile.Me.Owns("falke") && Says(p).StartsWith("Press E again"), "it asks once more: " + Says(p));
        Press(Key.E);
        Wait(0.1f);
        Expect(Profile.Me.Owns("falke") && Profile.Me.cash == 5000 && falke.open, "it's yours");
        Expect(!ForSale("falke") && ForSale("kaze"), "and no longer for sale");

        // in, around, out
        AtDoor(falke);
        Expect(Says(p).StartsWith("Press E to get in"), "you can get in: " + Says(p));
        Press(Key.E);
        Expect(Car.Mine == falke, "you're getting in");
        Wait(0.35f);
        Expect(Quaternion.Angle(Looks.Part(falke.transform, "Door_FL").localRotation, Quaternion.identity) > 30f, "through an open door");
        var tail = Looks.Part(falke.transform, "Door_FL").TransformPoint(0, 0, -1f);
        Expect(falke.transform.InverseTransformPoint(tail).x < -1.2f, "which opens outward");
        Wait(1.5f);
        var seat = Looks.Part(falke.transform, "Driver").position;
        Expect((p.head.position - seat).magnitude < 0.08f, $"you're in the driver's seat: {p.head.position} {seat}");
        Expect(Says(p) == "Press E to get out", "it says how to get out: " + Says(p));
        Expect(Quaternion.Angle(Looks.Part(falke.transform, "Door_FL").localRotation, Quaternion.identity) < 1f, "the door is shut again");
        Press(Key.Tab);
        Expect(!Only<BagScreen>(), "no stash in the car");
        Keyboard.current[Key.D].Set(true);
        Wait(0.6f);
        Expect(Looks.Part(falke.transform, "Wheel_FL").forward.x > 0.3f, "D turns the front wheels to the right");
        Expect((p.head.position - seat).magnitude < 0.08f, "and you stay where you are");
        Keyboard.current[Key.D].Set(false);
        falke.transform.position += Vector3.forward * 0.5f;
        Wait(0.1f);
        Expect((p.head.position - seat - Vector3.forward * 0.5f).magnitude < 0.08f, "when the car moves, you go along");
        falke.transform.position -= Vector3.forward * 0.5f;
        Wait(0.6f);
        Press(Key.E);
        Wait(1.6f);
        Expect(!Car.Mine && !p.move.seat, "you're out");
        var beside = falke.transform.InverseTransformPoint(p.transform.position);
        Expect(beside.x < -1.1f && p.transform.position.y > -0.2f && p.transform.position.y < 0.4f, $"next to your door: {beside}");

        // back home, and the next time you play
        GoTo(DoorTo(HomeSpot.What.Hideout), 1.2f);
        Press(Key.E);
        Wait(0.2f);
        Expect((p.transform.position - before).magnitude < 1f, $"back where you came from: {p.transform.position}");
        Profile.Forget();
        StartHome();
        if (!Controls.enabled)
            Click("Got it");
        Expect(Profile.Me.Owns("falke") && !Profile.Me.Owns("kaze"), "you still have it the next time");
        p = Only<Player>();
        GoTo(DoorTo(HomeSpot.What.Garage), 1.2f);
        Expect(Usable.InReach(p) is HomeSpot, "the door is there again");
        Press(Key.E);
        Wait(0.2f);
        Expect(CarOf("falke"), "your car is there");
        Expect(CarOf("falke").open && !ForSale("falke") && ForSale("hoshi"), "and it stands in the garage");

        // on a stand somewhere, as a showroom would have it
        var stand = new GameObject("Stand").transform;
        stand.position = p.transform.position + new Vector3(0, 0, -30f);
        var sale = CarForSale.Put(stand, CarKind.Get("hoshi"));
        Profile.Me.cash = 100000;
        sale.Use(p);
        sale.Use(p);
        Expect(Profile.Me.Owns("hoshi") && !sale.car.open && sale.Prompt(p).Contains("in your garage"), "bought off a stand, it's in your garage and the one there stays shut");
        Mini.Frame(Frame);
    }
}
