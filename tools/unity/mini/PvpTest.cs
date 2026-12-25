// PvP: alone against bots, and with several copies of this program in one match.
using System;
using System.Diagnostics;
using System.Linq;
using DeadSix;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

static partial class Program
{
    static PvpGame match;

    /// <summary>You turn to the nearest enemy in sight and shoot. Not very well.</summary>
    static void PlayPvp()
    {
        var p = Only<Player>();
        if (!p || !match || match.Me == null || !p.alive)
        {
            Mouse.current.leftButton.Set(false);
            return;
        }
        Fighter near = null;
        foreach (var f in match.fighters)
            if (f.alive && f.body && f.body.Foe && (near == null || Vector3.Distance(f.At, match.Me.At) < Vector3.Distance(near.At, match.Me.At)))
                near = f;
        var seen = near != null && Bot.Clear(p.head.position, near.Chest);
        Mouse.current.leftButton.Set(seen && Time.frameCount % 20 < 10);
        Mouse.current.rightButton.Set(seen);
        Keyboard.current[Key.W].Set(!seen);
        if (near == null)
            return;
        var to = near.Chest - p.head.position;
        p.move.yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        p.move.pitch = Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
    }

    static void FromTheMenu(string button)
    {
        SceneManager.LoadScene("Menu");
        Until("the menu is there", () => Only<MenuScreen>());
        Wait(2f);
        Click("PVP");
        Click(button);
    }

    static string Score() => $"{match.score[0]}:{match.score[1]}, " + string.Join(", ", match.fighters.Select(f => $"{f.name}{(f.bot ? "" : "*")} {f.kills}/{f.deaths}"));

    static void Pvp()
    {
        var clock = Stopwatch.StartNew();
        FromTheMenu("PLAY AGAINST BOTS");
        Until("the match starts", () => (match = Only<PvpGame>()) && match.running && match.Me.alive);
        Console.WriteLine($"started after {clock.Elapsed.TotalSeconds:0.0} s, {Only<Player>().transform.position}");
        Expect(!Only<ZombiesGame>(), "zombies mode has made room");
        Expect(match.fighters.Count == 8 && match.fighters.Count(f => f.bot) == 7, "seven bots and you");
        Mini.Between = PlayPvp;
        var walked = 0f;
        var was = match.fighters.Select(f => f.At).ToArray();
        for (var s = 0; s < 70 && match.running; s++)
        {
            Wait(1f);
            for (var i = 0; i < was.Length; i++)
            {
                walked += Mathf.Min(Vector3.Distance(was[i], match.fighters[i].At), 8f);
                was[i] = match.fighters[i].At;
                Expect(!match.fighters[i].alive || was[i].y > -3f && was[i].y < 12f, $"{match.fighters[i].name} is on the ground: {was[i]}");
            }
        }
        Console.WriteLine($"{Score()}; {walked:0} m walked; {clock.Elapsed.TotalSeconds:0.0} s");
        Expect(match.score.Sum() > 4 && match.fighters.Sum(f => f.kills) == match.score.Sum(), "people are shot, and it adds up");
        // the end of the match, and the next one
        match.score[0] = PvpGame.KillsToWin;
        Until("the match is over", () => !match.running);
        Until("the next one starts", () => match.running && match.Me.alive, 20f);
        Expect(match.score.Sum() == 0, "it starts at nothing");
        // paused: another gun and the other team
        Mini.Between = null;
        var (team, gun) = (match.Me.team, PvpGame.MyGun);
        Press(Key.Escape);
        Press(Key.G);
        Expect(PvpGame.MyGun != gun, "G gives you another gun");
        Press(Key.T);
        Expect(match.Me.team != team, "T brings you to the other team");
        Until("you're back, with that gun", () => match.Me.alive && Only<Player>().guns.Current.stats.id == PvpGame.MyGun);
        Expect(match.fighters.All(f => !f.body || f.body.Foe == (f.team != match.Me.team)), "you can hit the others now, and not your own");
        PvpGame.MyGun = gun;
        Press(Key.Escape);
        Press(Key.M);
        Until("you're in the menu", () => Only<MenuScreen>());
        Wait(1f);
    }

    // ================================================================= several people
    static void PvpHost()
    {
        Net.MyName = "Hanna";
        FromTheMenu("HOST A MATCH");
        Until("the match starts", () => (match = Only<PvpGame>()) && match.running && match.Me.alive);
        Meanwhile("there's a code", () => Net.Code != "");
        Process ann = Another("pvp-join", Net.Code, "Ann"), ben = Another("pvp-join", Net.Code, "Ben");
        Meanwhile("Ann and Ben play", () => match.fighters.Count(f => !f.bot && f.alive) == 3, 60f);
        Expect(match.fighters.Count(f => !f.bot && f.team == 0) is 1 or 2, "they're spread over the teams");
        Mini.Between = PlayPvp;
        Meanwhile("they've played", () => match.fighters.Count(f => !f.bot) == 1, 60f);
        Console.WriteLine(Score());
        Expect(match.score.Sum() > 3 && match.fighters.Count == 8, "people were shot, and bots took over again");
        var dan = Another("pvp-join", Net.Code, "Dan");
        Meanwhile("Dan plays", () => match.fighters.Any(f => f.name == "Dan" && f.alive), 60f);
        Rest(2f);
        Mini.Between = null;
        Press(Key.Escape);
        Press(Key.M);                               // the host goes home, and so does everybody
        Ends(ann, "Ann");
        Ends(ben, "Ben");
        Ends(dan, "Dan");
        Expect(!Net.Online, "you're not hosting any more");
    }

    static void PvpJoin(string code, string name)
    {
        SceneManager.LoadScene("Menu");
        Net.MyName = name;
        Meanwhile("the menu is there", () => Only<MenuScreen>());
        Rest(0.2f);
        Expect(Net.Join(code), "the code is a code");
        Meanwhile("the match is there", () => (match = Only<PvpGame>()) && match.Me != null && match.Me.alive && Only<Player>().alive, 60f);
        Expect(match.fighters.Count == 8 && match.fighters.Any(f => f.name == "Hanna" && !f.bot), "the host is one of the eight");
        Meanwhile("everybody is somewhere", () => match.fighters.All(f => !f.alive || f == match.Me || f.body && f.body.transform.position.y > -10f), 5f);
        Mini.Between = PlayPvp;
        if (name == "Dan")
        {
            Meanwhile("the host leaves", () => Only<MenuScreen>(), 30f);
            Expect(!Net.Online, "you're not online any more");
            return;
        }
        float moved = 0f, most = 0f;
        var host = match.Find(1);
        var was = Vector3.zero;
        var end = real.Elapsed.TotalSeconds + 25;
        while (real.Elapsed.TotalSeconds < end)
        {
            RealFrame();
            host = match.Find(1);
            if (!host.body)
                continue;
            moved += Mathf.Min(Vector3.Distance(host.At, was), 1f);
            most = Mathf.Max(most, Vector3.Distance(host.At, host.body.now.at));
            was = host.At;
        }
        Console.WriteLine($"{Score()}; the host walked {moved:0} m");
        Expect(moved > 5f, "you see the host move");
        Expect(match.score.Sum() == match.fighters.Sum(f => f.kills) || match.score.Sum() > 0, "the score arrives");
        Mini.Between = null;
        Press(Key.Escape);
        Press(Key.M);
        Meanwhile("you're in the menu", () => Only<MenuScreen>());
        Rest(0.5f);
    }
}
