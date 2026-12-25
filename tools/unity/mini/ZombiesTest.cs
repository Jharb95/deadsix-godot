// Zombies mode beyond the first minute: rag dolls, the map, AI teammates, helping each other up, and the Welder.
using System;
using System.Linq;
using DeadSix;
using UnityEngine;
using UnityEngine.InputSystem;

static partial class Program
{
    /// <summary>For picture.mjs: you, your teammates and the map. The zombies are left out, the stand-in can't animate them.</summary>
    static void ZombiesPictures(string folder)
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene("Downtown");
        Until("zombies mode starts", () => Controls.enabled && Only<Player>());
        var game = Only<ZombiesGame>();
        game.Rounds.hold = true;
        for (var i = 0; i < 3; i++)
            game.AddMate();
        var p = Only<Player>();
        Wait(2f);
        for (var i = 0; i < 4; i++)
        {
            var at = game.zombieSpots[i * 5 % game.zombieSpots.Length].position;
            p.move.Teleport(at, Mathf.Atan2(-at.x, -at.z) * Mathf.Rad2Deg);
            foreach (var m in game.mates)
                m.Place(p.transform.TransformPoint(new Vector3(m.id * 1.3f + 2.6f, 0, 4.5f)), p.move.yaw + 150f + m.id * 40f);
            game.PowerUps.Drop("ammo", p.transform.TransformPoint(new Vector3(3f, 0, 7f)), 30f);
            Wait(0.3f);
            Picture.Write($"{folder}/team{i}.json");
        }
        ((IPrey)game.mates[1]).Bite(1000f, Vector3.zero, null);
        Wait(0.6f);
        Picture.Write($"{folder}/down.json");
    }

    static void ZombiesMore()
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene("Downtown");
        Until("zombies mode starts", () => Controls.enabled && Only<Player>());
        var game = Only<ZombiesGame>();
        var p = Only<Player>();
        var map = Only<Minimap>();
        Expect(map, "there's a map");
        Expect(map.On(p.transform.position + p.transform.forward * 10f, out var at) && Mathf.Abs(at.x) < 0.01f && at.y > 50f, $"ahead is up on the map: {at}");
        Expect(map.On(p.transform.position + p.transform.right * 10f, out at) && Mathf.Abs(at.y) < 0.01f && at.x > 50f, $"right is right on the map: {at}");
        Expect(!map.On(p.transform.position + p.transform.right * 200f, out at) && Mathf.Abs(at.magnitude - 0.42f * Minimap.Size) < 0.1f, $"far away is at the edge: {at}");

        // three teammates do the shooting
        for (var i = 0; i < 4; i++)
            game.AddMate();
        Expect(game.mates.Count == 3 && Prey.All.Count == 4, "three teammates, and no more");
        p.vitals.god = true;
        Until("they shoot some zombies", () => game.mates.Sum(m => m.Points) > 300, 90f);
        Console.WriteLine($"teammates: {string.Join(", ", game.mates.Select(m => $"{m.title} {m.Points}"))}, round {game.Rounds.Now}");

        // every kind of zombie falls over, sinks and is gone
        game.MatesGod(true);
        foreach (var m in game.mates)
            m.enabled = false;
        foreach (var kind in new[] { "walker", "runner", "brute", "boss" })
        {
            game.Make(kind, p.transform.position + p.transform.forward * 6f);
            var z = Zombie.All[^1];
            Until($"the {kind} is up", () => z.OutOfGround);
            Wait(0.5f);
            Expect(z.name.Contains(kind) && z.Alive, $"it's the {kind}");
            for (var i = 0; i < 100 && z.Alive; i++)
                z.TakeHit(1e6f, i % 2 == 0, z.Feet + Vector3.up, p.transform.forward);
            Expect(!z.Alive && z.GetComponentsInChildren<Rigidbody>().Length == 15, $"the {kind} is a rag doll of 14 parts: {z.GetComponentsInChildren<Rigidbody>().Length - 1}");
            Until($"the {kind} is gone", () => !z, 8f);
        }

        // down, and helped up
        foreach (var m in game.mates)
            m.enabled = true;
        game.Rounds.hold = true;
        foreach (var z in Zombie.All.ToArray())
            z.Vanish();
        Wait(3f);
        p.vitals.god = false;
        game.MatesGod(false);
        p.TakeDamage(1000f);
        Expect(!p.alive, "you're down");
        Until("a teammate helps you up", () => p.alive, 15f);
        Expect(Controls.enabled, "you can move again");
        var hudson = game.mates[0];
        ((IPrey)hudson).Bite(1000f, Vector3.zero, null);
        Expect(hudson.Down, "Hudson is down");
        Until("Hudson is up", () => hudson.Up, 15f);

        // you help
        foreach (var m in game.mates.Skip(1).ToArray())
            m.enabled = false;
        ((IPrey)hudson).Bite(1000f, Vector3.zero, null);
        p.move.Teleport(hudson.Feet - Vector3.forward * 1.4f, 0f);
        p.move.pitch = -25f;
        Wait(0.2f);
        Keyboard.current[Key.E].Set(true);
        Until("you helped Hudson up", () => hudson.Up, 5f);
        Keyboard.current[Key.E].Set(false);

        // from behind
        game.FromBehind = true;
        Mouse.current.leftButton.Set(true);
        Wait(1f);
        Mouse.current.leftButton.Set(false);
        Expect(Camera.main && Camera.main != p.view && Vector3.Distance(Camera.main.transform.position, p.view.transform.position) is > 0.3f and < 3f, "the camera is behind you");
        game.FromBehind = false;
        Wait(0.1f);
        Expect(Camera.main == p.view && p.view.enabled, "and back in your eyes");

        // nobody left
        game.RemoveMates();
        Wait(0.1f);
        p.TakeDamage(1000f);
        Wait(1f);
        Expect(!p.alive && Prey.All.Count == 1, "game over");
        Press(Key.R);
        Until("a new game starts", () => Only<ZombiesGame>() != game && Controls.enabled && Only<Player>() && Only<Player>().alive);
    }
}
