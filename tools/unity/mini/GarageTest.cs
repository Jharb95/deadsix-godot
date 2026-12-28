// The garage put into a home base from before it had one, the way it happens on the computer of somebody who changed theirs by hand.
using System;
using System.Linq;
using DeadSix;
using DeadSix.Editing;
using UnityEngine;
using UnityEngine.InputSystem;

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
        int Doors(string name) => UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Count(t => t.name.StartsWith(name));
        var before = Everything();
        for (var times = 0; times < 2; times++)                 // the second time as "Build the garage again" does
        {
            GarageBuilder.Put(room, Only<HomeGame>());
            Expect(Everything() == before, "nothing else in the hideout has changed");
            var walls = room.GetComponentsInChildren<MeshRenderer>().Where(r => r.name == "Wall").ToArray();
            Expect(walls.Length == 6, $"three walls, and one in three pieces: {walls.Length}");
            Expect(Only<HomeGame>().testTrack && Doors("Test track") == 2 && Only<Garage>().track && UnityEngine.Object.FindObjectsByType<GarageGate>(FindObjectsInactive.Include).Length == 3, "one test track, and doors that open onto it");
            Expect(Doors("Garage door") == 3 && Only<HomeGame>().panelDoors, "three garage doors");
            Expect(UnityEngine.Object.FindObjectsByType<Garage>(FindObjectsInactive.Include).Length == 1 && Only<HomeGame>().hasGarage, "one garage");
        }
        PlainDoors();
    }

    /// <summary>The garage as it was on its first day, with plain doors, one of them moved and one deleted by hand.</summary>
    static void PlainDoors()
    {
        var doors = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Where(t => t.name.StartsWith("Garage door")).OrderBy(t => t.name).ToArray();
        foreach (var d in doors)
        {
            foreach (var c in d.Cast<Transform>().ToArray())
                UnityEngine.Object.DestroyImmediate(c.gameObject);
            d.name = d.name.Replace("Garage door", "Roller door");
            DeadSix.Editing.Pieces.Box(d, "Slat", null, Vector3.zero, Vector3.one, 1f, false);
        }
        doors[1].localPosition += Vector3.right * 0.2f;
        UnityEngine.Object.DestroyImmediate(doors[2].gameObject);
        var at = doors[1].position;
        foreach (var d in doors.Take(2))
            UnityEngine.Object.DestroyImmediate(d.GetComponent<GarageGate>());
        var garage = Only<Garage>();
        foreach (var t in garage.GetComponentsInChildren<Transform>(true).Where(t => t && t.name.StartsWith("Test track")).ToArray())
            UnityEngine.Object.DestroyImmediate(t.gameObject);
        // the wall behind the doors was one piece then
        foreach (var w in garage.room.Cast<Transform>().Where(t => t.name == "Wall" && t.localPosition.z < -4.1f).ToArray())
            UnityEngine.Object.DestroyImmediate(w.gameObject);
        DeadSix.Editing.Pieces.Box(garage.room, "Wall", null, new Vector3(0, 1.65f, -4.25f), new Vector3(12.7f, 3.3f, 0.3f), 2f);
        UnityEngine.Object.DestroyImmediate(Only<SwingDoor>().transform.Find("Doorway").gameObject);
        Only<HomeGame>().panelDoors = Only<HomeGame>().testTrack = Only<HomeGame>().linedDoorway = Only<HomeGame>().tubeLights = false;
        foreach (var l in garage.room.GetComponentsInChildren<Light>().ToArray())            // one light between the two lamps, as it was
        {
            if (l.transform.parent.GetComponentsInChildren<Light>().Length > 1)
                UnityEngine.Object.DestroyImmediate(l.gameObject);
            else
                l.transform.localPosition = new Vector3(0, -0.45f, 0.4f);
        }
        Expect(garage.room.GetComponentsInChildren<Light>().Length == 3, "three lights as before");
        GarageBuilder.Renew(Only<HomeGame>());
        Expect(doors[1].name == "Garage door 2" && doors[1].position == at && doors[1].childCount == 1 && Looks.Part(doors[1], "Section_5").childCount == 4, "a new door where the old one stood");
        Expect(UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Count(t => t.name == "Section_1") == 2, "and none where somebody took it away");
        Expect(garage.room.Cast<Transform>().Count(t => t.name == "Wall" && t.localPosition.z < -4.1f) == 5, "two holes in the wall behind them");
        Expect(garage.track && UnityEngine.Object.FindObjectsByType<GarageGate>(FindObjectsInactive.Include).Length == 2 && Only<HomeGame>().testTrack, "which open onto the test track");
        var lights = garage.room.GetComponentsInChildren<Light>();
        Expect(lights.Length == 12 && Only<HomeGame>().tubeLights && lights.All(l => l.type == LightType.Spot && l.transform.forward.y < -0.99f && l.transform.parent.Cast<Transform>().Any(t => t.name == "Tube" && Mathf.Abs(t.localPosition.x - l.transform.localPosition.x) < 0.01f)), $"the light comes out of the lamps: {lights.Length}");
        Expect(Only<SwingDoor>().transform.Find("Doorway") is Transform lined && lined.childCount == 4 && Only<HomeGame>().linedDoorway, "and the red door's way through the wall is lined");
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

    static GarageGate GateOf(string car) => UnityEngine.Object.FindObjectsByType<GarageGate>(FindObjectsInactive.Include).OrderBy(g => (g.transform.position - CarOf(car).transform.position).magnitude).First();

    /// <summary>The garage doors, and a drive out of them, around some cones and back.</summary>
    static void Track()
    {
        HomeWith("falke", "kaze", "hoshi");
        var p = Only<Player>();
        var garage = Only<Garage>();
        Expect(!garage.track.gameObject.activeSelf, "in the hideout there's no track");
        Expect(!UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include).Any(l => l.type == LightType.Directional && l.gameObject.activeSelf), "and no light for the whole scene: it turns materials purple");
        ThroughRedDoor();
        Expect(!garage.track.gameObject.activeSelf, "and with the garage doors shut neither");
        var gate = GateOf("kaze");
        Transform Section(int i) => Looks.Part(gate.transform, $"Section_{i}");
        Expect(Section(5).localPosition.y > 2.1f && Section(1).localRotation == Quaternion.identity, "it's shut");

        // on foot
        p.move.Teleport(gate.transform.TransformPoint(1.0f, 0.05f, 0.7f), 0f);
        for (var i = 0; i < 2; i++)
        {
            Mini.Frame(Frame);
            Turn(gate.transform.TransformPoint(0.2f, 1.1f, 0f));
        }
        Expect(Usable.InReach(p) == gate && Says(p).Contains("open the garage door"), "you can open it: " + Says(p));
        Press(Key.E);
        Mini.Frame(Frame);
        Expect(!gate.Shut && garage.track.gameObject.activeSelf, "it starts, and the track is there");
        var before = Section(5).position;
        for (var t = 0f; t < 4.7f; t += Frame)
        {
            Mini.Frame(Frame);
            for (var i = 1; i < 5; i++)
            {
                var gap = (Section(i).TransformPoint(0, 0.53f, 0.026f) - Section(i + 1).TransformPoint(0, 0, 0.026f)).magnitude;
                Expect(gap < 0.02f, $"the sections stay together: {gap}");
            }
            Expect((Section(5).position - before).magnitude < 0.12f, "and move smoothly");
            before = Section(5).position;
        }
        Expect(gate.Wide && Section(1).localPosition.y > 2.55f && Section(5).localPosition.y > 2.8f && Section(5).localPosition.z > 1.5f, $"it's under the ceiling: {Section(1).localPosition} {Section(5).localPosition}");
        Expect(Section(5).up.y < 0.01f && Section(5).TransformPoint(0, 0, 0).y < 3f, "lying flat");
        Turn(gate.transform.TransformPoint(1.0f, 1.2f, -8f));
        Keyboard.current[Key.W].Set(true);
        Wait(1.6f);
        Keyboard.current[Key.W].Set(false);
        var out_ = garage.transform.InverseTransformPoint(p.transform.position);
        Expect(out_.z < -5.5f && Mathf.Abs(out_.y) < 0.1f, $"you walk out: {out_}");
        Expect(garage.room.gameObject.activeSelf && !garage.hideout.gameObject.activeSelf, "the garage is still there, the hideout isn't");
        p.move.Teleport(garage.track.transform.TransformPoint(25f, 0.05f, 20f), 0f);
        Wait(5.2f);
        Expect(gate.Shut && garage.track.gameObject.activeSelf && garage.room.gameObject.activeSelf, "far away it shuts, and you're still outside");
        Expect(Mathf.Abs(p.transform.position.y) < 0.1f, "on the ground");
        p.move.Teleport(gate.transform.TransformPoint(0f, 0.05f, -1.6f), 0f);
        for (var i = 0; i < 2; i++)
        {
            Mini.Frame(Frame);
            Turn(gate.transform.TransformPoint(0f, 1.1f, 0f));
        }
        Expect(Usable.InReach(p) == gate, "you can open it from outside");
        Press(Key.E);
        Wait(4.7f);
        Turn(gate.transform.TransformPoint(1.4f, 1.5f, 0f));
        Mini.Frame(Frame);
        Expect(Says(p).Contains("shut"), "and shut it: " + Says(p));
        Press(Key.E);
        Wait(1f);
        p.move.Teleport(gate.transform.TransformPoint(0f, 0.05f, 0f), 0f);
        Wait(4.7f);
        Expect(gate.Wide, "but not on yourself");

        // in the car
        var car = CarOf("falke");
        gate = GateOf("falke");
        AtDoor(car);
        Press(Key.E);
        Wait(6.5f);
        Expect(Car.Mine == car && gate.Wide, "from the car it opens by itself");
        Keyboard.current[Key.W].Set(true);
        float low = 1f, high = -1f;
        for (var t = 0f; t < 3.2f; t += Frame)
        {
            Mini.Frame(Frame);
            (low, high) = (Mathf.Min(low, car.transform.position.y), Mathf.Max(high, car.transform.position.y));
        }
        Keyboard.current[Key.W].Set(false);
        var at = garage.track.transform.InverseTransformPoint(car.transform.position);
        Expect(at.z > 12f && Mathf.Abs(at.x + gate.transform.localPosition.x) < 1f && low > -0.12f && high < 0.12f, $"you drive out: {at}, {low} to {high}");
        // a cone in the way
        var cone = garage.track.GetComponentsInChildren<KnockOver>().OrderBy(c => (c.transform.position - car.transform.position).magnitude).First();
        var stood = cone.transform.position;
        Expect(cone.gameObject.layer == Layers.Loose && !cone.Moved, "cones are light");
        cone.Hit(car.Drive);
        Expect(cone.Moved && cone.GetComponent<Rigidbody>().linearVelocity.magnitude > 3f, "a cone flies off");
        Keyboard.current[Key.Space].Set(true);
        Wait(5f);
        Keyboard.current[Key.Space].Set(false);
        Expect(car.Drive.Velocity.magnitude < 0.5f && gate.Shut, $"you stop, and behind you it shuts: {car.Drive.Velocity.magnitude}");
        Expect(garage.track.gameObject.activeSelf && garage.room.gameObject.activeSelf, "everything is still there");
        car.Drive.Place(gate.transform.TransformPoint(0, 0.02f, -85f), Quaternion.Euler(0, 180, 0) * gate.transform.rotation);        // far enough from wherever the cone flew, and looking away
        car.Drive.Wake();
        Wait(7f);
        Expect(!cone.Moved && (cone.transform.position - stood).magnitude < 0.05f, "the cone is back while you don't look");
        car.Drive.Place(gate.transform.TransformPoint(0, 0.02f, -14f), gate.transform.rotation);
        car.Drive.Wake();
        Wait(5f);
        Expect(gate.Wide, "it opens when you come home");
        Keyboard.current[Key.W].Set(true);
        for (var t = 0f; t < 4f && gate.transform.InverseTransformPoint(car.transform.position).z < 2.5f; t += Frame)
            Mini.Frame(Frame);
        Keyboard.current[Key.W].Set(false);
        Keyboard.current[Key.S].Set(true);
        for (var t = 0f; t < 3f && car.Drive.Speed > 0.3f; t += Frame)
            Mini.Frame(Frame);
        Keyboard.current[Key.S].Set(false);
        Keyboard.current[Key.Space].Set(true);
        Wait(0.6f);
        Expect(gate.transform.InverseTransformPoint(car.transform.position).z > 2f, $"and you're back in: {gate.transform.InverseTransformPoint(car.transform.position)}");
        Press(Key.E);
        Keyboard.current[Key.Space].Set(false);
        Wait(1.7f);
        Expect(!Car.Mine, "out of the car");
        ThroughRedDoor();
        Expect(!garage.track.gameObject.activeSelf && !garage.room.gameObject.activeSelf, "in the hideout only the hideout is there");
        ThroughRedDoor();
        Expect(gate.Shut && !garage.track.gameObject.activeSelf, "and next time the doors are shut");
    }

    static void TrackPictures(string folder)
    {
        HomeWith("falke", "kaze", "hoshi");
        var garage = Only<Garage>();
        foreach (var c in UnityEngine.Object.FindObjectsByType<Car>(FindObjectsInactive.Include))
            Looks.Part(c.transform, "Far").gameObject.SetActive(false);
        garage.room.gameObject.SetActive(true);
        var p = Only<Player>();
        void At(string name, Vector3 from, Vector3 to, float fov = 60f) => UnityEngine.Picture.Write($"{folder}/{name}.json", garage.track.transform.TransformPoint(from), garage.track.transform.TransformPoint(to), fov);
        p.move.Teleport(garage.transform.TransformPoint(-2f, 0.05f, 1f), 0f);
        Wait(0.2f);
        foreach (var g in UnityEngine.Object.FindObjectsByType<GarageGate>(FindObjectsInactive.Include))
            g.Use(p);
        Wait(2.1f);
        OwnBody.Now.Me.Model.gameObject.SetActive(false);
        At("t1-half", new Vector3(2.6f, 1.7f, -6.4f), new Vector3(-1f, 1.6f, 2f), 75f);
        Wait(3f);
        OwnBody.Now.Me.Model.gameObject.SetActive(false);
        At("t2-open", new Vector3(2.6f, 1.7f, -6.9f), new Vector3(-2f, 1.3f, 4f), 75f);
        At("t3-front", new Vector3(-6f, 1.8f, 15f), new Vector3(2.5f, 2.3f, 0f), 65f);
        foreach (var (id, x, z, yaw) in new[] { ("falke", 46.6f, 38f, -8f), ("kaze", 16f, 49.2f, 95f), ("hoshi", -16f, 32f, 0f) })
            CarOf(id).transform.SetPositionAndRotation(garage.track.transform.TransformPoint(new Vector3(x, 0, z)), garage.track.transform.rotation * Quaternion.Euler(0, yaw, 0));
        At("t4-slalom", new Vector3(47.6f, 2.2f, 26f), new Vector3(43.5f, 0.5f, 60f), 60f);
        At("t5-circle", new Vector3(3f, 3.2f, 38f), new Vector3(17f, 0f, 60f), 65f);
        At("t6-jump", new Vector3(-21.5f, 1.9f, 24f), new Vector3(-13f, 0.8f, 50f), 60f);
        At("t7-above", new Vector3(0f, 95f, 2f), new Vector3(0f, 0f, 66f), 75f);
        At("t8-back", new Vector3(-38f, 5f, 100f), new Vector3(0f, 0.5f, 30f), 70f);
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
        At("8-door", new Vector3(12.2f, 1.65f, 0.9f), new Vector3(11.8f, 1.5f, -5.3f), 75f);
        At("9-close", new Vector3(13.2f, 1.7f, -3.4f), new Vector3(12.4f, 1.9f, -5.3f), 70f);
        At("7-noses", new Vector3(17.3f, 1.5f, -5.1f), new Vector3(11f, 0.7f, -3.4f), 70f);
    }
}
