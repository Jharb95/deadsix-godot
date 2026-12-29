// The hidden hatches in the ground of The Trenches.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DeadSix;
using UnityEngine;
using UnityEngine.InputSystem;

static partial class Program
{
    static LootBox[] Hatches => Boxes.Values.Where(b => b.IsHatch).OrderBy(b => b.id).ToArray();

    static void Alone(string name)
    {
        FreshHome(name);
        StartHome();
        Click("Got it");
        GoIntoTheCity("squad", false);
        foreach (var f in raid.fighters)
            f.shield = 1e9f;
        typeof(RaidGame).GetField("frozen", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(raid, true);
    }

    /// <summary>How many shapes the small map draws for hatches now.</summary>
    static int HatchOnMap()
    {
        // it's a picture now (Resources/Raid/map_hatch.png), not drawn from shapes: count the ones the map shows this frame
        var map = raid.Map;
        var used = Inside<HashSet<object>>(map, "used");
        used.Clear();
        typeof(RaidGame).GetMethod("MarkHatches", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(raid, new object[] { map });
        var signs = Inside<Dictionary<object, UnityEngine.UI.Graphic>>(map, "signs");
        return used.Count(u => signs[u] is UnityEngine.UI.RawImage i && i.texture && i.texture.name == "map_hatch" && i.color.a > 0f);
    }

    static void HatchAlone()
    {
        Alone("hatch");
        var p = Only<Player>();
        var world = 1 << Layers.World;
        Expect(Hatches.Length == Hatch.places.Length, $"all of them are there: {Hatches.Length}");
        foreach (var h in Hatches)
        {
            // flat ground under it, room in front for the door that lands there, a wall behind it, nothing above
            Vector3 On(float x, float z) => h.transform.TransformPoint(new Vector3(x, 0, z));
            float Ground(Vector3 at) => Physics.Raycast(new Vector3(at.x, 45f, at.z), Vector3.down, out var hit, 60f, world) ? hit.point.y : 99f;
            for (var x = -0.8f; x <= 0.81f; x += 0.2f)
                for (var z = -0.9f; z <= 0.91f; z += 0.2f)
                    Expect(Mathf.Abs(Ground(On(x, z)) - h.transform.position.y) < 0.005f, $"flat at {h.transform.position} {x} {z}: {Ground(On(x, z))}");
            for (var x = -1.6f; x <= 1.61f; x += 0.4f)
                for (var z = -0.8f; z <= 2.9f; z += 0.4f)
                    Expect(Mathf.Abs(Ground(On(x, z)) - h.transform.position.y) < 0.06f, $"room at {h.transform.position} {x} {z}");
            Expect(raid.exits.All(e => Vector3.Distance(e.transform.position, h.transform.position) > 40f), "not next to a normal exit");
            Expect(UnityEngine.AI.NavMesh.SamplePosition(h.Front, out var stand, 0.6f, -1), "you can stand there");
            GoTo(h);
            Expect(Usable.InReach(p) == h && raid.PromptFor(h) == "Escape hatch: locked. You need C4", $"you can reach it: {Usable.InReach(p)} {raid.PromptFor(h)}");
        }
        var b = Hatches[0];
        // the small map shows it from 40 metres on, the big map and the list of exits never
        Vector3 Off(float far) => b.transform.position + Vector3.forward * far;
        foreach (var (far, seen) in new[] { (60f, false), (41f, false), (30f, true), (5f, true) })
        {
            p.move.Teleport(Off(far) + Vector3.up * 0.1f, 0f);
            p.move.Fly(true);
            Mini.Frame(Frame);
            p.transform.position = Off(far);
            Mini.Frame(Frame);
            Expect(HatchOnMap() > 0 == seen, $"on the small map at {far} m: {HatchOnMap()}");
        }
        p.move.Fly(false);
        Press(Key.M);
        Wait(0.2f);
        Expect(raid.exits.Count == 3 && !UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Exclude).Any(t => t.text.ToLowerInvariant().Contains("hatch")), "the big map says nothing about it");
        Press(Key.M);
        Wait(0.2f);
        // without C4 nothing happens
        GoTo(b);
        Press(Key.E);
        Wait(3.5f);
        Expect(!b.Drilling && !b.open, "it stays shut");
        p.move.Teleport(b.transform.position + Vector3.up * 0.05f, 0f);
        Wait(1f);
        Expect(raid.how == "", "you can walk over it while it's shut");
        raid.kit.Add(Stack.Of("c4"));
        raid.kit.Add(Stack.Of("gold", 2));
        var worth = Items.Total(raid.kit.Everything) - Items.Total(new List<Stack> { Stack.Of("c4") });
        GoTo(b);
        Expect(raid.PromptFor(b) == "Press E to plant your C4 on the escape hatch", raid.PromptFor(b));
        Press(Key.E);
        Until("it's planted", () => b.Drilling, 6f);
        var left = b.drilled - Time.time;
        Expect(left is > 4f and <= Locks.HatchFuse && raid.kit.Count("c4") == 0, $"it goes off soon: {left}");
        Expect(!Mine.Is(Raider.Wanted), "nobody is after you for it");
        p.move.Teleport(b.transform.position + b.transform.forward * 12f + Vector3.up * 0.05f, 180f);
        Until("it's open", () => b.open, 6f);
        Expect(p.vitals.alive && raid.callAt == null, "you stood back, and no alarm rings");
        Wait(3f);
        foreach (var door in b.GetComponentsInChildren<Transform>().Where(t => t.name == "Door" && t.gameObject.activeSelf))
        {
            var box = Looks.Size(door, b.transform);
            Console.WriteLine($"a door lies at {box.center}, {box.size}, lowest {box.min.y:0.000}");
            Expect(box.min.y > -0.05f && box.max.y < 0.5f && box.center.magnitude > 0.7f, "the doors lie beside the hole");
            Expect(box.min.x > 0.45f || box.min.z > 0.6f, $"and not over it: {box.min}");
        }
        // hands up, or in a car, you don't fall in
        GoTo(b);
        Expect(Usable.InReach(p) == b && raid.PromptFor(b) == "Press E to climb down and get out", raid.PromptFor(b));
        var clock = Time.time;
        Press(Key.E);
        Until("you're out", () => raid.how != "", 3f);
        Console.WriteLine($"out after {Time.time - clock:0.00} s");
        Expect(raid.how == "left" && raid.byWhom == "Escape hatch" && Time.time - clock < 1.2f, $"through the hatch: {raid.how} {raid.byWhom}");
        Wait(1f);
        GoHome();
        Expect(Mathf.Abs(Items.Total(Profile.Me.kit.Everything) - worth) < 50 && Profile.Me.stats.escaped == 1 && !Profile.Me.inRaid, $"with everything: {worth}, {Items.Total(Profile.Me.kit.Everything)}");

        // again, straight in: by walking, and a cop can't
        GoIntoTheCity("squad", false);
        b = Hatches[1];
        typeof(RaidGame).GetMethod("Tell", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { new Msg("open").Put(b.id) });
        Until("it's open", () => b.open, 2f);
        Wait(2.6f);
        p = Only<Player>();
        p.vitals.god = true;
        p.move.Teleport(b.transform.position + b.transform.forward * 1.8f + Vector3.up * 0.05f, b.transform.eulerAngles.y + 180f);
        Wait(0.3f);
        Expect(raid.how == "", "not yet");
        Hold(Key.W, true);
        Until("you walked into it", () => raid.how != "", 3f);
        Hold(Key.W, false);
        Expect(raid.how == "left", raid.how);
        GoHome();

        GoIntoTheCity("cop");
        b = Hatches[2];
        typeof(RaidGame).GetMethod("Tell", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { new Msg("open").Put(b.id) });
        Until("it's open", () => b.open, 2f);
        p = Only<Player>();
        p.vitals.god = true;
        p.move.Teleport(b.transform.position + Vector3.up * 0.05f, 0f);
        Wait(2f);
        Expect(raid.how == "" && raid.PromptFor(b) == "" && HatchOnMap() == 0, "it's nothing for the police");
    }

    static void HatchPictures(string folder)
    {
        Alone("hatch-pictures");
        var b = Hatches[0];
        var p = Only<Player>();
        p.vitals.god = true;
        var at = b.transform;
        Vector3 On(float x, float y, float z) => at.TransformPoint(new Vector3(x, y, z));
        void Shoot(string name) => Picture.Write($"{folder}/{name}.json", On(1.3f, 1.65f, 3.6f), On(-0.1f, 0f, 0.4f), 60f);
        GoTo(b);
        Wait(1f);
        Shoot("0_shut");
        Picture.Write($"{folder}/9_screen_far.json");
        raid.kit.Add(Stack.Of("c4"));
        Wait(0.2f);
        Picture.Write($"{folder}/9_screen.json");
        Press(Key.E);
        Until("planted", () => b.Drilling, 6f);
        Wait(2f);
        Shoot("1_planted");
        p.move.Teleport(On(0, 0.05f, 12f), 180f);
        Until("it goes off", () => b.open, 8f);
        var past = 0f;
        foreach (var t in new[] { 0.05f, 0.15f, 0.3f, 0.6f, 0.9f, 1.3f, 3f, 14f })
        {
            Wait(t - past);
            past = t;
            Shoot($"2_after_{t:00.00}");
        }
        Picture.Write($"{folder}/3_down.json", On(0.2f, 1.6f, 1.0f), On(0f, 0f, 0.05f), 70f);
        GoTo(b);
        Wait(0.5f);
        Picture.Write($"{folder}/9_screen_open.json");
        var eye = On(1.3f, 1.65f, 3.6f);
        var to = On(-0.1f, 0f, 0.4f) - eye;
        Console.WriteLine(FormattableString.Invariant($"VIEW {eye.x} {eye.y} {eye.z} {Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg} {Mathf.Asin(to.normalized.y) * Mathf.Rad2Deg}"));
    }
}
