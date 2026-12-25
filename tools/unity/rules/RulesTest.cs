using System;
using System.Collections.Generic;
using System.Linq;
using DeadSix;

/// <summary>
/// Plays the rules of zombies mode without Unity: python3 tools/unity/check.py --rules. The numbers it compares with are the
/// Godot version's (scripts/zombies_game.gd, boss.gd, power_ups.gd, mystery_box.gd, player.gd).
/// </summary>
static class RulesTest
{
    static int bad, done;

    static void Same(string what, double is_, double should)
    {
        done++;
        if (Math.Abs(is_ - should) < 0.001)
            return;
        bad++;
        Console.WriteLine($"WRONG  {what}: {is_}, should be {should}");
    }

    static void True(string what, bool ok) => Same(what, ok ? 1 : 0, 1);

    static int Main()
    {
        Numbers();
        PlayRounds();
        DropLuck();
        BoxGuns();
        Health();
        Sliders();
        Console.WriteLine($"{done} checks, {bad} wrong");
        return bad;
    }

    static void Numbers()
    {
        var zombies = new[] { 6, 8, 13, 18, 24, 30, 36, 42, 48, 54 };
        for (var i = 0; i < zombies.Length; i++)
            Same($"zombies in round {i + 1}", Rounds.Zombies(i + 1), zombies[i]);
        foreach (var (round, people, many) in new[] { (1, 1, 6), (1, 2, 9), (2, 4, 20), (5, 3, 48), (10, 4, 135) })
            Same($"zombies in round {round} for {people}", Rounds.Zombies(round, people), many);
        foreach (var (round, health) in new[] { (1, 150), (2, 250), (4, 450), (5, 550), (10, 550), (11, 600), (20, 1050), (43, 2200), (90, 2200) })
            Same($"health in round {round}", Rounds.Health(round), health);
        foreach (var (round, health) in new[] { (5, 5500), (10, 7150), (15, 800 * 16), (30, 1550 * 25), (100, 2200 * 25) })
            Same($"boss health in round {round}", Rounds.BossHealth(round), health);
        foreach (var (round, chance) in new[] { (1, 0.0), (2, 0.0), (3, 0.16), (5, 0.48), (8, 0.85), (50, 0.85) })
            Same($"runners in round {round}", Rounds.RunChance(round), chance);
        Same("perks", Perks.All.Sum(p => p.cost), 14000);
        Same("a kill", Pay.ForKill(false, false), 60);
        Same("a headshot", Pay.ForKill(true, false), 100);
        Same("a knife kill", Pay.ForKill(false, true), 130);
    }

    /// <summary>Twelve rounds, where every zombie lives for a while. Everyone has to come, and never too many at once.</summary>
    static void PlayRounds()
    {
        var rules = new Rounds(new Random(4));
        var alive = new List<(float dies, string kind)>();
        var sent = new Dictionary<int, List<string>>();
        var time = 0f;
        int most = 0, finished = 0;
        rules.Started += n => sent[n] = new List<string>();
        rules.Finished += n => finished = n;
        rules.Send += kind =>
        {
            sent[rules.Now].Add(kind);
            alive.Add((time + 25f, kind));
        };
        while (finished < 12 && time < 7200f)
        {
            time += 1f / 60f;
            alive.RemoveAll(z => z.dies <= time);
            most = Math.Max(most, alive.Count);
            rules.Tick(1f / 60f, alive.Count);
        }
        Same("rounds played", finished, 12);
        True($"never more than 24 (and the boss) at once: {most}", most <= Rounds.MostAtOnce + 1);
        for (var n = 1; n <= 12; n++)
        {
            var boss = n % 5 == 0;
            Same($"zombies sent in round {n}", sent[n].Count(k => k != "boss"), boss ? Rounds.Zombies(n) / 2 : Rounds.Zombies(n));
            Same($"bosses sent in round {n}", sent[n].Count(k => k == "boss"), boss ? 1 : 0);
            if (n < 3)
                True($"only walkers in round {n}", sent[n].All(k => k == "walker"));
            if (n < 4)
                True($"no brutes in round {n}", !sent[n].Contains("brute"));
        }

        // the debug menu
        rules.JumpTo(10);
        for (var i = 0; i < 60; i++)
            rules.Tick(1f / 60f, 0);
        Same("jumped to round", rules.Now, 10);
        True("and it has started", rules.Fighting);
        rules.hold = true;
        var before = rules.ToCome;
        for (var i = 0; i < 600; i++)
            rules.Tick(1f / 60f, 0);
        Same("nobody comes while that's switched off", rules.ToCome, before);
        True("and the round isn't over", rules.Fighting);
    }

    static void DropLuck()
    {
        var drops = new Drops(new Random(7));
        int kills = 0, found = 0, most = 0, dry = 0, longest = 0;
        var kinds = new List<string>();
        for (var round = 1; round <= 4000; round++)
        {
            drops.NewRound();
            var now = 0;
            for (var i = 0; i < 30; i++)
            {
                kills++;
                dry++;
                if (!(drops.Died() is string kind))
                    continue;
                kinds.Add(kind);
                longest = Math.Max(longest, dry);
                dry = 0;
                now++;
            }
            found += now;
            most = Math.Max(most, now);
        }
        var every = kills / (double)found;
        True($"a power-up about every 20 kills: every {every:0.0}", every > 16 && every < 24);
        True($"at most 4 in a round: {most}", most <= 4);
        True($"no endless dry spells: longest {longest}", longest < 120);
        for (var i = 0; i + 4 <= kinds.Count; i += 4)
            Same("nothing twice before everything came once", kinds.Skip(i).Take(4).Distinct().Count(), 4);
    }

    static void BoxGuns()
    {
        var teddies = 0;
        for (var game = 0; game < 2000; game++)
        {
            var luck = new BoxLuck(new Random(game));
            for (var use = 1; use <= 10; use++)
            {
                var got = luck.Roll(id => id == "m4" || id == "ak47", true);
                True("nothing you already have", got != "m4" && got != "ak47");
                if (got != BoxLuck.Teddy)
                    continue;
                True("the bear never comes in the first four uses", use > 4);
                teddies++;
            }
        }
        var share = teddies / (2000.0 * 6);
        True($"the bear comes 17% of the time after that: {share:P1}", share > 0.15 && share < 0.19);
        var full = new BoxLuck(new Random(1));
        True("you still get something when you have every gun", BoxLuck.Guns.Contains(full.Roll(_ => true, false)));
    }

    static void Health()
    {
        var v = new Vitals();
        v.Damage(30);
        Same("30 damage", v.health, 70);
        v.Tick(2.5f);
        Same("no healing yet", v.health, 70);
        v.Tick(0.2f);
        True("healing", v.health > 70);
        v.Tick(9f);
        Same("full again", v.health, 100);

        True("a plate needs a vest", !v.CanUsePlate);
        v.vest = true;
        v.plates = 5;
        for (var i = 0; i < 3; i++)
            v.UsePlate();
        Same("three plates", v.armor, 150);
        True("the vest is full", !v.CanUsePlate);
        Same("plates left", v.plates, 2);
        True("armor takes it", v.Damage(100) == Vitals.Hurt.Armor && v.health == 100);
        True("armor breaks, the rest goes through", v.Damage(80) == Vitals.Hurt.ArmorBroke && v.health == 70);

        v.points = 2600;
        True("can't pay too much", !v.Spend(2601) && v.points == 2600);
        True("can pay", v.Spend(2500) && v.points == 100);
        v.Give("skin");
        Same("Thick Skin fills you up", v.health, 200);
        v.Give("pockets");
        Same("a third gun", v.GunSlots, 3);
        v.Give("wind");
        True("down", v.Damage(500) == Vitals.Hurt.Down && !v.alive);
        True("nothing hurts you then", v.Damage(500) == Vitals.Hurt.Nothing);
        v.Tick(9f);
        Same("no healing while down", v.health, 0);
        True("Second Wind", v.LosePerks());
        v.StandUp(Perks.WindHealth);
        v.safe = Perks.WindSafe;
        True("safe for a moment", v.Damage(50) == Vitals.Hurt.Nothing && v.health == 50);
        v.Tick(2.1f);
        True("and then not any more", v.Damage(10) == Vitals.Hurt.Health);
        Same("two guns again", v.GunSlots, 2);
        v.god = true;
        True("god mode", v.Damage(9999) == Vitals.Hurt.Nothing);
    }

    static void Sliders()
    {
        foreach (var s in Tuning.Sliders)
            Same(s.id, Tuning.Of(s.id), 1);
        Tuning.Put("recoil", 1.52f);
        Tuning.Put("jump", 99f);
        Same("steps of 0.05", Tuning.Of("recoil"), 1.5);
        Same("not past the end", Tuning.Of("jump"), 4);
        True(Tuning.AsText(), Tuning.AsText() == "Dead Six tuning: Recoil (aim climb) 1.5x, Jump height 4x");
        Tuning.Put("recoil", 1f);
        Tuning.Reset();
        True("reset", Tuning.AsText() == "Dead Six tuning: everything at 1x");
    }
}
