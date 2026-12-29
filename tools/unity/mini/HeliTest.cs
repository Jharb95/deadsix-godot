using System;
using System.Linq;
using DeadSix;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>The helicopter that comes for the green smoke, and holding on to its rope.</summary>
static partial class Program
{
    /// <summary>You go into the smoke, wait for the rope, and hold on to it. The wait is cut short.</summary>
    static ExitZone OnTheRope(int i)
    {
        var e = raid.exits[i];
        var p = Only<Player>();
        Wait(0.1f);
        p.move.Teleport(e.transform.position + Vector3.up * 0.1f, 0f);
        Until("the helicopter is called", () => e.Called, 3f);
        // robbers leave this way too. If theirs is full or about to go, it's no use to you: you wait in the smoke until it's out of
        // sight, and then one comes for you
        if (e.heli.riders.Count >= Helicopter.Room || e.heli.since > e.heli.leaves - 3f)
        {
            Console.WriteLine($"{e.title}: others are leaving, {e.heli.riders.Count} on the rope, {e.heli.since - e.heli.leaves:0.0} s after it went");
            Wait(0.1f);
            var told = Inside<UnityEngine.UI.Text>(Only<Hud>(), "title").text + ": " + Inside<UnityEngine.UI.Text>(Only<Hud>(), "under").text;
            Console.WriteLine(told);
            Expect(told.StartsWith("HELICOPTER TAKEN: Stay in the smoke") && new[] { 0, 1 }.Any(d => told.Contains($" {Mathf.RoundToInt(e.heli.GoneIn) + d} seconds")), "you're told that the next one comes: " + told);
            Until("the helicopter that others took is out of sight", () => !e.Called, 30f);
            Expect(Usable.InReach(p) is not RopePoint, "there's no rope to take in between");
            Until("another one is called for you", () => e.Called && e.heli.riders.Count == 0 && e.heli.since < 2f, 3f);
        }
        e.heli.since = Mathf.Max(e.heli.since, Helicopter.RopeDown - 1f);
        Until("the rope is down", () => e.heli.Ready, 2f);
        Turn(e.RopeSpot + Vector3.up * 1.3f);
        Wait(0.2f);
        Expect(Usable.InReach(p) is RopePoint, $"the rope is in reach: {Usable.InReach(p)}");
        Press(Key.E);
        Until("you hold it", () => raid.Riding, 1f);
        return e;
    }

    static void FlyOut(int i)
    {
        OnTheRope(i);
        Until("you're out", () => raid.how != "", 25f);
    }

    static void HeliAlone()
    {
        FreshHome("heli");
        StartHome();
        Click("Got it");
        GoIntoTheCity("squad", false);
        var p = Only<Player>();
        foreach (var f in raid.fighters)
            f.shield = 1e9f;
        foreach (var x in raid.exits)
        {
            var h = Helicopter.Make(x);
            var where = Inside<Vector3>(h, "hover");
            Console.WriteLine($"{x.title}: rope at {x.RopeSpot}, {where.y - x.RopeSpot.y:0} m up, heading {Inside<Quaternion>(h, "heading").eulerAngles.y:0}, pulled up in {h.Pull:0.0} s, turns {Inside<float>(h, "sideIn"):0} and {Inside<float>(h, "sideOut"):0}");
            Expect(!Physics.Raycast(x.RopeSpot + Vector3.up * 0.3f, Vector3.up, 80f, 1 << Layers.World), "open sky over the rope of " + x.title);
            Expect(!Physics.CheckSphere(where + Vector3.up * 1.5f, 8f, 1 << Layers.World), "and room for the rotor");
            Expect(h.Pull > 4f && h.Pull < 9f, "it doesn't take forever");
            // the whole way in and out: over every roof, nose down while it flies, banked in its turns
            float lowest = 99f, bank = 0f, down = 0f, brakes = 0f, lowAt = 0f;
            h.leaves = Helicopter.RopeDown + 5f;
            for (var t = 0f; t < h.leaves + 12f; t += 0.1f)
            {
                h.since = t;
                typeof(Helicopter).GetMethod("Fly", BindingFlags_).Invoke(h, new object[] { 0.1f });
                var at = h.transform.position;
                var roof = Physics.Raycast(new Vector3(at.x, at.y + 200f, at.z), Vector3.down, out var hit, 400f, 1 << Layers.World) ? hit.point.y : -99f;
                if (at.y - roof < lowest)
                    (lowest, lowAt) = (at.y - roof, t);
                var e3 = h.transform.eulerAngles;
                var pitch = Mathf.DeltaAngle(0f, e3.x);
                bank = Mathf.Max(bank, Mathf.Abs(Mathf.DeltaAngle(0f, e3.z)));
                if (t < 6f || t > h.leaves + 3f)
                    Expect(pitch > 4f && pitch < 14f, $"its nose is down a little while it flies: {pitch:0.0} at {t:0.0}");
                down = Mathf.Max(down, pitch);
                brakes = Mathf.Min(brakes, pitch);
                if (t > Helicopter.Arrives + 1f && t < h.leaves)
                    Expect(Mathf.Abs(pitch) < 5f && Mathf.Abs(Mathf.DeltaAngle(0f, e3.z)) < 3f && Vector3.Distance(at, where) < 1f, "it hangs still");
            }
            Console.WriteLine($"  never lower than {lowest:0.0} m over a roof (after {lowAt:0.0} s), banks up to {bank:0}, nose down up to {down:0} and up {-brakes:0} to brake");
            Expect(lowest > 2.5f, "over every roof");
            Expect(bank > 12f && bank <= 27f && brakes < -8f, "it banks and flares");
            UnityEngine.Object.Destroy(h.gameObject);
        }
        var worth = Items.Total(raid.kit.Everything);
        Wait(0.2f);
        var e = raid.exits[0];
        p.move.Teleport(e.transform.position + new Vector3(0, 0.1f, 1.2f), 0f);
        Until("it's called by itself", () => e.Called, 3f);
        var clock = Time.time;
        Expect(e.heli.gameObject.activeSelf && !e.heli.Ready && !raid.CanTakeRope(e), "it's on its way");
        Expect(raid.HeliNews(out _).StartsWith("Helicopter"), raid.HeliNews(out _));
        p.move.Teleport(e.transform.position + new Vector3(9f, 0.1f, 0f), 0f);
        Wait(5f);
        Expect(e.Called && raid.how == "", "stepping out doesn't call it off");
        p.move.Teleport(e.transform.position + new Vector3(0, 0.1f, 1.2f), 0f);
        Until("the rope is down", () => e.heli.Ready, 20f);
        Console.WriteLine($"the rope is down {Time.time - clock:0.0} s after the call");
        Expect(Mathf.Abs(Time.time - clock - Helicopter.RopeDown) < 0.5f, "20 seconds");
        Wait(2f);
        Expect(raid.how == "", "standing there isn't enough");
        // nobody takes it: it goes, and can be called again
        e.heli.since = e.heli.leaves - 0.5f;
        Wait(0.2f);
        Expect(!raid.CanTakeRope(e), "too late");
        e.heli.since = e.heli.leaves + 13.5f;
        Until("it's gone", () => !e.Called, 2f);
        Until("the next one", () => e.Called, 3f);
        OnTheRope(0);
        clock = Time.time;
        var ride = Inside<Helicopter.Rider>(raid, "ride");
        var gun = p.guns;
        raid.Me.shield = 0f;
        p.vitals.god = false;
        var top = 0f;
        var swing = 0f;
        var jump = 0f;
        var was = p.view.transform.position;
        var last = Vector3.zero;
        var shown = false;
        while (raid.how == "" && Time.time - clock < 25f)
        {
            Mini.Frame(Frame);
            var now = p.view.transform.position;
            jump = Mathf.Max(jump, ((now - was) - last).magnitude);
            (last, was) = (now - was, now);
            top = Mathf.Max(top, now.y - e.RopeSpot.y);
            if (ride.inside <= 0f)
                swing = Mathf.Max(swing, Inside<Vector2>(e.heli, "lean").magnitude);
            if (raid.how == "")
                Expect(!e.heli.Safe(ride) || e.heli.Doors >= 1f, "the doors");
            if (Time.time - clock > 1f && !shown)
            {
                shown = true;
                Expect(!p.gunView.enabled && gun.slung >= 1f, "the gun is on your back");
                Expect(Inside<Soldier>(OwnBody.Now, "me").gameObject.activeSelf, "you see your own hands");
                var health = p.vitals.health + p.vitals.armor;
                Shot(raid.fighters.First(f => f.bot && f.alive && f.team != raid.Me.team), raid.Me, 20f);
                Mini.Frame(Frame);
                Expect(p.vitals.health + p.vitals.armor < health - 5f && raid.Me.alive, $"on the rope you can be shot: {health} {p.vitals.health + p.vitals.armor}");
                p.vitals.god = true;
                Expect(Usable.InReach(p) == null || raid.job == null, "and you can't search anything");
            }
        }
        Console.WriteLine($"out after {Time.time - clock:0.0} s, eyes up to {top:0.0} m, biggest jerk {jump:0.000} m in a frame, the rope swings out {Mathf.Atan(swing) * Mathf.Rad2Deg:0} degrees");
        Expect(raid.how == "left" && raid.byWhom == e.title, $"{raid.how} {raid.byWhom}");
        Expect(ride.inside >= 1f && e.heli.Doors >= 1f, "you sit inside and the doors are shut");
        Expect(swing > 0.12f, "the rope swung out as it flew off and banked");
        Shot(raid.fighters.First(f => f.bot && f.alive && f.team != raid.Me.team), raid.Me, 500f);
        Wait(0.1f);
        Expect(p.vitals.health > 0f, "behind the doors nothing can happen to you");
        Expect(top > 14f && jump < 0.12f, "high up, without jumps");
        Wait(12f);
        var high = p.view.transform.position;
        Expect(e.Called && high.y > 20f && !Physics.CheckSphere(high, 0.4f, 1 << Layers.World), $"behind the last screen you're still in the air: {high}");
        GoHome();
        Expect(Only<Player>() && Mathf.Abs(Items.Total(Profile.Me.kit.Everything) - worth) < 50 && Profile.Me.stats.escaped == 1 && !Profile.Me.inRaid, $"with everything: {worth}, {Items.Total(Profile.Me.kit.Everything)}");

        // your squad comes along, and so do other squads by themselves
        GoIntoTheCity();
        p = Only<Player>();
        foreach (var f in raid.fighters)
            f.shield = 1e9f;
        e = raid.exits[1];
        var mates = raid.fighters.Where(f => f.team == raid.Me.team && f.bot && f.body).ToList();
        Expect(mates.Count > 0, "you have a squad");
        var k = 0;
        foreach (var f in mates)
            Put(f, e.RopeSpot + Quaternion.Euler(0, 120 * k++, 0) * new Vector3(0, 0, 4f));
        OnTheRope(1);
        Until("they're on the rope", () => mates.All(RaidGame.IsOnRope), 12f);
        Expect(e.heli.riders.Select(r => r.slot).Distinct().Count() == mates.Count + 1, "one below the other");
        var all = e.heli.riders.ToList();
        Until("you're out", () => raid.how != "" || !all.All(r => !e.heli.Safe(r) || all.All(e.heli.Safe)), 30f);
        Expect(raid.how == "left" && all.All(r => r.inside >= 1f), $"the doors only shut when everybody sits: {raid.how}");
        Until("and so are they", () => mates.All(f => !f.alive || !f.body), 20f);
        GoHome();

        GoIntoTheCity();
        p = Only<Player>();
        foreach (var f in raid.fighters)
            f.shield = 1e9f;
        var lead = raid.fighters.First(f => f.bot && f.alive && f.team != raid.Me.team && f.team < RaidGame.Cops && raid.LeaderOf(f.team) == f);
        var them = raid.fighters.Where(f => f.team == lead.team && f.alive && f.body).ToList();
        e = raid.exits[2];
        k = 0;
        foreach (var f in them)
        {
            Put(f, e.transform.position + Quaternion.Euler(0, 100 * k++, 0) * new Vector3(0, 0, 3f));
            typeof(RaidBot).GetField("wayOut", BindingFlags_).SetValue(f.body, e);
        }
        Until("they call it", () => e.Called, 15f);
        Until("and hold on to the rope", () => them.All(f => RaidGame.IsOnRope(f)), 45f);
        Until("and they're gone", () => them.All(f => !f.body), 30f);
        Expect(them.All(f => !f.alive), "out of the city");
        // hurt, on the ground: the rope still works, and the time running out up there doesn't matter
        e = raid.exits[3 % raid.exits.Count];
        p.move.Teleport(e.transform.position + new Vector3(0, 0.1f, 0.5f), 0f);
        Until("called", () => e.Called, 3f);
        e.heli.since = Helicopter.RopeDown;
        raid.Me.shield = 0f;
        Shot(raid.fighters.First(f => f.bot && f.alive && f.team == RaidGame.Cops), raid.Me, 900f);
        Until("you're down", () => raid.downed, 2f);
        Wait(1.6f);
        p.move.Teleport(e.RopeSpot + new Vector3(0, 0.05f, -0.9f), 0f);
        Turn(e.RopeSpot + Vector3.up * 0.5f);
        Wait(0.2f);
        Press(Key.E);
        Until("you hold it", () => raid.Riding, 1f);
        Wait(0.5f);
        Expect(!raid.downed && raid.Me.alive, "you're up");
        p.vitals.god = true;
        Until("out", () => raid.how != "", 25f);
        Expect(raid.how == "left", raid.how);
        GoHome();

        // shot dead on the rope: a bot falls off it, and so do you, without lying on the ground first
        GoIntoTheCity();
        p = Only<Player>();
        foreach (var f in raid.fighters)
            f.shield = 1e9f;
        e = raid.exits[1];
        var mate = raid.fighters.First(f => f.team == raid.Me.team && f.bot && f.body);
        var foe = raid.fighters.First(f => f.bot && f.alive && f.team != raid.Me.team && f.team < RaidGame.Cops);
        foreach (var f in raid.fighters.Where(f => f.team == raid.Me.team && f.bot && f.body))
            Put(f, e.RopeSpot + new Vector3(0, 0, 3f));
        OnTheRope(1);
        ride = Inside<Helicopter.Rider>(raid, "ride");
        Until("your mate is on it too", () => RaidGame.IsOnRope(mate), 12f);
        Until("high up", () => ride.up > 6f && e.heli.riders.First(r => r.id == mate.id).up > 3f, 12f);
        var body = mate.body;
        mate.shield = 0f;
        Shot(foe, mate, 900f);
        Wait(0.1f);
        Expect(!mate.alive && !RaidGame.Downed(mate) && !body.Alive && body.rope == null && !e.heli.riders.Exists(r => r.id == mate.id), "the bot is dead and off the rope");
        Expect(raid.Riding && raid.how == "", "you still hang there");
        raid.Me.shield = 0f;
        p.vitals.god = false;
        Shot(foe, raid.Me, 900f);
        Wait(0.2f);
        Expect(raid.how == "died" && !raid.Riding && !raid.downed && !e.heli.riders.Exists(r => r.id == raid.Me.id), $"and so are you: {raid.how}");
        GoHome();
        Expect(Profile.Me.stats.died == 1, "you lost it all");
    }

    const System.Reflection.BindingFlags BindingFlags_ = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;

    static void Shot(Fighter by, Fighter to, float n) =>
        typeof(RaidGame).GetMethod("Deal", BindingFlags_).Invoke(raid, new object[] { by, to, n, false, false, Vector3.forward, Limb.LegL });

    static void Put(Fighter f, Vector3 at)
    {
        f.body.now.at = at;
        f.body.transform.position = at;
    }

    /// <summary>For picture.mjs: the ride, from outside and from your eyes.</summary>
    static void HeliPictures(string folder, string gun)
    {
        FreshHome("heli-pictures");
        StartHome();
        Click("Got it");
        GoIntoTheCity();
        var p = Only<Player>();
        p.vitals.god = true;
        foreach (var f in raid.fighters)
            f.shield = 1e9f;
        // somebody else, from outside
        var e = raid.exits[1];
        var bot = raid.fighters.First(f => f.bot && f.body && f.team == raid.Me.team);
        p.move.Teleport(e.RopeSpot + new Vector3(2.5f, 0.1f, -5f), -20f);
        Wait(0.3f);
        Put(bot, e.RopeSpot + new Vector3(0, 0, -0.8f));
        bot.body.now.gun = gun;
        raid.CallHeli(e);
        e.heli.since = Helicopter.RopeDown + 1f;
        Wait(0.1f);
        Put(bot, e.RopeSpot + new Vector3(0, 0, -0.8f));
        raid.HoldRope(e, (Raider)bot);
        var ride = e.heli.riders[0];
        foreach (var t in new[] { 0.5f, 1.3f, 2.4f, 4.5f, 7.0f, 7.9f, 9.5f })
        {
            while (ride.t < t)
                Mini.Frame(Frame);
            var at = ride.at + Vector3.up * 1.05f;
            Picture.Write($"{folder}/4_out_{t:0.00}_a.json", at + ride.turn * new Vector3(-1.9f, 0.2f, 1.3f), at, 50f);
            Picture.Write($"{folder}/4_out_{t:0.00}_b.json", at + ride.turn * new Vector3(1.4f, 0.3f, -1.9f), at, 50f);
        }
        e = raid.exits[0];
        OwnBody.Of(p);
        p.move.Teleport(e.transform.position + new Vector3(-0.6f, 0.1f, -2.2f), 0f);
        raid.CallHeli(e);
        Turn(e.RopeSpot + Vector3.up * 1.5f);
        e.heli.since = 16f;
        Wait(1f);
        var side = e.RopeSpot + new Vector3(7f, 1.7f, -9f);
        void Far(string name) => Picture.Write($"{folder}/{name}.json", side, e.RopeSpot + Vector3.up * 8f, 80f);
        Wait(1.6f);
        Far("0_drops");
        Until("ready", () => e.heli.Ready, 5f);
        Wait(0.6f);
        Far("1_down");
        Picture.Write($"{folder}/2_you.json");
        Wait(0.1f);
        Turn(e.RopeSpot + Vector3.up * 1.3f);
        p.move.Teleport(e.RopeSpot + new Vector3(0, 0.1f, -1.0f), 0f);
        Wait(0.1f);
        Press(Key.E);
        Until("you hold it", () => raid.Riding, 1f);
        ride = Inside<Helicopter.Rider>(raid, "ride");
        foreach (var t in new[] { 0.7f, 1.7f, 3.5f, 5.5f, 7.2f, 8.3f, 9.6f, 10.6f })
        {
            while (ride.t < t)
                Mini.Frame(Frame);
            Picture.Write($"{folder}/3_eyes_{t:00.0}.json");
            if (t == 5.5f)
                Picture.Write($"{folder}/5_flies_off.json", e.heli.transform.position + new Vector3(16f, -9f, -20f), e.heli.transform.position + Vector3.down * 4f, 50f);
        }
        // on its way in, banked into its turn
        e = raid.exits[2];
        raid.CallHeli(e);
        e.heli.since = 5.5f;
        Wait(0.1f);
        var h = e.heli.transform;
        Picture.Write($"{folder}/6_comes_in.json", h.position + h.rotation * new Vector3(9f, -3f, 22f), h.position, 50f);
    }
}
