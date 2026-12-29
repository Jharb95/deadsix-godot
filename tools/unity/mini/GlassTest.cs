// Windows that are shot out: `mini.dll glass` goes into a raid and tries them, `mini.dll glass-picture FOLDER` writes down what a bullet hole looks like.
using System;
using System.IO;
using System.Linq;
using DeadSix;
using UnityEngine;

static partial class Program
{
    static void GlassAlone()
    {
        FreshHome("glass");
        StartHome();
        Click("Got it");
        GoIntoTheCity();
        foreach (var f in raid.fighters)
            f.shield = 1e9f;
        Glass();
        Console.WriteLine("glass: fine");
    }

    /// <summary>The first bullet cracks a pane, the second brings it down; people can't walk through it; the bank's outside windows stay shut.</summary>
    static void Glass()
    {
        var city = CityMap.Now;
        var bank = city.bank;
        var p = Only<Player>();
        var god = p.vitals.god;
        p.vitals.god = true;
        var back = bank.Front.inverse;
        var panes = city.panes;
        Console.WriteLine($"panes: {panes.Count}, {panes.Count(q => bank.Inside(q.Middle))} of them in the bank; widths {panes.Min(q => q.size.x):0.00} to {panes.Max(q => q.size.x):0.00}, heights {panes.Min(q => q.size.y):0.00} to {panes.Max(q => q.size.y):0.00}");
        foreach (var g in panes.GroupBy(q => $"{q.size.x:0.0} x {q.size.y:0.0}").OrderByDescending(g => g.Count()).Take(6))
            Console.WriteLine($"  {g.Count()} of {g.Key}, {g.Min(z => z.Middle.y):0.0} to {g.Max(z => z.Middle.y):0.0} up");
        Expect(panes.Count > 40, "there are windows to shoot out");
        // none in the bank's outside walls, on any floor
        foreach (var q in panes)
        {
            var at = back.MultiplyPoint3x4(q.Middle);
            Expect(!(at.y > -1f && Mathf.Abs(at.x) < 17.5f && at.z < 0.5f && at.z > -28.5f) || Mathf.Abs(at.x) < 16f && at.z < -1f && at.z > -27f, $"no pane in the bank's outside walls: {at}");
        }
        // the tellers: thirteen panes over the counter, with a frame that's solid
        var tellers = panes.Where(q => bank.Inside(q.Middle) && Mathf.Abs(q.size.x - 1.44f) < 0.02f && Mathf.Abs(q.size.y - 0.72f) < 0.02f).OrderBy(q => back.MultiplyPoint3x4(q.Middle).x).ToArray();
        Expect(tellers.Length == 13, $"thirteen teller windows: {tellers.Length}");
        var hall = bank.Front.MultiplyVector(Vector3.forward);                  // from the counter to the front doors
        var pane = tellers[6];
        var floor = bank.Place.y;
        Console.WriteLine($"a teller's pane: {back.MultiplyPoint3x4(pane.Middle)}, {pane.Middle.y - floor:0.00} above the floor");
        foreach (var x in new[] { -0.735f, 0.735f })
            Expect(Physics.Raycast(pane.Middle + pane.transform.right * x + hall * 1f, -hall, out var post, 1.2f, 1 << Layers.World) && Mathf.Abs(Vector3.Dot(post.point - pane.Middle, hall)) < 0.05f, "the posts of the frame are solid");
        Expect(Physics.Raycast(pane.Middle + Vector3.up * 0.385f + hall * 1f, -hall, out var bar, 1.2f, 1 << Layers.World) && Mathf.Abs(Vector3.Dot(bar.point - pane.Middle, hall)) < 0.05f, "and the bar over it");
        Expect(!Physics.Raycast(pane.Middle + hall * 1f, -hall, 1.2f, 1 << Layers.World), "eyes go through the glass");
        Expect(Physics.Raycast(pane.Middle + hall * 1f, -hall, out var glass, 1.2f, 1 << Layers.Glass) && glass.collider.GetComponent<Pane>() == pane, "but it's there");
        Expect(Physics.CheckSphere(pane.Middle, 0.3f, 1 << Layers.Glass), "and something as big as a head bumps into it");
        // shooting it
        var landed = new System.Collections.Generic.List<Vector3>();
        Action<Vector3> hear = landed.Add;
        p.guns.Landed += hear;
        var told = 0;
        var before = Pane.Told;
        Pane.Told = q => { told++; before?.Invoke(q); };
        p.move.Teleport(new Vector3(pane.Middle.x, floor + 0.05f, pane.Middle.z) + hall * 3f, 0f);
        Wait(0.3f);
        ShootAt(pane.Middle + Vector3.up * 0.1f);
        var pellets = p.guns.Current.stats.pellets;
        Console.WriteLine($"shot with the {p.guns.Current.stats.id}, {pellets} to a shot: state {pane.state}, landed {landed.Count}");
        Expect(pane.state == (pellets > 1 ? Pane.Gone : Pane.Cracked), $"the first bullet cracks it: {pane.state}");
        Expect(landed.Count > 0 && landed.All(at => Vector3.Dot(at - pane.Middle, hall) < -0.3f), "and goes on to what's behind it");
        if (pellets == 1)
        {
            Expect(pane.GetComponentsInChildren<MeshRenderer>().Length == 1 && Physics.CheckSphere(pane.Middle, 0.3f, 1 << Layers.Glass), "a hole with cracks is on it, and it still stands");
            ShootAt(pane.Middle - Vector3.up * 0.1f);
        }
        Expect(pane.state == Pane.Gone && !Physics.CheckSphere(pane.Middle, 0.3f, 1 << Layers.Glass), "the second brings it down");
        Expect(pane.GetComponentsInChildren<MeshRenderer>().Length == 0 && UnityEngine.Object.FindObjectsByType<GlassShards>(FindObjectsInactive.Exclude).Length > 0, "the cracks go with it, and shards fly");
        var shot = Time.time;                                           // at the latest: the pane came down during the shot before
        Expect(told == 2, $"the others are told each time: {told}");
        Expect(tellers.Count(q => q.state != Pane.Whole) == 1, "the panes next to it are whole");
        ShootAt(pane.Middle);
        Expect(told <= 2, "a pane that's gone isn't shot again");
        // the shards: there for two seconds after the last shot that could have brought it down, and then gone
        if (Time.time - shot < GlassShards.Stays - 0.5f)
        {
            Wait(GlassShards.Stays - 0.5f - (Time.time - shot));
            Expect(UnityEngine.Object.FindObjectsByType<GlassShards>(FindObjectsInactive.Exclude).Length > 0, "the shards are still there just before two seconds are over");
        }
        Wait(Mathf.Max(0f, GlassShards.Stays + 0.3f - (Time.time - shot)));
        Expect(UnityEngine.Object.FindObjectsByType<GlassShards>(FindObjectsInactive.Exclude).Length == 0, $"and gone after two seconds: {Time.time - shot:0.0} s");
        Wait(4f);
        // a window somewhere else: it had a solid sheet in its place, and now eyes and bullets go through
        var other = panes.Where(q => !bank.Inside(q.Middle) && q.size.x < 2.2f && q.size.y > 1f && q.Middle.y < 3f && q.state == Pane.Whole).OrderBy(q => (q.Middle - bank.Place).sqrMagnitude).First();
        var n = other.transform.forward;
        Console.WriteLine($"a window in town: {other.Middle}, {other.size}");
        Expect(!Physics.Linecast(other.Middle + n * 0.6f, other.Middle - n * 0.6f, 1 << Layers.World), "nothing solid in a window but its glass");
        Pane.Along(other.Middle + n * 2f, other.Middle - n * 2f);
        Expect(other.state == Pane.Cracked, "a bot's bullet cracks it");
        Pane.Along(other.Middle - n * 2f, other.Middle + n * 2f);
        Expect(other.state == Pane.Gone && told >= 4, "and the next one brings it down");
        // somebody who comes in now hears about both
        var world = (Msg)typeof(RaidGame).GetMethod("World", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(raid, null);
        Expect(world != null, "the world can be told");
        // the bank's own windows, from the street: bullets stop there
        landed.Clear();
        var street = bank.Place + hall * 9f + bank.Front.MultiplyVector(Vector3.right) * 8.3f;
        p.move.Teleport(street + Vector3.up * 0.05f, 0f);
        Wait(0.3f);
        var window = bank.Front.MultiplyPoint3x4(new Vector3(8.3f, 2.2f, 0f));
        ShootAt(window);
        Expect(landed.Count > 0 && landed.All(at => back.MultiplyPoint3x4(at).z > -0.6f), $"a bullet doesn't get into the bank through a window: {string.Join(" ", landed.Select(at => back.MultiplyPoint3x4(at)))}");
        p.guns.Landed -= hear;
        Pane.Told = before;
        p.vitals.god = god;
    }

    /// <summary>The two pictures of a bullet hole, as rows of numbers: red, green, blue and how solid, for every dot.</summary>
    static void GlassPictures(string folder)
    {
        Directory.CreateDirectory(folder);
        for (var i = 0; i < Looks.Cracks; i++)
        {
            var picture = (Texture2D)Looks.Crack(i).GetTexture(Shader.PropertyToID("_BaseMap"));
            var dots = (Color[])typeof(Texture2D).GetField("dots", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(picture);
            using var to = new BinaryWriter(File.Create(Path.Combine(folder, $"crack{i}.f32")));
            to.Write(picture.width);
            foreach (var d in dots)
            {
                to.Write(d.r); to.Write(d.g); to.Write(d.b); to.Write(d.a);
            }
            Console.WriteLine($"crack{i}: {picture.width} dots wide");
        }
    }
}
