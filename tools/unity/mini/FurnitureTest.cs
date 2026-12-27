// Moving, copying and deleting furniture of The Trenches in the editor, and a raid with what was changed.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DeadSix;
using DeadSix.Editing;
using UnityEngine;

static partial class Program
{
    static void Run(IEnumerator all)
    {
        while (all.MoveNext()) { }
    }

    static FurniturePiece[] Pieces => UnityEngine.Object.FindObjectsByType<FurniturePiece>(FindObjectsInactive.Include).Where(p => p.id != "").ToArray();
    static FurnitureChanges Saved
    {
        get
        {
            FurnitureEditor.Save();
            return FurnitureChanges.Read();
        }
    }

    static void Furniture()
    {
        // a project of its own: this writes a file
        var folder = Path.Combine(Path.GetTempPath(), "mini-furniture-" + Environment.ProcessId);
        Directory.CreateDirectory(Path.Combine(folder, "Assets/Resources/City"));
        foreach (var part in Directory.GetDirectories("Assets").Select(Path.GetFullPath).Where(d => !d.EndsWith("Resources")))
            Directory.CreateSymbolicLink(Path.Combine(folder, "Assets", Path.GetFileName(part)), part);
        Environment.CurrentDirectory = folder;

        var packed = Resources.Load<TextAsset>("City/city").bytes;
        int Corners(CityFile f) => f.blocks.Sum(b => b.corners.Length);
        var plain = CityFile.Read(packed, true);
        var apart = CityFile.Read(packed, true, null, true);
        Console.WriteLine($"{plain.items.Count} pieces, {Corners(plain) / 1000} thousand corners, {Corners(apart) / 1000} without furniture, {plain.solids.Length} solid boxes, {apart.solids.Length} without");
        Expect(Corners(apart) < Corners(plain) && apart.solids.Length < plain.solids.Length, "the furniture can be left out");

        Application.isPlaying = false;
        var city = new GameObject("City").AddComponent<CityMap>();
        Run(city.Load());
        Run(FurnitureEditor.Show(city));
        FurnitureEditor.Draw(Vector3.zero);
        Expect(FurnitureEditor.Ready && Pieces.Length == plain.items.Count(t => !t.spare), $"every piece has an object: {Pieces.Length}");
        Expect(Saved.all.Count == 0 && !File.Exists(FurnitureChanges.File), "nothing was changed, so there's nothing to save");
        var other = apart.items.Where(t => t.things.Count > 0 && plain.RoomAt(t.was.MultiplyPoint3x4(Vector3.zero) + Vector3.up * 0.3f) != RoomOf(apart, t)).ToArray();
        Console.WriteLine($"{other.Length} pieces would get another light: {string.Join(", ", other.Take(12).Select(t => t.id))}");

        // a counter with a till, moved and turned
        var till = Pieces.First(p => p.holds == "register" && Pieces.Any(c => c.id.StartsWith("counter") && FurnitureEditor.On(c.gameObject).Contains(p.gameObject)));
        var counter = Pieces.First(c => c.id.StartsWith("counter") && FurnitureEditor.On(c.gameObject).Contains(till.gameObject)).transform;
        Expect(till.GetComponent<MeshFilter>().sharedMesh, "the till can be seen, and clicked");
        // a first aid kit and the bench under it are two things
        var bench = Pieces.First(c => c.id.StartsWith("low_bench") && FurnitureEditor.On(c.gameObject).Any(o => o.GetComponent<FurniturePiece>().holds == "medical"));
        var kit = FurnitureEditor.On(bench.gameObject).Single().transform;
        var (kitAt, benchAt) = (kit.position, bench.transform.position);
        bench.transform.position += Vector3.right;
        Expect(kit.position == kitAt, "the kit stays when the bench moves");
        kit.position += Vector3.up;
        Expect(bench.transform.position == benchAt + Vector3.right, "and the bench when the kit moves");
        (kit.position, bench.transform.position) = (kitAt, benchAt);
        Expect(Saved.all.Count == 0, "put back by hand is the same as never moved");
        var tillWas = till.transform.position;
        var counterWas = counter.position;
        counter.position += new Vector3(0.6f, 0f, 0.3f);
        till.transform.position += new Vector3(0.6f, 0f, 0.3f);
        counter.rotation = Quaternion.Euler(0, 90, 0) * counter.rotation;
        var tillAt = till.transform.position;
        // a shelf with loot, copied; and one deleted
        var full = Pieces.Where(p => p.holds == "groceries" && p.lootable).ToArray();
        var shelf = city.file.items.First(t => t.id == full[0].id);
        var copied = FurnitureEditor.Make(shelf, shelf.now, full[0].transform.parent);          // Ctrl+D
        copied.lootable = copied.first = true;
        copied.transform.position = full[0].transform.position + Vector3.up * 0.01f + Vector3.forward * 0.8f;
        var goneAt = full[1].transform.position;
        UnityEngine.Object.DestroyImmediate(full[1].gameObject);
        full[2].lootable = false;
        // a desk, twice as wide
        var desk = Pieces.First(p => p.id.StartsWith("desk@"));
        desk.transform.localScale = new Vector3(2, 1, 1);
        var (tillId, offId) = (till.id, full[2].id);
        var deskId = desk.id;
        // ramps, which stand nowhere until you add them: two on end with a platform, and one that's turned and twice as high
        CityFile.Item New(string model) => FurnitureEditor.Models.Single(t => t.model == model);
        Expect(FurnitureEditor.Models.Count(t => t.model.StartsWith("ramp_")) == 8 && Pieces.All(p => !p.id.StartsWith("ramp_")), "there are ramps to add, and none in the city");
        var street = new Vector3(79f, 0.15f, 192f);
        Transform Ramp(string model, Vector3 at)
        {
            var t = FurnitureEditor.Make(New(model), Matrix4x4.TRS(at, Quaternion.identity, Vector3.one), full[0].transform.parent).transform;
            Expect(t.GetComponent<MeshFilter>().sharedMesh && t.GetComponents<MeshCollider>().Length > 0, model + " can be seen and stood on");
            return t;
        }
        var ramps = new[]
        {
            Ramp("ramp_steel_0_to_3m", street), Ramp("ramp_steel_3_to_6m", street + Vector3.back * 12f), Ramp("ramp_deck_6m", street + Vector3.back * 20f),
            Ramp("ramp_concrete_3m", new Vector3(66f, 0.15f, 172f)),
        };
        ramps[3].rotation = Quaternion.Euler(0, 90, 0);
        ramps[3].localScale = new Vector3(1, 2, 1);
        // your own thing, dropped into the furniture by accident
        var mine = new GameObject("My own lamp");
        mine.transform.SetParent(counter, true);

        var saved = Saved.all;
        foreach (var c in saved)
            Console.WriteLine($"  {c.what} {c.id} to {c.at}, search {c.search}");
        int Of(string what) => saved.Count(c => c.what == what);
        Expect(Of("added") == 1 + ramps.Length && Of("removed") == 1, "one added, one deleted");
        Expect(saved.Any(c => c.id == tillId) && saved.Any(c => c.id == offId && c.search == 0), "the till and the shelf that's off are in there");
        Expect(mine && !mine.transform.parent, "your own thing was taken out of the furniture");
        FurnitureEditor.Hide();
        Expect(Pieces.Length == 0 && mine, "the furniture goes, your own things stay");

        // open it again: it's as you left it
        Run(city.Load());
        Run(FurnitureEditor.Show(city));
        Expect(Pieces.Length == plain.items.Count(t => !t.spare) + ramps.Length, $"one more and one less: {Pieces.Length}");
        Expect(Pieces.Any(p => p.holds == "register" && Vector3.Distance(p.transform.position, tillAt) < 0.01f), "the till is where it was left");
        var before = File.ReadAllText(FurnitureChanges.File);
        FurnitureEditor.Save();
        Expect(File.ReadAllText(FurnitureChanges.File) == before || Saved.all.Count == saved.Count, "saving again changes nothing");
        foreach (var p in Pieces)
            UnityEngine.Object.DestroyImmediate(p.gameObject);
        FurnitureEditor.Save();
        Expect(FurnitureChanges.Read().all.Count == saved.Count, "everything gone at once isn't saved");
        FurnitureEditor.Hide();
        UnityEngine.Object.DestroyImmediate(city.gameObject);
        Application.isPlaying = true;

        // what the game makes of it
        var now = CityFile.Read(packed, true, FurnitureChanges.Read());
        Expect(now.solids.Length == plain.solids.Length && now.hulls.Length > plain.hulls.Length + ramps.Length, $"one shelf more to bump into, one less: {now.solids.Length}");
        Expect(now.added == 1 && now.loot.Length == plain.loot.Length + 1, "the copy has loot too");
        var nowApart = CityFile.Read(packed, true, FurnitureChanges.Read(), true);
        float Wide(CityFile f) => f.SolidsOf(f.items.First(t => t.id == deskId)).Single().size.x;
        Expect(Mathf.Abs(Wide(nowApart) - 2f * Wide(apart)) < 0.01f, "the desk is twice as wide to bump into");
        // the city got another piece in that place: what you moved is still there
        var lost = FurnitureChanges.Read();
        foreach (var c in lost.all)
            c.id = c.Model + "@somewhere else";
        var later = CityFile.Read(packed, true, lost);
        Expect(later.items.Count(t => t.copy) == saved.Count - 1, "changes to things that are gone from the city become things of their own");
        File.WriteAllText(FurnitureChanges.File, "{ broken");
        Expect(FurnitureChanges.Read() == null, "a broken file is noticed");
        UnityEngine.Debug.Errors--;                                     // it says so, and that's right
        File.WriteAllText(FurnitureChanges.File, before);

        foreach (var old in new[] { false, true })
        {
            oldCity = old;
            FreshHome("furniture" + old);
            StartHome();
            Click("Got it");
            GoIntoTheCity();
            bool Has(string kind, Vector3 at) => Boxes.Values.Any(b => b.kind == kind && Vector3.Distance(b.transform.position, at) < 0.15f);
            Expect(Has("register", tillAt) && !Has("register", tillWas), $"the till moved (old scene: {old})");
            Expect(!Has("groceries", goneAt) && !Has("groceries", saved.First(c => c.search == 0).at), "nothing to find where the shelf was deleted or turned off");
            Expect(Has("groceries", saved.First(c => c.what == "added").at), "you can search the new shelf");
            Expect(!Boxes.Values.GroupBy(b => (b.kind, Mathf.RoundToInt(b.transform.position.x * 5f), Mathf.RoundToInt(b.transform.position.y * 5f), Mathf.RoundToInt(b.transform.position.z * 5f))).Any(g => g.Count() > 1), "nothing is there twice");
            // every shelf that can be searched looks empty when everything is taken, and full when something is put back
            var stocked = new[] { "liquor", "drinks", "groceries", "medicine", "jewelry", "clothes", "electronics", "guns" };
            int Drawn() => UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include).Select(m => m.sharedMesh).Where(m => m && m.name.StartsWith("City ")).Sum(m => m.kept.Count(i => i != 0));
            // (the fridges in kitchens have a closed door)
            bool Closed(LootBox b) => CityMap.Now.file.items.Any(t => t.model == "home_fridge" && Vector3.Distance(t.now.MultiplyPoint3x4(Vector3.zero), b.transform.position) < 0.1f);
            var shelves = Boxes.Values.Where(b => b.bare && stocked.Contains(b.kind) && !Closed(b)).ToArray();
            var nothing = shelves.Where(b => !CityMap.Now.ShowGoods(b.kind, b.transform.position, !b.empty)).ToArray();
            Expect(nothing.Length == 0, $"every shelf has goods on it that can go: {nothing.Length} of {shelves.Length} don't, such as {string.Join(", ", nothing.Take(5).Select(b => b.kind + b.transform.position))}");
            foreach (var kind in shelves.Where(b => !b.empty).GroupBy(b => b.kind))
            {
                var (one, at) = (kind.First(), Drawn());
                one.empty = true;
                var left = Drawn();
                one.empty = true;
                Expect(left < at && Drawn() == left, $"the {kind.Key} shelf is empty: {(at - left) / 3} triangles less");
                one.empty = false;
                Expect(Drawn() == at, $"and full again ({kind.Key})");
            }
            // a file cabinet is closed until it's empty, and then its drawers hang open: one of three ways
            var ways = new HashSet<int>();
            foreach (var b in Boxes.Values.Where(b => b.bare && b.kind == "drawers" && !b.empty).ToArray())
            {
                var at = Drawn();
                b.empty = true;
                var more = Drawn() - at;
                ways.Add(more);
                b.empty = false;
                if (more < 1000 || Drawn() != at)
                    Expect(false, $"the file cabinet at {b.transform.position} opens and closes: {more / 3} triangles more, {Drawn() - at} left");
            }
            Expect(ways.Count == 3, $"file cabinets stand open in three ways: {string.Join(", ", ways.Select(w => w / 3))} triangles more");
            var middle = saved.First(c => c.id.StartsWith("counter")).at;
            Expect(Physics.Raycast(middle + Vector3.up * 1.7f, Vector3.down, out var hit, 1.2f) && hit.point.y > middle.y + 0.5f, "you bump into the counter where it is now");
            Expect(!UnityEngine.AI.NavMesh.SamplePosition(middle, out var walk, 0.2f, UnityEngine.AI.NavMesh.AllAreas), "and computer players walk around it");
            // up both ramps, onto the platform, the way you walk
            var p = Only<Player>();
            p.move.Teleport(street + new Vector3(0.5f, 0.1f, 7f), 180f);
            var body = p.GetComponent<CharacterController>();
            for (var i = 0; i < 280; i++)
                body.Move(new Vector3(0f, -0.06f, -0.1f));
            Console.WriteLine($"up the ramps: {p.transform.position}");
            Expect(p.transform.position.y > 6.1f && p.transform.position.y < 6.4f, "you can walk up the ramps");
            for (var i = 0; i < 60; i++)
                body.Move(new Vector3(0f, -0.06f, 0.1f));
            for (var i = 0; i < 60; i++)
                body.Move(new Vector3(-0.1f, -0.06f, 0f));
            Expect(p.transform.position.x > street.x - 2.1f, $"the rail keeps you on it: {p.transform.position}");
            Expect(Physics.Raycast(new Vector3(66f, 12f, 172f), Vector3.down, out var top, 12f) && Mathf.Abs(top.point.y - 3.15f) < 0.1f, $"the other one is twice as high: {top.point}");
            Expect(Pieces.Length == 0, "none of the editor's things are in the game");
            Console.WriteLine($"{Boxes.Count} to search");
        }
    }

    static int RoomOf(CityFile f, CityFile.Item t)
    {
        var thing = Inside<Array>(f, "things").GetValue(t.things[0]);
        return (int)thing.GetType().GetField("room").GetValue(thing);
    }
}
