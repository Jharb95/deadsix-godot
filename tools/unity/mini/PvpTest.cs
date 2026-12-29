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
        Until("you can move", () => Controls.enabled, 10f);
        OverShoulder("in PvP");
        Expect(Only<Player>().guns.ballistics, "bullets fall and get weaker with distance");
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
                Expect(!match.fighters[i].alive || Mathf.Max(Mathf.Abs(was[i].x), Mathf.Abs(was[i].z)) < 41f, $"{match.fighters[i].name} is inside the map: {was[i]}");
            }
        }
        Console.WriteLine($"{Score()}; {walked:0} m walked; {clock.Elapsed.TotalSeconds:0.0} s");
        Expect(match.score.Sum() > 4 && match.fighters.Sum(f => f.kills) == match.score.Sum(), "people are shot, and it adds up");
        // the end of the match, and the next one
        match.score[0] = PvpGame.KillsToWin;
        Until("the match is over", () => !match.running);
        Until("the next one starts", () => match.running && match.Me.alive, 20f);
        Expect(match.score.Sum() == 0, "it starts at nothing");
        // you can hit them, with a gun and with the knife
        foreach (var how in new[] { "gun", "knife" })
        {
            var before = match.Me.kills;
            Mini.Between = () =>
            {
                var foe = match.fighters.FirstOrDefault(f => f.alive && f.body && f.body.Foe && f.shield < 0f);
                var you = Only<Player>();
                if (foe == null || !you.alive)
                    return;
                match.Me.health = 100f;
                var way = Quaternion.Euler(0, foe.body.now.yaw, 0) * Vector3.forward;
                you.move.Teleport(foe.At - way * 1.3f, foe.body.now.yaw);
                you.move.pitch = -8f;
                Mouse.current.leftButton.Set(how == "gun" && Time.frameCount % 20 < 10);
                Keyboard.current[Key.V].Set(how == "knife" && Time.frameCount % 45 < 5);
            };
            Until("you get somebody with the " + how, () => match.Me.kills > before, 20f);
            Mouse.current.leftButton.Set(false);
            Keyboard.current[Key.V].Set(false);
        }
        // nobody walks out of the map, and who gets out anyway dies and comes back
        for (var k = 0; k < 4 * 82; k++)
        {
            var out_ = Quaternion.Euler(0, k / 82 * 90f, 0);
            Expect(Physics.Raycast(out_ * new Vector3(k % 82 - 40.5f, 1f, 39.5f), out_ * Vector3.forward, 3f, 1 << Layers.World), $"the edge is closed at {out_ * new Vector3(k % 82 - 40.5f, 1f, 41f)}");
        }
        Mini.Between = null;
        Until("you're there", () => match.Me.alive);
        var (deaths, all) = (match.Me.deaths, match.score.Sum());
        Only<Player>().move.Teleport(new Vector3(70, -5, 70), 0f);
        Until("you die from falling", () => !match.Me.alive && !Only<Player>().alive, 5f);
        Expect(match.Me.deaths == deaths + 1, "it counts as a death");
        Until("you're back after falling", () => match.Me.alive && Only<Player>().alive && Only<Player>().transform.position.y > -1f, 20f);
        // paused: another gun and the other team
        Mini.Between = null;
        var (team, gun) = (match.Me.team, PvpGame.MyGun);
        Press(Key.Escape);
        Click(">");
        Expect(PvpGame.MyGun != gun, "> gives you another gun");
        Click("Switch team");
        Expect(match.Me.team != team, "that button brings you to the other team");
        Until("you're back, with that gun", () => match.Me.alive && Only<Player>().guns.Current.stats.id == PvpGame.MyGun);
        Expect(match.fighters.All(f => !f.body || f.body.Foe == (f.team != match.Me.team)), "you can hit the others now, and not your own");
        PvpGame.MyGun = gun;
        Press(Key.Escape);
        Click("Main menu");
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
        Click("Main menu");                               // the host goes home, and so does everybody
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
        Click("Main menu");
        Meanwhile("you're in the menu", () => Only<MenuScreen>());
        Rest(0.5f);
    }

    /// <summary>Writes down a few moments for picture.mjs to draw.</summary>
    static void Pictures(string folder)
    {
        SceneManager.LoadScene("Menu");
        Until("the menu is there", () => Only<MenuScreen>());
        Wait(2f);
        Picture.Write(folder + "/menu.json");
        Click("PVP");
        Wait(0.5f);
        Picture.Write(folder + "/setup.json");
        Click("PLAY AGAINST BOTS");
        Until("the match starts", () => (match = Only<PvpGame>()) && match.running && match.Me.alive);
        var n = 0;
        Mini.Between = () =>
        {
            PlayPvp();
            match.Me.health = 100f;
        };
        var last = -99f;
        Until("enough is seen", () =>
        {
            if (Time.time - last < 4f)
                return false;
            foreach (var f in match.fighters.Where(f => f.body && f.alive))
            {
                if (!match.fighters.Any(g => g.alive && g.team != f.team && Bot.Clear(f.At + Vector3.up * 1.6f, g.Chest)))
                    continue;
                // three pictures of someone in a fight: from the front, the side and behind
                last = Time.time;
                n++;
                foreach (var (side, angle) in new[] { ("front", 25f), ("side", 95f), ("back", 200f), ("left", 290f) })
                {
                    var way = Quaternion.Euler(0, f.body.now.yaw + angle, 0) * Vector3.forward;
                    if (Bot.Clear(f.At + way * 2.8f + Vector3.up * 1.5f, f.At + Vector3.up * 1.3f))
                        Picture.Write($"{folder}/fight{n}_{side}.json", f.At + way * 2.6f + Vector3.up * 1.5f, f.At + Vector3.up * 0.95f);
                }
                Picture.Write($"{folder}/you{n}.json");
                break;
            }
            return n == 6;
        }, 120f);
        Keyboard.current[Key.Tab].Set(true);
        Wait(0.3f);
        Picture.Write(folder + "/scores.json");
        Keyboard.current[Key.Tab].Set(false);
        // what you see with an enemy in front of you
        Mini.Between = () => match.Me.health = 100f;
        Until("there's an enemy in the open", () =>
        {
            foreach (var foe in match.fighters.Where(f => f.alive && f.body && f.body.Foe))
            {
                var way = Quaternion.Euler(0, foe.body.now.yaw + 20f, 0) * Vector3.forward;
                var you = Only<Player>();
                if (!you.alive || !Bot.Clear(foe.At + way * 5f + Vector3.up * 1.6f, foe.Chest))
                    continue;
                you.move.Teleport(foe.At + way * 4.5f, foe.body.now.yaw + 195f);
                you.move.pitch = -6f;
                return true;
            }
            return false;
        });
        Wait(0.6f);
        Picture.Write(folder + "/yours.json");
        Press(Key.Escape);
        Picture.Write(folder + "/pause.json");
        Press(Key.Escape);
        // somebody just shot, half a second and two seconds later
        var down = match.fighters.First(f => f.body && f.alive);
        var at = down.At;
        typeof(PvpGame).GetMethod("Deal", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Invoke(match, new object[] { match.fighters.First(f => f.team != down.team && f.alive), down, 999f, false, false, Vector3.forward, Limb.LegL });
        foreach (var when in new[] { 0.4f, 1.6f })
        {
            Wait(when);
            Picture.Write($"{folder}/fall_{when:0.0}.json", at + new Vector3(2f, 1.8f, -2f), at + Vector3.up * 0.4f);
        }
    }
}
