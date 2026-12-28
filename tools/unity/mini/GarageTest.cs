// The garage put into a home base from before it had one, the way it happens on the computer of somebody who changed theirs by hand.
using System;
using System.Linq;
using DeadSix;
using DeadSix.Editing;
using UnityEngine;

static partial class Program
{
    static bool oldHome;

    /// <summary>As the home base was: no garage, one whole wall at that side. And somebody moved a few things.</summary>
    static void BuildOldHome()
    {
        HomeBuilder.Build();
        UnityEngine.Object.DestroyImmediate(Only<Garage>().gameObject);
        var room = GameObject.Find("Hideout").transform;
        var parts = room.GetComponentsInChildren<MeshRenderer>().Where(r => r.name == "Wall" && r.transform.localPosition.x > 5f).ToArray();
        Expect(parts.Length == 3, $"the wall has three pieces around the door: {parts.Length}");
        var brick = parts[0].sharedMaterial;
        foreach (var w in parts)
            UnityEngine.Object.DestroyImmediate(w.gameObject);
        DeadSix.Editing.Pieces.Box(room, "Wall", brick, new Vector3(5.35f, 1.55f, 0), new Vector3(0.3f, 3.1f, 8f), 2f);
        Only<HomeGame>().hasGarage = false;
        room.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Couch", StringComparison.OrdinalIgnoreCase)).localPosition += Vector3.left * 0.7f;
        DeadSix.Editing.Pieces.Box(room, "My own box", brick, new Vector3(-3f, 0.2f, 0.5f), Vector3.one * 0.4f, 1f);

        string Everything() => string.Join("\n", room.GetComponentsInChildren<Transform>().Where(t => t.name != "Wall").Select(t => $"{t.name} {t.position} {t.rotation}"));
        var before = Everything();
        for (var times = 0; times < 2; times++)                 // the second time as "Build the garage again" does
        {
            GarageBuilder.Put(room, Only<HomeGame>());
            Expect(Everything() == before, "nothing else in the hideout has changed");
            var walls = room.GetComponentsInChildren<MeshRenderer>().Where(r => r.name == "Wall").ToArray();
            Expect(walls.Length == 6, $"three walls, and one in three pieces: {walls.Length}");
            Expect(UnityEngine.Object.FindObjectsByType<Garage>(FindObjectsInactive.Include).Length == 1 && Only<HomeGame>().hasGarage, "one garage");
        }
    }

    static void GarageAdded()
    {
        oldHome = true;
        FreshHome("garage");
        StartHome();
        Click("Got it");
        Wait(0.2f);
        ThroughRedDoor();
        ThroughRedDoor();
    }

    static void GaragePictures(string folder)
    {
        HomeWith("falke", "kaze", "hoshi");
        var p = Only<Player>();
        void At(string name, Vector3 from, Vector3 to, float fov = 60f) => UnityEngine.Picture.Write($"{folder}/{name}.json", from, to, fov);
        foreach (var c in UnityEngine.Object.FindObjectsByType<Car>(FindObjectsInactive.Include))
            Looks.Part(c.transform, "Far").gameObject.SetActive(false);             // both are drawn in these pictures
        At("1-shut", new Vector3(1.6f, 1.6f, 1.2f), new Vector3(5.2f, 1.25f, 1.75f));
        GoTo(Only<SwingDoor>(), 1.2f);
        Press(UnityEngine.InputSystem.Key.E);
        Wait(0.35f);
        At("2-opening", new Vector3(2.6f, 1.6f, 1.6f), new Vector3(5.2f, 1.3f, 1.75f));
        Wait(0.6f);
        At("3-open", new Vector3(2.6f, 1.6f, 1.6f), new Vector3(5.2f, 1.3f, 1.75f));
        At("4-through", new Vector3(4.6f, 1.6f, 1.95f), new Vector3(9f, 1.0f, 0f), 70f);
        At("5-back", new Vector3(9.5f, 1.7f, 2.4f), new Vector3(5.5f, 1.2f, 1.6f), 60f);
        At("6-from-above", new Vector3(17.4f, 3f, 2.6f), new Vector3(10.5f, 0.5f, -2f), 75f);
        At("7-noses", new Vector3(17.3f, 1.5f, -5.1f), new Vector3(11f, 0.7f, -3.4f), 70f);
    }
}
