// The tests. One program that plays the part named first: `dotnet mini.dll zombies` and so on. check.py --play runs them.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using DeadSix;
using UnityEngine;
using UnityEngine.InputSystem;

static partial class Program
{
    const float Frame = 1f / 60f;

    static int Main(string[] args)
    {
        Resources.Folder = Path.GetFullPath("Assets/Resources");          // started in a copy of the project made of links, see check.py
        Mini.MakeScene = name =>
        {
            if (name == "Downtown")
                DeadSix.Editing.DowntownBuilder.Build();
            else if (name == "Menu")
                DeadSix.Editing.MenuBuilder.Build();
            else if (name == "Range")
                DeadSix.Editing.RangeBuilder.Build();
            else if (name == "Home" && oldHome)
                BuildOldHome();
            else if (name == "Home")
                DeadSix.Editing.HomeBuilder.Build();
            else if (name == "Hub")
                DeadSix.Editing.HubBuilder.Build();
            else if (name == "City" && oldCity)
                BuildOldCity();
            else if (name == "City")
                DeadSix.Editing.CityBuilder.Build();
            else
                throw new Exception("There is no scene called " + name);
        };
        try
        {
            Mini.Begin(typeof(Program).Assembly);
            switch (args[0])
            {
                case "zombies": Zombies(); break;
                case "zombies-more": ZombiesMore(); break;
                case "zombies-picture": ZombiesPictures(args[1]); break;
                case "zombies-feet": Feet(); break;
                case "scene": Scene(args[1], args[2]); break;
                case "crawl-picture": CrawlPictures(args[1]); break;
                case "hud-picture": HudPictures(args[1]); break;
                case "debug-picture": DebugPictures(args[1]); break;
                case "models-picture": ModelsPictures(args[1]); break;
                case "inject-outside": InjectOutside(args[1]); break;
                case "inject-picture": InjectPictures(args[1], args.Length > 2 ? args[2] : "m4"); break;
                case "bandage-picture": BandagePictures(args[1], args.Length > 2 ? args[2] : "m4", args.Length > 3 ? args[3] : "", args.Length > 4 ? int.Parse(args[4]) : 22); break;
                case "bandage-outside": BandageOutside(args[1]); break;
                case "clothes-picture": ClothesPictures(args[1], args.Length > 2 ? args[2] : "m4"); break;
                case "surrender-picture": SurrenderPictures(args[1], args.Length > 2 ? args[2] : "m4", args.Length > 3 ? args[3] : ""); break;
                case "limbs": LimbsOff(); break;
                case "dolls": Dolls(args[1], args.Length > 2 ? args[2] : null); break;
                case "limbs-picture": LimbsPictures(args[1]); break;
                case "boss-picture": BossPictures(args[1]); break;
                case "zombies-host": ZombiesHost(args.Length > 1 ? args[1] : null); break;
                case "zombies-join": ZombiesJoin(args[1], args[2]); break;
                case "range": Range(); break;
                case "bullets": Bullets(); break;
                case "range-picture": RangePictures(args[1]); break;
                case "downtown": Downtown(); break;
                case "again": Again(); break;
                case "pvp": Pvp(); break;
                case "picture": Pictures(args[1]); break;
                case "pvp-host": PvpHost(); break;
                case "pvp-join": PvpJoin(args[1], args[2]); break;
                case "raid": RaidAlone(); break;
                case "stash": Stash(); break;
                case "hub": Hub(args[1]); break;
                case "hub-picture": HubPictures(args[1]); break;
                case "casino-rules": CasinoRules(); break;
                case "cars": Cars(); break;
                case "garage": GarageAdded(); break;
                case "track": Track(); break;
                case "track-picture": TrackPictures(args[1]); break;
                case "garage-picture": GaragePictures(args[1]); break;
                case "body": Body(); break;
                case "run-picture": RunPictures(args[1]); break;
                case "gait-video": GaitVideo(args[1], args.Length > 2 ? args[2] : "m4", args.Length > 3 ? args[3] : "man"); break;
                case "gait-picture": GaitPictures(args[1], args.Length > 2 ? args[2] : "m4", args.Length > 3 ? args[3] : "man"); break;
                case "pistol-picture": PistolPictures(args[1], args.Length > 2 ? args[2] : "jericho", args.Length > 3 ? args[3] : "man"); break;
                case "body-picture": BodyPictures(args[1]); break;
                case "own-car": OwnCar(); break;
                case "car-glass": CarWindows(); break;
                case "car-glass-picture": CarGlassPictures(args[1]); break;
                case "redline": Redline(); break;
                case "drive": Drive(args.Length > 1 ? args[1] : null); break;
                case "tune": Tune(args[1], args.Length > 2 ? args[2] : null); break;
                case "car-picture": CarPictures(args[1]); break;
                case "tumble": Tumble(args.Length > 1 ? args[1] : null); break;
                case "wild": Wild(); break;
                case "burnout-picture": BurnoutPictures(args[1]); break;
                case "raid-old": RaidOld(); break;
                case "furniture": Furniture(); break;
                case "raid-host": RaidHost(); break;
                case "raid-join": RaidJoin(args[1], args[2]); break;
                case "raid-picture": RaidPictures(args[1]); break;
                case "hatch": HatchAlone(); break;
                case "heli": HeliAlone(); break;
                case "heli-picture": HeliPictures(args[1], args.Length > 2 ? args[2] : "m4"); break;
                case "hatch-picture": HatchPictures(args[1]); break;
                case "bank-picture": BankPictures(args[1]); break;
                case "whale-picture": WhalePictures(args[1]); break;
                case "glass": GlassAlone(); break;
                case "glass-picture": GlassPictures(args[1]); break;
                case "raid-ends": RaidEnds(); break;
                case "raid-apart": RaidApart(); break;
                case "raid-bots": RaidBots(); break;
                case "net": NetHost(); break;
                case "net-join": NetJoin(args[1], args[2]); break;
                case "net-full": NetFull(args[1]); break;
                case "net-router": NetRouter(); break;
                case "net-old": NetOld(args[1]); break;
                case "net-left": NetLeft(args[1]); break;
                case "net-nobody": NetNobody(); break;
                default: throw new Exception("There is no test called " + args[0]);
            }
        }
        catch (Exception e)
        {
            UnityEngine.Debug.LogException(e);
        }
        Console.WriteLine(UnityEngine.Debug.Errors == 0 ? $"{string.Join(" ", args)}: fine" : $"{string.Join(" ", args)}: {UnityEngine.Debug.Errors} ERRORS");
        return UnityEngine.Debug.Errors == 0 ? 0 : 1;
    }

    /// <summary>Writes down everything in a scene, for tools/unity/flicker.py.</summary>
    static void Scene(string scene, string file)
    {
        if (scene == "Home")
        {
            HomeWith("falke", "kaze", "hoshi");
            Only<SwingDoor>().Use(Only<Player>());                      // so both rooms are there
            Mini.Frame(Frame);
            foreach (var g in UnityEngine.Object.FindObjectsByType<GarageGate>(FindObjectsInactive.Exclude).Take(1))
                g.Use(Only<Player>());                                  // and the test track
        }
        else
            UnityEngine.SceneManagement.SceneManager.LoadScene(scene);
        Until(scene + " starts", () => Controls.enabled && Only<Player>());
        Wait(0.5f);
        Picture.Write(file, Vector3.up, Vector3.zero);
    }

    /// <summary>Runs the game until this is true, as fast as it goes. Complains if it takes longer than this many seconds of the game.</summary>
    static void Until(string what, Func<bool> done, float most = 30f)
    {
        for (var t = 0f; t < most; t += Frame)
        {
            Mini.Frame(Frame);
            if (done())
                return;
        }
        throw new Exception("This never happened: " + what);
    }

    static void Wait(float seconds)
    {
        for (var t = 0f; t < seconds; t += Frame)
            Mini.Frame(Frame);
    }

    static T Only<T>() where T : UnityEngine.Object => UnityEngine.Object.FindFirstObjectByType<T>();

    static void Expect(bool ok, string what)
    {
        if (!ok)
            UnityEngine.Debug.LogError("Not so: " + what);
    }

    /// <summary>How often two walls have a side in exactly the same place. That flickers.</summary>
    static int Overlaps()
    {
        var all = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude)
            .Where(r => r.GetComponent<MeshFilter>().sharedMesh.name == "Box").Select(r => r.bounds).ToArray();
        var found = 0;
        for (var i = 0; i < all.Length; i++)
            for (var j = 0; j < i; j++)
            {
                Bounds a = all[i], b = all[j];
                float Both(int k) => Mathf.Min(a.max[k], b.max[k]) - Mathf.Max(a.min[k], b.min[k]);
                foreach (var (k, other) in new[] { (0, 2), (2, 0) })
                    if (Both(1) > 0.05f && Both(other) > 0.05f && Both(k) > 0f)
                        found += (Mathf.Abs(a.min[k] - b.min[k]) < 0.002f ? 1 : 0) + (Mathf.Abs(a.max[k] - b.max[k]) < 0.002f ? 1 : 0);
            }
        Console.WriteLine($"{all.Length} boxes, {found} overlapping sides");
        return found;
    }

    /// <summary>A minute of zombies mode: does it start, do they come, can you shoot them?</summary>
    static void Zombies()
    {
        var clock = Stopwatch.StartNew();
        UnityEngine.SceneManagement.SceneManager.LoadScene("Downtown");
        Until("zombies mode starts", () => Controls.enabled && Only<Player>());
        Console.WriteLine($"started after {clock.Elapsed.TotalSeconds:0.0} s, {Only<Player>().transform.position}");
        var game = Only<ZombiesGame>();
        Expect(!Only<Player>().guns.ballistics, "bullets are the same at every distance in zombies mode");
        Expect(Overlaps() == 0, "no two walls show in the same place");
        Until("a zombie comes", () => Zombie.All.Count > 0);
        var p = Only<Player>();
        Mini.Between = () =>
        {
            Zombie near = null;
            foreach (var z in Zombie.All)
                if (z.Alive && (near == null || Vector3.Distance(z.Feet, p.transform.position) < Vector3.Distance(near.Feet, p.transform.position)))
                    near = z;
            if (near == null)
                return;
            var to = near.Feet + Vector3.up * 1.2f - p.head.position;
            p.move.yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            p.move.pitch = Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
            Mouse.current.leftButton.Set(to.magnitude < 12f && Time.frameCount % 12 < 4);
        };
        Wait(60f);
        Console.WriteLine($"round {game.Rounds.Now}, {game.Kills} kills, health {p.vitals.health}, {clock.Elapsed.TotalSeconds:0.0} s");
        Expect(game.Kills > 0, "somebody was shot");
        Mini.Between = null;
        if (!p.alive)
            return;
        p.vitals.god = false;
        p.move.Teleport(new Vector3(0, -5, 70), 0f);
        p.move.grounded = false;
        Until("falling out of the map is the end", () => !p.alive, 5f);
        Expect(p.transform.position.y > -3f, "you lie in the map");
    }

    /// <summary>The shooting range starts, zombies come when you ask for them, and M goes to the menu.</summary>
    static void Range()
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene("Range");
        Until("the range starts", () => Controls.enabled && Only<Player>());
        OverShoulder("on the range");
        Expect(Only<Player>().guns.Wears == SoldierLooks.Mine && SoldierLooks.Get(SoldierLooks.Mine).bare, $"on the range you are the body and the outfit you picked, so the pause menu can change them: {Only<Player>().guns.Wears}");
        foreach (var id in new[] { "mp5", "uzi", "m4", "ak47", "scar", "rpk" })
        {
            Only<Player>().guns.Carry(id);
            Wait(0.5f);
            var glass = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude).Where(r => r.sharedMaterial == DeadSix.Looks.RedDot(false) || r.sharedMaterial == DeadSix.Looks.RedDot(true));
            Expect(glass.Any(), $"the {id} has the glass its red dot is drawn on");
        }
        WoodTargets();
        DebugOnTheRange();
        Press(Key.Z);
        Until("a zombie comes", () => Zombie.All.Count > 0);
        Wait(3f);
        Press(Key.Escape);
        Click("Main menu");
        Until("you're in the menu", () => Only<MenuScreen>());
        Wait(1f);
    }

    /// <summary>The range has the whole debug menu too: yourself, zombies, perks, the look and the sliders.</summary>
    static void DebugOnTheRange()
    {
        var p = Only<Player>();
        Press(Key.F1);
        Wait(0.2f);
        var menu = Only<DebugMenu>();
        Expect(menu && menu.Open && !Controls.enabled, "F1 opens the debug menu on the range");
        Expect(string.Join(", ", menu.Categories) == "Player, Zombies, Perks, Models, Graphics, Motion, Tuning", "the categories of the range: " + string.Join(", ", menu.Categories));
        void Do(string words)
        {
            Expect(menu.Find(words), "there's a button " + words);
            menu.GetComponentsInChildren<UnityEngine.UI.Button>().First(b => b.GetComponentInChildren<UnityEngine.UI.Text>().text == words).onClick.Invoke();
            Wait(0.1f);
        }
        Do("God mode:  off");
        Do("Infinite ammo:  off");
        Expect(p.vitals.god && p.guns.endlessMag, "god mode and infinite ammo go on");
        Do("God mode:  ON");
        Do("Infinite ammo:  ON");
        Expect(!p.vitals.god && !p.guns.endlessMag, "and off again");
        Do("Freeze zombies:  off");
        Do("Show hitboxes:  off");
        Do("Walker");
        Do("Brute");
        Wait(0.3f);
        Expect(Zombie.All.Count == 2 && UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude).Any(m => m.name == "Seen hitbox"), "zombies come out of the menu, with their hitboxes drawn");
        Do("Kill all");
        Do("Despawn all");
        Do("Show hitboxes:  ON");
        Do("Freeze zombies:  ON");
        Wait(0.3f);
        Expect(!Zombie.All.Any(z => z.Alive) && !Zombie.frozen && !UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude).Any(m => m.name == "Seen hitbox"), "and go again");
        Do("All perks");
        Expect(p.vitals.Has("skin"), "perks are given");
        Do("Lose all perks");
        Expect(!p.vitals.Has("skin"), "and taken");
        Do("Wet   F8");
        Do("Original   F6");
        Do("Reset all to 1x");
        Press(Key.F1);
        Wait(0.2f);
        Expect(!menu.Open && Controls.enabled, "F1 closes it");
        FreeCamAndModels(menu, Do, null);
    }

    /// <summary>The camera that flies on its own, and player models in any clothes to look at. folder: pictures of it go there.</summary>
    static void FreeCamAndModels(DebugMenu menu, Action<string> Do, string folder)
    {
        var p = Only<Player>();
        void Open(bool open)
        {
            Press(Key.F1);
            Wait(0.2f);
            Expect(menu.Open == open, open ? "the menu opens" : "the menu closes");
        }
        void Next(string what, int times = 1)
        {
            // the > of the row that starts with these words
            var label = menu.GetComponentsInChildren<UnityEngine.UI.Text>(true).First(t => t.text == what);
            var row = menu.GetComponentsInChildren<UnityEngine.UI.Button>(true).Where(b => b.transform.parent == label.transform.parent && Mathf.Abs(((RectTransform)b.transform).anchoredPosition.y - label.rectTransform.anchoredPosition.y) < 1f);
            var next = row.First(b => b.GetComponentInChildren<UnityEngine.UI.Text>().text == ">");
            for (var i = 0; i < times; i++)
                next.onClick.Invoke();
        }
        Open(true);
        // ------------------------------------------------------------ models
        Do("Spawn in front of you");
        Expect(Mannequin.Here.Count == 1 && Mannequin.Here[0].GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(k => k.name.StartsWith("hoodie")), "a man in the first outfit stands there");
        var first = Mannequin.Here[0];
        Expect(Vector3.Distance(first.Feet, p.transform.position) is > 2f and < 5f && Vector3.Dot(first.transform.forward, p.transform.position - first.Feet) > 0f, "in front of you, facing you");
        Expect(!Shootables.All.Contains(first), "bullets pass through it");
        Next("Body");
        Next("Outfit", Wardrobe.Outfits.Length);          // round to none
        Do("Spawn in front of you");
        var bare = Mannequin.Here[1];
        Expect(bare.GetComponentsInChildren<SkinnedMeshRenderer>(true).All(k => !k.TryGetComponent<Covered>(out _)) && bare.Model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(k => k.sharedMesh && k.sharedMesh.name.ToLowerInvariant().Contains("woman") || k.name.ToLowerInvariant().Contains("woman")) || SoldierLooks.Get("woman").body == "woman", "then the woman in nothing but her underwear");
        Expect(Vector3.Distance(bare.Feet, first.Feet) > 0.8f, "next to the first, not inside him");
        Next("Pose");
        Wait(0.5f);
        Expect(Mannequin.Here.All(m => (m.now.doing & Doing.HandsUp) != 0), "a new pose is taken by the ones that are there too");
        Next("Pose");
        Wait(0.5f);
        Expect(Mannequin.Here.All(m => m.now.gun == "jericho" && (m.now.doing & Doing.Aim) != 0), "such as aiming a pistol");
        Do("Every outfit in a row");
        Expect(Mannequin.Here.Count == 2 + Wardrobe.Outfits.Length + 1, $"every outfit in a row: {Mannequin.Here.Count - 2} more");
        Do("Remove all");
        Wait(0.1f);
        Expect(Mannequin.Here.Count == 0 && !Only<Mannequin>(), "and all are gone again");
        // a mix of your own: the hoodie in its third colour, and shorts
        var top = "No top";
        Expect(menu.Find("Spawn these pieces"), "pieces can be chosen one by one");
        var tops = menu.GetComponentsInChildren<UnityEngine.UI.Text>(true).First(t => t.text == top);
        var pick = menu.GetComponentsInChildren<UnityEngine.UI.Button>(true).Where(b => b.transform.parent == tops.transform.parent && Mathf.Abs(((RectTransform)b.transform).anchoredPosition.y - tops.rectTransform.anchoredPosition.y) < 1f).ToArray();
        pick.First(b => b.GetComponentInChildren<UnityEngine.UI.Text>().text == ">").onClick.Invoke();
        var colour = pick.First(b => b.GetComponentInChildren<UnityEngine.UI.Text>().text == "Colour");
        colour.onClick.Invoke();
        colour.onClick.Invoke();
        Expect(tops.text == "Hoodie   3/6", "the hoodie in its third colour: " + tops.text);
        Do("On both bodies");
        Expect(Mannequin.Here.Count == 2 && Mannequin.Here.All(m => m.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(k => k.name.StartsWith("hoodie")) && !m.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(k => k.name.StartsWith("pants"))), "the man and the woman in just that hoodie");
        Next("Pose", Mannequin.Poses.Length - 2);       // standing again
        if (folder != null)
        {
            Do("Remove all");
            Next("Body");                               // the man
            Do("Every outfit in a row");
            Next("Body");
            menu.Go("Models");
            Picture.Write($"{folder}/debug-Models.json");
        }
        // ------------------------------------------------------------ the free camera
        Do("Free camera:  off");
        Open(false);
        Wait(0.2f);
        var cam = Camera.main;
        Expect(FreeCam.On && cam && cam != p.view && Only<ThirdPerson>() && Only<ThirdPerson>().Me.Model.gameObject.activeInHierarchy, "the free camera is on, and you stand there whole");
        var stood = p.transform.position;
        var from = cam.transform.position;
        Expect(Vector3.Distance(from, p.view.transform.position) < 0.5f, "it starts at your eyes");
        Keyboard.current[Key.W].Set(true);
        Wait(1f);
        Keyboard.current[Key.W].Set(false);
        Keyboard.current[Key.Space].Set(true);
        Wait(0.5f);
        Keyboard.current[Key.Space].Set(false);
        var flown = cam.transform.position - from;
        Expect(Vector3.Dot(flown, p.view.transform.forward) > 2f && flown.y > 1f, $"W flies it forward and Space up: {flown}");
        Expect(Vector3.Distance(p.transform.position, stood) < 0.05f && !Controls.enabled, "while you stay where you are");
        Mouse.current.delta.v = new Vector2(200f, 0f);
        Mini.Frame(Frame);
        Wait(0.1f);
        Expect(Vector3.Angle(cam.transform.forward, p.view.transform.forward) > 20f, "the mouse turns the camera, not you");
        Press(Key.P);
        Expect(FreeCam.On && Only<ThirdPerson>(), "P does nothing meanwhile");
        if (folder != null)
        {
            var row = Mannequin.Here;
            var mid = row[0].Feet * 0.5f + row[row.Count - 1].Feet * 0.5f;
            Picture.Write($"{folder}/models_row.json", mid + (p.transform.position - mid).normalized * 3.4f + Vector3.up * 1.3f, mid + Vector3.up * 0.95f, 55f);
            Picture.Write($"{folder}/models_close.json", row[2].Feet + row[2].transform.forward * 1.1f + Vector3.up * 1.45f + row[2].transform.right * 0.3f, row[2].Feet + Vector3.up * 1.35f, 45f);
            Picture.Write($"{folder}/freecam.json");
        }
        Open(true);
        Do("Hide the HUD:  off");
        Expect(Hud.Hidden && !Only<Hud>().GetComponent<Canvas>().enabled, "the HUD can be hidden");
        Do("Hide the HUD:  ON");
        Expect(!Hud.Hidden, "and shown");
        Do("Free camera:  ON");
        Open(false);
        Wait(0.2f);
        Expect(!FreeCam.On && Camera.main == p.view && !Only<ThirdPerson>() && !Only<FreeCam>() && Controls.enabled, "off again, you look out of your own eyes and can move");
        // from third person it goes back to third person
        Press(Key.P);
        Wait(0.1f);
        Open(true);
        Do("Free camera:  off");
        Do("Free camera:  ON");
        Open(false);
        Wait(0.2f);
        Expect(Only<ThirdPerson>() && Camera.main != p.view && ThirdPerson.wanted, "from over your shoulder it goes back over your shoulder");
        Press(Key.P);
        Wait(0.1f);
        Mannequin.Clear();
        Wait(0.1f);
    }

    /// <summary>For picture.mjs: the category Models, a row of every outfit and the view of the free camera.</summary>
    static void ModelsPictures(string folder)
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene("Range");
        Until("the range starts", () => Controls.enabled && Only<Player>());
        Wait(0.5f);
        Press(Key.F1);
        Wait(0.2f);
        var menu = Only<DebugMenu>();
        Press(Key.F1);
        Wait(0.2f);
        FreeCamAndModels(menu, words =>
        {
            Expect(menu.Find(words), "there's a button " + words);
            menu.GetComponentsInChildren<UnityEngine.UI.Button>().First(b => b.GetComponentInChildren<UnityEngine.UI.Text>().text == words).onClick.Invoke();
            Wait(0.1f);
        }, folder);
        Console.WriteLine("pictures of the models are in " + folder);
    }

    /// <summary>The wooden targets have the health of a player, fall over without it, and stand up again. Shot with a real gun.</summary>
    static void WoodTargets()
    {
        var all = UnityEngine.Object.FindObjectsByType<WoodTarget>(FindObjectsInactive.Exclude);
        Expect(all.Length == 16, $"there are 16 targets, not {all.Length}");
        Expect(all.All(t => Shootables.All.Contains(t)), "the knife finds them");
        var p = Only<Player>();
        var target = all.OrderBy(t => Vector3.Distance(t.Feet, p.transform.position)).First();
        Transform Part(string name) => target.GetComponentsInChildren<HitPart>().First(h => h.name == name).transform;
        float Tilt() => Vector3.Angle(Part("Body").up, Vector3.up);
        void Aim(Vector3 at)
        {
            var to = at - p.head.position;
            p.move.yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            p.move.pitch = Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
        }
        void Shoot(string part, string id)
        {
            p.guns.Carry(id);
            p.move.Teleport(target.Feet - target.transform.forward * 4f, 0f);
            Mini.Between = () => Aim(Part(part).position);
            Wait(1.2f);
            Mouse.current.leftButton.Set(true);
            Mini.Frame(Frame);
            Mini.Frame(Frame);
            Mouse.current.leftButton.Set(false);
        }
        Expect(target.life.health == new Vitals().health, "a target starts with the health of a player");
        Shoot("Body", "jericho");
        var body = new Vitals().health - target.life.health;
        Expect(body > 0f && target.life.alive, $"one pistol bullet in the body hurts and doesn't fell it ({body})");
        Wait(6f);
        Expect(target.life.health == new Vitals().health && Tilt() < 0.5f, $"it heals like a player and stands still ({target.life.health}, {Tilt()})");
        Shoot("Head", "jericho");
        var head = target.life.alive ? new Vitals().health - target.life.health : 999f;
        Expect(head > body, $"the head counts for more ({head}, body {body})");
        Wait(6f);
        Expect(!target.TakeHit(99f, false, Part("Body").position, target.transform.forward) && target.life.alive, "99 is not enough");
        Expect(target.TakeHit(1f, false, Part("Body").position, target.transform.forward) && !target.life.alive, "100 is");
        Until("it lies on its back", () => Tilt() > 85f, 2f);
        Expect(Part("Head").position.z > target.Feet.z + 1f, "it falls away from you");
        Expect(!target.TakeHit(50f, false, Part("Body").position, target.transform.forward), "you can't fell it twice");
        Until("it stands again", () => target.life.alive && Tilt() < 0.5f, 6f);
        Expect(target.life.health == new Vitals().health, "with all its health");
        Mini.Between = null;
        p.move.Teleport(Vector3.zero, 0f);
        Wait(0.5f);
    }

    static void RangePictures(string folder)
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene("Range");
        Until("the range starts", () => Controls.enabled && Only<Player>());
        Only<Player>().guns.Carry("m4");
        Wait(1.5f);
        Picture.Write(folder + "/start.json");
        Picture.Write(folder + "/line.json", new Vector3(9f, 1.9f, -8.5f), new Vector3(-3f, 2.6f, 14f), 60f);
        Picture.Write(folder + "/field.json", new Vector3(-3f, 1.7f, 7f), new Vector3(1f, 5.5f, 60f), 55f);
        var targets = UnityEngine.Object.FindObjectsByType<WoodTarget>(FindObjectsInactive.Exclude).OrderBy(t => Vector3.Distance(t.Feet, new Vector3(-9, 0, 0))).ToArray();
        var dice = new System.Random(5);
        foreach (var t in targets.Take(2))
            for (var i = 0; i < 5; i++)
                t.TakeHit(15f, false, t.Feet + new Vector3((float)dice.NextDouble() * 0.3f - 0.15f, 0.8f + (float)dice.NextDouble() * 0.9f, 0), t.transform.forward);
        Wait(0.06f);
        Picture.Write(folder + "/targets.json", new Vector3(-8.6f, 1.55f, 10.2f), new Vector3(-9.7f, 1.15f, 13.7f), 50f);
        Wait(1.5f);
        targets[0].TakeHit(100f, false, targets[0].Feet + Vector3.up, targets[0].transform.forward);
        Wait(0.33f);
        Picture.Write(folder + "/fall.json", new Vector3(-7.4f, 1.6f, 10.6f), new Vector3(-9.6f, 0.9f, 14.2f), 50f);
        Picture.Write(folder + "/back.json", new Vector3(-2f, 1.7f, 45f), new Vector3(0f, 3.5f, 0f), 55f);
    }

    /// <summary>In the editor you press Play many times, and everything static stays from the time before.</summary>
    static void Again()
    {
        FreshHome("again");
        for (var time = 1; time <= 3; time++)
        {
            foreach (var place in new[] { "Downtown", "Range", "Home" })
            {
                var what = $"{place}, time {time}";
                Console.WriteLine(what);
                if (place == "Home")
                {
                    StartHome();
                    if (time == 1)
                        Click("Got it");
                    Old(what);
                    GoIntoTheCity();
                }
                else
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene(place);
                    Until(what, () => Controls.enabled && Only<Player>());
                }
                if (place == "Downtown")
                {
                    Only<Player>().vitals.god = true;
                    foreach (var kind in new[] { "walker", "runner", "brute", "boss" })
                        Only<ZombiesGame>().Make(kind, new Vector3(0, 0, 3f));
                    var z = Zombie.All[0];
                    Until("a zombie is up", () => z.OutOfGround);
                    Expect(z.GetComponentsInChildren<MeshCollider>().Length > 5, "bullets hit it");
                    Expect(Inside<float>(z, "nextVoice") < UnityEngine.Time.time + 5f, "zombies groan");
                }
                Wait(20f);
                Old(what);
                Mini.PlayAgain(typeof(Program).Assembly);
            }
        }

        static void Old(string what)
        {
            var old = Mini.Stale().ToArray();
            Expect(old.Length == 0, $"{what}: everything is new: {old.Length}, {string.Join(", ", old.Distinct().Take(8))}");
        }
    }

    /// <summary>P and Y, as they work in every mode: behind you, over the other shoulder, and back in your eyes.</summary>
    static void OverShoulder(string where)
    {
        var p = Only<Player>();
        float Beside() => Vector3.Dot(Camera.main.transform.position - p.view.transform.position, p.view.transform.right);
        Press(Key.P);
        Wait(0.1f);
        Expect(Camera.main && Camera.main != p.view && !p.view.enabled && Beside() > 0.3f, where + ": P puts the camera over your right shoulder");
        Expect(!OwnBody.Now || !OwnBody.Now.Me.Model.gameObject.activeInHierarchy, where + ": only one of you is drawn");
        Press(Key.Y);
        Wait(0.5f);
        Expect(Beside() < -0.3f, where + ": Y moves it over your left shoulder");
        Press(Key.Y);
        Wait(0.5f);
        Expect(Beside() > 0.3f, where + ": Y again moves it back");
        Press(Key.P);
        Wait(0.1f);
        Expect(Camera.main == p.view && p.view.enabled && !Only<ThirdPerson>(), where + ": P again, and you look out of your eyes");
    }

    static void Press(Key key)
    {
        Keyboard.current[key].Set(true);
        Mini.Frame(Frame);
        Keyboard.current[key].Set(false);
        Mini.Frame(Frame);
    }

    static void Click(string button)
    {
        foreach (var b in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Exclude))
            if (b.gameObject.name == button)
            {
                b.onClick.Invoke();
                return;
            }
        throw new Exception("There is no button " + button);
    }
}
