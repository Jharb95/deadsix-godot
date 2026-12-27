// Downtown's things and what you bump into: the same as before, also after somebody moved, copied and deleted things.
using System;
using System.Collections.Generic;
using System.Linq;
using DeadSix;
using DeadSix.Editing;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

static partial class Program
{
    /// <summary>Downtown the way it was built before: what's solid in a group of its own.</summary>
    static DowntownBuilder.City OldDowntown()
    {
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Where(t => !t.parent).ToArray())
            Object.DestroyImmediate(t.gameObject);
        var city = DowntownBuilder.Read();
        DowntownBuilder.Models(city, DowntownBuilder.Group("Models"));
        DowntownBuilder.Boxes(city, DowntownBuilder.Group("Walls and floors"));
        DowntownBuilder.Solids(city, DowntownBuilder.Group(OwnShapes.Before));
        return city;
    }

    static GameObject Named(string model, int which) => Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include)
        .Where(f => AssetDatabase.GetAssetPath(f.sharedMesh).EndsWith($"/{model}.gltf")).Select(f => PrefabUtility.GetNearestPrefabInstanceRoot(f.gameObject)).ElementAt(which);

    static Transform Top(string name) => Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).First(t => !t.parent && t.name == name);

    /// <summary>Do you bump into something here? Looks from a metre and a half away on four sides.</summary>
    static bool Solid(Vector3 at) => new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back }
        .Any(w => Physics.Raycast(at + w * 1.5f, -w, out _, 1.5f, 1 << Layers.World));

    /// <summary>What a lot of rays hit, from above and level with your knees and your chest.</summary>
    static List<float> Feel()
    {
        var all = new List<float>();
        float Far(Vector3 from, Vector3 way) => Physics.Raycast(from, way, out var hit, 100f, 1 << Layers.World) ? hit.distance : -1f;
        for (var x = -40.3f; x < 41f; x += 0.77f)
            for (var z = -40.1f; z < 41f; z += 0.77f)
                all.Add(Far(new Vector3(x, 50, z), Vector3.down));
        for (var a = -40.2f; a < 41f; a += 0.31f)
            foreach (var y in new[] { 0.4f, 1.3f })
                foreach (var start in new[] { -44f, -9f, 0f, 9f, 24f })
                {
                    all.Add(Far(new Vector3(start, y, a), Vector3.right));
                    all.Add(Far(new Vector3(a, y, start), Vector3.forward));
                }
        return all;
    }

    static readonly string[] small =
    {
        "Prop_Bollard", "Prop_Drain", "Prop_ManholeCover", "TrafficCone_1", "TrafficCone_2", "TrashBag_1", "TrashBag_2", "CinderBlock", "Pallet", "Pallet_Broken",
    };

    static bool IsSmall(Collider c)
    {
        var look = c.GetComponentInChildren<MeshFilter>();
        return look && small.Any(s => AssetDatabase.GetAssetPath(look.sharedMesh).EndsWith($"/{s}.gltf"));
    }

    /// <summary>Zombies get from everywhere they come from to the middle and to everything you can buy.</summary>
    static void FindTheWay(DowntownBuilder.City city)
    {
        NavMeshBuilder.BuildNavMeshData(new NavMeshBuildSettings { agentRadius = 0.4f }, null, default, default, default);
        Vector3 At(DowntownBuilder.Thing t) => Axes.Flip(DowntownBuilder.Three(t.at));
        var start = At(city.spots.First(s => s.name == "PlayerStart"));
        var ways = 0;
        foreach (var from in city.spots.Where(s => s.name == "zombie"))
        {
            var path = new NavMeshPath();
            Expect(NavMesh.SamplePosition(At(from), out var a, 1f, NavMesh.AllAreas) && NavMesh.SamplePosition(start, out var b, 1f, NavMesh.AllAreas) &&
                NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete, $"zombies get in from {At(from)}");
            ways++;
        }
        foreach (var to in city.spots.Where(s => s.name != "zombie" && s.name != "PlayerStart"))
        {
            var path = new NavMeshPath();
            Expect(NavMesh.SamplePosition(start, out var a, 1f, NavMesh.AllAreas) && NavMesh.SamplePosition(new Vector3(At(to).x, 0.15f, At(to).z), out var b, 2f, NavMesh.AllAreas) &&
                NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete, $"zombies get to the {to.name} {to.what}");
            ways++;
        }
        Console.WriteLine($"{ways} ways through the map");
    }

    static void Downtown()
    {
        // nobody changed anything: it feels exactly the same
        var city = OldDowntown();
        var before = Feel();
        var loose = Object.FindObjectsByType<Collider>(FindObjectsInactive.Include).Length;
        Expect(OwnShapes.Give(city), "there was something to do");
        var after = Feel();
        // the small things weren't solid then, so a ray may stop sooner, but only at one of those
        var longer = before.Zip(after, (a, b) => b < 0f && a >= 0f || a >= 0f && b > a + 0.06f ? 1 : 0).Sum();
        var sooner = before.Zip(after, (a, b) => b >= 0f && (a < 0f || b < a - 0.06f) ? 1 : 0).Sum();
        Console.WriteLine($"{loose} loose shapes, {before.Count} rays, {longer} go further now, {sooner} stop sooner");
        Expect(longer == 0, "everything is still solid");
        foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include).Where(IsSmall))
            c.enabled = false;
        Expect(before.Zip(Feel(), (a, b) => Mathf.Abs(a - b) > 0.06f ? 1 : 0).Sum() == 0, "only the small things are new");
        foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include).Where(IsSmall))
            c.enabled = true;
        FindTheWay(city);
        var left = Top(OwnShapes.After).GetComponentsInChildren<Collider>(true);
        Expect(left.Length == 9, $"only the ground, four blocks and four edges are left, not {left.Length}");
        Expect(!OwnShapes.Give(city), "once is enough");

        // a map the first version already did: the small things get theirs, copies too, and nothing else changes
        Object.DestroyImmediate(Named("Couch", 1).GetComponent<BoxCollider>());
        foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include).Where(IsSmall).ToArray())
            Object.DestroyImmediate(c);
        var cone = PrefabUtility.Duplicate(Named("TrafficCone_1", 0));
        cone.transform.position = new Vector3(-3f, 0, 3f);
        var count = Object.FindObjectsByType<Collider>(FindObjectsInactive.Include).Length;
        Top(OwnShapes.After).gameObject.name = OwnShapes.First;
        Expect(OwnShapes.Give(city), "the small things still had to be done");
        var added = Object.FindObjectsByType<Collider>(FindObjectsInactive.Include).Length - count;
        Expect(added == city.models.Count(m => small.Contains(m.name)) + 1, $"every small thing got one shape: {added}");
        Expect(Solid(cone.transform.position + Vector3.up * 0.3f), "a copied cone too");
        Expect(!Named("Couch", 1).GetComponent<BoxCollider>(), "a shape you took away stays away");
        Expect(Top(OwnShapes.After).GetComponentsInChildren<Collider>(true).Length == 9, "the ground and the edge are still there");

        // copying and deleting afterwards
        var away = new Vector3(0, 0.15f, 3f);
        var copy = PrefabUtility.Duplicate(Named("StreetLights", 0));
        copy.transform.position = away;
        Expect(Solid(away + Vector3.up), "a copied street light is solid");
        Expect(copy.GetComponents<Collider>().Length == 1, "with one shape");
        Object.DestroyImmediate(copy);
        Expect(!Solid(away + Vector3.up), "nothing is left of it");
        var wall = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include).First(f => f.gameObject.name == "AlleyWall").gameObject;
        var stood = wall.transform.position;
        Expect(Solid(stood), "the alley wall is solid");
        Object.DestroyImmediate(wall);
        Expect(!Solid(stood), "and gone when it's deleted");

        // a map somebody already worked on
        city = OldDowntown();
        GameObject gone = Named("Barrel", 0), moved = Named("Couch", 0), pushed = Named("Barrel", 2);
        Vector3 goneFrom = gone.transform.position, movedFrom = moved.transform.position, pushedFrom = pushed.transform.position;
        Object.DestroyImmediate(gone);
        var movedTo = new Vector3(2f, 0, -3f);
        moved.transform.position = movedTo;
        var copied = PrefabUtility.Duplicate(Named("Container_Red", 0));
        copied.transform.position = new Vector3(-2f, 0, 25f);
        // moved together with its loose shape, and a light that got the capsule Unity makes, and one that got a good one
        var shape = Top(OwnShapes.Before).GetComponentsInChildren<BoxCollider>(true)
            .First(c => (c.transform.position - pushedFrom - Vector3.up * 0.45f).magnitude < 0.1f);
        pushed.transform.position += new Vector3(0, 0, 1f);
        shape.transform.position += new Vector3(0, 0, 1f);
        GameObject wide = PrefabUtility.Duplicate(Named("TrafficLight_2", 0)), thin = PrefabUtility.Duplicate(Named("TrafficLight_2", 0));
        wide.transform.position = new Vector3(1f, 0, 33f);
        thin.transform.position = new Vector3(4f, 0, -33f);
        var look = wide.GetComponentInChildren<MeshFilter>();
        var big = look.gameObject.AddComponent<CapsuleCollider>();
        (big.center, big.radius, big.height) = (look.sharedMesh.bounds.center, 2.1f, 4.65f);
        var good = thin.AddComponent<CapsuleCollider>();
        (good.center, good.radius, good.height) = (new Vector3(0, 2.325f, 0), 0.15f, 4.65f);
        // an invisible wall of your own
        var mine = new GameObject("Mine").AddComponent<BoxCollider>();
        mine.transform.SetParent(Top(OwnShapes.Before), false);
        mine.transform.position = new Vector3(3f, 1f, 10f);

        Expect(OwnShapes.Give(city), "there was something to do");
        Expect(!Solid(goneFrom + Vector3.up * 0.5f), "no invisible barrel");
        Expect(!Solid(movedFrom + Vector3.up * 0.5f), "no invisible couch");
        Expect(Solid(movedTo + Vector3.up * 0.5f), "the couch is solid where it is now");
        Expect(Solid(copied.transform.position + Vector3.up), "the copied container is solid");
        Expect(!shape && pushed.GetComponentsInChildren<Collider>(true).Length == 1, "the pushed barrel has one shape");
        Expect(wide.GetComponentsInChildren<Collider>(true).Single() is BoxCollider, "the far too wide capsule is gone");
        Expect(thin.GetComponentsInChildren<Collider>(true).Single() is CapsuleCollider, "a good capsule stays");
        Expect(mine, "your own invisible wall stays");
    }
}
