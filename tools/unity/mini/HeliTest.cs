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
            Console.WriteLine($"{x.title}: rope at {x.RopeSpot}, {where.y - x.RopeSpot.y:0} m up, heading {Inside<Quaternion>(h, "heading").eulerAngles.y:0}, to the top in {h.Climb(0):0.0} s, all of it {h.RideTime(0):0.0} s");
            Expect(!Physics.Raycast(x.RopeSpot + Vector3.up * 0.3f, Vector3.up, 80f, 1 << Layers.World), "open sky over the rope of " + x.title);
            Expect(!Physics.CheckSphere(where + Vector3.up * 1.5f, 8f, 1 << Layers.World), "and room for the rotor");
            Expect(h.RideTime(0) < 16f, "it doesn't take forever");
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
        raid.Me.shield = Mathf.Max(raid.Me.shield, 1f);
        var top = 0f;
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
            if (Time.time - clock > 1f && !shown)
            {
                shown = true;
                Expect(!p.gunView.enabled && gun.slung >= 1f, "the gun is on your back");
                Expect(Inside<Soldier>(OwnBody.Now, "me").gameObject.activeSelf, "you see your own hands");
                Shot(raid.fighters.First(f => f.bot && f.alive), raid.Me, 500f);
                Expect(raid.Me.alive && p.vitals.alive, "nothing can happen to you");
                Expect(Usable.InReach(p) == null || raid.job == null, "and you can't search anything");
            }
        }
        Console.WriteLine($"out after {Time.time - clock:0.0} s, eyes up to {top:0.0} m, biggest jerk {jump:0.000} m in a frame");
        Expect(raid.how == "left" && raid.byWhom == e.title, $"{raid.how} {raid.byWhom}");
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
        Until("you're out", () => raid.how != "", 30f);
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
        Until("out", () => raid.how != "", 25f);
        Expect(raid.how == "left", raid.how);
        GoHome();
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
        foreach (var t in new[] { 0.25f, 0.5f, 0.9f, 1.3f, 2.2f, 3.5f })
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
        foreach (var t in new[] { 0.2f, 0.4f, 0.7f, 1.2f, 1.7f, 2.5f, 4.5f, 6.5f })
        {
            while (ride.t < t)
                Mini.Frame(Frame);
            Picture.Write($"{folder}/3_eyes_{t:0.0}.json");
        }
    }
}
