// Zombies mode with friends: three copies of this program in one game.
using System;
using System.Diagnostics;
using System.Linq;
using DeadSix;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

static partial class Program
{
    static ZombiesGame coop;
    static Player me;
    static string part = "";                    // what the host says we're testing now

    static void Together()
    {
        ZombiesGame was = coop;
        Meanwhile("the game is there", () => (coop = Only<ZombiesGame>()) && coop != was && (me = Only<Player>()) && Controls.enabled, 60f);
        Net.FromHost("part", (by, m) => part = m.Text());
        me.vitals.god = me.guns.endlessMag = true;
        me.guns.Carry("m4");
    }

    static void Part(string name)
    {
        Net.Send(new Msg("part").Put(name));
        part = name;
        Console.WriteLine($"-- {name}");
    }

    static Friend Pal(string name) => coop.mates.OfType<Friend>().FirstOrDefault(f => f.title == name);

    static int Living => Zombie.All.Count(z => z.Alive);

    /// <summary>Walks up to a thing and looks at it.</summary>
    static void Face(Transform thing, float away) => me.move.Teleport(thing.position + thing.forward * away + Vector3.up * 0.1f, thing.eulerAngles.y + 180f);

    static void ShootZombies()
    {
        if (!me)
            return;
        Zombie near = null;
        foreach (var z in Zombie.All)
            if (z.Alive && z.OutOfGround && Bot.Clear(me.head.position, z.Feet + Vector3.up * 1.2f) &&
                (near == null || Vector3.Distance(z.Feet, me.transform.position) < Vector3.Distance(near.Feet, me.transform.position)))
                near = z;
        Mouse.current.leftButton.Set(near && Time.frameCount % 12 < 4);
        if (near == null)
            return;
        var to = near.Feet + Vector3.up * 1.2f - me.head.position;
        me.move.yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        me.move.pitch = Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
    }

    /// <param name="folder">for picture.mjs: writes down a few moments here</param>
    static void ZombiesHost(string folder = null)
    {
        Net.MyName = "Hanna";
        SceneManager.LoadScene("Menu");
        Until("the menu is there", () => Only<MenuScreen>());
        Wait(2f);
        Click("ZOMBIES");
        Click("HOST A GAME");
        Meanwhile("there's a code", () => Net.Code != "");
        Process ann = Another("zombies-join", Net.Code, "Ann"), ben = Another("zombies-join", Net.Code, "Ben");
        Meanwhile("Ann and Ben are in the lobby", () => Net.People.Count == 3, 60f);
        Rest(1f);
        if (folder != null)
            Picture.Write(folder + "/lobby.json");
        Click("START");
        Together();
        Meanwhile("everybody is here", () => coop.mates.Count == 2 && coop.mates.All(m => m.Up), 60f);
        Expect(coop.Rounds.people == 3, "zombies for three");
        Net.FromAnyone("done", (by, m) => arrived.Add(Net.People[by].name + " " + m.Text()));

        coop.Rounds.JumpTo(3);
        Mini.Between = ShootZombies;
        Part("fight");
        Meanwhile("both have shot some", () => arrived.Contains("Ann fight") && arrived.Contains("Ben fight"), 90f);
        Console.WriteLine($"round {coop.Rounds.Now}, you {coop.Kills} kills, {string.Join(", ", coop.mates.Select(m => $"{m.title} {m.Points}"))}");
        Mini.Between = null;
        Mouse.current.leftButton.Set(false);

        coop.Rounds.hold = true;
        coop.Rounds.NoMore();
        foreach (var z in Zombie.All.ToArray())
            z.Vanish();
        Zombie.frozen = true;
        if (folder != null)
        {
            Rest(1f);
            var to = coop.mates[0].Feet - me.transform.position;
            me.move.Teleport(coop.mates[0].Feet - to.normalized * 4f, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
            me.move.pitch = 0f;
            Rest(0.5f);
            Picture.Write(folder + "/friends.json");
        }
        Part("box");
        Both("box");
        Part("press");
        Both("press");

        // a bite travels, and the power-ups are for everybody
        Part("bite");
        Rest(0.5f);
        ((IPrey)Pal("Ann")).Bite(30f, Vector3.zero, null);
        Both("bite");
        coop.PowerUps.Drop("double", Pal("Ann").Feet, 30f);
        Part("double");
        Both("double");
        Expect(coop.PowerUps.Left("double") > 0f, "you have it too");
        for (var i = 0; i < 5; i++)
            coop.Make("walker", me.transform.position + Quaternion.Euler(0, i * 72f, 0) * Vector3.forward * 6f);
        Rest(2.5f);
        Part("nuke");
        Rest(0.3f);
        coop.PowerUps.Drop("nuke", me.transform.position, 30f);
        Both("nuke");
        Expect(Living == 0, "the nuke got them all");

        // Big Weld
        Zombie.frozen = false;
        coop.Make("boss", me.transform.position + Vector3.forward * 9f);
        var boss = coop.Boss;
        Part("boss");
        Both("boss");
        Part("torch");
        boss.Act("burn");
        Both("torch");
        boss.Act("roar");
        boss.TakeHit(1500f, true, boss.Feet, Vector3.forward);
        Expect(!boss.Masked && boss.Alive, "his mask is off");
        Part("berserk");
        Both("berserk");
        while (boss.Alive)
            boss.TakeHit(1e5f, true, boss.Feet, Vector3.forward, false, Limb.ArmR);
        Part("dead");
        Both("dead");
        Rest(6f);
        foreach (var z in Zombie.All.ToArray())
            z.Vanish();

        // down, and helped up by a friend
        Part("help");
        Both("help");
        Expect(Pal("Ann").Up, "Ann is up again");
        me.vitals.god = false;
        me.TakeDamage(1000f);
        Part("help me");
        Meanwhile("Ben helped you up", () => me.alive, 20f);

        // somebody goes home
        Part("bye");
        Ends(ben, "Ben");
        Meanwhile("Ben is gone", () => coop.mates.Count == 1, 5f);
        Expect(coop.Rounds.people == 2 && Prey.All.Count == 2, "two of you left");

        // everybody down, and once more
        me.TakeDamage(1000f);
        Rest(1.5f);
        Expect(coop.Life == Friend.Is.Down, "Ann is still standing, so it isn't over");
        Part("fall");
        Both("fall", false);
        Expect(coop.Life == Friend.Is.Out && !Net.InGame, "game over");
        Press(Key.R);
        Together();
        Expect(!Pal("Ann").Here, "Ann's computer is slow this time");
        Meanwhile("the first round starts without Ann", () => coop.Rounds.Now == 1 && Living > 0, 45f);
        me.vitals.god = true;
        Meanwhile("Ann is here again", () => Pal("Ann").Up, 60f);
        Rest(2f);
        Press(Key.Escape);
        Click("Main menu");
        Ends(ann, "Ann");
        Expect(!Net.Online, "you're not hosting any more");
    }

    static readonly System.Collections.Generic.HashSet<string> arrived = new System.Collections.Generic.HashSet<string>();

    static void Both(string what, bool ben = true) =>
        Meanwhile("everybody is done with: " + what, () => arrived.Contains("Ann " + what) && (!ben || arrived.Contains("Ben " + what)), 40f);

    static void Done(string what) => Net.Send(new Msg("done").Put(what), Net.Host1);

    static void Now(string what) => Meanwhile("the host gets to: " + what, () => part == what, 90f);

    static void ZombiesJoin(string code, string name)
    {
        var isAnn = name == "Ann";
        SceneManager.LoadScene("Menu");
        Net.MyName = name;
        Meanwhile("the menu is there", () => Only<MenuScreen>());
        Rest(0.2f);
        Expect(Net.Join(code), "the code is a code");
        Together();
        Meanwhile("everybody is here", () => coop.mates.Count == 2 && coop.mates.All(m => m.Up), 60f);
        Expect(Vector3.Distance(me.transform.position, Pal("Hanna").Feet) is > 0.9f and < 3f, $"you stand beside the host: {me.transform.position} {Pal("Hanna").Feet}");
        var v = me.vitals;

        // the host's zombies come here too, walk, and can be shot
        Now("fight");
        Meanwhile("a zombie comes", () => Living > 0);
        var first = Zombie.All.First(z => z.Alive);
        var was = first.Feet;
        Expect(first.Puppet && coop.Rounds.Now == 3, $"it's the host's, in round {coop.Rounds.Now}");
        Mini.Between = ShootZombies;
        Meanwhile("it walks", () => !first || Vector3.Distance(first.Feet, was) > 1f, 15f);
        Meanwhile("you killed two", () => coop.Kills >= 2, 80f);
        Console.WriteLine($"{coop.Kills} kills, {v.points} points, {Living} alive");
        Expect(v.points > Pay.AtStart + 100, $"you earned points: {v.points}");
        Mini.Between = null;
        Mouse.current.leftButton.Set(false);
        Done("fight");

        // both want the box at the same moment: one gets it, the other gets their points back
        Now("box");
        v.points = 20000;
        Face(coop.Box.transform, 1.6f);
        coop.Box.Use(me);
        Rest(2f);
        var mine = v.points == 20000 - BoxLuck.Cost;
        Expect(mine || v.points == 20000, $"paid, or paid back: {v.points}");
        Meanwhile("the box is ready", () => !mine || coop.Box.Prompt(me).Contains("take") || coop.Box.Prompt(me).Contains("Mystery"), 10f);
        if (mine && coop.Box.Prompt(me).Contains("take"))
        {
            var before = me.guns.Current.stats.id;
            coop.Box.Use(me);
            Expect(me.guns.Current.stats.id != before, "you have another gun");
        }
        Meanwhile("the box is shut", () => coop.Box.Free, 15f);
        Done("box");

        // the same with the press
        Now("press");
        v.points = 20000;
        me.guns.Carry("m4", "ak47");
        var press = Only<GunPress>();
        press.Use(me);
        Rest(1f);
        mine = v.points < 20000;
        Expect(me.guns.Count == (mine ? 1 : 2), $"the press has your gun, or you do: {me.guns.Count}");
        Console.WriteLine(mine ? "the press is mine" : "the press was taken");
        Expect(mine || press.Prompt(me) == "", "somebody else's gun is in it");
        if (mine)
        {
            Meanwhile("it's done", () => press.Prompt(me).Contains("take"), 10f);
            press.Use(me);
            Expect(me.guns.Count == 2 && me.guns.Current.level == 1, "it's stronger now");
        }
        Meanwhile("the press is empty", () => press.Free, 30f);
        Done("press");

        Now("bite");
        if (isAnn)
        {
            v.god = false;
            Meanwhile("the host's zombie bit you", () => Mathf.Abs(v.health - (v.Most - 30f)) < 0.1f, 5f);
            v.god = true;
        }
        Done("bite");
        Now("double");
        Meanwhile("double points for everybody", () => coop.PowerUps.Left("double") > 0f, 5f);
        Done("double");
        Now("nuke");
        Expect(Living == 5, $"five zombies: {Living}");
        v.points = 0;
        Meanwhile("the nuke got them", () => Living == 0, 8f);
        Expect(v.points == 2 * Pay.Nuke, $"and you're paid, double: {v.points}");
        Done("nuke");

        Now("boss");
        Meanwhile("Big Weld is here", () => coop.Boss && coop.Boss.Alive && coop.Boss.OutOfGround, 8f);
        Expect(coop.Boss.Masked && coop.Boss.Share > 0.99f, "with his mask on");
        Rest(4f);
        Expect(coop.Boss.Alive, "he does his moves");
        Done("boss");
        Now("torch");
        Meanwhile("he raises his blowtorch here too", () => coop.Boss.Doing == "burn", 3f);
        Done("torch");
        Now("berserk");
        Meanwhile("his mask is off", () => coop.Boss.Berserk && !coop.Boss.Masked && coop.Boss.Share < 0.95f, 3f);
        v.points = 0;
        Done("berserk");
        Now("dead");
        Meanwhile("he's dead", () => !coop.Boss || !coop.Boss.Alive, 3f);
        Meanwhile("his arm comes off here too", () => UnityEngine.Object.FindObjectsByType<Severed>(FindObjectsInactive.Exclude).Any(s => s.limb == Limb.ArmR), 1f);
        Expect(v.points >= Pay.Boss, $"everybody is paid for him: {v.points}");
        Done("dead");

        Now("help");
        if (isAnn)
        {
            v.god = false;
            me.TakeDamage(1000f);
            Expect(!me.alive, "you're down");
            Meanwhile("Ben helps you up", () => me.alive, 20f);
            Expect(v.health < 60f && Controls.enabled, "and you can go on");
        }
        else
            HelpUp("Ann");
        Done("help");
        Now("help me");
        if (!isAnn)
        {
            HelpUp("Hanna");
            Now("bye");
            Press(Key.Escape);
            Click("Main menu");
            Meanwhile("you're in the menu", () => Only<MenuScreen>());
            Rest(0.5f);
            return;
        }

        Now("fall");
        Meanwhile("Ben is gone", () => coop.mates.Count == 1, 5f);
        v.god = false;
        me.TakeDamage(1000f);
        Meanwhile("it's over", () => coop.Life == Friend.Is.Out, 5f);
        Net.Started += (map, mode) => System.Threading.Thread.Sleep(31000);
        Done("fall");
        Together();
        Meanwhile("the host is here again, with the zombies", () => Pal("Hanna") && Pal("Hanna").Up && coop.Rounds.Now == 1 && Living > 0, 5f);
        Meanwhile("the host leaves", () => Only<MenuScreen>(), 30f);
        Expect(!Net.Online, "you're not online any more");
    }

    static void HelpUp(string name)
    {
        Meanwhile(name + " is down", () => Pal(name).Down, 5f);
        me.move.Teleport(Pal(name).Feet - Vector3.forward * 1.4f, 0f);
        me.move.pitch = -25f;
        Rest(0.2f);
        Keyboard.current[Key.E].Set(true);
        Meanwhile(name + " is up", () => Pal(name).Up, 8f);
        Keyboard.current[Key.E].Set(false);
    }
}
