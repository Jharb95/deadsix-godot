// The home base and raids: alone, and with several copies of this program in one city.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using DeadSix;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

static partial class Program
{
    static RaidGame raid;
    static HomeGame Home => Only<HomeGame>();

    /// <summary>A home base of its own for every copy of this program, so they don't share a stash.</summary>
    static void FreshHome(string name)
    {
        Application.persistentDataPath = Path.Combine(Path.GetTempPath(), "mini-home-" + name + "-" + Environment.ProcessId);
        Directory.CreateDirectory(Application.persistentDataPath);
        Profile.Forget();
    }

    static T Inside<T>(object of, string field)
    {
        for (var t = of.GetType(); t != null; t = t.BaseType)
            if (t.GetField(field, BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public) is FieldInfo f)
                return (T)f.GetValue(of);
        throw new Exception("no " + field);
    }
    static Dictionary<int, LootBox> Boxes => Inside<Dictionary<int, LootBox>>(raid, "boxes");
    static Raider Mine => (Raider)raid.Me;

    static void Turn(Vector3 at)
    {
        var p = Only<Player>();
        var to = at - p.head.position;
        p.move.yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        p.move.pitch = Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
    }

    static Vector3 SpotOf(Usable u) => (Vector3)typeof(Usable).GetProperty("Spot", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(u);

    /// <summary>Stand in front of something and look at it.</summary>
    static void GoTo(Usable u, float far = 1f)
    {
        var p = Only<Player>();
        var at = u is LootBox b ? b.Front : u.transform.position + u.transform.forward * far;
        p.move.Teleport(at + Vector3.up * 0.05f, 0f);
        Mini.Frame(Frame);
        Turn(SpotOf(u));
        Mini.Frame(Frame);
        Turn(SpotOf(u));
    }

    static void RightClick(ItemSlot s) => RightClick(s, new Vector2(900, -400));
    /// <param name="at">from the top left corner of the screen, up is more: that's where the pivot of the layer below a menu is</param>
    static void RightClick(ItemSlot s, Vector2 at)
    {
        Mouse.current.position.v = at;
        s.OnPointerDown(new PointerEventData { button = PointerEventData.InputButton.Right });
    }
    /// <summary>One of the choices of the small menu.</summary>
    static void Choose(string words)
    {
        Mini.Frame(Frame);
        Expect(ItemMenu.IsOpen, "the menu is open");
        var b = Only<ItemMenu>().GetComponentsInChildren<UnityEngine.UI.Button>().FirstOrDefault(b => b.name == words);
        Expect(b, $"it has {words}: " + string.Join(", ", Choices()));
        b?.onClick.Invoke();
        Mini.Frame(Frame);
    }
    static string[] Choices() => Only<ItemMenu>() is ItemMenu m && m ? m.GetComponentsInChildren<UnityEngine.UI.Button>().Select(b => b.name).ToArray() : new string[0];
    static ItemSlot Slot(string where, Func<ItemSlot, bool> which) =>
        UnityEngine.Object.FindObjectsByType<ItemSlot>(FindObjectsInactive.Exclude).FirstOrDefault(s => s.where == where && s.stack != null && !s.unseen && which(s));

    static void DoubleClick(ItemSlot s) => s.OnPointerClick(new PointerEventData { button = PointerEventData.InputButton.Left, clickCount = 2 });
    static ItemSlot Square(string where, int i = 0) =>
        UnityEngine.Object.FindObjectsByType<ItemSlot>(FindObjectsInactive.Exclude).First(s => s.where == where && s.index == i);

    static void DragTo(ItemSlot from, ItemSlot to)
    {
        var e = new PointerEventData { button = PointerEventData.InputButton.Left };
        from.OnBeginDrag(e);
        from.OnDrag(e);
        to.OnDrop(e);
        from.OnEndDrag(new PointerEventData { button = PointerEventData.InputButton.Left, pointerCurrentRaycast = new RaycastResult { gameObject = to.gameObject } });
    }

    static void StartHome()
    {
        SceneManager.LoadScene("Home");
        Until("the home base is there", () => Home && Only<Player>() && (Controls.enabled || UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Exclude).Any(b => b.name == "Got it")));
        Wait(0.5f);
    }

    static void GoIntoTheCity(string role = "squad", bool mates = true)
    {
        (Profile.Me.role, Profile.Me.mates) = (role, mates);
        Home.Use(HomeSpot.What.Door);
        Wait(0.1f);
        var clock = Stopwatch.StartNew();
        Click("GO IN");
        Until("you're in the city", () =>
        {
            if ((raid = Only<RaidGame>()) && raid.Inside)
                return true;
            System.Threading.Thread.Sleep(2);       // the city is read on another thread, and that takes real time
            return false;
        }, 120f);
        Console.WriteLine($"in the city after {clock.Elapsed.TotalSeconds:0.0} s, {Only<Player>().transform.position}");
    }

    /// <summary>On the screen, the map in the corner and the big map: after you got out of it, until you're next to it.</summary>
    static void YourCarIsMarked(Car car)
    {
        var you = Only<Player>();
        var texts = Inside<List<UnityEngine.UI.Text>>(Only<Waypoints>(), "far");
        string Far() => string.Join(" ", texts.Where(t => t.enabled).Select(t => t.text));
        Expect(raid.MyCar == car, "your car is marked");
        Expect(Far() == "", "not on the screen while you stand next to it: " + Far());
        you.move.Teleport(CityMap.Now.start.at + Vector3.up * 0.1f, CityMap.Now.start.yaw);
        Wait(0.2f);
        var to = car.transform.position - you.transform.position;
        to.y = 0f;
        Expect(to.magnitude > 60f && Far() == $"{to.magnitude:0} m", $"how far your car is: {Far()}, {to.magnitude}");
        Expect(!raid.Map.On(car.transform.position, out _), "it's further away than the map in the corner shows");
        Press(Key.M);
        Wait(0.1f);
        var paper = UnityEngine.Object.FindObjectsByType<UnityEngine.UI.RawImage>(FindObjectsInactive.Exclude).First(i => i.name == "Map" && i.transform.parent.name == "Sheet").transform;
        var at = (car.transform.position - raid.Map.Center) * (860f / raid.Map.Metres);
        Mouse.current.position.v = paper.TransformPoint(new Vector3(at.x, at.z, 0));
        Wait(0.1f);
        var sign = paper.GetComponentsInChildren<Transform>(true).First(t => t.name == "Sign");
        Expect(sign.gameObject.activeSelf && sign.GetComponentInChildren<UnityEngine.UI.Text>().text == "Your car", "it's on the big map");
        Press(Key.Escape);
        Wait(0.1f);
    }

    /// <summary>The car you chose at home, from the garage to the street and back.</summary>
    static void OwnCar()
    {
        FreshHome("own car");
        StartHome();
        Click("Got it");
        Wait(0.2f);
        var me = Profile.Me;
        Expect(me.Drives == null, "no car yet");
        me.cash = 200000;
        me.BuyCar("falke");
        Expect(me.Drives?.id == "falke", "your first one is the one you take");
        me.BuyCar("kaze");
        Expect(me.Drives?.id == "falke", "and the second doesn't change that");
        StartHome();
        if (!Controls.enabled)
            Click("Got it");
        var p = Only<Player>();
        ThroughRedDoor();
        AtDoor(CarOf("kaze"));
        Press(Key.E);
        Wait(1.6f);
        Expect(Car.Mine && me.Drives?.id == "kaze", "the one you sat in last is the one you take");
        Press(Key.E);
        Wait(1.6f);
        Home.Use(HomeSpot.What.Door);
        Wait(0.1f);
        Click("Falke E3");
        Expect(me.Drives?.id == "falke", "or choose it at the door");
        Click("On foot");
        Expect(me.Drives == null, "or none");
        Click("Kaze S5");
        Click("Back");
        Profile.Forget();
        Expect(Profile.Me.Drives?.id == "kaze", "it's remembered");
        var seen = new HashSet<Vector3>();
        for (var time = 0; time < 2; time++)
        {
            GoIntoTheCity();
            foreach (var f in raid.fighters)
                f.shield = 1e9f;
            p = Only<Player>();
            Wait(0.5f);
            Expect(Spawned.Length == 1 && Car.Mine == Spawned[0] && Car.Mine.kind.id == "kaze", "you start in your car");
            var at = Car.Mine.transform.position;
            seen.Add(at);
            Expect(Mathf.Abs(at.x) > 195f || Mathf.Abs(at.z) > 155f, $"at the edge of the map: {at}");
            Expect(raid.exits.All(e => Vector3.Distance(e.transform.position, at) > 25f), "not next to an exit");
            Expect(raid.fighters.Where(f => f != raid.Me && f.team == raid.Me.team && f.alive).All(f => Vector3.Distance(f.At, at) < 15f), "your squad is there too: " + string.Join(" ", raid.fighters.Where(f => f.team == raid.Me.team).Select(f => f.At)));
            var ahead = Car.Mine.transform.forward;
            Expect(Vector3.Dot(ahead, -at) > 0f, "it points into the city");
            HoldUntil(new[] { Key.W }, () => Vector3.Distance(Car.Mine.transform.position, at) > 12f, 6f);
            Expect(Vector3.Distance(Car.Mine.transform.position, at) > 12f, $"and the way is free: {Vector3.Distance(Car.Mine.transform.position, at)}");
            var stopping = Car.Mine;
            HoldUntil(new[] { Key.Space }, () => stopping.Drive.Velocity.magnitude < 0.5f, 6f);
            Press(Key.E);
            Wait(1.7f);
            Expect(!Car.Mine, "out");
            YourCarIsMarked(stopping);
            if (time == 0)
                Leave1();
        }
        Console.WriteLine("started at " + string.Join(" and ", seen));
        var mine = Spawned[0];
        // every street has room for every car
        var fits = typeof(RaidGame).GetMethod("StreetFor", BindingFlags.Instance | BindingFlags.NonPublic);
        var street = new HashSet<Vector3>();
        for (var i = 0; i < 300; i++)
        {
            var asked = new object[] { raid.Me, CarKind.All[i % 3], null, null };
            Expect((bool)fits.Invoke(raid, asked), "there's a street");
            street.Add((Vector3)asked[2]);
        }
        Console.WriteLine($"{street.Count} places: " + string.Join(" ", street));
        Expect(street.All(s => Mathf.Abs(s.x) > 215f || Mathf.Abs(s.z) > 175f), "all at the edge");
        Expect(street.Count >= 4, "and several of them");
        // on its roof you can turn it back
        mine.Drive.Place(mine.transform.position + Vector3.up * 1.4f, Quaternion.Euler(0, 0, 180f));
        mine.Drive.Wake();
        Wait(2f);
        Expect(mine.Prompt(p).Contains("back on its wheels"), "on its roof: " + mine.Prompt(p));
        mine.Use(p);
        Wait(2f);
        Expect(mine.transform.up.y > 0.95f && mine.Prompt(p).Contains("get in"), "and it stands again: " + mine.Prompt(p));
        // somebody else's
        mine.whose = "Ann";
        mine.Use(p);
        Expect(!Car.Mine && mine.Prompt(p) == "This is Ann's car", "somebody else's stays shut");
        mine.whose = "";
        // the debug menu's button leaves it alone
        typeof(RaidGame).GetMethod("NoCars", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(raid, new object[] { false });
        Expect(Spawned.Length == 1, "it stays when the debug menu's cars go");
        Leave1();
        Expect(Profile.Me.Owns("kaze") && Profile.Me.Drives.id == "kaze", "and it's still yours at home");
        // cops go on foot
        GoIntoTheCity("cop");
        Wait(0.5f);
        Expect(Spawned.Length == 0 && !Car.Mine, "a cop goes on foot");
    }

    static void Leave1()
    {
        FlyOut(0);
        Wait(0.3f);
        Expect(Spawned.Length == 0, "your car leaves with you");
        GoHome();
    }

    /// <summary>The house, the stash, the trader, and a whole raid from the door to an exit.</summary>
    static void RaidAlone()
    {
        FreshHome("alone");
        StartHome();
        Expect(Profile.Me.cash == 2500, "you start with $2,500");
        Click("Got it");
        Wait(0.2f);
        AtHome();
        GoIntoTheCity();
        LookAround();
        OverShoulder("in a raid");
        foreach (var f in raid.fighters)
            f.shield = 1e9f;                                    // nobody dies while we try things
        Dots();
        TakeADrill();
        MapOfPlaces();
        Showroom();
        PawnShop();
        Loot1();
        TakeAll();
        Locked();
        ThroughWalls();
        WhaleEgg();
        Glass();
        BankFront();
        Vault();
        Things();
        Leave();
    }

    static UnityEngine.UI.Button TileOf(string id, bool yours) => UnityEngine.Object.FindObjectsByType<ItemSlot>(FindObjectsInactive.Exclude)
        .First(s => s.stack?.id == id && (s.GetComponent<RectTransform>().sizeDelta.x == ItemSlot.Size) == yours).GetComponent<UnityEngine.UI.Button>();

    static void PauseKeys()
    {
        Press(Key.Escape);
        Expect(!Controls.enabled && Inside<bool>(Only<GameBase>(), "paused"), "ESC with nothing open pauses");
        var sliders = UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Slider>(FindObjectsInactive.Exclude);
        Expect(sliders.Length == 9, $"two settings and seven volume sliders: {sliders.Length}");
        sliders.First(s => s.name == "Field of view").value = 95f;
        Expect(Prefs.fieldOfView == 95f, "a slider changes the setting");
        // each kind of sound has its own volume
        var hum = Sfx.Loop(Only<GameBase>().gameObject, "car_engine_low", 0f);
        var heard = Only<GameBase>().GetComponents<AudioSource>().Last();
        sliders.First(s => s.name == "Vehicles").value = 0.5f;
        Expect(Prefs.loud[(int)Sfx.Kind.Vehicles] == 0.5f && Mathf.Abs(heard.volume - 0.5f) < 0.001f && hum.volume == 1f,
            $"the Vehicles slider turns a running engine down at once: {heard.volume}");
        hum.volume = 0.4f;
        Expect(Mathf.Abs(heard.volume - 0.2f) < 0.001f, $"and what the game sets later too: {heard.volume}");
        sliders.First(s => s.name == "Guns").value = 0.26f;
        Expect(Prefs.loud[(int)Sfx.Kind.Guns] == 0.25f && Prefs.loud[(int)Sfx.Kind.Effects] == 1f, "Guns goes in steps of 5% and leaves the others alone");
        Sfx.Play("ak47_in");
        Sfx.Play("plate_in");
        var flat = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude).Where(s => s.name == "Flat" && s.clip).ToArray();
        Expect(flat.Any(s => s.clip.name == "ak47_in" && Mathf.Abs(s.volume - 0.25f) < 0.001f), "a reload is a gun sound");
        Expect(flat.Any(s => s.clip.name == "plate_in" && s.volume == 1f), "an armor plate is not");
        sliders.First(s => s.name == "Master").value = 0.5f;
        Expect(AudioListener.volume == 0.5f, "Master is the volume of everything");
        Prefs.Save();
        Expect(PlayerPrefs.GetFloat("volume_vehicles", 1f) == 0.5f && PlayerPrefs.GetFloat("volume_guns", 1f) == 0.25f, "they're remembered");
        sliders.First(s => s.name == "Vehicles").value = 1f;
        sliders.First(s => s.name == "Guns").value = 1f;
        sliders.First(s => s.name == "Master").value = 0.7f;
        hum.Stop();
        UnityEngine.Object.Destroy(heard);
        Prefs.Save();
        Click("Resume");
        Wait(0.1f);
        Expect(Controls.enabled && !Only<PauseMenu>(), "Resume goes on");
        Press(Key.Escape);
        Press(Key.Escape);
        Expect(Controls.enabled && !Inside<bool>(Only<GameBase>(), "paused"), "and goes on");
    }

    /// <summary>C keeps you down until you press it again, sprint or jump. With the setting: only as long as you hold it.</summary>
    static void Crouching()
    {
        var move = Only<Player>().move;
        void After(Key key, bool down, string what)
        {
            Press(key);
            Wait(0.4f);
            Expect(move.crouch == (down ? 1f : 0f) && move.grounded, $"{what}: {move.crouch}");
        }
        After(Key.C, true, "C crouches");
        After(Key.C, false, "C again stands up");
        After(Key.C, true, "down");
        After(Key.LeftShift, false, "sprinting stands up");
        After(Key.C, true, "down");
        After(Key.Space, false, "jumping stands up, without a jump");
        After(Key.C, true, "down");
        PauseKeys();
        Wait(0.4f);
        Expect(move.crouch == 1f, "a pause doesn't change it");
        Press(Key.Escape);
        Expect(!Prefs.holdCrouch, "it's a toggle at first");
        Prefs.holdCrouch = true;
        Click("Resume");
        Wait(0.4f);
        Expect(move.crouch == 0f, "nobody holds it");
        Keyboard.current[Key.C].Set(true);
        Wait(0.4f);
        Expect(move.crouch == 1f, "holding it");
        Keyboard.current[Key.C].Set(false);
        Wait(0.4f);
        Expect(move.crouch == 0f, "letting go");
        Prefs.holdCrouch = false;
        Prefs.Save();
    }

    static void AtHome()
    {
        var me = Profile.Me;
        // the stash: something out of it and back
        var spots = UnityEngine.Object.FindObjectsByType<HomeSpot>(FindObjectsInactive.Exclude);
        Expect(spots.Length >= 5, $"there are places to use: {spots.Length}");
        foreach (var s in spots)
        {
            GoTo(s);
            Expect(Usable.InReach(Only<Player>()) == s || Usable.InReach(Only<Player>()) is HomeSpot or SwingDoor, "you can reach " + s.name);
        }
        Press(Key.Tab);
        Wait(0.1f);
        var gun = Slot("other", s => s.stack.id == "m870");
        Expect(gun, "the shotgun is in the stash");
        DragTo(gun, UnityEngine.Object.FindObjectsByType<ItemSlot>(FindObjectsInactive.Exclude).First(s => s.where == "primary"));
        Wait(0.1f);
        Expect(me.kit.worn[0]?.id == "m870" && me.stash.Any(s => s?.id == "mp5"), "it changes places with your gun");
        RightClick(Slot("other", s => s.stack.id == "mp5"));
        Choose("Pack");
        RightClick(Slot("other", s => s.stack.id == "plate"));
        Choose("Pack");
        Wait(0.1f);
        Press(Key.Tab);
        Expect(!Only<BagScreen>(), "TAB closes it");
        // the trader
        Home.Use(HomeSpot.What.Trader);
        Wait(0.1f);
        var cash = me.cash;
        Expect(me.Buy("bandage", 1) == null && me.cash < cash, "you can buy a bandage");
        Expect(me.Buy("drill", 1) != null || me.cash >= 0, "and not more than you can pay");
        foreach (var tab in new[] { "Ammo", "Armor", "Tools", "Guns" })
            foreach (var b in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Exclude).Where(b => b.name.StartsWith(tab)).Take(1).ToArray())
            {
                b.onClick.Invoke();
                Wait(0.05f);
            }
        // Muzz: "It shouldn't be that easy": the trader at home doesn't buy any more, only the pawn shop in the city does (PawnShop)
        me.cash = 2500;
        Expect(!TileOf("ak47", true) && me.stash.Any(s => s?.id == "ak47"), "you can't sell a gun at home");
        Expect(UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Exclude).Any(t => t.text == ShopScreen.NoSale), "it says where you can");
        Expect(!UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Exclude).Any(t => t.text.StartsWith("Sell all")), "and there's no button to sell everything");
        // $4,100, as when the AK-47 could still be sold here: then a SCAR and a pistol
        (me.cash, me.stash[Array.FindIndex(me.stash, s => s?.id == "ak47")]) = (4100, null);
        Click("Close");
        Wait(0.1f);
        Home.Use(HomeSpot.What.Trader);
        Wait(0.1f);
        TileOf("scar", false).onClick.Invoke();
        Wait(0.1f);
        Expect(me.cash == 260 && me.stash.Any(s => s?.id == "scar"), $"you can buy a SCAR: {me.cash}");
        TileOf("jericho", false).onClick.Invoke();
        Wait(0.1f);
        Expect(me.cash == 20 && me.stash.Any(s => s?.id == "jericho"), $"and a pistol: {me.cash}");
        TileOf("jericho", false).onClick.Invoke();
        Wait(0.1f);
        Expect(UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Exclude).Any(t => t.text == "You can't afford that"), "it says why you can't buy more");
        (me.cash, me.stash[Array.FindIndex(me.stash, s => s?.id == "scar")]) = (5000, null);
        Click("Close");
        Wait(0.1f);
        Expect(!Only<ShopScreen>() && Controls.enabled, "Close closes the trader");
        // Escape closes a screen, and only the next one pauses
        foreach (var what in new[] { HomeSpot.What.Stash, HomeSpot.What.Trader, HomeSpot.What.Door })
        {
            Home.Use(what);
            Wait(0.1f);
            Press(Key.Escape);
            Wait(0.1f);
            Expect(!Only<BagScreen>() && !Only<ShopScreen>() && !Only<DoorScreen>() && Controls.enabled && Time.timeScale > 0f, $"ESC closes the {what}, without pausing");
        }
        PauseKeys();
        Crouching();
        // the file
        var before = JsonUtility.Peek(me);
        me.Save();
        Profile.Forget();
        Expect(JsonUtility.Peek(Profile.Me) == before, "it's the same after reading it again");
        // the drill and the keys for the raid, and room for them
        me = Profile.Me;
        me.kit.Put("bag", 0, Stack.Of("bag_large"));
        foreach (var id in new[] { "drill", "key_green", "key_purple", "key_gold" })
            Expect(me.kit.Add(Stack.Of(id)) == 0, "there's room for " + id);
        me.Save();
        Console.WriteLine("home: " + string.Join(", ", me.kit.Everything.Select(s => s.n + " " + s.id)));
    }

    static int Owned(string id) => Profile.Me.kit.Everything.Concat(Profile.Me.stash).Count(s => s?.id == id);

    /// <summary>
    /// Muzz's six AK-47s: the raid before was cut off by stopping Play in the editor, which keeps Profile.Me, and its RaidGame still
    /// listened to your things. Then double clicks, and guns in pockets.
    /// </summary>
    static void Stash()
    {
        FreshHome("stash");
        StartHome();
        Click("Got it");
        GoIntoTheCity("squad", false);
        StartHome();
        if (!Controls.enabled)
            Click("Got it");
        var me = Profile.Me;
        Press(Key.Tab);
        Wait(0.1f);
        for (var i = 0; i < 3; i++)
            DragTo(Square("primary"), Square("other", 20 + i));
        Expect(me.kit.worn[0] == null && Square("primary").stack == null, "your gun is off");
        Expect(Owned("mp5") == 1 && me.stash[20]?.id == "mp5", $"and once in the stash: {Owned("mp5")}");

        DoubleClick(Slot("other", s => s.stack.id == "ak47"));
        Expect(me.kit.worn[0]?.id == "ak47" && Square("primary").stack?.id == "ak47", "double click puts the AK-47 in your hands");
        DoubleClick(Slot("other", s => s.stack.id == "m870"));
        Expect(Square("primary").stack?.id == "m870" && Slot("other", s => s.stack.id == "ak47"), "the next one changes places with it");
        DoubleClick(Slot("other", s => s.stack.id == "vest"));
        Expect(me.kit.worn[2].armor == 0f && me.stash.Any(s => s?.id == "vest" && s.armor == 50f), "a vest too");
        DoubleClick(Square("primary"));
        Expect(me.kit.worn[0] == null && Owned("m870") == 1, "on what you wear: back into the stash");

        DragTo(Slot("other", s => s.stack.id == "ak47"), Square("pockets", 3));
        Expect(me.kit.pockets[3]?.id == "ak47" && Square("pockets", 3).stack?.id == "ak47", "a gun goes in a pocket");
        DoubleClick(Square("pockets", 3));
        Expect(me.kit.worn[0]?.id == "ak47" && me.kit.pockets[3] == null, "and from there in your hands");
        RightClick(Slot("other", s => s.stack.id == "m870"));
        Expect(me.stash.Any(s => s?.id == "m870"), "a right click alone does nothing");
        Choose("Pack");
        Expect(me.kit.pack.Any(s => s?.id == "m870") && me.kit.worn[0].id == "ak47", "Pack packs it");
        ItemMenus();
        TicketAtHome();
        me = Profile.Me;

        // a smaller backpack with too much in this one
        me.Store(Stack.Of("bag_large"));
        for (var i = 0; i < me.kit.pack.Length; i++)
            me.kit.Set("pack", i, me.kit.pack[i] ?? Stack.Of("scrap", 20));
        me.kit.Tell();
        DoubleClick(Slot("other", s => s.stack.id == "bag_large"));
        Expect(me.kit.worn[3].id == "bag_large" && me.kit.pack.Length == 24 && Owned("bag_small") == 2, "a bigger backpack with everything in it");
        me.kit.Put("pack", 12, Stack.Of("scrap", 20));
        DoubleClick(Slot("other", s => s.stack.id == "bag_small"));
        Expect(me.kit.worn[3].id == "bag_large" && Owned("bag_small") == 2, "but not back to a small one");

        // no room
        for (var i = 0; i < me.kit.pack.Length; i++)
            me.kit.Set("pack", i, me.kit.pack[i] ?? Stack.Of("scrap", 20));
        me.kit.Put("pockets", 3, Stack.Of("scrap", 20));
        me.stash[40] = Stack.Of("drill");
        me.kit.Tell();
        DoubleClick(Square("other", 40));
        Expect(me.stash[40]?.id == "drill" && UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Exclude).Any(t => t.text == "Your inventory is full"), "it says when there's no room");
        foreach (var id in new[] { "mp5", "ak47", "m870", "jericho" })
            Expect(Owned(id) == 1, $"still one {id}: {Owned(id)}");
        Press(Key.Tab);
        // the raid that was cut off also stopped F after one thing in the next one
        GoIntoTheCity("squad", false);
        foreach (var f in raid.fighters)
            f.shield = 1e9f;
        TakeAll();
        TicketInTheCity();
        DebugInTheCity();
    }

    static void ItemMenus()
    {
        var me = Profile.Me;
        RightClick(Square("primary"));
        Expect(string.Join(",", Choices()) == "Take off,Put in stash", "what you can do with the gun you wear: " + string.Join(",", Choices()));
        Press(Key.Escape);
        Expect(!ItemMenu.IsOpen && Only<BagScreen>(), "ESC closes only the menu");
        RightClick(Square("primary"));
        Mouse.current.position.v = new Vector2(3, 3);
        Mouse.current.leftButton.Set(true);
        Mini.Frame(Frame);
        Mouse.current.leftButton.Set(false);
        Mini.Frame(Frame);
        Expect(!ItemMenu.IsOpen, "a click next to it too");
        MenuAtTheMouse();
        RightClick(Square("primary"));
        Choose("Take off");
        Expect(me.kit.worn[0] == null && Owned("ak47") == 1 && me.kit.pack.Any(s => s?.id == "ak47"), "it's off, and in your backpack");
        RightClick(Slot("pack", s => s.stack.id == "ak47"));
        Choose("Equip");
        Expect(me.kit.worn[0]?.id == "ak47" && Owned("ak47") == 1, "and back on");
        me.kit.Put("pockets", 3, Stack.Of("cash", 9));
        RightClick(Square("pockets", 3));
        Choose("Split in half");
        Expect(me.kit.pockets[3].n == 5 && me.kit.Count("cash") == 9, $"split: {me.kit.pockets[3].n} of {me.kit.Count("cash")}");
        Keyboard.current[Key.X].Set(true);
        Mini.Frame(Frame);
        Square("pockets", 3).OnPointerClick(new PointerEventData { button = PointerEventData.InputButton.Left, clickCount = 1 });
        Keyboard.current[Key.X].Set(false);
        Mini.Frame(Frame);
        Expect(me.kit.Count("cash") == 9, "at home there's no ground to drop it on");
        me.kit.Take("cash", 9);
    }

    /// <summary>Its top is where you clicked, with the mouse in the middle, and at the edges it stays on the screen.</summary>
    static void MenuAtTheMouse()
    {
        foreach (var at in new[] { new Vector2(900, -400), new Vector2(300, -200), new Vector2(3, -3), new Vector2(1917, -1077), new Vector2(3, -1077) })
        {
            RightClick(Square("primary"), at);
            Mini.Frame(Frame);
            Expect(ItemMenu.IsOpen, $"it stays open at {at}");
            var r = (RectTransform)Only<ItemMenu>().transform;
            // from the top left corner of the screen
            var left = r.anchorMin.x * 1920f + r.anchoredPosition.x - r.pivot.x * r.sizeDelta.x;
            var top = (r.anchorMin.y - 1f) * 1080f + r.anchoredPosition.y + (1f - r.pivot.y) * r.sizeDelta.y;
            var (wide, tall) = (r.sizeDelta.x, r.sizeDelta.y);
            Expect(left >= 0 && left + wide <= 1920 && top <= 0 && top - tall >= -1080, $"all of it is on the screen: {left} {top} {wide} {tall}");
            Expect(at.x >= left && at.x <= left + wide && at.y <= top && at.y >= top - tall, $"and it's at the mouse {at}: {left} {top}");
            if (at.x == 900 || at.x == 300)
                Expect(Mathf.Abs(left + wide / 2f - at.x) < 0.1f && Mathf.Abs(top - at.y) < 0.1f, $"under the mouse {at}: {left} {top}");
        }
        RightClick(Square("primary"));
        Mouse.current.position.v += new Vector2(0, 15);
        Mini.Frame(Frame);
        Expect(ItemMenu.IsOpen, "a little next to it is fine");
        Mouse.current.position.v += new Vector2(0, 15);
        Mini.Frame(Frame);
        Expect(!ItemMenu.IsOpen, "it's gone when the mouse leaves");
    }

    /// <summary>Rubs over the whole ticket like a hand would.</summary>
    static void RubItAll(float rows = 14)
    {
        var card = Only<ScratchTicket>().transform.Find("Ticket");
        Mouse.current.leftButton.Set(true);
        for (var row = 0; row < rows; row++)
            for (var i = 0; i <= 12; i++)
            {
                var x = row % 2 == 0 ? i / 12f : 1f - i / 12f;
                Mouse.current.position.v = card.TransformPoint(new Vector3(24 + 412 * x - 230, 382 - (160 + 309 * (row + 0.5f) / 14f), 0));
                Mini.Frame(Frame);
            }
        Mouse.current.leftButton.Set(false);
    }

    static void TicketAtHome()
    {
        var me = Profile.Me;
        // the odds, and that every ticket pays what it was drawn for
        var many = 200000;
        var paid = Enumerable.Range(0, many).Select(_ => new Tickets().Prize).ToArray();
        Console.WriteLine($"tickets: {100.0 * paid.Count(p => p > 0) / many:0.0}% win, on average {paid.Average():0} dollars, " + string.Join(", ", Tickets.Prizes.Select(p => $"{p.prize}: {paid.Count(q => q == p.prize)}")));
        Expect(Mathf.Abs(paid.Count(p => p > 0) / (float)many - Tickets.Prizes.Sum(p => p.odds)) < 0.006f, "one in four wins");
        for (var p = -1; p < Tickets.Prizes.Length; p++)
            Expect(Enumerable.Range(0, 3000).All(_ => new Tickets(p) is var t && t.Prize == (p < 0 ? 0 : Tickets.Prizes[p].prize) && t.under.Count(u => u == 0) == 0), "a ticket for " + p);
        var share = Loot.Tables.Keys.ToDictionary(k => k, k => Enumerable.Range(0, 4000).Count(_ => Loot.Roll(k).Any(s => s.id == "ticket")) / 40);
        Console.WriteLine("tickets in: " + string.Join(", ", share.Where(s => s.Value > 0).Select(s => $"{s.Key} {s.Value}%")));
        Expect(share["medical"] == 0 && share["medicine"] == 0 && share["register"] > 5, "not in first aid cabinets");

        me.stash[45] = Stack.Of("ticket", 3);
        me.kit.Tell();
        RightClick(Square("other", 45));
        Choose("Scratch");
        Wait(0.6f);
        var on = Only<ScratchTicket>();
        Expect(on && !Only<BagScreen>() && me.stash[45].n == 3, "the ticket lies in front of you");
        Click("Put it away");
        Wait(0.1f);
        Expect(!Only<ScratchTicket>() && Only<BagScreen>() && me.stash[45].n == 3, "you can put it back without scratching");
        RightClick(Square("other", 45));
        Choose("Scratch");
        Wait(0.6f);
        on = Only<ScratchTicket>();
        var t = Inside<Tickets>(on, "ticket");
        RubItAll(4);
        var opened = Inside<bool[]>(on, "open").Count(o => o);
        Expect(opened > 0 && opened < 12 && !Inside<bool>(on, "over"), $"the first row is off: {opened}");
        RubItAll();
        Until("it's all off", () => Inside<bool>(on, "over"), 3f);
        int Won() => me.stash.Concat(me.kit.Everything).Where(s => s?.id == Tickets.Winner).Sum(Items.Worth);
        Expect(me.stash[45].n == 2 && Won() == t.Prize, $"one is used, and it paid {t.Prize}: {Won()}");
        Click("Next ticket  (2 left)");
        Wait(0.5f);
        // a winner, and closing the screen halfway
        typeof(ScratchTicket).GetField("ticket", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(on, new Tickets(4));
        var had = Won();
        RubItAll(4);
        Press(Key.Escape);
        Wait(0.2f);
        Expect(!Only<ScratchTicket>() && me.stash[45].n == 1 && Won() == had + 2500, $"closing it halfway doesn't lose the prize: {Won() - had}");
        me.Save();
        Profile.Forget();
        me = Profile.Me;
        Expect(Won() == had + 2500, "a winning ticket is still worth that after reading the file");
        // only the pawn shop pays it out. Bills that were still lying around at home are money when the file is read
        var cash = me.cash;
        me.stash[46] = Stack.Of("cash_bundle", 2);
        me.stash[47] = new Stack { id = Items.Roll, n = 1, mag = 730 };
        me.Save();
        Profile.Forget();
        me = Profile.Me;
        Expect(me.cash == cash + 2730 && me.stash[46] == null && me.stash[47] == null && Won() == had + 2500, $"bills at home are money, a winning ticket isn't yet: {me.cash - cash}");
        for (var i = 0; i < me.stash.Length; i++)
            if (me.stash[i] != null && Items.Kind(me.stash[i].id) == "valuable")
                (me.cash, me.stash[i]) = (me.cash + Items.Worth(me.stash[i]), null);
        me.stash[45] = null;
        Press(Key.Tab);
        Wait(0.1f);
    }

    static void DebugInTheCity()
    {
        var p = Only<Player>();
        Press(Key.F1);
        Wait(0.2f);
        var menu = Only<DebugMenu>();
        Expect(menu && menu.Open && !Controls.enabled, "F1 opens the debug menu");
        UnityEngine.UI.Button B(string words) => menu.GetComponentsInChildren<UnityEngine.UI.Button>(true).First(b => b.GetComponentInChildren<UnityEngine.UI.Text>().text is string t && (t == words || t.StartsWith(words) && words.Length > 2));
        void Do(string words) { B(words).onClick.Invoke(); Wait(0.1f); }
        foreach (var i in Items.Everything)
            Expect(menu.GetComponentsInChildren<UnityEngine.UI.Text>(true).Any(t => t.text == i.name), "there's a button for " + i.name);
        // categories: tabs across the top, and only the chosen one's options are there
        bool Shown(string words) => menu.GetComponentsInChildren<UnityEngine.UI.Text>().Any(t => t.text == words);
        Expect(string.Join(", ", menu.Categories) == "You, Money, Spawn, Go to, Raid, Police, Items, Models, Graphics, Tuning", "the categories of the raid: " + string.Join(", ", menu.Categories));
        Expect(menu.Categories.All(c => Shown(c.ToUpperInvariant())), "every category has a tab");
        Expect(menu.Chosen == "You" && Shown("God mode:  off") && !Shown("Give me C4") && !Shown("Laptop"), "it opens on the first category, without the options of the others");
        Press(Key.E);
        Wait(0.1f);
        Expect(menu.Chosen == "Money" && !Shown("God mode:  off") && Shown("+$10,000"), "E goes to the next category");
        Press(Key.Q);
        Press(Key.Q);
        Wait(0.1f);
        Expect(menu.Chosen == "Tuning" && Shown("Reset all to 1x") && !Shown("+$10,000"), "Q goes back, and around to the last");
        Expect(menu.Find("Give me C4") && menu.Chosen == "Go to" && Shown("Give me C4") && !Shown("Laptop"), "an option is found in its category");
        Expect(Shown("Close  (F1)") && menu.Go("Police") && Shown("Close  (F1)") && !menu.Go("Nothing"), "the close button is there in every category");
        Do("Empty my backpack");
        Do("Empty my pockets");
        Do("Lottery ticket");
        Do("Gold bar");
        Do("Winning ticket");
        Expect(raid.kit.Count("ticket") == 1 && raid.kit.Count("gold") == 1 && raid.kit.Count(Tickets.Winner) == 1, "you get what you press");
        for (var i = 0; i < 30; i++)
            B("Mini drill").onClick.Invoke();
        Wait(0.2f);
        Expect(raid.kit.Everything.Sum(s => s.id == "drill" ? s.n : 0) + Boxes.Values.Where(b => b.kind == "bag").Sum(b => b.stacks.Count(s => s.id == "drill")) == 30, "what doesn't fit lies on the ground");
        Do("Empty my backpack");
        Do("Empty my pockets");
        Do("$1,000");
        Do("$10,000");
        Expect(raid.kit.Count("cash_bundle") == 11, $"$11,000 in your bag: {raid.kit.Count("cash_bundle")}");
        Do("Empty my backpack");
        Do("Empty my pockets");
        var rich = Profile.Me.cash;
        Do("+$100,000");
        Expect(Profile.Me.cash == rich + 100000, "and money at home, from the city");
        Profile.Me.cash = rich;
        Do("Full armor");
        Expect(p.vitals.vest && p.vitals.armor == Vitals.VestPlates * Vitals.Plate, $"full armor: {p.vitals.armor}");
        Do("God mode");
        p.TakeDamage(500f);
        Expect(p.alive && p.vitals.god, "god mode");
        Do("God mode");
        Do("Put me on the ground");
        Expect(raid.downed && RaidGame.Downed(raid.Me), "down");
        Press(Key.F1);
        Do("Get me up");
        Expect(!raid.downed, "and up");
        Do("Full armor");
        Do("Put the nearest robber down");
        Expect(raid.fighters.Any(f => f.bot && RaidGame.Downed(f)), "a robber is down");
        foreach (var where in new[] { "Next exit", "Next person", "Next safe", "Next drill", "Next till", "Go" })
        {
            var was = p.transform.position;
            Do(where);
            Expect((p.transform.position - was).magnitude > 1f && p.transform.position.y > -5f, $"{where}: {p.transform.position}");
        }
        Spawns(Do);
        Do("Freeze everybody");
        Wait(1f);
        Do("Open every lock");
        Expect(Boxes.Values.All(b => b.open), "every lock is open");
        Do("Fill everything again");
        Expect(Boxes.Values.Where(b => b.OfCity).All(b => !b.empty), "everything is full again");
        Do("You're wanted");
        Do("Computer players don't see you");
        Expect(raid.fighters.Where(f => f.bot).All(f => !raid.EnemiesOf(f).Contains(raid.Me)), "nobody sees you");
        var at = raid.fighters.Where(f => f.alive && f.Here && f.bot).ToDictionary(f => f, f => f.At);
        Wait(1.5f);
        Expect(at.All(a => !a.Key.Here || (a.Key.At - a.Value).magnitude < 0.05f), "nobody moves");
        Do("Freeze everybody");
        Do("Ring an alarm here");
        Press(Key.F1);
        Wait(0.1f);
        Expect(!menu.Open && Controls.enabled, "F1 closes it");
        Press(Key.F1);
        Press(Key.Escape);
        Wait(0.1f);
        Expect(!menu.Open && Controls.enabled, "ESC too");
        Press(Key.F1);
        Console.WriteLine($"armor {p.vitals.armor}, health {p.vitals.health}");
        Do("Full armor");                                       // somebody may have shot at you since
        Do("Leave now");
        Until("you're out", () => raid.how == "left", 2f);
        Expect(!menu.Open && Profile.Me.kit.Count("ticket") + Profile.Me.kit.Count("gold") == 0 && Profile.Me.kit.worn[2].armor == Vitals.VestPlates * Vitals.Plate, "and keep what you have");
        StartHome();
        if (!Controls.enabled)
            Click("Got it");
        Press(Key.F1);
        Wait(0.1f);
        menu = Only<DebugMenu>();
        var cash = Profile.Me.cash;
        Expect(string.Join(", ", menu.Categories) is "Player, Money, Items, Models, Graphics, Tuning" or "Player, Garage, Money, Items, Models, Graphics, Tuning", "the categories at home: " + string.Join(", ", menu.Categories));
        Do("+$10,000");
        Do("Laptop");
        Expect(Profile.Me.cash == cash + 10000 && Profile.Me.stash.Any(s => s?.id == "laptop"), "at home it goes in your stash");
        Press(Key.F1);
        Expect(!menu.Open && Controls.enabled, "and closes");
    }

    static Car[] Spawned => Inside<List<Car>>(raid, "spawned").Where(c => c).ToArray();
    static Fighter[] Extras => raid.fighters.Skip(25).Where(f => f.alive).ToArray();

    /// <summary>Somewhere with room for a car, looking at it.</summary>
    static void ToTheStreet()
    {
        var p = Only<Player>();
        var room = typeof(RaidGame).GetMethod("RoomFor", BindingFlags.Instance | BindingFlags.NonPublic);
        foreach (var spot in CityMap.Now.cops.Concat(CityMap.Now.exits).Concat(CityMap.Now.spawns))
            for (var yaw = 0f; yaw < 360f; yaw += 45f)
            {
                p.move.Teleport(spot.at + Vector3.up * 0.1f, yaw);
                Mini.Frame(Frame);
                var ahead = p.transform.position + Quaternion.Euler(0, yaw, 0) * Vector3.forward * 5f;
                if ((bool)room.Invoke(raid, new object[] { CarKind.Get("hoshi").size, ahead, yaw - 90f, null, 0.08f }))
                    return;
            }
        Expect(false, "there's a street with room for a car");
    }

    /// <summary>Drive a car the debug menu made, over a ramp and over somebody.</summary>
    static void DriveInTheCity(Player p, Car car, Action<string> press)
    {
        var (from, facing) = (car.transform.position, car.transform.rotation);
        foreach (var keys in new[] { new[] { Key.W }, new[] { Key.W, Key.D }, new[] { Key.S, Key.A }, new[] { Key.W, Key.A } })
        {
            HoldUntil(keys, () => false, 2f);
            var at = car.transform.position;
            Expect(!float.IsNaN(at.x + at.y + at.z) && at.y > from.y - 1f && at.y < from.y + 3f && car.transform.up.y > 0.5f, $"driving in the city: {at}, was {from}, up {car.transform.up.y}");
        }
        Expect((car.transform.position - from).magnitude > 1f, $"it went somewhere: {(car.transform.position - from).magnitude}");
        // somebody in the way
        car.Drive.Place(from, facing);                          // as it stood: that way the street is free, wherever it points by now
        var who = raid.fighters.First(f => f.bot && f.alive && f.body && f.team != raid.Me.team);
        (who.shield, who.health) = (0f, 100f);
        ((Raider)who).armor = 0f;
        car.Drive.Wake();
        car.Drive.Body.linearVelocity = car.transform.forward * 14f;
        who.body.now.at = who.body.transform.position = car.transform.position + car.transform.forward * (car.kind.size.z / 2f);
        for (var i = 0; i < 6; i++)
            Mini.Frame(Frame);
        Expect(!who.alive || RaidGame.Downed(who) || who.health < 30f, $"run over at 50 km/h: {who.health}");
        HoldUntil(new[] { Key.Space }, () => car.Drive.Velocity.magnitude < 1f, 6f);
        Press(Key.F1);
        ToTheStreet();
        Wait(0.2f);
        Expect(!Car.Mine, "teleported out of it");
        var ask = typeof(RaidGame).GetMethod("SpawnRamp", BindingFlags.Instance | BindingFlags.NonPublic);
        press("Jump ramp");                                     // it says so if there's no room: look another way then
        foreach (var spot in CityMap.Now.cops)
            for (var yaw = 0f; yaw < 360f && !Only<JumpRamp>(); yaw += 45f)
            {
                p.move.Teleport(spot.at + Vector3.up * 0.1f, yaw);
                Mini.Frame(Frame);
                ask.Invoke(raid, null);
            }
        var ramp = Only<JumpRamp>();
        Expect(ramp && Vector3.Distance(ramp.transform.position, p.transform.position) < 27f, "a ramp in front of you");
        Press(Key.F1);
        AtDoor(car);
        car.Use(p);
        Wait(1.8f);
        Expect(Car.Mine == car, "and in again");
    }

    /// <summary>Cars, cops and robbers out of the debug menu.</summary>
    static void Spawns(Action<string> press)
    {
        var p = Only<Player>();
        Expect(raid.fighters.Count == 25, "nobody extra yet");
        p.vitals.god = true;                                    // the robbers shoot at you
        foreach (var kind in CarKind.All)
        {
            ToTheStreet();
            var from = p.transform.position;
            press(kind.name);
            var car = Spawned.LastOrDefault();
            Expect(car && car.kind == kind && car.open, $"a {kind.name} you can get in");
            if (!car)
                continue;
            Expect(Vector3.Distance(car.transform.position, from) < 13f && Mathf.Abs(car.transform.position.y - from.y) < 0.5f, $"in front of you, on the ground: {car.transform.position}, you {from}");
            Expect(car.transform.InverseTransformPoint(from).x < 0.1f, "its driver's side towards you");
            press(kind.name);
            var second = Spawned.Last();
            Expect(second == car || Vector3.Distance(second.transform.position, car.transform.position) > 1.6f, "the next one isn't inside it");
        }
        Press(Key.F1);
        var mine = Spawned[0];
        AtDoor(mine);
        Expect(Says(p).StartsWith("Press E to get in"), "at its door: " + Says(p));
        Press(Key.E);
        Wait(1.8f);
        Expect(Car.Mine == mine && p.move.seat, "you're in it");
        DriveInTheCity(p, mine, press);
        Press(Key.F1);
        press("Remove these cars and ramps");
        Expect(!Car.Mine && !p.move.seat && Spawned.Length == 0 && !Only<JumpRamp>() && UnityEngine.Object.FindObjectsByType<Car>(FindObjectsInactive.Exclude).All(c => !c.open), "gone, and you stand on the street");
        Expect(p.transform.position.y > -5f, $"not under it: {p.transform.position}");

        ToTheStreet();
        press("Cops");
        var cops = Extras;
        Expect(cops.Length == 3 && cops.All(f => f.team == RaidGame.Cops && f.bot && f.body && f.name.StartsWith("Officer") && Vector3.Distance(f.At, p.transform.position) < 13f), "three cops: " + string.Join(", ", cops.Select(f => f.name + f.At)));
        press("Robbers");
        var gang = Extras.Except(cops).ToArray();
        Expect(gang.Length > 0 && gang.All(f => f.team == RaidGame.Cops + 1 && f.body && !((Raider)f).Is(Raider.Wanted)), $"a gang: {gang.Length}");
        press("Wanted robbers");
        var wanted = Extras.Except(cops).Except(gang).ToArray();
        Expect(wanted.Length > 0 && wanted.All(f => f.team == RaidGame.Cops + 2 && ((Raider)f).Is(Raider.Wanted)), $"a wanted gang of its own: {wanted.Length}");
        Expect(raid.EnemiesOf(cops[0]).Count == 0 || raid.EnemiesOf(cops[0]).All(f => ((Raider)f).Is(Raider.Wanted)), "cops go after wanted people only");
        Wait(5f);
        press("Kill everybody");
        Wait(1f);
        Expect(cops.Any(f => !f.alive) && cops.Where(f => !f.alive).All(f => f.backIn >= float.MaxValue), "spawned cops die for good");
        for (var i = 0; i < 30; i++)
        {
            ToTheStreet();
            press("Robbers");
        }
        Expect(raid.fighters.Count <= 65 && raid.fighters.Select(f => f.id).Distinct().Count() == raid.fighters.Count, $"no more than 40 extra: {raid.fighters.Count}");
        Console.WriteLine($"{Extras.Length} spawned people at once");
        Wait(5f);
        press("Remove these people");
        Expect(Extras.Length == 0 && raid.fighters.Skip(25).All(f => !f.body), "all gone again");
        Wait(3f);
        press("Cops");
        Expect(Extras.Length > 0, "and new ones can come");
        press("Remove these people");
        p.vitals.god = false;
    }

    static void TicketInTheCity()
    {
        raid.kit.Put("pockets", 3, null);
        raid.kit.Put("pockets", 2, null);
        raid.kit.Put("pockets", 3, Stack.Of("ticket", 2));
        Press(Key.Tab);
        Wait(0.1f);
        RightClick(Square("pockets", 3));
        Choose("Scratch");
        Wait(0.5f);
        var on = Only<ScratchTicket>();
        Expect(on && Controls.legsOnly && !Controls.enabled, "you scratch a ticket and can walk on");
        typeof(ScratchTicket).GetField("ticket", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(on, new Tickets(2));
        Press(Key.F);
        Until("F scratches it all", () => Inside<bool>(on, "over"), 5f);
        Expect(raid.kit.Count("ticket") == 1 && raid.kit.Everything.Any(s => s.id == Tickets.Winner && s.mag == 500), "it paid $500");
        Click("Done");
        Wait(0.1f);
        Expect(!Only<ScratchTicket>() && Controls.enabled, "and back to the game");
        // X and a click drops it, and somebody can find it
        Press(Key.Tab);
        Wait(0.1f);
        var bags = Boxes.Values.Count(b => b.kind == "bag");
        Keyboard.current[Key.X].Set(true);
        Mini.Frame(Frame);
        DoubleClick(Slot("pack", s => s.stack.id == Tickets.Winner) ?? Slot("pockets", s => s.stack.id == Tickets.Winner));
        Keyboard.current[Key.X].Set(false);
        Wait(0.2f);
        Expect(!raid.kit.Everything.Any(s => s.id == Tickets.Winner) && Boxes.Values.Any(b => b.kind == "bag" && b.stacks.Any(s => s.id == Tickets.Winner && s.mag == 500)), "it's on the ground, and still a $500 ticket");
        RightClick(Slot("pockets", s => s.stack.id == "ticket"));
        Choose("Drop");
        Wait(0.2f);
        Expect(raid.kit.Count("ticket") == 0, "Drop drops it");
        Press(Key.Tab);
        Wait(0.1f);
        Expect(!Inside<bool>(raid, "handsUp"), "X in the bag doesn't put your hands up");
    }

    static void LookAround()
    {
        var kinds = string.Join(", ", Boxes.Values.GroupBy(b => b.kind).Select(g => $"{g.Count()} {g.Key}"));
        Console.WriteLine($"{raid.fighters.Count(f => f.alive)} people, {raid.exits.Count} exits, {Boxes.Count} to search: {kinds}");
        Expect(raid.fighters.Count == 25 && raid.fighters.All(f => f.alive), "25 people");
        Expect(raid.exits.Count == 3, "three exits");
        Expect(Boxes.Values.Count(b => b.bare) > 50, "shelves you can search");
        foreach (LockKind l in Enum.GetValues(typeof(LockKind)))
            Expect(Boxes.Values.Any(b => b.needs == l), "something locked with " + l);
        Wait(2f);
        foreach (var f in raid.fighters)
            Expect(f.At.y > -6f && f.At.y < 12f && Mathf.Abs(f.At.x) < 245f && Mathf.Abs(f.At.z) < 205f, $"{f.name} is somewhere: {f.At}");
        foreach (var f in raid.fighters.Where(f => f.team == 0))
            Expect(Vector3.Distance(f.At, raid.Me.At) < 15f, $"{f.name} is with you");
        var cant = Boxes.Values.Where(b => !UnityEngine.AI.NavMesh.SamplePosition(b.Front, out var hit, 1f, -1)).ToArray();
        Console.WriteLine($"{cant.Length} can't be stood in front of: " + string.Join(", ", cant.Take(12).Select(b => $"{b.kind} {b.transform.position}")));
        Expect(cant.Length < Boxes.Count / 10, "you can get to nearly all of them");
    }

    /// <summary>The white dots: on a till, on both sides of its counter, but not from afar or from outside.</summary>
    static void Dots()
    {
        var p = Only<Player>();
        var dots = Only<SearchDots>();
        var tills = Boxes.Values.Where(b => b.kind == "register").ToArray();
        Expect(tills.Length > 30 && tills.Count(b => b.transform.position.y - b.Front.y > 0.6f) == tills.Length, $"every till is on a counter: {tills.Count(b => b.transform.position.y - b.Front.y > 0.6f)} of {tills.Length}");
        foreach (var t in tills.Take(12))
        {
            GoTo(t);
            Wait(0.5f);
            Expect(dots.IsOn(t), $"a dot on the till at {t.transform.position}");
            Expect(Usable.InReach(p) == t, "which you can search");
        }
        var one = tills[0];
        var far = 0;
        foreach (var away in new[] { 12f, 25f })
        {
            p.move.Teleport(one.Front + one.transform.forward * away, 0f);
            Turn(one.Dot);
            Wait(0.6f);
            far += dots.IsOn(one) ? 1 : 0;
        }
        Expect(far == 0, "but not from afar");
        foreach (var kind in Boxes.Values.Where(b => b.bare && !b.empty).GroupBy(b => b.kind))
        {
            var (seen, looked) = (0, 0);
            foreach (var b in kind.Take(5))
            {
                GoTo(b);
                Wait(0.4f);
                if (b.empty)            // another robber was here first
                    continue;
                looked++;
                seen += dots.IsOn(b) ? 1 : 0;
            }
            Console.WriteLine($"dots on {seen} of {looked} {kind.Key}");
            Expect(seen * 2 >= looked, "dots on " + kind.Key);
        }
    }

    /// <summary>Everything can be used from the floor in front of it, and nothing from the other side of the wall behind it.</summary>
    static void ThroughWalls()
    {
        var p = Only<Player>();
        var eye = Vector3.up * PlayerMove.EyeStand;
        foreach (var lots in Boxes.Values.Where(b => b.OfCity && !b.IsDoor && !(b.TakenWhole && b.empty)).GroupBy(b => b.kind))
        {
            var (all, front, behind, through) = (0, 0, 0, 0);
            foreach (var b in lots)
            {
                bool Offered(Vector3 feet)
                {
                    p.move.Teleport(feet, 0f);
                    p.view.transform.position = feet + eye;
                    p.view.transform.rotation = Quaternion.LookRotation(SpotOf(b) - (feet + eye));
                    var nearest = Usable.InReach(p);
                    return nearest == b || nearest && nearest is LootBox o && Vector3.Distance(SpotOf(o), feet + eye) <= Vector3.Distance(SpotOf(b), feet + eye) && b.Clear(feet + eye, b.DotSeen);
                }
                all++;
                if (Offered(b.Front))
                    front++;
                else
                    Console.WriteLine($"not from the front: {b.kind} at {b.transform.position}");
                foreach (var far in new[] { 0.9f, 1.3f })
                {
                    var feet = new Vector3(b.transform.position.x, b.Front.y, b.transform.position.z) - b.transform.forward * far;
                    // is there a wall as high as the room between the two?
                    var over = b.transform.position + b.transform.forward * 0.35f;
                    if (!new[] { 1.65f, 2f }.All(h => Physics.Linecast(feet + Vector3.up * h, new Vector3(over.x, feet.y + h, over.z), 1 << Layers.World)))
                        continue;
                    behind++;
                    p.move.Teleport(feet, 0f);
                    p.view.transform.position = feet + eye;
                    p.view.transform.rotation = Quaternion.LookRotation(SpotOf(b) - (feet + eye));
                    if (Usable.InReach(p) == b)
                    {
                        through++;
                        Console.WriteLine($"through the wall: {b.kind} at {b.transform.position}, needs {b.needs}, from {feet}");
                    }
                }
            }
            Console.WriteLine($"{lots.Key}: {front} of {all} from the front, {through} of {behind} through a wall");
            Expect(front == all && through == 0, "you use what's in the same room: " + lots.Key);
        }
        GoTo(Boxes.Values.First(b => b.needs == LockKind.Green));
    }

    static void TakeADrill()
    {
        var all = Boxes.Values.Where(b => b.kind == "drill").ToArray();
        Expect(all.Length == 6 && all.All(b => b.transform.position.y - b.Front.y > 0.6f), $"six drills on tables: {string.Join(", ", all.Select(b => $"{b.transform.position} {b.transform.position.y - b.Front.y:0.0}"))}");
        var drill = all.First(b => !b.empty);
        GoTo(drill);
        var thing = Usable.InReach(Only<Player>());
        Expect(thing == drill && thing.Prompt(Only<Player>()) == "Press E to take the drill", "you can take one: " + thing?.Prompt(Only<Player>()));
        var had = raid.kit.Count("drill");
        Press(Key.E);
        Until("you have it", () => raid.kit.Count("drill") == had + 1, 3f);
        Wait(0.3f);
        Expect(drill.empty && !raid.lookingIn && !drill.GetComponentsInChildren<Renderer>().Any(), "and the table is empty");
        Expect(Usable.InReach(Only<Player>()) != drill, "so there's nothing to take");
        raid.kit.Take("drill", 1);
    }

    /// <summary>
    /// Muzz: selling at the hideout is too easy, "the player should have some risk". The pawn shop in the city is the only place that
    /// buys, and what it pays is cash in your bag until you're out.
    /// </summary>
    static void PawnShop()
    {
        var p = Only<Player>();
        var counter = Only<PawnCounter>();
        var shop = CityMap.Now.places.First(x => x.name == "pawnshop");
        Expect(counter && UnityEngine.Object.FindObjectsByType<PawnCounter>(FindObjectsInactive.Exclude).Length == 1, "the pawn shop has a counter");
        var spot = SpotOf(counter);
        var till = Boxes.Values.Where(b => b.kind == "register").OrderBy(b => (b.transform.position - spot).magnitude).First();
        Console.WriteLine($"pawn shop: middle {shop.at}, counter {spot}, till {till.transform.position}, facing {counter.transform.forward}");
        Expect((spot - shop.at).magnitude < 12f && (spot - till.transform.position).magnitude < 0.6f, "in front of its till");
        // from the customers' side, with nothing to sell and then with a bag full
        var kit = raid.kit;
        var had = kit.pack.ToArray();
        var pockets = kit.pockets.ToArray();
        Array.Clear(kit.pack, 0, kit.pack.Length);
        Array.Clear(kit.pockets, 0, kit.pockets.Length);
        kit.Tell();
        Expect(Physics.Raycast(spot + counter.transform.forward * 0.7f, Vector3.down, out var floor, 3f, 1 << Layers.World) && floor.distance > 0.9f && floor.distance < 1.5f, $"there's a floor in front of it: {floor.distance}");
        Expect(UnityEngine.AI.NavMesh.SamplePosition(floor.point, out _, 0.5f, -1), "where people can walk");
        p.move.Teleport(floor.point + Vector3.up * 0.05f, 0f);
        Mini.Frame(Frame);
        Turn(spot);
        Mini.Frame(Frame);
        Turn(spot);
        Mini.Frame(Frame);
        Expect(Usable.InReach(p) == counter && Says(p).Contains("nothing to sell"), "with empty hands it says so: " + Says(p));
        Press(Key.E);
        Wait(0.1f);
        Expect(Only<ShopScreen>(), "it opens anyway, to look");
        Press(Key.Escape);
        Wait(0.1f);
        Expect(!Only<ShopScreen>() && Controls.enabled && Time.timeScale > 0f, "ESC closes it, without pausing");
        kit.Add(Stack.Of("gold", 2));
        kit.Add(Stack.Of("watch"));
        kit.Add(Stack.Of("scrap", 5));
        kit.Add(Stack.Of("cash_bundle", 3));
        kit.Add(new Stack { id = Tickets.Winner, n = 1, mag = 500 });
        kit.Add(Stack.Loaded("glock"));
        var carried = Items.Total(kit.Everything);
        var home = Profile.Me.cash;
        Mini.Frame(Frame);
        Expect(Usable.InReach(p) == counter && Says(p) == "Press E to sell at Gold & Pawn", "with loot: " + Says(p));
        Turn(SpotOf(till));
        Mini.Frame(Frame);
        Mini.Frame(Frame);
        Expect(Usable.InReach(p) == counter, "from the customers' side you sell, also when you look at the till");
        Press(Key.E);
        Wait(0.1f);
        var screen = Only<ShopScreen>();
        Expect(screen && !Controls.enabled, "E opens the counter");
        Expect(!TileOf("cash_bundle", true), "money isn't sold");
        TileOf("scrap", true).onClick.Invoke();
        Wait(0.1f);
        int Rolls() => kit.Loot.Where(s => s.id == Items.Roll).Sum(s => s.mag);
        Expect(kit.Count("scrap") == 0 && Rolls() == 200 && kit.Loot.Count(s => s.id == Items.Roll) == 1, $"scrap is paid in a roll of cash: {Rolls()}");
        TileOf("glock", true).onClick.Invoke();
        Wait(0.1f);
        Expect(Rolls() == 700 && kit.Loot.Count(s => s.id == Items.Roll) == 1 && !kit.Loot.Any(s => s.id == "glock"), $"a gun from your bag goes on the same roll: {Rolls()}");
        Expect(kit.worn[0] != null && Only<Player>().guns.Count > 0, "what you wear isn't on the counter");
        UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Exclude).First(b => b.GetComponentInChildren<UnityEngine.UI.Text>()?.text == "Sell all valuables   $6,400").onClick.Invoke();
        Wait(0.1f);
        Expect(Rolls() == 7100 && kit.Count("gold") == 0 && kit.Count("watch") == 0 && !kit.Loot.Any(s => s.id == Tickets.Winner) && kit.Count("cash_bundle") == 3, $"everything of value at once, but not your bills: {Rolls()}");
        Expect(Items.Total(kit.Everything) == carried && Profile.Me.cash == home, "you carry as much as before, and none of it is at home yet");
        Expect(UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Exclude).Any(t => t.text == "Cash on you   $10,100"), "it says what you have on you");
        Click("Close");
        Wait(0.1f);
        Expect(!Only<ShopScreen>() && Controls.enabled, "Close closes it");
        // a second roll when one is full, and what there's no room for
        var roll = kit.Loot.First(s => s.id == Items.Roll);
        roll.mag = Items.RollMost - 100;
        Expect(kit.Pay(300).Count == 0 && roll.mag == Items.RollMost && kit.Loot.Count(s => s.id == Items.Roll) == 2 && Rolls() == Items.RollMost + 200, "a full roll starts a second one");
        Expect(Items.RollMost <= ushort.MaxValue && Items.Check(roll).mag == Items.RollMost && Items.Worth(Items.Check(roll)) == Items.RollMost, "a full roll gets to another computer whole");
        Expect(Items.Check(new Stack { id = Items.Roll, n = 1, mag = 9999999 }).mag == Items.RollMost, "and nobody sends one that's fuller");
        // behind the counter the till is a till
        GoTo(till);
        Expect(Usable.InReach(p) == till, "from behind the counter you get at the till: " + Says(p));
        p.move.Teleport(floor.point + Vector3.up * 0.05f, 0f);
        Mini.Frame(Frame);
        Turn(spot);
        Mini.Frame(Frame);
        Turn(spot);
        Mini.Frame(Frame);
        Expect(Usable.InReach(p) == counter, "and from the front at the counter again");
        // a cop has nothing to sell
        raid.cop = true;
        Mini.Frame(Frame);
        Expect(Usable.InReach(p) != counter, "the police don't sell");
        raid.cop = false;
        // back to what you had, with one roll and the bundles: Leave looks at what becomes of them
        Array.Copy(had, kit.pack, had.Length);
        Array.Copy(pockets, kit.pockets, pockets.Length);
        kit.Tell();
        Expect(kit.Add(new Stack { id = Items.Roll, n = 1, mag = 7100 }) == 0 && kit.Add(Stack.Of("cash_bundle", 3)) == 0, "room for the money");
    }

    static void MapOfPlaces()
    {
        var places = CityMap.Now.places;
        Expect(places.Length == 39 && places.All(p => Resources.Load<Texture2D>(RaidGame.MapIcon(p))), $"{places.Length} places, each with a picture");
        Expect(places.Any(p => p.name == "police") && places.Any(p => p.name == "club" && p.needs == "Grandma's strip club") && places.Any(p => p.name == "bank"), "the police, the strip club and the bank");
        var police = places.First(p => p.name == "police");
        Only<Player>().move.Teleport(police.at + new Vector3(0, 0.1f, 0), 0f);
        Wait(0.2f);
        int Shown() => UnityEngine.Object.FindObjectsByType<UnityEngine.UI.RawImage>(FindObjectsInactive.Exclude).Count(i => i.enabled && i.name == "Icon");
        Expect(Shown() >= 1, "a badge on the minimap");
        var before = Shown();
        Press(Key.M);
        Wait(0.2f);
        var kinds = places.Select(p => p.name).Distinct().Count();
        Expect(Shown() == before + places.Length + kinds, $"all of them on the big map, and what they mean: {Shown()} = {before} + {places.Length} + {kinds}");
        // what you point at
        var club = places.First(p => p.name == "club");
        var paper = UnityEngine.Object.FindObjectsByType<UnityEngine.UI.RawImage>(FindObjectsInactive.Exclude).First(i => i.name == "Map" && i.transform.parent.name == "Sheet").transform;
        GameObject Sign() => paper.GetComponentsInChildren<Transform>(true).First(t => t.name == "Sign").gameObject;
        var k = 860f / raid.Map.Metres;
        Mouse.current.position.v = paper.TransformPoint(new Vector3((club.at.x - raid.Map.Center.x) * k + 5f, (club.at.z - raid.Map.Center.z) * k, 0));
        Wait(0.1f);
        Expect(Sign().activeSelf && Sign().GetComponentInChildren<UnityEngine.UI.Text>().text == "Grandma's strip club", "it says what the mouse is on");
        Mouse.current.position.v = paper.TransformPoint(new Vector3(-429f, 429f, 0));
        Wait(0.1f);
        Expect(!Sign().activeSelf, "and nothing where there's nothing");
        // a waypoint: with the left button or the wheel, and on the same place again it's gone
        void ClickMap(Vector3 at, Press button)
        {
            Mouse.current.position.v = paper.TransformPoint(new Vector3((at.x - raid.Map.Center.x) * k, (at.z - raid.Map.Center.z) * k, 0));
            button.Set(true);
            Mini.Frame(Frame);
            button.Set(false);
            Wait(0.1f);
        }
        ClickMap(club.at, Mouse.current.middleButton);
        Expect(raid.MyMark is Vector3 one && new Vector2(one.x - club.at.x, one.z - club.at.z).magnitude < 0.5f && Mathf.Abs(one.y) < 3f, $"a waypoint at the club: {raid.MyMark}");
        ClickMap(police.at, Mouse.current.leftButton);
        Expect(raid.Marks.Count() == 1 && raid.MyMark is Vector3 two && Vector3.Distance(two, police.at) < 4f, $"only the last one stays: {raid.MyMark}");
        ClickMap(police.at, Mouse.current.leftButton);
        Expect(raid.MyMark == null, "click it again and it's gone");
        Mouse.current.position.v = paper.TransformPoint(new Vector3(438f, 0, 0));       // between the map and the list
        Mouse.current.leftButton.Set(true);
        Mini.Frame(Frame);
        Mouse.current.leftButton.Set(false);
        Mini.Frame(Frame);
        Expect(raid.MyMark == null, "beside the map isn't on it");
        ClickMap(club.at, Mouse.current.leftButton);
        Expect(raid.MyMark != null, "and back again");
        // the list beside the map: a left click on a name puts your waypoint on the nearest place of that kind
        var listed = places.GroupBy(p => p.name).OrderByDescending(g => g.Count()).First().ToArray();
        float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        var nearest = listed.OrderBy(p => Flat(p.at, raid.You.transform.position)).First();
        var line = paper.parent.GetComponentsInChildren<UnityEngine.UI.Text>().First(t => t.transform.parent == paper.parent && t.text == listed[0].needs);
        var picture = Inside<List<(Vector2 at, UnityEngine.UI.Text words, string name, Color color)>>(Only<RaidHud>(), "mapList").First(l => l.words == line).at;
        void ClickList(Press button)
        {
            Mouse.current.position.v = paper.TransformPoint(picture + new Vector2(60f, 0));
            Mini.Frame(Frame);
            button.Set(true);
            Mini.Frame(Frame);
            button.Set(false);
            Wait(0.1f);
        }
        var held = raid.MyMark;
        ClickList(Mouse.current.middleButton);
        Expect(raid.MyMark == held, "the wheel on the list does nothing");
        ClickList(Mouse.current.leftButton);
        Expect(line.color == MenuScreen.gold, "the name under the mouse lights up");
        Expect(raid.Marks.Count() == 1 && raid.MyMark is Vector3 pick && Flat(pick, nearest.at) < 0.5f, $"a click on '{listed[0].needs}' in the list: your waypoint on the nearest of {listed.Length}, {raid.MyMark} = {nearest.at}");
        ClickList(Mouse.current.leftButton);
        Expect(raid.MyMark == null, "the same name again and it's gone");
        ClickList(Mouse.current.leftButton);
        Expect(raid.MyMark != null, "and back again from the list");
        Press(Key.Escape);
        Wait(0.1f);
        var pins = Only<Waypoints>();
        string Far() => string.Join(" ", Inside<List<UnityEngine.UI.Text>>(pins, "far").Where(t => t.enabled).Select(t => t.text));
        var you = Only<Player>();
        var there = raid.MyMark ?? Vector3.zero;
        var flat = there - you.transform.position;
        flat.y = 0f;
        Expect(Far() == $"{flat.magnitude:0} m", "it says how far it is: " + Far());
        var screen = new Vector2(1920, 1080);
        Vector2 Seen(float turned, out Vector2? way)
        {
            you.move.yaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg + turned;
            you.move.pitch = 0f;
            Mini.Frame(Frame);
            return Waypoints.OnScreen(you.view, there + Vector3.up * 2f, screen, out way);
        }
        Expect(Mathf.Abs(Seen(0f, out var to).x) < 20f && to == null, "straight ahead it's in the middle");
        Expect(Seen(-90f, out to).x > 600f && to?.x > 0.9f, "it's held at the right when you look to the left of it");
        Expect(Seen(90f, out to).x < -600f && to?.x < -0.9f, "and at the left the other way");
        Expect(Seen(180f, out to).y < -350f && to?.y < -0.9f, "at the bottom when it's behind you");
        var crew = raid.fighters.Where(f => f.team == raid.Me.team).Select(raid.MateColor).ToArray();
        Expect(crew.Length == 3 && crew.Distinct().Count() == 3 && raid.fighters.Where(f => f.team == RaidGame.Cops).Take(4).Select(raid.MateColor).Distinct().Count() == 4, "everybody in a squad has a color of their own");
        Wait(0.1f);
        // you walk on with the map open, without letting go of the keys
        var move = Only<Player>().move;
        move.Teleport(raid.fighters.First(f => f.bot && f.alive && f.team > 0).At + Vector3.up * 0.1f, 0f);
        Keyboard.current[Key.W].Set(true);
        Keyboard.current[Key.LeftShift].Set(true);
        Wait(0.5f);
        Press(Key.M);
        for (var turn = 0; turn < 8 && move.Speed < 5f; turn++)         // away from the wall
        {
            move.yaw += 45f;
            Wait(0.5f);
        }
        Expect(raid.Map && Only<RaidHud>().MapOpen && move.sprinting && move.Speed > 5f, $"you sprint with the map open: {move.Speed}");
        var yaw = move.yaw;
        Mouse.current.delta.v = new Vector2(200, 0);
        Mouse.current.leftButton.Set(true);
        var mag = Only<Player>().guns.Current.inMag;
        Wait(0.3f);
        Expect(move.yaw == yaw && Only<Player>().guns.Current.inMag == mag, "the mouse doesn't turn you or shoot");
        Mouse.current.leftButton.Set(false);
        Press(Key.M);
        Expect(!Only<RaidHud>().MapOpen && move.Speed > 1f, "and on when you close it");
        Press(Key.Tab);
        Wait(0.6f);
        Expect(move.Speed < 0.5f, "a bag does stop you");
        Press(Key.Tab);
        Keyboard.current[Key.W].Set(false);
        Keyboard.current[Key.LeftShift].Set(false);
    }

    static bool oldCity;

    /// <summary>City.unity as it was made before the tills moved to counters, with two things changed by hand.</summary>
    static void BuildOldCity()
    {
        DeadSix.Editing.CityBuilder.Build();
        foreach (var s in UnityEngine.Object.FindObjectsByType<LootSpot>(FindObjectsInactive.Include))
            UnityEngine.Object.DestroyImmediate(s.gameObject);
        var n = 0;
        var tills = 0;
        foreach (var line in System.IO.File.ReadLines(System.IO.Path.Combine(OldLoot, "old_loot.json")).Where(l => l.StartsWith("[") && l.Length > 3))
        {
            var m = System.Text.Json.JsonDocument.Parse(line.TrimEnd(',')).RootElement;
            float F(int i) => m[i].GetSingle();
            if (++n == 2)
                continue;                                       // this duffel bag was deleted
            var spot = new GameObject().AddComponent<LootSpot>();
            spot.Set(new CityFile.Mark { at = new Vector3(F(0), F(1), F(2)), yaw = F(3), name = m[4].GetString(), rich = F(5) > 0, needs = m[6].GetString(), on = F(7) > 0 });
            if (spot.holds == LootSpot.Holds.Register && ++tills == 2)
                spot.transform.position += Vector3.right * 0.7f;        // and this till moved a little
        }
        Only<RaidGame>().lootList = 0;
    }

    static string OldLoot => Environment.GetEnvironmentVariable("DEADSIX_TOOLS") ?? "";

    static void RaidOld()
    {
        oldCity = true;
        FreshHome("old");
        StartHome();
        Click("Got it");
        GoIntoTheCity();
        var tills = Boxes.Values.Where(b => b.kind == "register").ToArray();
        var low = tills.Count(b => b.transform.position.y - b.Front.y < 0.5f);
        Console.WriteLine($"{Boxes.Count} to search, {tills.Length} tills, {low} of them on the floor");
        Expect(low == 1 && tills.Length > 30, $"only the till moved by hand is still on the floor: {low}");
        Expect(Boxes.Values.Count(b => b.kind == "drill") == 6, "there are drills");
        Expect(!Boxes.Values.Any(b => b.kind == "duffel" && Vector3.Distance(b.transform.position, new Vector3(-31.63f, 0.15f, 2.655f)) < 0.2f), "what was deleted stays deleted");
        Expect(!Boxes.Values.GroupBy(b => (b.kind, Mathf.RoundToInt(b.transform.position.x * 5f), Mathf.RoundToInt(b.transform.position.y * 5f), Mathf.RoundToInt(b.transform.position.z * 5f))).Any(g => g.Count() > 1), "nothing is there twice");
    }

    static void Loot1()
    {
        foreach (var b in new[] { Boxes.Values.First(b => b.bare && b.open), Boxes.Values.First(b => !b.bare && b.open) })
        {
            GoTo(b);
            var thing = Usable.InReach(Only<Player>());
            Expect(thing is LootBox near && near.open, $"you can reach the {b.kind}: {thing}");
            if (thing != b)
                Console.WriteLine($"  took {thing} instead of {b.kind}");
            Press(Key.E);
            Until("it's open", () => raid.lookingIn, 5f);
            var had = Items.Total(raid.kit.Everything);
            var inside = Items.Total(raid.lookingIn.stacks);
            Console.WriteLine($"{raid.lookingIn.title}: {string.Join(", ", raid.lookingIn.stacks.Select(s => s.n + " " + s.id))}");
            Wait(4f);
            Expect(raid.lookingIn, "it stays open while there's something in it");
            Press(Key.F);
            Wait(1f);
            if (b.stacks.Count > 0)                 // no room for all of it
            {
                Expect(raid.lookingIn && raid.kit.Loot.Count > 10, "it stays open with what didn't fit");
                Press(Key.Tab);
            }
            else
                Expect(Items.Total(raid.kit.Everything) == had + inside, $"it's empty now, and you have it: {had} + {inside} = {Items.Total(raid.kit.Everything)}");
            Expect(!raid.lookingIn, "it closes by itself once it's empty");
            if (b.stacks.Count > 0 || Usable.InReach(Only<Player>()) != b)
                continue;
            Press(Key.E);
            Until("the empty one opens again when you ask for it", () => raid.lookingIn, 5f);
            Wait(2f);
            Expect(raid.lookingIn, "and then it stays open");
            Press(Key.Tab);
            Expect(!raid.lookingIn, "TAB closes it");
        }
        Expect(Mine.Is(Raider.Wanted), "you're wanted");
    }

    /// <summary>You carry all you can: what you drag out of a container changes places with what you let go of it on.</summary>
    static void SwapFull(LootBox b, Func<bool> saysFull)
    {
        var kit = raid.kit;
        string Left() => string.Join(", ", b.stacks.Select(s => s.n + " " + s.id));
        ItemSlot There(string id) => Slot("other", s => s.stack.id == id);
        void Drag(string id, string where, int i = 0)
        {
            DragTo(There(id), Square(where, i));
            Wait(0.1f);
        }
        Drag("gold", "pack", 1);
        Expect(kit.pack[1]?.id == "gold" && kit.pack[1].n == 2 && Left() == "1 laptop, 3 bandage, 1 drill" && !saysFull(), "the gold for a drill out of your backpack: " + Left());
        Drag("laptop", "pockets", 2);
        Expect(kit.pockets[2]?.id == "laptop" && Left() == "3 bandage, 1 drill, 5 bandage" && !saysFull(), "the laptop for the bandages in a pocket: " + Left());
        Drag("bandage", "pockets", 0);
        Expect(kit.Count("bandage") == 15 && b.stacks.Where(s => s.id == "bandage").Sum(s => s.n) == 8 && saysFull(), "more of the same on a full stack doesn't fit: " + Left());

        kit.Put("sidearm", 0, Stack.Loaded("glock"));
        Only<Player>().guns.Carried.First(g => g.stats.id == "glock").inMag = 3;
        b.stacks.Add(Stack.Loaded("jericho"));
        b.stacks.Add(Stack.Loaded("glock"));
        Only<BagScreen>().Refresh();
        Drag("jericho", "sidearm");
        Expect(kit.worn[1]?.id == "jericho" && b.stacks.Any(s => s.id == "glock" && s.mag == 3), "your pistol for theirs, with what was left in it");
        Expect(Only<Player>().guns.Carried.Any(g => g.stats.id == "jericho"), "and it's in your hands");
        Drag("glock", "primary");
        Expect(b.stacks.Count(s => s.id == "glock") == 2 && kit.At("primary")?.id != "glock", "a pistol still doesn't go where the big gun goes");
        for (var i = 0; i < 2; i++)                 // two at once, before the first has arrived
            DragTo(There(i == 0 ? "drill" : "bandage"), Square("pack", 1));
        Wait(0.2f);
        Expect(kit.Everything.Concat(b.stacks).Where(s => s.id == "gold").Sum(s => s.n) == 2, "nothing is lost or copied: " + Left());
        Sweep(b, saysFull);
    }

    static void Point(ItemSlot s)
    {
        s.OnPointerEnter(new PointerEventData());
        Wait(0.1f);
        s.OnPointerExit(new PointerEventData());
        Wait(0.05f);
    }

    /// <summary>G held down: what the mouse passes goes across, and the rest stays where it is.</summary>
    static void Sweep(LootBox b, Func<bool> saysFull)
    {
        var kit = raid.kit;
        Until("the last message is gone", () => !saysFull(), 5f);
        b.stacks = new List<Stack> { Stack.Of("watch", 1), Stack.Of("laptop"), Stack.Of("scrap", 5), Stack.Of("cash", 7) };
        for (var i = 0; i < kit.pack.Length; i++)
            kit.Set("pack", i, i < 2 ? null : Stack.Of("drill"));
        kit.Tell();
        Only<BagScreen>().Refresh();
        ItemSlot Of(string id) => Slot("other", s => s.stack.id == id);
        var (watch, laptop, scrap, cash) = (Of("watch"), Of("laptop"), Of("scrap"), Of("cash"));
        Point(watch);
        Expect(b.stacks.Count == 4, "without G nothing moves");
        Keyboard.current[Key.G].Set(true);
        Point(watch);
        Expect(kit.pack[0]?.id == "watch" && watch.stack == null && laptop.stack?.id == "laptop" && cash.stack?.id == "cash", "the watch comes out and the others keep their squares");
        Point(laptop);
        Expect(kit.pack[1]?.id == "laptop" && b.stacks.Count == 2 && !saysFull(), "and the laptop");
        Point(scrap);
        Expect(b.stacks.Count == 2 && b.stacks.Sum(s => s.n) == 12 && scrap.stack?.id == "scrap" && saysFull(), "no room for the scrap: it stays");
        Point(Square("pack", 0));
        Expect(kit.pack[0] == null && b.stacks.Any(s => s.id == "watch"), "the watch goes back in");
        Keyboard.current[Key.G].Set(false);
        Point(Square("pack", 1));
        Expect(kit.pack[1]?.id == "laptop", "and it stops when you let go");
    }

    /// <summary>F takes everything that fits, in order, also what comes after something too big, and says so when it's not all.</summary>
    static void TakeAll()
    {
        var kit = raid.kit;
        var (pockets, pack, pistol) = (kit.pockets.ToArray(), kit.pack.ToArray(), kit.worn[1]);
        bool SaysFull() => UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Exclude).Any(t => t.text == "Your inventory is full");
        LootBox Open(params Stack[] inside)
        {
            var b = Boxes.Values.First(b => !b.bare && b.open && !b.empty && b.OfCity && b.needs == LockKind.None);
            b.rolled = true;
            b.stacks = inside.ToList();
            GoTo(b);
            Press(Key.E);
            Until("it's open", () => raid.lookingIn, 5f);
            Expect(raid.lookingIn == b, $"the right one: {raid.lookingIn}");
            Press(Key.F);
            Wait(0.1f);
            return b;
        }
        for (var i = 0; i < 4; i++)
            kit.Set("pockets", i, null);
        for (var i = 0; i < kit.pack.Length; i++)
            kit.Set("pack", i, null);
        kit.Tell();
        Open(Stack.Of("gold", 2), Stack.Loaded("ak47"), Stack.Of("scrap", 20), Stack.Of("ammo_762", 90), Stack.Of("watch"), Stack.Of("laptop"), Stack.Of("bandage", 5));
        Expect(kit.Loot.Count == 7 && !SaysFull(), $"one F takes all seven: {kit.Loot.Count}");
        Until("it closes by itself", () => !raid.lookingIn, 2f);

        for (var i = 0; i < 4; i++)
            kit.Set("pockets", i, Stack.Of("bandage", i == 0 ? 3 : 5));
        for (var i = 0; i < kit.pack.Length; i++)
            kit.Set("pack", i, i == 0 ? null : Stack.Of("drill"));
        kit.Tell();
        var b = Open(Stack.Of("watch"), Stack.Of("laptop"), Stack.Of("bandage", 5), Stack.Of("gold", 2));
        Expect(kit.pack[0]?.id == "watch" && kit.Count("bandage") == 20, "the first in the last free slot, and the bandages on top of yours");
        Expect(string.Join(", ", b.stacks.Select(s => s.n + " " + s.id)) == "1 laptop, 3 bandage, 2 gold", "the rest stays as it was: " + string.Join(", ", b.stacks.Select(s => s.n + " " + s.id)));
        Expect(SaysFull(), "it says your inventory is full");
        Wait(4f);
        Expect(!SaysFull() && raid.lookingIn, "for a moment");
        SwapFull(b, SaysFull);
        Press(Key.Tab);

        (kit.pockets, kit.pack, kit.worn[1]) = (pockets, pack, pistol);
        kit.Tell();
    }

    static void Locked()
    {
        foreach (var l in new[] { LockKind.Drill, LockKind.Green, LockKind.Purple, LockKind.Gold })
        {
            var b = Boxes.Values.First(b => b.needs == l && !b.open);
            GoTo(b);
            Expect(Usable.InReach(Only<Player>()) == b, $"you can reach the one with {l}");
            Console.WriteLine($"{raid.PromptFor(b)}");
            var had = raid.kit.Count(Locks.Item(l));
            Press(Key.E);
            if (l == LockKind.Drill)
            {
                Until("it's drilling", () => b.Drilling, 6f);
                BarUnder(b);
                Until("it's through", () => b.open, 70f);
            }
            else
                Until("it's open", () => b.open, 4f);
            Expect(raid.kit.Count(Locks.Item(l)) == had - 1, "that used it up");
            Press(Key.E);
            Until("you see what's in it", () => raid.lookingIn == b && b.stacks.Count > 0, 5f);
            Console.WriteLine($"{b.title} ({l}): {string.Join(", ", b.stacks.Select(s => s.n + " " + s.id))}, {Items.Total(b.stacks)}");
            Press(Key.Tab);
            Press(Key.E);
        }
        var shut = Boxes.Values.First(b => !b.open);
        GoTo(shut);
        Press(Key.E);
        Wait(4f);
        Expect(!shut.open && !raid.lookingIn, "without a key it stays shut");
    }

    /// <summary>A drill at work: a bar without words, that fills up, and only for the squad that put it there.</summary>
    static void BarUnder(LootBox b)
    {
        var bar = b.GetComponentInChildren<DrillBar>(true);
        var fill = bar.GetComponentsInChildren<UnityEngine.UI.Image>(true).Last().rectTransform;
        Wait(1f);
        var (full, wide) = (bar.Full, fill.sizeDelta.x);
        Expect(raid.PromptFor(b) == "" && bar.Shown && full < 0.1f && !bar.GetComponentsInChildren<UnityEngine.UI.Text>(true).Any(), $"a bar and no words: {full}");
        Wait(10f);
        Expect(Mathf.Abs(bar.Full - full - 10f / Locks.TimeFor(b.needs)) < 0.01f && fill.sizeDelta.x > wide + 30f, $"it fills up: {full} to {bar.Full}");
        b.drilledBy = raid.Me.team + 1;
        Wait(0.1f);
        Expect(!bar.Shown && raid.PromptFor(b) == "", "another squad doesn't see it");
        b.drilledBy = raid.Me.team;
        Wait(0.1f);
        Expect(bar.Shown, "yours does");
        Until("it's nearly through", () => bar.Full > 0.97f, 100f);
        Until("it's through", () => b.open, 5f);
        Wait(0.1f);
        Expect(!bar, "and the bar is gone");
    }

    /// <summary>The bank's front doors: shut for good and the only way in, until somebody finds C4 and gets well back.</summary>
    static void BankFront()
    {
        var kit = raid.kit;
        var (pockets, pack, pistol) = (kit.pockets.ToArray(), kit.pack.ToArray(), kit.worn[1]);
        for (var i = 0; i < kit.pack.Length; i++)
            kit.Set("pack", i, null);
        kit.Tell();
        var door = CityMap.Now.bank;
        var b = Boxes.Values.Single(b => b.IsEntrance);
        var p = Only<Player>();
        var body = p.GetComponent<CharacterController>();
        Vector3 At(float x, float z) => b.transform.position + b.transform.forward * z + b.transform.right * x + Vector3.up * 0.05f;
        float WalkIn(float aside)
        {
            p.move.Teleport(At(aside, 1.6f), 0f);
            for (var i = 0; i < 110; i++)
                body.Move(-b.transform.forward * 0.05f + Vector3.down * 0.05f);
            return -Vector3.Dot(p.transform.position - b.transform.position, b.transform.forward);
        }
        // every way in, from all four sides: from 3 metres out, at every height you could climb or jump to, straight at the wall
        var holes = new List<string>();
        foreach (var (from, way, wide) in new[] { (At(0f, 3f), -b.transform.forward, 17f), (At(0f, -31f), b.transform.forward, 17f), (At(20f, -14f), -b.transform.right, 14f), (At(-20f, -14f), b.transform.right, 14f) })
            for (var x = -wide + 0.4f; x < wide - 0.4f; x += 0.1f)
                for (var y = 0.3f; y < 8f; y += 0.2f)
                {
                    var at = from + Vector3.Cross(Vector3.up, way) * x + Vector3.up * y;
                    if (!Physics.Raycast(at, way, 4.2f, 1 << Layers.World))
                        holes.Add($"{way} {x:0.0} {y:0.0}");
                }
        for (var x = -16f; x < 16f; x += 0.25f)
            for (var z = -27f; z < -1f; z += 0.25f)
                if (!Physics.Raycast(At(x, z) + Vector3.up * 40f, Vector3.down, out var roof, 60f, 1 << Layers.World) || roof.point.y < b.transform.position.y + 3f)
                    holes.Add($"from above {x:0.0} {z:0.0}");
        Expect(holes.Count == 0, $"no gap anywhere around the bank: {holes.Count} {string.Join(", ", holes.Take(8))}");
        var inside = Boxes.Values.Where(o => door.Inside(o.transform.position)).ToArray();
        Console.WriteLine("in the bank: " + string.Join(", ", inside.GroupBy(o => o.kind).Select(g => g.Count() + " " + g.Key)));
        Expect(inside.Length > 15 && inside.Any(o => o.IsVault) && !inside.Contains(b), "the bank is full");
        Expect(!door.open && !b.open && WalkIn(0f) < 0f && WalkIn(0.7f) < 0f, "the doors are shut");
        foreach (var m in CityMap.Now.spawns.Concat(CityMap.Now.cops).Concat(CityMap.Now.exits))
            Expect(!door.Inside(m.at), "nobody starts, and no exit is, in there: " + m.at);
        for (var i = 0; i < 400; i++)
            Expect(raid.NextBox(7, At(0f, 2f)) is var next && (!next || !inside.Contains(next) && next != b), "bots don't try to go in");
        // how rare it is
        var many = Boxes.Values.Where(o => o.OfCity && !o.IsDoor && o.kind != "cash" && !inside.Contains(o)).ToArray();
        int raids = 150, had = 0, drills = 0;
        for (var i = 0; i < raids; i++)
        {
            var all = many.SelectMany(o => Loot.Roll(o.Table, o.rich)).ToArray();
            had += all.Count(s => s.id == "c4");
            drills += all.Count(s => s.id == "vault_drill");
        }
        Console.WriteLine($"C4 in a whole city: {(float)had / raids:0.00} on average, bank vault drills {(float)drills / raids:0.00}, from {many.Length} places outside the bank");
        Expect(had / (float)raids is > 0.08f and < 0.5f, "C4 is there, but in most raids nobody finds any");
        GoTo(b);
        Expect(Usable.InReach(p) == b && raid.PromptFor(b) == "Bank doors: locked. You need C4", raid.PromptFor(b));
        Press(Key.E);
        Wait(4f);
        Expect(!b.Drilling, "without it nothing happens");
        Press(Key.F1);
        Wait(0.2f);
        Only<DebugMenu>().GetComponentsInChildren<UnityEngine.UI.Button>(true).First(x => x.GetComponentInChildren<UnityEngine.UI.Text>(true).text == "Give me C4").onClick.Invoke();
        Press(Key.F1);
        Wait(0.2f);
        Expect(kit.Count("c4") == 1, "the debug menu gives you one");
        Console.WriteLine(raid.PromptFor(b) + " / " + Items.About(Stack.Of("c4")));
        Press(Key.E);
        Until("it's planted", () => b.Drilling, 6f);
        Expect(kit.Count("c4") == 0 && raid.PromptFor(b) == "", "that used it up");
        // its timer counts down with the bar under it
        var clock = b.GetComponentInChildren<FuseClock>();
        var says = $"00:{FuseClock.Seconds(b.drilled - Time.time):00}";
        Expect(clock.Reads == says && b.drilled - Time.time > Locks.FuseTime - 3f, $"the C4 shows what's left: {clock.Reads}, and not {says}");
        Expect(FuseClock.Seconds(30f) == 30 && FuseClock.Seconds(29.9f) == 30 && FuseClock.Seconds(0.4f) == 1 && FuseClock.Seconds(0f) == 0 && FuseClock.Seconds(-1f) == 0, "30 at first, 0 only as it goes off");
        Expect(FuseClock.Dots(12.8f) && !FuseClock.Dots(12.3f) && FuseClock.Dots(0f), "the dots blink once a second");
        // you stand back, but not far enough
        var (god, shield) = (p.vitals.god, raid.Me.shield);
        (p.vitals.god, raid.Me.shield) = (false, 0f);
        (p.vitals.health, p.vitals.armor) = (p.vitals.Most, 0f);
        p.move.Teleport(At(0f, 6.5f), 180f);
        BarUnder(b);
        Wait(0.2f);
        Expect(p.vitals.health < p.vitals.Most && p.vitals.alive, $"it hurts at 6 metres: {p.vitals.health:0}");
        p.vitals.health = p.vitals.Most;
        Expect(door.open && !b.HasDot && raid.PromptFor(b) == "", "it's open");
        Wait(16f);
        foreach (var aside in new[] { 0f, -0.7f, 0.7f })
            Expect(WalkIn(aside) > 2f, $"you can walk in: {WalkIn(aside)}");
        foreach (var leaf in door.GetComponentsInChildren<BoxCollider>())
        {
            var mid = leaf.transform.TransformPoint(leaf.center);
            Console.WriteLine($"a door lies at {b.transform.InverseTransformPoint(mid)}, {Vector3.Angle(leaf.transform.forward, Vector3.down):0} degrees from flat");
            Expect(mid.y - b.transform.position.y is > 0f and < 0.3f && Vector3.Angle(leaf.transform.forward, Vector3.down) < 2f, "the doors lie flat on the floor");
        }
        Expect(raid.NextBox(7, At(0f, -4f)), "now bots may go in");
        (p.vitals.god, raid.Me.shield) = (god, shield);
        (kit.pockets, kit.pack, kit.worn[1]) = (pockets, pack, pistol);
        kit.Tell();
    }

    static readonly FieldInfo windowShots = typeof(RaidGame).GetField("windowShots", BindingFlags.Instance | BindingFlags.NonPublic);

    /// <summary>One pull of the trigger, with the gun in your hands, at this point.</summary>
    static void ShootAt(Vector3 at)
    {
        var gun = Only<Player>().guns.Current;
        gun.inMag = 5;
        Turn(at);
        Mouse.current.rightButton.Set(true);                        // aimed, or it goes anywhere
        Wait(0.6f);
        Turn(at);
        Mouse.current.leftButton.Set(true);
        Mini.Frame(Frame);
        Mouse.current.leftButton.Set(false);
        Wait(gun.stats.pump ? 1.2f : 0.15f);
        Expect(gun.inMag == 4, $"one shot: {gun.inMag}");
        Mouse.current.rightButton.Set(false);
    }

    /// <summary>Four shots into each of the windows over the bank's sign, and nothing else, start the fireworks.</summary>
    static void WhaleEgg(Action<float> film = null)
    {
        var p = Only<Player>();
        var bank = CityMap.Now.bank;
        var street = bank.Front.MultiplyVector(Vector3.forward);
        var god = p.vitals.god;
        p.vitals.god = true;                                        // somebody may come and shoot at you meanwhile
        string Shots() => string.Join(" and ", (int[])windowShots.GetValue(raid));
        void Expected(string shots, string what) => Expect(Shots() == shots && !Fireworks.Now, $"{what}: {Shots()}");
        p.move.Teleport(bank.Place + street * 13f + Vector3.up * 0.05f, 0f);
        // where the panes really are
        foreach (var side in new[] { -1, 1 })
        {
            var glass = bank.Window(side);
            foreach (var (x, y) in new[] { (0f, 0f), (0.6f, 1.05f), (-0.6f, -1.05f), (0.6f, -1.05f), (-0.6f, 1.05f) })
            {
                var at = glass + bank.Front.MultiplyVector(new Vector3(x, y, 0f));
                Expect(Physics.Raycast(at + street * 5f, -street, out var hit, 6f, 1 << Layers.World) && Mathf.Abs(Vector3.Dot(hit.point - glass, street)) < 0.08f, $"there's glass {side} {x} {y}: {hit.point - glass}");
                Expect(bank.WindowAt(hit.point) == side, "and it counts");
            }
            var wall = glass + bank.Front.MultiplyVector(new Vector3(1.2f, 0f, 0f));
            Expect(Physics.Raycast(wall + street * 5f, -street, out var stone, 6f, 1 << Layers.World) && bank.WindowAt(stone.point) == 0, "the wall next to it doesn't");
        }
        var left = bank.Window(-1);
        Turn(bank.Place + Vector3.up * 6f);
        Mini.Frame(Frame);
        Expect(p.view.transform.InverseTransformPoint(left).x < -1f && p.view.transform.InverseTransformPoint(bank.Window(1)).x > 1f, "left is left as you look at it");
        ShootAt(bank.Place + Vector3.up * 4.4f);
        Expected("0 and 0", "the sign");
        for (var i = 1; i <= 4; i++)
        {
            ShootAt(left);
            Expected(i + " and 0", "the left one");
        }
        ShootAt(left);
        Expected("5 and 0", "a fifth doesn't matter");
        for (var i = 1; i <= 3; i++)
        {
            ShootAt(bank.Window(1));
            Expected("5 and " + i, "the right one");
        }
        ShootAt(bank.Window(1));
        var show = Fireworks.Now;
        Expect(show && Shots() == "0 and 0", "and there it goes");
        // no roof is in front of it, from here
        var from = p.view.transform.position;
        foreach (var star in Inside<System.Collections.IList>(show, "shells").Cast<object>().Where(s => Inside<float>(s, "life") > 5f).SelectMany(s => ((Array)s.GetType().GetField("stars").GetValue(s)).Cast<object>().Select(x => Inside<Vector3>(s, "middle") + Inside<Vector3>(x, "to"))))
            Expect(!Physics.Raycast(from, (star - from).normalized, out _, Vector3.Distance(star, from), 1 << Layers.World), $"you can see every star of the word: {star}");
        ShootAt(left);
        Expect(Fireworks.Now == show && Shots() == "0 and 0", "shots during the show don't count");
        var most = 0;
        for (var t = 0.8f; t < 40f && Fireworks.Now; t += Frame)
        {
            film?.Invoke(Inside<float>(show, "t"));
            Mini.Frame(Frame);
            if (!Fireworks.Now)
                break;
            var sheet = Inside<object>(show, "lights");
            most = Mathf.Max(most, (int)sheet.GetType().GetField("count", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(sheet));
        }
        Console.WriteLine($"fireworks: at most {most} squares at once");
        Expect(!Fireworks.Now && most > 500 && most < 6000, $"it ends by itself, and there was room for everything: {most}");
        ShootAt(left);
        Expected("1 and 0", "afterwards it can be done again");
        windowShots.SetValue(raid, new int[2]);
        p.vitals.god = god;
    }

    /// <summary>Writes down moments of the fireworks as you see them from the street, and says where that is.</summary>
    static void WhalePictures(string folder)
    {
        FreshHome("pictures");
        StartHome();
        Click("Got it");
        GoIntoTheCity();
        foreach (var f in raid.fighters)
            f.shield = 1e9f;
        var bank = CityMap.Now.bank;
        var eye = bank.Place + bank.Front.MultiplyVector(Vector3.forward) * 13f + Vector3.up * 1.7f;
        var to = Vector3.zero;
        var moments = new Queue<float>(new[] { 1.2f, 2.0f, 3.6f, 5.3f, 7.3f, 9.6f, 13.3f, 14.9f, 16.8f });
        WhaleEgg(t =>
        {
            if (moments.Count == 0 || t < moments.Peek())
                return;
            to = Inside<Vector3>(Fireworks.Now, "middle") + Vector3.down * 14f;
            Picture.Write($"{folder}/whale_{moments.Dequeue():00.0}.json", eye, to, 60f);
        });
        Console.WriteLine("VIEW " + FormattableString.Invariant($"{eye.x} {eye.y} {eye.z} {Mathf.Atan2(to.x - eye.x, to.z - eye.z) * Mathf.Rad2Deg} {Mathf.Asin((to - eye).normalized.y) * Mathf.Rad2Deg}"));
    }

    /// <summary>The bank: the vault is shut, the big drill opens it, you can walk in, and the cash pallets hold 10 to 25 thousand.</summary>
    static void Vault()
    {
        var kit = raid.kit;
        var (pockets, pack, pistol) = (kit.pockets.ToArray(), kit.pack.ToArray(), kit.worn[1]);
        for (var i = 0; i < kit.pack.Length; i++)
            kit.Set("pack", i, null);
        kit.Tell();
        var door = CityMap.Now.vault;
        var b = Boxes.Values.Single(b => b.IsVault);
        var p = Only<Player>();
        var body = p.GetComponent<CharacterController>();
        Vector3 At(float z) => b.transform.position + b.transform.forward * z + Vector3.up * 0.05f;
        // walks straight on from in front of the door; returns how far behind the wall you get
        float WalkIn(float aside)
        {
            p.move.Teleport(At(1.6f) + b.transform.right * aside, 0f);
            for (var i = 0; i < 90; i++)
                body.Move(-b.transform.forward * 0.05f + Vector3.down * 0.05f);
            return -Vector3.Dot(p.transform.position - b.transform.position, b.transform.forward);
        }
        var inside = Boxes.Values.Where(o => door.Inside(o.transform.position)).ToArray();
        Console.WriteLine("in the vault: " + string.Join(", ", inside.GroupBy(o => o.kind).Select(g => g.Count() + " " + g.Key)));
        Expect(inside.Count(o => o.kind == "safe") == 3 && inside.Count(o => o.kind == "cash") == 2 && inside.Any(o => o.kind == "deposit"), "the vault is full");
        Expect(!inside.Contains(b) && !door.open && WalkIn(0f) < 0f, "the door is shut");
        for (var i = 0; i < 400; i++)
            Expect(raid.NextBox(7, At(-4f)) is var next && (!next || !inside.Contains(next) && next != b), "bots don't try to go in");
        GoTo(b);
        Expect(Usable.InReach(p) == b && raid.PromptFor(b) == "Bank vault: you need a bank vault drill", raid.PromptFor(b));
        kit.Add(Stack.Of("vault_drill"));
        Console.WriteLine(raid.PromptFor(b));
        Press(Key.E);
        Until("it's drilling", () => b.Drilling, 6f);
        Expect(kit.Count("vault_drill") == 0, "that used it up");
        BarUnder(b);
        Until("it's through", () => b.open, 100f);
        p.move.Teleport(At(0.7f), 0f);                  // right in the way
        Wait(5f);
        Expect(door.open && Vector3.Dot(p.transform.position - b.transform.position, b.transform.forward) > 0.7f, "the door takes you along");
        Wait(6f);
        Expect(Mathf.Abs(Mathf.DeltaAngle(door.transform.eulerAngles.y, door.Yaw)) is > 149f and < 151f, $"it's wide open: {door.transform.eulerAngles.y - door.Yaw}");
        foreach (var aside in new[] { 0f, -0.4f, 0.4f })
            Expect(WalkIn(aside) > 1.5f, $"you can walk in: {WalkIn(aside)}");
        GoTo(b);
        Expect(raid.PromptFor(b) == "" && !b.HasDot, "nothing to search on the door itself");
        foreach (var cash in inside.Where(o => o.kind == "cash" && !o.empty))
        {
            for (var i = 0; i < kit.pack.Length; i++)
                kit.Set("pack", i, null);
            kit.Tell();
            GoTo(cash);
            Expect(Usable.InReach(p) == cash, "you can reach the money");
            Press(Key.E);
            Until("you see the money", () => raid.lookingIn == cash && cash.stacks.Count > 0, 5f);
            Console.WriteLine($"{raid.PromptFor(cash)}: {Items.Total(cash.stacks)}");
            Expect(Items.Total(cash.stacks) is >= 10000 and <= 25000, "10 to 25 thousand");
            Press(Key.F);
            Until("it closes by itself", () => !raid.lookingIn, 3f);
            Expect(cash.empty && kit.Count("cash_bundle") >= 10, "and it's yours");
        }
        var many = Enumerable.Range(0, 6000).Select(i => Items.Total(Loot.Cash())).ToArray();
        Console.WriteLine($"cash on a pallet: {many.Min()} to {many.Max()}, {many.Average():0} on average, {many.Count(c => c == 25000) / 60f:0.0}% have it all");
        Expect(many.Min() == 10000 && many.Max() == 25000 && many.Count(c => c == 25000) < many.Count(c => c == 10000) / 4, "a lot is rarer than a little");
        (kit.pockets, kit.pack, kit.worn[1]) = (pockets, pack, pistol);
        kit.Tell();
    }

    /// <summary>Healing, dropping, the map, hands up, body cam.</summary>
    static void Things()
    {
        var p = Only<Player>();
        p.move.Teleport(Boxes.Values.First(b => b.bare).Front, 0f);
        p.vitals.health = 50f;
        raid.kit.Add(Stack.Of("bandage", 2));
        raid.kit.Tell();
        var had = raid.kit.Count("bandage");
        Press(Key.H);
        Until("a bandage goes round your arm", () => p.guns.left.Wrapping, 2f);
        Expect((SoldierState.Of(p).doing & Doing.Bandage) != 0, "and the others see it");
        Press(Key.X);
        Until("putting your hands up stops it", () => !p.guns.left.Wrapping, 1f);
        PauseKeys();
        Expect(raid.kit.Count("bandage") == had && p.vitals.health < 51f, "and nothing is used up");
        Press(Key.X);
        Wait(1f);
        Press(Key.H);
        Until("you're better", () => p.vitals.health > 60f, 10f);
        Until("your hands are free again", () => !p.guns.left.Wrapping, 1f);
        Expect(raid.kit.Count("bandage") == had - 1, "one bandage is gone");
        Press(Key.Tab);
        Wait(0.2f);
        Expect(Only<BagScreen>(), "your bag opens");
        var some = Slot("pack", s => true);
        var id = some.stack.id;
        some.OnBeginDrag(new PointerEventData());
        some.OnEndDrag(new PointerEventData());
        Wait(0.3f);
        Expect(Boxes.Values.Any(b => b.kind == "bag" && b.stacks.Any(s => s.id == id)), "what you threw away is in a bag on the ground");
        Press(Key.Tab);
        Press(Key.M);
        Wait(0.3f);
        Expect(raid.Me.alive, "the map");
        Press(Key.Escape);
        Wait(0.1f);
        Expect(!Only<RaidHud>().MapOpen && Controls.enabled, "ESC closes the map");
        Press(Key.Tab);
        Press(Key.Escape);
        Wait(0.1f);
        Expect(!Only<BagScreen>() && Controls.enabled, "and the bag");
        PauseKeys();
        Press(Key.X);
        Wait(0.5f);
        Expect(raid.handsUp, "your hands are up");
        Press(Key.X);
        // you shoot somebody
        var foe = raid.fighters.First(f => f.bot && f.team is > 0 and < RaidGame.Cops && f.alive && ((Raider)f).trail.Count > 2);
        (foe.shield, foe.health, ((Raider)foe).armor) = (0f, 5f, 0f);
        Mini.Between = () =>
        {
            if (!foe.alive)
                return;
            raid.Me.shield = 1e9f;                              // shooting takes it away, and their friends shoot back
            var at = foe.At + Quaternion.Euler(0, 180, 0) * (foe.body.transform.forward * 4f);
            if (UnityEngine.AI.NavMesh.SamplePosition(at, out var hit, 3f, -1))
                p.move.Teleport(hit.position, 0f);
            Turn(foe.Chest);
            Mouse.current.leftButton.Set(Time.frameCount % 40 < 5);
        };
        p.guns.endlessMag = true;                               // the shotgun's five shells aren't always enough
        Until("they're down", () => RaidGame.Downed(foe) || !foe.alive, 20f);
        Until("you shot them", () => !foe.alive, 20f);
        p.guns.endlessMag = false;
        Mini.Between = null;
        Mouse.current.leftButton.Set(false);
        raid.Me.shield = 1e9f;                                  // shooting took it away
        Until("you have their body cam", () => raid.route != null, 3f);
        Console.WriteLine($"body cam: {string.Join(", ", raid.route.list.Select(r => $"{r.name} {r.at.Length}"))}");
        Press(Key.B);
        Wait(1f);
        Press(Key.Escape);
        Expect(!Only<BodyCam>().Playing && Controls.enabled, "ESC closes the body cam");
        var body = Boxes.Values.FirstOrDefault(b => b.kind == "body");
        Expect(body && body.stacks.Count > 0, "you can go through their pockets");
    }

    static void Leave()
    {
        var kit = Items.Total(raid.kit.Everything);
        var cash = Profile.Me.cash;
        FlyOut(0);
        var banked = raid.banked;
        Expect(raid.carriedOut.Any(s => s.id == Items.Roll) && UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Exclude).Any(t => t.text.Contains("in cash is in your money now")), "the last screen shows the roll, and says where it went");
        Expect(raid.how == "left", $"you left: {raid.how} {raid.byWhom} {Inside<string>(raid, "lastGun")} {Only<Player>().transform.position}");
        Wait(1f);
        Click("Go home");
        Until("you're home", () => Home && Controls.enabled, 20f);
        Expect(Mathf.Abs(Items.Total(Profile.Me.kit.Everything) + banked - kit) < 50, $"with everything: {kit}, {Items.Total(Profile.Me.kit.Everything)} and {banked}");
        Expect(banked >= 10100 && Profile.Me.cash == cash + banked && !Profile.Me.kit.Everything.Any(s => Items.Money(s.id)), $"the pawn shop's roll and your bills are money at home now: {banked}");
        Expect(Profile.Me.stats.escaped == 1 && !Profile.Me.inRaid, "it's written down");
        Wait(1f);
    }

    static void GoHome()
    {
        Wait(0.5f);
        Click("Go home");
        Until("you're home", () => Home && Controls.enabled, 20f);
        Wait(0.3f);
    }

    static RaidBot CopNearYou(float far) => CopNear(raid.Me, far);

    /// <summary>In sight of them.</summary>
    static RaidBot CopNear(Fighter who, float far)
    {
        var cop = raid.fighters.First(f => f.team == RaidGame.Cops && f.bot && f.alive);
        for (var turn = 0; turn < 360; turn += 20)
        {
            var at = who.At + Quaternion.Euler(0, turn, 0) * Vector3.forward * far;
            if (UnityEngine.AI.NavMesh.SamplePosition(at, out var hit, 1f, -1) && Bot.Clear(hit.position + Vector3.up * 1.5f, who.Chest))
            {
                cop.body.Place(hit.position, turn + 180f);
                return (RaidBot)cop.body;
            }
        }
        throw new Exception("there's no room for a cop");
    }

    /// <summary>On your own: you go down, crawl, are helped up by a bot, go down again and wait to be shot.</summary>
    static void YouGoDown(Fighter foe, Action<Fighter, Fighter, float> hit)
    {
        var p = Only<Player>();
        Press(Key.Tab);
        hit(foe, raid.Me, 500f);
        Wait(0.1f);
        Expect(raid.downed && raid.Inside && RaidGame.Downed(raid.Me) && !Only<BagScreen>() && Controls.enabled, "you're down, not dead");
        hit(foe, raid.Me, 500f);
        Expect(p.alive, "nothing hurts you for a moment");
        var at = p.transform.position;
        Keyboard.current[Key.W].Set(true);
        Wait(1f);
        Expect((p.transform.position - at).magnitude < 0.3f, "you can't move yet");
        Wait(2.4f);
        Keyboard.current[Key.W].Set(false);
        var far = (p.transform.position - at).magnitude;
        Expect(far is > 0.8f and < 3f && p.move.Speed < 1.2f, $"you crawl: {far:0.0} m");
        Expect(p.head.localPosition.y < 0.7f, $"close to the ground: {p.head.localPosition.y:0.00}");
        Press(Key.Tab);
        Press(Key.Space);
        Expect(!Only<BagScreen>() && p.guns.stowed, "without your bag and your guns");
        var mate = raid.fighters.First(f => f.bot && f.team == raid.Me.team);
        typeof(RaidGame).GetMethod("BringBack", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(raid, new object[] { mate });
        mate.shield = 1e9f;
        mate.body.Place(Beside(4f), 0f);
        Until("a squadmate helps you up", () => !raid.downed, 20f);
        Expect(Mathf.Abs(p.vitals.health - 50f) < 1f && !RaidGame.Downed(raid.Me), "with half your health");
        Wait(2f);
        Expect(p.head.localPosition.y > 1.4f && !p.guns.stowed, "you're on your feet");
        // and you help them
        mate.shield = 0f;
        hit(foe, mate, 900f);
        Wait(0.5f);
        Expect(RaidGame.Downed(mate) && mate.body.Crawls, "your squadmate is down");
        mate.body.Place(Beside(1.4f), 0f);
        raid.frozen = true;
        Wait(1f);
        Turn(SpotOf(mate.body.GetComponent<CuffPoint>()));
        Wait(0.1f);
        Press(Key.E);
        Expect(raid.job != null, "you help them");
        Until("they're up", () => !RaidGame.Downed(mate), 8f);
        raid.frozen = false;
        Expect(mate.alive && mate.health == 50f, "with half their health");
        typeof(RaidGame).GetMethod("TakeOut", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(raid, new object[] { mate });
        // the next time nobody comes
        raid.Me.shield = 0f;
        p.vitals.safe = 0f;
        hit(foe, raid.Me, 500f);
        Wait(2f);
        Expect(raid.downed && raid.bleeds < RaidGame.BleedOut - 1.5f, "you bleed");
        Keyboard.current[Key.X].Set(true);
        Wait(0.8f);
        Keyboard.current[Key.X].Set(false);
        Wait(0.2f);
        Expect(raid.how == "" && raid.givingIn == 0f, "a short press doesn't give up");
        (raid.Me.shield, p.vitals.safe) = (0f, 0f);
    }

    /// <summary>A free spot this far from you, in sight.</summary>
    static Vector3 Beside(float far)
    {
        for (var turn = 0; turn < 360; turn += 20)
            if (UnityEngine.AI.NavMesh.SamplePosition(raid.Me.At + Quaternion.Euler(0, turn, 0) * Vector3.forward * far, out var hit, 0.5f, -1) && Bot.Clear(hit.position + Vector3.up * 0.5f, raid.Me.At + Vector3.up * 0.5f))
                return hit.position;
        throw new Exception("there's no room next to you");
    }

    /// <summary>As a cop: shoot somebody who's wanted, walk up and arrest them. And one a computer cop arrests, one who bleeds out.</summary>
    static void ArrestOnTheGround(Action<Fighter, Fighter, float> hit)
    {
        var p = Only<Player>();
        var some = raid.fighters.Where(f => f.bot && f.alive && f.team != RaidGame.Cops).Cast<Raider>().Take(3).ToArray();
        var pay = raid.pay;
        hit(raid.Me, some[0], 0f);
        foreach (var f in some)
        {
            typeof(RaidGame).GetMethod("MakeWanted", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(raid, new object[] { f, "" });
            f.shield = 0f;
            hit(raid.Me, f, 900f);
            Expect(RaidGame.Downed(f) && !raid.GaveUp(f) && raid.CanCuff(f), "down, and you can arrest them");
        }
        Expect(raid.pay == pay, "you aren't paid for that yet");
        Mini.Between = () =>
        {
            if (!some[0].alive)
                return;
            p.vitals.health = 100f;
            raid.Me.shield = 9f;
            if (raid.job == null)
                p.move.Teleport(some[0].At + some[0].body.transform.forward * 1.3f + Vector3.up * 0.05f, 0f);
            Turn(some[0].Chest);
            Keyboard.current[Key.E].Set(Time.frameCount % 30 < 3);
        };
        Until("you arrest them", () => !some[0].alive, 15f);
        Mini.Between = null;
        Keyboard.current[Key.E].Set(false);
        Wait(0.2f);
        Expect(raid.pay >= pay + 2500 && some[0].Is(Raider.Away) && !Boxes.Values.Any(b => b.kind == "body" && b.title.Contains(some[0].name)), $"for the pay of an arrest: {raid.pay - pay}");
        var cop = raid.fighters.First(f => f.team == RaidGame.Cops && f.bot && f.alive);
        cop.shield = 1e9f;
        CopNear(some[1], 5f);
        some[2].bleeds = 1f;
        Until("one bleeds out", () => !some[2].alive, 3f);
        Expect(Boxes.Values.Any(b => b.kind == "body" && b.title.Contains(some[2].name)), "and leaves a body");
        Until("a computer cop arrests the other", () => !some[1].alive, 30f);
        Expect(some[1].Is(Raider.Away) && !Boxes.Values.Any(b => b.kind == "body" && b.title.Contains(some[1].name)), "alive");
        cop.body.Place(new Vector3(0, -40f, 0), 0f);
    }

    /// <summary>All the other ways a raid can end, and being a cop.</summary>
    static void RaidEnds()
    {
        FreshHome("ends");
        StartHome();
        Click("Got it");
        var me = Profile.Me;
        // you die
        GoIntoTheCity("squad", false);
        Expect(raid.fighters.Count(f => f.alive) == 23, "you went alone");
        var foe = raid.fighters.First(f => f.bot && f.team == 3);
        foreach (var f in raid.fighters)
            f.shield = 0f;
        var deal = typeof(RaidGame).GetMethod("Deal", BindingFlags.Instance | BindingFlags.NonPublic);
        void Hit(Fighter by, Fighter to, float n) => deal.Invoke(raid, new object[] { by, to, n, false, false, Vector3.forward, Limb.LegL });
        Hit(foe, raid.Me, 60f);
        Expect(Only<Player>().vitals.armor < 1f && Only<Player>().vitals.health < 100f && raid.Inside, "your armor takes some of it");
        YouGoDown(foe, Hit);
        Hit(foe, raid.Me, 500f);
        Wait(0.2f);
        Expect(raid.how == "died" && raid.byWhom == foe.name, "you died: " + raid.how);
        Expect(Boxes.Values.Any(b => b.kind == "body" && b.stacks.Any(s => s.id == "mp5")), "your gun is on your body");
        Expect(me.kit.Everything.Count == 0 && me.stats.died == 1, "all of it is gone");
        GoHome();
        Expect(me.kit.worn[1]?.id == Kit.FreePistol, "you're given a pistol");

        // you're arrested
        me.kit.Put("bag", 0, Stack.Of("bag_small"));
        GoIntoTheCity("squad", false);
        raid.kit.Add(Stack.Of("gold", 2));
        Press(Key.X);
        Expect(!raid.handsUp, "they aren't after you yet");
        Expect(raid.fighters.Where(f => f.team == RaidGame.Cops).All(f => !raid.EnemiesOf(f).Contains(raid.Me)), "cops leave you alone");
        typeof(RaidGame).GetMethod("MakeWanted", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(raid, new object[] { raid.Me, "test" });
        Wait(3.2f);                                             // for a moment after you come in nobody can touch you
        var officer = CopNearYou(7f);
        var away = officer.now.at - raid.Me.At;
        officer.Place(officer.now.at, Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg);             // with their back to you
        officer.CalledTo(officer.now.at + away.normalized * 60f);
        Wait(0.3f);
        Expect(!Inside<bool>(officer, "sees"), "the cop walks away and doesn't see you");
        Press(Key.X);
        Expect(raid.handsUp, "your hands are up");
        Until("a cop arrests you", () => raid.how != "", 30f);
        Expect(raid.how == "arrested", "you're arrested: " + raid.how);
        Expect(raid.seized.Any(s => s.id == "gold") && me.kit.worn[1] != null && me.kit.Count("gold") == 0, "they took the loot and left your gun");
        GoHome();

        // the time runs out
        GoIntoTheCity();
        raid.timeLeft = 2f;
        Until("the city is locked down", () => raid.how != "", 5f);
        Expect(raid.how == "lockdown", raid.how);
        GoHome();

        // you give up
        GoIntoTheCity();
        Press(Key.Escape);
        Click("Give up and go home");
        Expect(raid.how == "", "it asks first");
        Wait(0.1f);
        Click("Give up and go home");
        Until("you're home", () => Home && Controls.enabled, 20f);
        Expect(me.stats.died == 2, "that costs you what you had on you");

        // you're a cop
        var cash = me.cash;
        var own = JsonUtility.Peek(me.kit);
        GoIntoTheCity("cop");
        Expect(raid.cop && raid.fighters.Count(f => f.alive) == 25, "you're a cop");
        int Orange() => Inside<List<UIVertex>>(Inside<MapMarks>(raid.Map, "marks"), "corners").Count(v => ((Color)v.color).r == 1f && Mathf.Abs(((Color)v.color).g - 0.6f) < 0.01f);
        foreach (var (far, corners) in new[] { (200f, 4), (15f, 21) })
        {
            raid.callAt = raid.Me.At + Vector3.forward * far;
            Mini.Frame(Frame);
            Expect(Orange() == corners, $"an alarm at {far} m is {(far > 100f ? "an arrow" : "a dot")}: {Orange()}");
        }
        raid.callAt = null;
        var thief = (Raider)raid.fighters.First(f => f.bot && f.team == 2);
        thief.shield = 1e9f;
        typeof(RaidGame).GetMethod("MakeWanted", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(raid, new object[] { thief, "" });
        var p = Only<Player>();
        foreach (var f in raid.fighters)
            if (f.team == RaidGame.Cops && f != raid.Me)
                f.body.Place(new Vector3(0, -40f, 0), 0f);          // not them, you
        Mini.Between = () =>
        {
            if (!thief.alive)
                return;
            p.vitals.health = 100f;
            raid.Me.shield = 9f;
            p.move.Teleport(thief.At + thief.body.transform.forward * 1.5f + Vector3.up * 0.05f, 0f);
            Turn(thief.Chest);
            if (raid.GaveUp(thief))
                Keyboard.current[Key.E].Set(Time.frameCount % 30 < 3);
            else
                Keyboard.current[Key.X].Set(Time.frameCount % 60 < 3);
        };
        Until("you arrest somebody", () => raid.pay > 0, 90f);
        Mini.Between = null;
        Keyboard.current[Key.E].Set(false);
        Keyboard.current[Key.X].Set(false);
        Console.WriteLine($"paid {raid.pay}");
        ArrestOnTheGround(Hit);
        // cops come back: after 10 seconds, 30, 45 and 45
        var robber = raid.fighters.First(f => f.bot && f.alive && f.team != RaidGame.Cops && f != thief);
        void Dies(float wait)
        {
            raid.Me.shield = 0f;
            Hit(robber, raid.Me, 900f);
            Wait(0.1f);
            Expect(raid.how == "" && !raid.Inside && Mathf.Abs(raid.Me.backIn - wait) < 1f, $"you're back in {raid.Me.backIn:0.0} seconds: {wait}");
            raid.Me.backIn = 0.5f;
            Until("you're back on duty", () => raid.Inside, 3f);
            Expect(p.vitals.health == 100f && p.vitals.armor > 50f && raid.cop, "with everything a cop has");
        }
        foreach (var wait in new[] { 10f, 30f, 45f, 45f })
            Dies(wait);
        robber.shield = 0f;
        Hit(raid.Me, robber, 900f);
        Expect(robber.alive && RaidGame.Downed(robber), "they go down first");
        Hit(raid.Me, robber, 900f);
        Expect(robber.alive, "nothing hurts them for a moment");
        robber.shield = 0f;
        Hit(raid.Me, robber, 900f);
        Expect(!robber.alive, "you kill one");
        robber = raid.fighters.First(f => f.bot && f.alive && f.team != RaidGame.Cops);
        Dies(10f);
        var other = raid.fighters.First(f => f.bot && f.alive && f.team == RaidGame.Cops);
        other.shield = 0f;
        Hit(robber, other, 900f);
        Expect(!other.alive && Mathf.Abs(other.backIn - 10f) < 1f, "computer cops wait too");
        other.backIn = 0.2f;
        Wait(1f);
        Expect(other.alive && other.body && raid.pay > 0, "and come back, and you keep your pay");
        FlyOut(1);
        Expect(raid.how == "shift" && me.cash > cash && JsonUtility.Peek(me.kit) == own, "you're paid, and your own things are still at home");
        GoHome();
    }

    /// <summary>What everybody does while you stand somewhere out of the way.</summary>
    /// <summary>A bot that only wants to get somewhere.</summary>
    class Runner : Bot
    {
        public Vector3 goal;
        protected override void Think(float dt)
        {
            now.speed = 0f;
            if (Flat(goal - now.at).magnitude > 0.5f)
                WalkTo(goal, Run, dt);
        }
    }

    /// <summary>Nobody walks through you, wherever a raid can start: one runs from one side of you to the other, and you walk into it
    /// when it stands still, also with a wall behind it. In a dead end it can't get away, and you can't go on.</summary>
    static void RaidApart()
    {
        FreshHome("apart");
        StartHome();
        Click("Got it");
        GoIntoTheCity();
        raid.Me.shield = 1e9f;
        raid.timeLeft = 1e6f;
        var you = Only<Player>();
        foreach (var f in raid.fighters)
            if (f.bot && f.body)
                f.body.gameObject.SetActive(false);         // only the runner
        float Gap(Soldier who) => new Vector2(who.Feet.x - you.transform.position.x, who.Feet.z - you.transform.position.z).magnitude;
        var (tried, nearest, nearestPushed) = (0, 9f, 9f);
        foreach (var start in Only<CityMap>().spawns)
            for (var round = 0; round < 6; round++)
            {
                UnityEngine.AI.NavMesh.SamplePosition(start.at, out var ground, 8f, -1);
                you.move.Teleport(ground.position, 0f);
                Wait(0.1f);
                var side = Quaternion.Euler(0, round * 60f, 0) * Vector3.forward * 5f;
                var middle = you.transform.position;
                bool Reach(Vector3 p) => UnityEngine.AI.NavMesh.SamplePosition(p, out var on, 4f, -1) && new Vector2(on.position.x - p.x, on.position.z - p.z).magnitude < 0.5f;
                if (!Bot.Clear(middle + Vector3.up * 0.5f - side, middle + Vector3.up * 0.5f + side) || !Reach(middle + side) || !Reach(middle - side))
                    continue;
                tried++;
                var runner = Soldier.Make<Runner>(-99, "Runner", "", false, middle + side, 0f);
                runner.goal = middle - side;
                var (took, gap) = (0f, 9f);
                for (; took < 8f && (runner.Feet - runner.goal).magnitude > 1f; took += Frame)
                {
                    Mini.Frame(Frame);
                    gap = Mathf.Min(gap, Gap(runner));
                }
                Expect(took is > 1f and < 3f, $"it gets past you in good time at {start.at}, {round}: {took:0.0} s, it's at {runner.Feet}, goal {runner.goal}");
                nearest = Mathf.Min(nearest, gap);
                Expect(gap > 0.7f, $"it runs around you at {start.at}, {round}: {gap:0.00} m");
                gap = 9f;
                for (var t = 0f; t < 2f; t += Frame)
                {
                    var way = runner.Feet - you.transform.position;         // past everything that would stop you: it has to get away by itself
                    you.move.Teleport(you.transform.position + new Vector3(way.x, 0, way.z).normalized * (4f * Frame), 0f);
                    Mini.Frame(Frame);
                    gap = Mathf.Min(gap, Gap(runner));
                }
                nearestPushed = Mathf.Min(nearestPushed, gap);
                Expect(gap > 0.55f, $"it gets out of your way at {start.at}, {round}: {gap:0.00} m");
                UnityEngine.Object.Destroy(runner.gameObject);
            }
        Console.WriteLine($"{tried} runs past you: as near as {nearest:0.00} m, and {nearestPushed:0.00} m when you walk into it");
        Expect(tried > 60, $"enough places to try: {tried}");

        // a dead end, too narrow to pass each other
        UnityEngine.AI.NavMesh.SamplePosition(Only<CityMap>().spawns[0].at, out var here, 8f, -1);
        var walls = new[]
        {
            Block(here.position + new Vector3(-0.5f, 1f, 1f), new Vector3(0.2f, 2f, 4f), Quaternion.identity),
            Block(here.position + new Vector3(0.5f, 1f, 1f), new Vector3(0.2f, 2f, 4f), Quaternion.identity),
            Block(here.position + new Vector3(0f, 1f, 3f), new Vector3(1.4f, 2f, 0.2f), Quaternion.identity),
        };
        var caught = Soldier.Make<Runner>(-99, "Caught", "", false, here.position + Vector3.forward * 2.5f, 180f);
        caught.goal = here.position + Vector3.forward * 2.5f;
        you.move.Teleport(here.position, 0f);
        Wait(0.1f);
        var least = 9f;
        Hold(Key.W, true);
        for (var t = 0f; t < 3f; t += Frame)
        {
            Mini.Frame(Frame);
            least = Mathf.Min(least, Gap(caught));
        }
        Hold(Key.W, false);
        Console.WriteLine($"in a dead end: {least:0.00} m");
        Expect(least is > 0.55f and < 0.8f, $"you walk up to it, and no further: {least:0.00} m");
        Hold(Key.S, true);
        Wait(1f);
        Hold(Key.S, false);
        Expect(Gap(caught) > 1.5f, "and you can walk away again");
        foreach (var w in walls)
            UnityEngine.Object.Destroy(w);
    }

    static void RaidBots()
    {
        FreshHome("bots");
        StartHome();
        Click("Got it");
        GoIntoTheCity();
        raid.Me.shield = 1e9f;

        var clock = Stopwatch.StartNew();
        var was = raid.fighters.Select(f => f.At).ToArray();
        var still = new int[was.Length];
        var walked = 0f;
        raid.timeLeft = 330f;
        for (var s = 0; s < 200; s++)
        {
            Wait(1f);
            for (var i = 0; i < was.Length; i++)
            {
                var f = raid.fighters[i];
                if (!f.alive || !f.bot || f.team == 0)
                    continue;
                walked += Mathf.Min(Vector3.Distance(f.At, was[i]), 8f);
                still[i] = Vector3.Distance(f.At, was[i]) < 0.1f ? still[i] + 1 : 0;
                was[i] = f.At;
                Expect(f.At.y > -6f && f.At.y < 16f || RaidGame.IsOnRope(f), $"{f.name} is on a floor: {f.At}");
                if (still[i] == 45)
                {
                    var path = new UnityEngine.AI.NavMeshPath();
                    Console.WriteLine($"DBG exits {string.Join(" ", raid.exits.Select(e => e.transform.position + (UnityEngine.AI.NavMesh.CalculatePath(f.At, e.transform.position, -1, path) ? path.status.ToString() : "no")))}; lead {raid.LeaderOf(f.team).At}; box {Inside<LootBox>(f.body, "box")?.Front} {Inside<int>(f.body, "searched")} way {Inside<ExitZone>(f.body, "wayOut")} enemy {Inside<Fighter>(f.body, "enemy")?.name} path {Inside<int>(f.body, "count")}");
                }
                if (still[i] == 45)
                    Console.WriteLine($"  {f.name} (team {f.team}) hasn't moved for 45 s at {f.At}");
            }
        }
        var empty = Boxes.Values.Count(b => b.rolled && b.OfCity);
        Console.WriteLine($"{walked:0} m walked, {empty} searched, {raid.fighters.Sum(f => f.kills)} kills, {Boxes.Values.Count(b => b.kind == "body")} bodies, {raid.fighters.Count(f => f.alive)} alive, {clock.Elapsed.TotalSeconds:0} s");
        Expect(walked > 3000f && empty > 15, "they go around and rob the city");
    }

    /// <summary>Writes down the home base and its screens for picture.mjs to draw. For the city itself there's draw_city.py.</summary>
    /// <summary>The bank's front doors: shut, with the C4 on them, moments of the blast, and what's left.</summary>
    static void BankPictures(string folder)
    {
        FreshHome("pictures");
        StartHome();
        Click("Got it");
        GoIntoTheCity();
        foreach (var f in raid.fighters)
            f.shield = 1e9f;
        var b = Boxes.Values.Single(b => b.IsEntrance);
        var p = Only<Player>();
        var (eye, to) = (b.transform.position + b.transform.forward * 7.5f + b.transform.right * 3f + Vector3.up * 1.7f, b.transform.position + Vector3.up * 1.6f);
        void Shoot(string name) => Picture.Write($"{folder}/{name}.json", eye, to, 60f);
        GoTo(b);
        Wait(1f);
        Shoot("0_shut");
        raid.kit.Add(Stack.Of("c4"));
        Press(Key.E);
        Until("planted", () => b.Drilling, 6f);
        Wait(12f);
        Shoot("1_planted");
        Picture.Write($"{folder}/2_close.json", b.transform.position + b.transform.forward * 1.3f + Vector3.up * 1.6f, b.transform.position + Vector3.up * 1.35f, 60f);
        p.move.Teleport(b.transform.position + b.transform.forward * 14f, 180f);
        Until("it goes off", () => b.open, 40f);
        var past = 0f;
        foreach (var at in new[] { 0.05f, 0.13f, 0.25f, 0.5f, 0.8f, 1.3f, 2.2f, 14f })
        {
            Wait(at - past);
            past = at;
            Shoot($"3_after_{at:00.00}");
        }
        var v = FormattableString.Invariant($"{eye.x} {eye.y} {eye.z} {Mathf.Atan2(to.x - eye.x, to.z - eye.z) * Mathf.Rad2Deg} {Mathf.Asin((to - eye).normalized.y) * Mathf.Rad2Deg}");
        Console.WriteLine("VIEW " + v);
    }

    static void RaidPictures(string folder)
    {
        FreshHome("pictures");
        StartHome();
        Click("Got it");
        var at = Only<Player>();
        at.move.Teleport(new Vector3(-3.6f, 0.05f, 2.4f), 125f);
        at.move.pitch = -6f;
        Wait(0.5f);
        Picture.Write(folder + "/home.json");
        at.move.Teleport(new Vector3(2.4f, 0.05f, 1.1f), 77f);                                  // the door to the garage, with its sign
        at.move.pitch = -2f;
        Wait(0.5f);
        Picture.Write(folder + "/garage_door.json");
        foreach (var s in new[] { HomeSpot.What.Stash, HomeSpot.What.Trader, HomeSpot.What.Door })
        {
            Home.Use(s);
            Wait(0.3f);
            Picture.Write($"{folder}/{s}.json".ToLowerInvariant());
        }
        Press(Key.Tab);
        Press(Key.Escape);
        Picture.Write(folder + "/pause_home.json");
        Press(Key.Escape);
        Loading.Begin("City");
        Loading.Step("Buildings", 0.35f);
        Wait(1.5f);
        Picture.Write(folder + "/loading.json");
        Loading.Done();
        GoIntoTheCity();
        Press(Key.Escape);
        Picture.Write(folder + "/pause_city.json");
        Press(Key.Escape);
        foreach (var name in new[] { "police", "pawnshop", "club" })                 // the dot, the minimap, and what draw_city.py needs for the rest
        {
            var place = CityMap.Now.places.First(x => x.name == name);
            var till = Boxes.Values.Where(b => b.kind == "register").OrderBy(b => Vector3.Distance(b.transform.position, place.at)).First();
            var you = Only<Player>();
            you.move.Teleport(new Vector3(till.transform.position.x, till.Front.y + 0.05f, till.transform.position.z) - till.transform.forward * 2.2f + till.transform.right * 0.5f, 0f);
            Turn(till.Dot);
            Wait(1f);
            Picture.Write($"{folder}/dot_{name}.json");
            var eye = you.view.transform;
            Console.WriteLine(FormattableString.Invariant($"VIEW {name} {eye.position.x} {eye.position.y} {eye.position.z} {eye.eulerAngles.y} {-Mathf.DeltaAngle(0, eye.eulerAngles.x)}"));
        }
        var squad = raid.fighters.Where(f => f.team == raid.Me.team).ToArray();         // waypoints of the whole squad
        var pins = Inside<Dictionary<int, Vector3>>(raid, "marks");
        raid.PlaceMark(CityMap.Now.places.First(x => x.name == "bank").at);
        pins[squad[1].id] = CityMap.Now.places.First(x => x.name == "police").at;
        pins[squad[2].id] = Only<Player>().transform.position + Only<Player>().transform.forward * 40f + Only<Player>().transform.right * 12f;
        Press(Key.M);
        Wait(0.3f);
        Picture.Write(folder + "/map.json");
        Press(Key.Escape);
        Wait(0.3f);
        Only<Player>().move.Teleport(CityMap.Now.start.at + Vector3.up * 0.1f, CityMap.Now.start.yaw);
        pins[squad[1].id] = Only<Player>().transform.position + Only<Player>().transform.right * 60f;
        pins[squad[2].id] = Only<Player>().transform.position + Only<Player>().transform.forward * 60f + Only<Player>().transform.right * 14f;
        Wait(6f);
        Picture.Write(folder + "/waypoints.json");
        var car = Car.Make(CarKind.All[0], Only<Player>().transform.position + Only<Player>().transform.forward * 18f - Only<Player>().transform.right * 5f, 40f, null, true);
        typeof(RaidGame).GetField("yours", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(raid, car);
        Wait(0.5f);
        Picture.Write(folder + "/car_near.json");
        car.transform.position += Only<Player>().transform.right * 90f;
        car.Drive.Body.position = car.transform.position;
        Wait(0.1f);
        Picture.Write(folder + "/car_far.json");
        Press(Key.M);
        Wait(0.3f);
        Picture.Write(folder + "/car_map.json");
        Press(Key.Escape);
        var from = Only<Player>().view.transform;
        Console.WriteLine(FormattableString.Invariant($"VIEW waypoints {from.position.x} {from.position.y} {from.position.z} {from.eulerAngles.y} {-Mathf.DeltaAngle(0, from.eulerAngles.x)}"));
        raid.kit.Add(Stack.Of("drill"));
        foreach (var kind in new[] { "liquor", "medicine", "jewelry", "safe" })     // where to point draw_city.py
            foreach (var b in Boxes.Values.Where(b => b.kind == kind).Take(4))
                Console.WriteLine(FormattableString.Invariant($"{kind} {b.needs}: {(b.Front + b.transform.forward * 1.1f).x:0.0} {b.Front.y + 1.6f:0.0} {(b.Front + b.transform.forward * 1.1f).z:0.0} {b.transform.eulerAngles.y + 180f:0} -8"));
        foreach (var f in raid.fighters)
            f.shield = 1e9f;
        VaultBar(folder);
        var safe = Boxes.Values.First(b => b.needs == LockKind.Drill);
        GoTo(safe);
        Press(Key.E);
        Until("it's drilling", () => safe.Drilling, 6f);
        Wait(4f);
        Picture.Write(folder + "/drill.json", safe.transform.position + Quaternion.Euler(0, 35, 0) * safe.transform.forward * 1.7f + Vector3.up * 1.4f, safe.transform.position + Vector3.up * 0.5f);
        BarPictures(folder, safe, "safe", 1.3f);
        Until("it's through", () => safe.open, 70f);
        Press(Key.E);
        Until("you see what's in it", () => raid.lookingIn, 5f);
        Wait(3f);
        Picture.Write(folder + "/loot.json");
    }

    /// <summary>What you see of a drill at work from this far away, and from the side.</summary>
    static void BarPictures(string folder, LootBox b, string name, float away)
    {
        var p = Only<Player>();
        var bar = b.GetComponentInChildren<DrillBar>(true).transform;
        foreach (var (side, how) in new[] { (0f, "front"), (0.8f, "side") })
        {
            p.move.Teleport(new Vector3(b.transform.position.x, b.Front.y + 0.05f, b.transform.position.z) + b.transform.forward * away + b.transform.right * side * away, 0f);
            Turn(bar.position + Vector3.up * 0.1f);
            Wait(0.5f);
            Picture.Write($"{folder}/bar_{name}_{how}.json");
        }
    }

    static void VaultBar(string folder)
    {
        var b = Boxes.Values.Single(b => b.IsVault);
        b.Drill(Locks.VaultTime * 0.4f, raid.Me.team);
        BarPictures(folder, b, "vault", 2f);
    }

    // ================================================================= several people
    static Raider Person(string name) => (Raider)raid.fighters.FirstOrDefault(f => f.name == name && !f.bot);

    static void IntoTheCityTogether(string role)
    {
        // friends come in through a private raid now: the host starts it, a guest picks a team and says they're ready
        if (Net.PrivateRaid && !Net.IsHost)
            Home.ChooseRole(role);
        else
            Profile.Me.role = role;
        Home.Use(HomeSpot.What.Door);
        Click(!Net.PrivateRaid ? "GO IN" : Net.IsHost ? "START RAID" : "READY UP");
    }

    static void InTheCity() => Meanwhile("you're in the city", () => (raid = Only<RaidGame>()) && raid.Inside, 60f);

    static void RaidHost()
    {
        Net.MyName = "Hanna";
        FreshHome("hanna");
        StartHome();
        Click("Got it");
        Home.Use(HomeSpot.What.Door);
        Home.Host();                                            // HOST RAID at the door: a private raid with an invite
        Meanwhile("there's a code", () => Net.Code != "");
        Process ann = Another("raid-join", Net.Code, "Ann"), cop = Another("raid-join", Net.Code, "Cop");
        Meanwhile("they're in the group", () => Net.People.Values.Count(p => p.role == "squad" && p.name == "Ann" || p.role == "cop") == 2, 30f);
        IntoTheCityTogether("squad");
        InTheCity();
        foreach (var f in raid.fighters)
            f.shield = 1e9f;
        // two teller windows: one with a hole, one gone. The others see the same, whether they're here yet or not
        var tellers = CityMap.Now.panes.Where(q => CityMap.Now.bank.Inside(q.Middle)).ToArray();
        tellers[0].Shot(tellers[0].Middle, tellers[0].transform.forward);
        tellers[1].Shot(tellers[1].Middle, tellers[1].transform.forward);
        tellers[1].Shot(tellers[1].Middle, tellers[1].transform.forward);
        Expect(tellers[0].state == Pane.Cracked && tellers[1].state == Pane.Gone, "two teller windows are shot at");
        Meanwhile("they're in the city too", () => Person("Ann") is Raider a && a.alive && Person("Cop") is Raider c && c.alive, 60f);
        Raider Ann() => Person("Ann");
        // your drill on the vault: Ann sees the bar, the cop doesn't
        var vault = Boxes.Values.Single(b => b.IsVault);
        typeof(RaidGame).GetMethod("Tell", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { new Msg("drilling").Put(vault.id).Put(900f).Put(raid.Me.team) });
        Expect(Ann().team == 0 && Person("Cop").team == RaidGame.Cops && raid.fighters.Count == 25, "Ann is in your squad, Cop is with the police");
        Meanwhile("you see Ann's waypoint", () => raid.Marks.Any(m => m.who == Ann() && Vector3.Distance(m.at, new Vector3(20, m.at.y, -30)) < 0.1f), 40f);
        Expect(!raid.Marks.Any(m => m.who.name == "Cop"), "but not the one of the police");
        raid.PlaceMark(new Vector3(-40, 0, 10));
        Meanwhile("Ann has robbed something", () => Ann().Is(Raider.Wanted) && Boxes.Values.Any(b => b.empty && b.lookers.Contains(Ann().id)), 40f);
        Rest(2f);
        // what the debug menu makes is there for the others too: Ann looks for it when she comes back
        var place = Only<Player>().transform.position;
        ToTheStreet();
        object Ask(string what, params object[] with) => typeof(RaidGame).GetMethod(what, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(raid, with);
        Ask("SpawnCar", CarKind.All[0], global::Redline.PowerSpec.Classic);
        // you drive it, and Ann sees that
        var ride = Spawned[0];
        ride.GetIn(Only<Player>());
        Rest(2f);
        Expect(Car.Mine == ride, "you're in the car");
        foreach (var key in new[] { Key.W, Key.S, Key.W, Key.S })
        {
            Hold(key, true);
            Rest(1.2f);
            Hold(key, false);
        }
        Hold(Key.Space, true);
        Meanwhile("it stops", () => ride.Drive.Velocity.magnitude < 1f, 8f);
        Hold(Key.Space, false);
        ride.GetOut();
        Meanwhile("you're out of the car, and it's parked", () => !Car.Mine && ride.Drive.Parked, 8f);
        Ask("SpawnPeople", RaidGame.Cops + 1, false);
        foreach (var f in Extras)
            f.shield = 1e9f;
        Expect(Spawned.Length == 1 && Extras.Length > 0, "a car and robbers");
        Only<Player>().move.Teleport(place + Vector3.up * 0.1f, 0f);
        // Ann dies, and comes back
        var foe = raid.fighters.First(f => f.bot && f.team == 3);
        Ann().shield = 0f;
        typeof(RaidGame).GetMethod("Deal", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(raid, new object[] { foe, Ann(), 900f, false, false, Vector3.forward, Limb.LegL });
        Meanwhile("Ann is down", () => RaidGame.Downed(Ann()) && Ann().body.Crawls, 5f);
        typeof(RaidGame).GetMethod("HelpUp", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(raid, new object[] { raid.Me, Ann() });
        Expect(RaidGame.Downed(Ann()), "you're too far away to help");
        Only<Player>().move.Teleport(Ann().At + Vector3.right * 1.2f + Vector3.up * 0.1f, 0f);
        Rest(0.2f);
        Net.Send(new Msg("help").Put(Ann().id), Net.Host1);
        Meanwhile("Ann is up", () => !RaidGame.Downed(Ann()) && !Ann().body.Crawls, 5f);
        Rest(2f);
        foreach (var wait in new[] { 0, 1 })
        {
            Ann().shield = 0f;
            typeof(RaidGame).GetMethod("Deal", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(raid, new object[] { foe, Ann(), 900f, false, false, Vector3.forward, Limb.LegL });
            Rest(2f);
        }
        Expect(UnityEngine.Object.FindObjectsByType<Severed>(FindObjectsInactive.Exclude).Any(s => s.limb == Limb.LegL), "the leg that was shot comes off, also of somebody on another computer");
        Meanwhile("Ann is dead", () => Boxes.Values.Any(b => b.kind == "body" && b.title.Contains("Ann")), 5f);
        Expect(Boxes.Values.First(b => b.kind == "body").stacks.Any(s => s.id == "mp5"), "her gun is on her body");
        Meanwhile("Ann is home", () => Ann() == null, 15f);
        Meanwhile("Ann is back", () => Ann() is Raider a && a.alive, 60f);
        Meanwhile("her car is there, and only hers", () => Spawned.Any(c => c.kind.id == "hoshi" && c.whose == "Ann"), 10f);
        var hers = Spawned.First(c => c.whose == "Ann");
        Expect(hers.Prompt(Only<Player>()) is "" or "This is Ann's car", "you can't take it: " + hers.Prompt(Only<Player>()));
        typeof(RaidGame).GetMethod("Tell", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { new Msg("open").Put(Hatches[1].id) });
        // the cop gets you
        typeof(RaidGame).GetMethod("MakeWanted", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(raid, new object[] { raid.Me, "test" });
        Meanwhile("the cop is there", () => Vector3.Distance(Person("Cop").At, raid.Me.At) < 3f, 20f);
        Press(Key.X);
        Meanwhile("you're arrested", () => raid.how != "", 20f);
        Expect(raid.how == "arrested" && raid.byWhom == "Cop", $"by Cop: {raid.how} {raid.byWhom}");
        var exit = raid.exits[0];
        Meanwhile("the cop calls the helicopter", () => exit.Called, 15f);
        exit.heli.since = Helicopter.RopeDown - 1f;
        Meanwhile("and goes up", () => RaidGame.IsOnRope(Person("Cop")) && Person("Cop").body.rope.up > 1f, 12f);
        Expect((Person("Cop").body.transform.position - Person("Cop").body.rope.at).magnitude < 0.3f, "that's where you see them");
        Meanwhile("and lets go", () => !RaidGame.IsOnRope(Person("Cop")), 10f);
        Meanwhile("Ann gets out", () => Ann() == null, 30f);
        Meanwhile("and her car is gone", () => !Spawned.Any(c => c.whose == "Ann"), 5f);
        Rest(1f);
        Click("Go home");
        Meanwhile("you're home", () => Home, 20f);
        Rest(1f);
        Ends(ann, "Ann");
        Ends(cop, "Cop");
    }

    static void RaidJoin(string code, string name)
    {
        Net.MyName = name;
        FreshHome(name);
        StartHome();
        Click("Got it");
        Profile.Me.role = name == "Cop" ? "cop" : "squad";
        Home.Join(code);
        Meanwhile("you're connected", () => Net.Online && Net.People.Count > 0 && !Net.IsHost && Home.Guest);
        Home.ChooseRole(Profile.Me.role);                       // the host waits to see a cop
        IntoTheCityTogether(Profile.Me.role);
        InTheCity();
        Expect(raid.fighters.Count == 25 && raid.exits.Count == 3 && Boxes.Count > 200, $"you know everybody and everything: {raid.fighters.Count}, {raid.exits.Count}, {Boxes.Count}");
        var p = Only<Player>();
        var tellers = CityMap.Now.panes.Where(q => CityMap.Now.bank.Inside(q.Middle)).ToArray();
        Meanwhile("the teller windows Hanna shot at are broken here too", () => tellers[0].state == Pane.Cracked && tellers[1].state == Pane.Gone, 20f);
        Expect(tellers[0].GetComponentsInChildren<MeshRenderer>().Length == 1 && !tellers[1].GetComponent<BoxCollider>().enabled && tellers.Count(q => q.state != Pane.Whole) == 2, "one has its hole, the other is out of the way, the rest are whole");
        var vault = Boxes.Values.Single(b => b.IsVault);
        Meanwhile("Hanna's drill is on the vault", () => vault.Drilling, 20f);
        Rest(0.2f);
        Expect(vault.GetComponentInChildren<DrillBar>(true).Shown == (name != "Cop"), "only her squad sees the bar");
        if (name == "Cop")
        {
            raid.PlaceMark(new Vector3(0, 0, 0));
            Meanwhile("Hanna is wanted", () => Person("Hanna") is Raider h && h.Is(Raider.Wanted), 120f);
            Mini.Between = () =>
            {
                if (!(Person("Hanna") is Raider h) || !h.alive || !raid.Inside)
                    return;
                if (Vector3.Distance(p.transform.position, h.At) > 2f)
                    p.move.Teleport(h.At + h.body.transform.forward * 1.4f + Vector3.up * 0.05f, 0f);
                Turn(h.Chest);
                Keyboard.current[Key.E].Set(raid.GaveUp(h) && Time.frameCount % 30 < 3);
            };
            Meanwhile("you're paid for her", () => raid.pay > 0, 60f);
            Mini.Between = null;
            Console.WriteLine($"paid {raid.pay}");
            // the helicopter comes for you, and you let go again on the way up
            var exit = raid.exits[0];
            p.move.Teleport(exit.transform.position + Vector3.up * 0.1f, 0f);
            Meanwhile("the helicopter is called", () => exit.Called, 5f);
            exit.heli.since = Helicopter.RopeDown - 1f;             // the host does the same
            Rest(2f);
            Turn(exit.RopeSpot + Vector3.up * 1.3f);
            Rest(0.3f);
            for (var i = 0; i < 6 && !raid.Riding; i++)             // the host's rope can be down a moment later than yours here
            {
                Console.WriteLine($"E at {exit.heli.since:0.0}, {Usable.InReach(p)}");
                Press(Key.E);
                Rest(0.5f);
            }
            Meanwhile("you're on the rope", () => raid.Riding, 3f);
            Rest(3f);
            Expect(p.transform.position.y > 1.5f && raid.how == "", $"it pulls you up: {p.transform.position}");
            p.move.Teleport(exit.transform.position + new Vector3(8f, 0.1f, 0f), 0f);
            Rest(0.5f);
            Expect(!raid.Riding && p.guns.slung == 0f && raid.how == "", "and you're off it again, with your gun");
            Meanwhile("the host goes home", () => raid.how != "", 60f);
            Expect(raid.how == "shift" && raid.pay >= 2500, "your shift ends: " + raid.how);
            Click("Go home");
            Meanwhile("you're home", () => Home, 20f);
            Rest(0.5f);
            return;
        }
        Expect(Person("Hanna").team == raid.Me.team, "you're with Hanna");
        raid.PlaceMark(new Vector3(20, 0, -30));
        Meanwhile("you see Hanna's waypoint", () => raid.Marks.Any(m => m.who.name == "Hanna" && Mathf.Abs(m.at.x + 40f) < 0.1f), 40f);
        Expect(raid.Marks.Count() == 2 && raid.MateColor(raid.Me) != raid.MateColor(Person("Hanna")), "in another color than yours");
        var b = Boxes.Values.First(b => b.bare && b.open && !b.empty);
        GoTo(b);
        Rest(0.4f);                                 // until the host has seen you there
        Press(Key.E);
        Meanwhile("you see what's in it", () => raid.lookingIn == b && b.stacks.Count > 0, 10f);
        Rest(3f);
        var had = Items.Total(raid.kit.Everything);
        var inside = Items.Total(b.stacks);
        Press(Key.F);
        Meanwhile("it's yours", () => b.stacks.Count == 0 && b.empty && Items.Total(raid.kit.Everything) == had + inside, 5f);
        Meanwhile("the host's debug menu made a car", () => Spawned.Length == 1, 20f);
        Meanwhile("Hanna drives it", () => Spawned[0].taken && Spawned[0].Drive.Remote && Spawned[0].Drive.Velocity.magnitude > 3f, 20f);
        Expect(Person("Hanna").body.Sits && (Person("Hanna").body.transform.position - Spawned[0].transform.position).magnitude < 0.01f, "and sits in it");
        Meanwhile("you see her at the wheel", () => Person("Hanna").body.Model.gameObject.activeSelf || !Person("Hanna").body.ride, 1f);
        Meanwhile("she gets out", () => !Spawned[0].taken && !Spawned[0].Drive.Remote && Spawned[0].Drive.Parked, 30f);
        Meanwhile("the host's debug menu made a car and robbers", () => Spawned.Length == 1 && Extras.Any(f => f.team == RaidGame.Cops + 1 && f.body), 20f);
        Press(Key.Tab);
        Meanwhile("somebody shoots you", () => raid.how == "died", 30f);
        Rest(1f);
        Click("Go home");
        Meanwhile("you're home", () => Home && Controls.enabled, 20f);
        Rest(1f);
        Expect(Net.Online, "you're still in the group");
        Profile.Me.cash = 100000;
        Profile.Me.BuyCar("hoshi");
        IntoTheCityTogether("squad");
        InTheCity();
        Meanwhile("you start in your car", () => Car.Mine && Car.Mine.kind.id == "hoshi" && Car.Mine.whose == "", 10f);
        Expect(Boxes.Values.Any(b => b.kind == "body"), "your old body is still there");
        Meanwhile("you're told about Hanna's waypoint again, and yours is gone", () => raid.Marks.Count() == 1 && raid.Marks.First().who.name == "Hanna", 5f);
        Rest(0.2f);
        Expect(Boxes.Values.Single(b => b.IsVault) is var still && still.Drilling && still.GetComponentInChildren<DrillBar>(true).Shown, "and so is the bar under the drill");
        Expect(Spawned.Length == 2 && raid.fighters.Skip(25).Any(f => f.team == RaidGame.Cops + 1), "and so are the car and the robbers from the debug menu");
        Expect(Mathf.Abs(raid.Me.At.x) > 195f || Mathf.Abs(raid.Me.At.z) > 155f, $"at the edge of the map: {raid.Me.At}");
        Meanwhile("you see Hanna", () => Vector3.Distance(raid.Me.At, Person("Hanna").At) < 250f, 3f);
        Meanwhile("Hanna is arrested", () => !Person("Hanna").alive, 60f);
        p = Only<Player>();
        Expect(Hatches.Length == Hatch.places.Length, $"the hatches are there: {Hatches.Length}");
        Meanwhile("Hanna's C4 opened one", () => Hatches[1].open, 10f);
        p.move.Teleport(Hatches[1].transform.position + Vector3.up * 0.1f, 0f);
        Meanwhile("you're out through it", () => raid.how != "", 5f);
        Expect(raid.how == "left" && raid.byWhom == "Escape hatch", $"{raid.how} {raid.byWhom}");
        Rest(0.5f);
        Click("Go home");
        Meanwhile("you're home", () => Home && Controls.enabled, 20f);
        Rest(1f);
    }
}
