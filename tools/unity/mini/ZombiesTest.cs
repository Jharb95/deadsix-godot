// Zombies mode beyond the first minute: rag dolls, the map, AI teammates, helping each other up, and Big Weld.
using System;
using System.Collections.Generic;
using System.Linq;
using DeadSix;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

static partial class Program
{
    /// <summary>For picture.mjs: you, your teammates and the map.</summary>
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

    /// <summary>A badly hurt soldier: going down, and crawling, from the side and the front.</summary>
    static void CrawlPictures(string folder)
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene("Range");
        Until("the range starts", () => Only<Player>());
        Wait(0.5f);
        var at = Only<Player>().transform.position + Vector3.forward * 3f;
        var s = Soldier.Make<Soldier>(0, "", "", false, at, 90f);
        s.now.gun = "m4";
        Wait(1f);
        void Shoot(string name)
        {
            var feet = s.Feet;
            Picture.Write($"{folder}/{name}_side.json", feet + new Vector3(0, 0.9f, -2.3f), feet + Vector3.up * 0.4f);
            Picture.Write($"{folder}/{name}_front.json", feet + new Vector3(1.9f, 0.9f, -0.9f), feet + Vector3.up * 0.4f);
        }
        s.now.doing = Doing.Crawl;
        Wait(0.25f);
        Shoot("0_falling");
        Wait(1f);
        Shoot("1_still");
        for (var i = 2; i < 6; i++)
        {
            for (var t = 0f; t < (i == 2 ? 1f : 0.17f); t += 1f / 60f)
            {
                s.now.speed = 0.9f;
                s.now.at += Vector3.right * 0.9f / 60f;
                Wait(1f / 60f);
            }
            Shoot(i + "_crawl");
        }
    }

    /// <summary>For picture.mjs: everything zombies mode shows on the screen at once.</summary>
    static void HudPictures(string folder)
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene("Downtown");
        Until("zombies mode starts", () => Controls.enabled && Only<Player>());
        var game = Only<ZombiesGame>();
        var p = Only<Player>();
        game.Rounds.hold = true;
        p.vitals.god = true;
        for (var i = 0; i < 3; i++)
            game.AddMate();
        p.vitals.vest = true;
        p.vitals.armor = 80f;
        p.vitals.plates = 2;
        foreach (var perk in Perks.All)
            p.GivePerk(perk.id);
        p.vitals.health = 100f;
        Wait(3f);
        void Set(int round)
        {
            typeof(Rounds).GetProperty("Now").SetValue(game.Rounds, round);
            Wait(1.6f);
        }
        void Shoot(string name)
        {
            p.Earn(Pay.Hit);
            Wait(0.15f);
            p.Earn(Pay.Hit);
            Wait(0.15f);
            game.Killed(false, true);
            Wait(0.2f);
            Picture.Write($"{folder}/{name}.json");
        }
        foreach (var round in new[] { 4, 17, 128 })
        {
            Set(round);
            Shoot("hud" + round);
        }
        p.vitals.heals = false;
        foreach (var share in new[] { 0.35f, 0.2f })
        {
            p.vitals.health = p.vitals.Most * share;
            Wait(1f);
            Picture.Write($"{folder}/low{share * 100f:0}.json");
        }
        p.vitals.heals = true;
        game.Make("boss", p.transform.position + p.transform.forward * 9f);
        Until("he's up", () => game.Boss.OutOfGround);
        Wait(1.5f);
        Picture.Write($"{folder}/hudboss.json");
    }

    /// <summary>For picture.mjs: the debug menu with each of its categories chosen.</summary>
    static void DebugPictures(string folder)
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene("Downtown");
        Until("zombies mode starts", () => Controls.enabled && Only<Player>());
        Only<ZombiesGame>().Rounds.hold = true;
        Wait(1f);
        Press(Key.F1);
        Wait(0.2f);
        var menu = Only<DebugMenu>();
        foreach (var c in menu.Categories.ToArray())
        {
            menu.Go(c);
            Wait(0.1f);
            Picture.Write($"{folder}/debug-{c}.json");
        }
    }

    /// <summary>For picture.mjs: another soldier doing it, from the front and the side.</summary>
    static void InjectOutside(string folder)
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene("Range");
        Until("the range starts", () => Only<Player>());
        Wait(0.5f);
        var s = Soldier.Make<Soldier>(0, "", "", false, Only<Player>().transform.position + Vector3.forward * 3f, 90f);
        s.now.gun = "m4";
        Wait(1f);
        for (var i = 1; i < 10; i++)
        {
            s.now.doing = Doing.Inject;
            s.now.progress = i / 10f;
            Wait(0.05f);
            Picture.Write($"{folder}/out{i}.json", s.Feet + new Vector3(1.6f, 1.4f, 1.1f), s.Feet + Vector3.up * 1.15f);
        }
    }

    /// <summary>For picture.mjs: jabbing a perk into your leg, as you see it: every 1/20 of the whole.</summary>
    static void InjectPictures(string folder, string gun)
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene("Downtown");
        Until("zombies mode starts", () => Controls.enabled && Only<Player>());
        Only<ZombiesGame>().Rounds.hold = true;
        var p = Only<Player>();
        p.vitals.god = true;
        p.guns.Carry(gun);
        Wait(1.5f);
        var hands = p.guns.left;
        hands.Inject("trigger");
        for (var i = 1; hands.Injecting; i++)
        {
            Until("a bit further", () => { hands.Now(out var t); return t >= i / 20f || !hands.Injecting; });
            if (hands.Injecting)
                Picture.Write($"{folder}/{gun}{i:00}.json");
        }
    }

    /// <summary>For picture.mjs: wrapping a bandage round your arm, as you see it, every 1/22 of the whole. look: "" or "plo".</summary>
    static void BandagePictures(string folder, string gun, string look, int steps)
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene("Range");
        Until("the range starts", () => Only<Player>());
        Wait(0.5f);
        var p = Only<Player>();
        p.guns.Wear(look);
        p.guns.Carry(gun);
        Wait(1.5f);
        p.guns.stowed = true;
        for (var i = 0; i <= steps; i++)
        {
            for (var k = 1; k <= 4; k++)
            {
                p.guns.bandage = Mathf.Max(0f, (i - 1 + k / 4f) / steps);
                Wait(2.2f / steps / 4f);
            }
            Picture.Write($"{folder}/{gun}{look}{i:00}.json");
        }
        p.guns.stowed = false;
        p.guns.bandage = -1f;
        Wait(0.6f);
        Expect(!p.guns.left.Wrapping, "the hands are free again");
        Picture.Write($"{folder}/{gun}{look}{steps + 1:00}.json");
    }

    /// <summary>For picture.mjs: putting your hands up for the police, as you see it and as a cop does. Then down again.</summary>
    /// <summary>Every outfit on the man and the woman: standing with a gun, then with their hands up, and your own sleeves.</summary>
    static void ClothesPictures(string folder, string gun)
    {
        const float Apart = 1.1f;
        UnityEngine.SceneManagement.SceneManager.LoadScene("Range");
        Until("the range starts", () => Only<Player>());
        Wait(0.5f);
        var p = Only<Player>();
        p.guns.Carry(gun);
        p.guns.Wear("man/Block");
        var all = new List<Soldier>();
        var outfits = Wardrobe.Outfits;
        for (var i = 0; i < outfits.Length; i++)
        {
            var look = (i % 2 == 0 ? "man/" : "woman/") + outfits[i].name;
            var s = Soldier.Make<Soldier>(i, "", look, false, p.transform.position + new Vector3((i - (outfits.Length - 1) * 0.5f) * Apart, 0f, 4f), 180f);
            s.now.gun = i % 3 == 0 ? gun : "";
            all.Add(s);
            var worn = Wardrobe.Worn(look);
            var skins = s.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Expect(worn.All(w => skins.Any(k => k.name.StartsWith(w.piece.name))), $"{look} wears {string.Join(", ", worn.Select(w => w.piece.name))}");
            Expect(skins.Any(k => k.TryGetComponent<Covered>(out var c) && c.hides == worn.Aggregate(0, (sum, w) => sum | w.piece.hides)), $"{look}: the skin under it isn't drawn");
            if (worn.Any(w => w.piece.name == "jersey" || w.piece.name == "tee"))
                Expect(s.GetComponentInChildren<ClothSway>() && s.GetComponentsInChildren<Transform>(true).Count(t => t.name.StartsWith("sway.")) == 4, $"{look}: the top hangs on four bones of its own");
            Expect(worn.All(w => w.piece.without == null || skins.Where(k => w.piece.without.Any(k.name.StartsWith)).All(k => k.forceRenderingOff)), $"{look}: no hair through a hat");
        }
        Expect(SoldierLooks.Get("woman/Court").body == "woman" && SoldierLooks.Get("man/hoodie:2+pants").bare, "a dressed look is still its body");
        Expect(Wardrobe.Worn("man/hoodie:2+tee+pants").Count == 2 && Wardrobe.Worn("man/hoodie:2+tee+pants")[1].piece.name == "pants" && Wardrobe.Worn("man").Count == 0, "one piece for each place");
        Expect(p.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(k => k.name.StartsWith("hoodie")), "you see the sleeves of your hoodie on your own arms");
        Wait(1.5f);
        var mid = all[0].Feet * 0.5f + all[all.Count - 1].Feet * 0.5f;
        void Shoot(string name)
        {
            Picture.Write($"{folder}/{name}_own.json");
            Picture.Write($"{folder}/{name}_front.json", mid + new Vector3(0.6f, 1.3f, -5.2f), mid + Vector3.up * 0.95f, 40f);
            Picture.Write($"{folder}/{name}_back.json", mid + new Vector3(-0.6f, 1.4f, 5.2f), mid + Vector3.up * 0.95f, 40f);
            Picture.Write($"{folder}/{name}_left.json", mid + new Vector3(-1.5f, 1.45f, -2.6f), mid + new Vector3(-1.5f, 1.05f, 0f), 40f);
            Picture.Write($"{folder}/{name}_right.json", mid + new Vector3(1.5f, 1.45f, -2.6f), mid + new Vector3(1.5f, 1.05f, 0f), 40f);
        }
        Shoot("stand");
        p.guns.stowed = p.guns.handsUp = true;
        foreach (var s in all)
            s.now.doing |= Doing.HandsUp;
        Wait(4f);
        Shoot("up");
        // aiming, each one alone from close behind and above, as you see yourself in third person, and from the front
        p.guns.stowed = p.guns.handsUp = false;
        foreach (var s in all)
        {
            s.now.gun = gun;
            s.now.doing = Doing.Aim;
        }
        Wait(3f);
        for (var i = 0; i < all.Count; i++)
        {
            for (var j = 0; j < all.Count; j++)         // one at a time, so nobody stands in the way
                all[j].transform.position += Vector3.up * (j == i ? 0f : -50f);
            Wait(0.05f);
            var at = all[i].Feet;
            Picture.Write($"{folder}/aim_back{i}.json", at + new Vector3(0.45f, 1.95f, 1.7f), at + Vector3.up * 1.15f, 40f);
            Picture.Write($"{folder}/aim_front{i}.json", at + new Vector3(-0.5f, 1.5f, -2.0f), at + Vector3.up * 1.05f, 40f);
            Picture.Write($"{folder}/aim_side{i}.json", at + new Vector3(-2.2f, 1.3f, 0.2f), at + Vector3.up * 1.05f, 40f);
            Picture.Write($"{folder}/aim_feet{i}.json", at + new Vector3(-0.7f, 0.45f, -0.75f), at + Vector3.up * 0.12f, 40f);
            Picture.Write($"{folder}/aim_head{i}.json", at + new Vector3(-0.55f, 1.75f, 0.75f), at + Vector3.up * 1.62f, 40f);
            for (var j = 0; j < all.Count; j++)
                all[j].transform.position += Vector3.up * (j == i ? 0f : 50f);
        }
        Console.WriteLine("pictures of the clothes are in " + folder);
    }

    static void SurrenderPictures(string folder, string gun, string look)
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene("Range");
        Until("the range starts", () => Only<Player>());
        Wait(0.5f);
        var p = Only<Player>();
        p.guns.Carry(gun);
        var s = Soldier.Make<Soldier>(0, "", look, false, p.transform.position + Vector3.forward * 3f, 90f);
        s.now.gun = gun;
        Wait(1.5f);
        var n = 0;
        void Shoot()
        {
            Picture.Write($"{folder}/{gun}_own{n:00}.json");
            Picture.Write($"{folder}/{gun}_front{n:00}.json", s.Feet + new Vector3(2.6f, 1.45f, 0.5f), s.Feet + Vector3.up * 1.2f);
            Picture.Write($"{folder}/{gun}_back{n:00}.json", s.Feet + new Vector3(-2.3f, 1.6f, -1.3f), s.Feet + Vector3.up * 1.2f);
            // close under the arms: nothing may be pulled out between the arm and the ribs
            Picture.Write($"{folder}/{gun}_pit{n:00}.json", s.Feet + new Vector3(-1.1f, 1.45f, -0.75f), s.Feet + Vector3.up * 1.38f, 30f);
            Picture.Write($"{folder}/{gun}_chest{n:00}.json", s.Feet + new Vector3(1.3f, 1.4f, 0.25f), s.Feet + Vector3.up * 1.38f, 30f);
            n++;
        }
        Shoot();
        p.guns.stowed = p.guns.handsUp = true;
        s.now.doing |= Doing.HandsUp;
        for (var i = 0; i < 9; i++)
        {
            Wait(i < 8 ? 0.15f : 3f);
            Shoot();
        }
        var bones = SoldierLooks.Bones(s.Model);
        var head = bones["head"].position.y;
        foreach (var side in new[] { ".L", ".R" })
        {
            Expect(bones["wrist" + side].position.y > head, $"{gun}: the {side} hand is up beside the head");
            Expect(bones["finger3-3" + side].position.y > bones["wrist" + side].position.y + 0.08f, $"{gun}: the {side} fingers point up");
        }
        Expect(Vector3.Distance(bones["wrist.L"].position, bones["wrist.R"].position) > 0.5f, $"{gun}: the hands are apart");
        p.guns.stowed = p.guns.handsUp = false;
        s.now.doing = 0;
        for (var i = 0; i < 4; i++)
        {
            Wait(i < 3 ? 0.25f : 1f);
            Shoot();
        }
        Expect(bones["wrist.R"].position.y < head - 0.2f, $"{gun}: the hands are down on the gun again");
    }

    /// <summary>For picture.mjs: another soldier doing it, from the front.</summary>
    static void BandageOutside(string folder)
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene("Range");
        Until("the range starts", () => Only<Player>());
        Wait(0.5f);
        var s = Soldier.Make<Soldier>(0, "", "", false, Only<Player>().transform.position + Vector3.forward * 3f, 90f);
        s.now.gun = "m4";
        Wait(1f);
        for (var i = 1; i < 12; i++)
        {
            s.now.doing = Doing.Bandage;
            s.now.progress = i / 12f;
            Wait(0.05f);
            Picture.Write($"{folder}/wrap{i:00}.json", s.Feet + new Vector3(1.6f, 1.4f, 1.1f), s.Feet + Vector3.up * 1.15f);
        }
        s.now.doing = 0;
        Wait(0.5f);
        Picture.Write($"{folder}/wrap12.json", s.Feet + new Vector3(1.6f, 1.4f, 1.1f), s.Feet + Vector3.up * 1.15f);
    }

    /// <summary>For picture.mjs: Big Weld and his blowtorch, with real animations.</summary>
    static void BossPictures(string folder)
    {
        UnityEngine.Animations.AnimationMixerPlayable.Moves = true;
        UnityEngine.SceneManagement.SceneManager.LoadScene("Downtown");
        Until("zombies mode starts", () => Controls.enabled && Only<Player>());
        var game = Only<ZombiesGame>();
        game.Rounds.hold = true;
        var p = Only<Player>();
        p.vitals.god = true;
        p.move.Teleport(new Vector3(0, 0.1f, 6f), 180f);
        game.Make("boss", new Vector3(0, 0, 0));
        var boss = game.Boss;
        void Shot(string name, Vector3 from, Vector3 to, float fov = 40f) =>
            Picture.Write($"{folder}/{name}.json", boss.transform.TransformPoint(from), boss.transform.TransformPoint(to), fov);
        void All(string name)
        {
            Shot(name + "-front", new Vector3(-1.4f, 1.9f, 5f), new Vector3(0, 1.45f, 0));
            Shot(name + "-side", new Vector3(-4.6f, 1.7f, 1.4f), new Vector3(0, 1.45f, 0.4f));
            var hand = boss.transform.InverseTransformPoint(boss.GetComponentsInChildren<Transform>().First(t => t.name == "wrist.R").position);
            Shot(name + "-hand", hand + new Vector3(-0.9f, 0.35f, 1.5f), hand + new Vector3(0, 0, 0.15f), 40f);
            Shot(name + "-palm", hand + new Vector3(1.1f, 0.3f, 1.2f), hand + new Vector3(0, 0, 0.15f), 40f);
        }
        Until("he's up", () => boss.OutOfGround);
        Wait(1.2f);
        All("roar");
        Until("he walks", () => boss.Doing == "" && boss.OutOfGround, 5f);
        Wait(0.35f);
        All("walk");
        Until("he lights it", () => boss.Doing == "burn", 30f);
        Wait(0.75f);
        All("raise");
        Wait(0.9f);
        All("burn");
        Shot("fire-side", new Vector3(-9f, 2.2f, 4.5f), new Vector3(0, 1.4f, 4f), 50f);
        Shot("fire-you", new Vector3(3f, 1.7f, 9f), new Vector3(0, 1.5f, 0), 55f);
        Wait(0.6f);
        Shot("fire-late", new Vector3(-7f, 2.4f, 7f), new Vector3(0, 1.4f, 2.5f), 50f);
        Until("he throws a rock", () => { p.move.Teleport(boss.transform.position + Vector3.forward * 14f, 180f); return boss.Doing == "throw"; }, 60f);
        Wait(0.75f);
        All("throw");
        Shot("throw-hip", new Vector3(2.4f, 1.6f, 1.6f), new Vector3(0.2f, 1f, 0));
        Until("he's done", () => boss.Doing != "throw", 5f);
        Wait(0.3f);
        All("after");
        boss.TakeHit(1e7f, false, boss.Feet, Vector3.forward);
        Wait(1.5f);
        All("dead");
    }

    /// <summary>Everybody stands on the ground, also where the walkable surface is too low or too high.</summary>
    static void Feet()
    {
        UnityEngine.Animations.AnimationMixerPlayable.Moves = true;         // real animations, from the start
        UnityEngine.SceneManagement.SceneManager.LoadScene("Downtown");
        Until("zombies mode starts", () => Controls.enabled && Only<Player>());
        var game = Only<ZombiesGame>();
        var p = Only<Player>();
        p.vitals.god = game.Rounds.hold = true;
        Expect(Floors.Fix() == 0, "the tiles are solid already");
        Expect(Physics.Raycast(new Vector3(-21f, 1f, 19.5f), Vector3.down, out var tile, 2f, 1 << Layers.World) && Mathf.Abs(tile.point.y - 0.168f) < 0.003f, $"you stand on the tiles you see: {tile.point.y}");
        foreach (var (name, spot) in new[] { ("street", new Vector3(0, 0, 3f)), ("shop", new Vector3(-21f, 0.168f, 19.5f)) })
            foreach (var kind in new[] { "walker", "runner", "brute", "boss" })
                foreach (var off in new[] { 0f, -0.15f, 0.12f })
                {
                    foreach (var old in Zombie.All.ToArray())
                        old.Vanish();
                    p.move.Teleport(spot + new Vector3(0, 0.1f, 1.1f), 180f);
                    Wait(0.1f);
                    game.Make(kind, spot + Vector3.up * off);
                    var z = Zombie.All[^1];
                    var agent = z.GetComponent<UnityEngine.AI.NavMeshAgent>();
                    agent.enabled = false;                                  // stays exactly there
                    Until($"the {kind} is up", () => z.OutOfGround, 8f);
                    Wait(0.4f);
                    float low = 9f, high = -9f;
                    for (var i = 0; i < 90; i++)
                    {
                        Wait(1f / 60f);
                        var y = z.GetComponentsInChildren<MeshCollider>().Where(c => c.transform.parent.name.StartsWith("foot"))
                            .SelectMany(c => c.sharedMesh.vertices.Select(v => c.transform.TransformPoint(v).y)).Min() - tileOr(spot);
                        (low, high) = (Mathf.Min(low, y), Mathf.Max(high, y));
                    }
                    Console.WriteLine($"{name}, {kind}, {off * 100f:0} cm off: feet {low * 100f:0.0} to {high * 100f:0.0} cm above the ground");
                    Expect(low > -0.05f && high < 0.06f, $"the {kind} stands on the {name}");
                }
        // walking, the body stays level: only the legs keep the feet out of the ground
        foreach (var kind in new[] { "walker", "runner", "brute", "boss" })
            foreach (var runs in new[] { false, true })
            {
                foreach (var old in Zombie.All.ToArray())
                    old.Vanish();
                p.move.Teleport(new Vector3(0, 0.1f, 9f), 180f);
                Wait(0.1f);
                var z = Zombie.Spawn(kind, new Vector3(0, 0, -14f), p, runs);
                Until($"the {kind} is up", () => z.OutOfGround, 8f);
                Wait(1.2f);
                var model = z.transform.GetChild(0);
                float low = 9f, high = -9f, sole = 9f;
                for (var i = 0; i < 100; i++)
                {
                    Wait(1f / 60f);
                    (low, high) = (Mathf.Min(low, model.position.y), Mathf.Max(high, model.position.y));
                    sole = Mathf.Min(sole, z.GetComponentsInChildren<MeshCollider>().Where(c => c.transform.parent.name.StartsWith("foot"))
                        .SelectMany(c => c.sharedMesh.vertices.Select(v => c.transform.TransformPoint(v).y)).Min());
                }
                Expect(high - low < 0.01f, $"the {kind} doesn't bob up and down: {(high - low) * 100f:0.0} cm");
                Expect(sole > -0.02f, $"the {kind}'s feet stay out of the street: {sole * 100f:0.0} cm");
            }

        // up a curb: the body goes up smoothly, never in one jump, and so do your own eyes
        {
            foreach (var old in Zombie.All.ToArray())
                old.Vanish();
            Expect(Mathf.Abs(tileOr(new Vector3(8f, 0, 3f)) - tileOr(new Vector3(8f, 0, 10f))) > 0.1f, "there's a curb between the street and the sidewalk");
            p.move.Teleport(new Vector3(8f, 0.2f, 13f), 180f);
            Wait(0.2f);
            var z = Zombie.Spawn("walker", new Vector3(8f, 0, 3f), p, true);
            Until("it's up", () => z.OutOfGround, 8f);
            var model = z.transform.GetChild(0);
            var was = model.position.y;
            var most = 0f;
            for (var i = 0; i < 150; i++)
            {
                Wait(1f / 60f);
                most = Mathf.Max(most, Mathf.Abs(model.position.y - was));
                was = model.position.y;
            }
            Expect(was > 0.1f, $"it's on the sidewalk: {was}");
            Expect(most < 0.035f, $"no jump at the curb: {most * 100f:0.0} cm in a frame");
            z.Vanish();
            p.move.Teleport(new Vector3(8f, 0.05f, 3f), 0f);
            Wait(0.5f);
            var (from, eyes, feet) = (p.transform.position.y, p.view.transform.position.y, p.transform.position.y);
            (most, var jump) = (0f, 0f);
            Keyboard.current[Key.W].Set(true);
            for (var i = 0; i < 90; i++)
            {
                Mini.Frame(Frame);
                (most, jump) = (Mathf.Max(most, Mathf.Abs(p.view.transform.position.y - eyes)), Mathf.Max(jump, Mathf.Abs(p.transform.position.y - feet)));
                (eyes, feet) = (p.view.transform.position.y, p.transform.position.y);
            }
            Keyboard.current[Key.W].Set(false);
            Expect(p.transform.position.y - from > 0.1f, $"you walked up the curb: {p.transform.position}");
            Expect(most < 0.05f, $"your eyes follow smoothly: {most * 100f:0.0} cm in a frame, your feet {jump * 100f:0.0}");
        }
        float tileOr(Vector3 at) => Physics.Raycast(at + Vector3.up * 0.8f, Vector3.down, out var hit, 2f, 1 << Layers.World) ? hit.point.y : 0f;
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

        // everything on the map can be used from in front of it
        var things = Usable.All.Where(u => u is WallBuy || u is MysteryBox || u is PerkMachine || u is GunPress).ToArray();
        var (stood, eyes) = (p.transform.position, p.view.transform);
        var cut = things.Where(u =>
        {
            eyes.position = new Vector3(SpotOf(u).x, u.transform.position.y, SpotOf(u).z) + u.transform.forward * 1.2f;
            eyes.position = new Vector3(eyes.position.x, 0.2f + PlayerMove.EyeStand, eyes.position.z);
            eyes.rotation = Quaternion.LookRotation(SpotOf(u) - eyes.position);
            return Usable.InReach(p) != u;
        }).ToArray();
        Expect(things.Length > 10 && cut.Length == 0, $"you can use all {things.Length}, but not: {string.Join(", ", cut.Select(u => $"{u.GetType().Name} {u.name} {u.transform.position}"))}");
        p.move.Teleport(stood, p.move.yaw);
        Wait(0.1f);

        // the edges of the screen are red while your health is low, and only then
        var edges = UnityEngine.Object.FindObjectsByType<RawImage>(FindObjectsInactive.Exclude).Single(i => i.name == "Blood edges");
        float Red() => edges.enabled ? edges.color.a : 0f;
        Expect(edges.texture && edges.rectTransform.rect.size.x > 1900f, "blood for the whole screen");
        Expect(Red() == 0f, "no blood when you're fine");
        (p.vitals.god, game.Rounds.hold) = (false, true);
        foreach (var z in Zombie.All.ToArray())
            z.Vanish();
        p.vitals.health = 100f;
        p.vitals.armor = 0f;
        p.TakeDamage(40f);
        Wait(0.3f);
        Expect(Red() == 0f, "60 isn't low");
        p.TakeDamage(40f);
        Wait(0.3f);
        Expect(Red() > 0.99f, $"20 is: {Red()}");
        Until("your health comes back", () => p.vitals.health > 45f, 5f);
        Expect(Red() is > 0f and < 0.7f, $"it fades with it: {Red()}");
        Wait(1.5f);
        Expect(Red() == 0f, "and the screen is clear again");
        (p.vitals.god, game.Rounds.hold) = (true, false);

        // points pop up right of the crosshair: what you really got, the newest at the bottom
        string[] Gains() => UnityEngine.Object.FindObjectsByType<Text>(FindObjectsInactive.Exclude).Where(t => t.name == "Gain" && t.color.a > 0.01f)
            .OrderBy(t => t.rectTransform.anchoredPosition.y).Select(t => t.text).ToArray();
        void Gives(string what, Action how, params string[] shown)
        {
            Wait(1.5f);
            Expect(Gains().Length == 0, "the last points are gone from the screen");
            how();
            Wait(0.5f);
            Expect(Gains().SequenceEqual(shown), $"{what}: {string.Join(" ", Gains())}");
        }
        Gives("a hit", () => p.Earn(Pay.Hit), "+10");
        Gives("a kill", () => game.Killed(false, false), "+60");
        Gives("a head", () => game.Killed(true, false), "+100");
        Gives("the knife", () => game.Killed(false, true), "+130");
        Gives("the knife at a friend's house", () => { p.Earn(Pay.Hit); game.Killed(false, true, Pay.Hit); }, "+130");
        Gives("three bullets", () => { p.Earn(Pay.Hit); Wait(0.1f); p.Earn(Pay.Hit); Wait(0.1f); game.Killed(false, false); }, "+60", "+10", "+10");
        Gives("eight at once", () => { for (var i = 0; i < 8; i++) p.Earn(Pay.Hit); }, "+10", "+10", "+10", "+10", "+10", "+10");
        Gives("shopping", () => p.Spend(100));
        var said = UnityEngine.Object.FindObjectsByType<Text>(FindObjectsInactive.Exclude).Select(t => t.text ?? "").ToArray();
        Expect(said.Any(t => t == $"{p.vitals.health:0} / {p.vitals.Most:0}"), "your health in numbers");
        Expect(!said.Any(t => t.Contains("Best")), "no best round while you play");

        // Big Weld's fire: it burns you, not somebody at his side or behind a wall
        var god = p.vitals.god;
        p.vitals.god = false;
        game.Rounds.hold = true;
        (float health, float armor) Now() => (p.vitals.health, p.vitals.armor);
        void Fresh(Vector3 at)
        {
            foreach (var z in Zombie.All.ToArray())
                z.Vanish();
            Wait(0.1f);
            game.Make("boss", Vector3.zero);
            game.Boss.transform.rotation = Quaternion.identity;
            p.vitals.god = true;
            p.move.Teleport(at, 180f);
            Until("he lights his torch", () => game.Boss.Doing == "burn", 40f);
            p.vitals.god = false;
            p.vitals.health = 100f;
            p.vitals.armor = 0f;
        }
        Fresh(new Vector3(0, 0.1f, 5f));
        Wait(0.8f);
        Expect(Now().health > 99f, "you have a moment to get away");
        Until("the fire burns you", () => Now().health < 99f, 1.5f);
        Expect(Mathf.Abs(Now().health - 85f) < 3f, $"a bit at a time: {Now()}");
        Until("it stops", () => game.Boss.Doing != "burn", 4f);
        Console.WriteLine($"standing still in the fire: {100f - p.vitals.health:0} damage");
        Expect(Now().health < 50f, "standing still is a bad idea");
        Fresh(new Vector3(0, 0.1f, 4f));
        Until("fire", () => game.Boss.Burning && UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude).Any(l => l.name == "Fire light" && l.enabled), 2f);
        Until("he's done burning", () =>
        {
            var c = game.Boss.transform.position;       // running around him
            var ahead = Mathf.Atan2(p.transform.position.x - c.x, p.transform.position.z - c.z) * Mathf.Rad2Deg;
            p.move.Teleport(c + Quaternion.Euler(0, ahead + 5f / 3.5f * Mathf.Rad2Deg / 60f, 0) * Vector3.forward * 3.5f + Vector3.up * 0.1f, 0f);
            return game.Boss.Doing != "burn";
        }, 5f);
        Console.WriteLine($"running around him: {100f - p.vitals.health:0} damage");
        Expect(p.vitals.health > 60f, "you can run around him");
        // behind a wall
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.localScale = new Vector3(6f, 4f, 0.3f);
        wall.transform.position = new Vector3(0, -50f, 0);
        Fresh(new Vector3(0, 0.1f, 5f));
        wall.transform.position = Vector3.Lerp(game.Boss.transform.position, p.transform.position, 0.6f) + Vector3.up * 2f;
        Until("he's done burning", () => game.Boss.Doing != "burn", 5f);
        Expect(p.vitals.health > 99f, $"fire doesn't go through walls: {p.vitals.health}");
        UnityEngine.Object.Destroy(wall);
        p.vitals.god = god;
        game.Rounds.hold = false;
        foreach (var z in Zombie.All.ToArray())
            z.Vanish();
        Expect(!UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude).Any(l => l.name == "Fire light" && l.enabled), "no fire without him");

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
            Until($"the {kind} is gone", () => !z, 9f);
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
        float Beside() => Vector3.Dot(Camera.main.transform.position - p.view.transform.position, p.view.transform.right);
        var upright = p.view.transform.up;
        var right = Beside();
        Expect(right > 0.3f, "over your right shoulder");
        Press(Key.Y);
        Wait(0.05f);
        Expect(Mathf.Abs(Beside()) < right - 0.05f, "Y: the camera slides across, it doesn't jump");
        Wait(0.5f);
        Expect(Mathf.Abs(Beside() + right) < 0.02f, "and ends just as far over your left shoulder");
        Expect(Vector3.Angle(upright, p.view.transform.up) < 0.01f && Mathf.Abs(Vector3.Dot(Camera.main.transform.up, p.view.transform.right)) < 0.01f, "nothing leans: your eyes and the camera stay upright");
        var look = p.view.transform;
        var aimed = look.position + look.forward * (Physics.Raycast(look.position, look.forward, out var lookHit, 250f, Layers.Shootable) ? Mathf.Max(lookHit.distance, 1f) : 250f);
        Expect(Vector3.Angle(Camera.main.transform.forward, aimed - Camera.main.transform.position) < 0.1f, "the camera still looks where your eyes look");
        game.FromBehind = false;
        Wait(0.1f);
        game.FromBehind = true;
        Wait(0.1f);
        Expect(Mathf.Abs(Beside() + right) < 0.02f, "the shoulder is remembered when you turn third person on again");
        Press(Key.Y);
        Wait(0.5f);
        Expect(Mathf.Abs(Beside() - right) < 0.02f, "Y again: back over the right shoulder");
        // hands up, seen from behind: the soldier you watch puts them up too
        p.guns.stowed = p.guns.handsUp = true;
        Wait(SurrenderMoves.Up + 0.6f);
        var seen = SoldierLooks.Bones(Only<ThirdPerson>().Me.Model);
        foreach (var side in new[] { ".L", ".R" })
            // beside the head: the wrist about as high as where the head starts (the base bodies' is right at it), the fingers well above
            Expect(seen["wrist" + side].position.y > seen["head"].position.y - 0.05f && seen["finger3-3" + side].position.y > seen["head"].position.y + 0.08f,
                $"from behind: your {side} hand is up beside your head");
        p.guns.stowed = p.guns.handsUp = false;
        Wait(SurrenderMoves.Back + 0.6f);
        foreach (var side in new[] { ".L", ".R" })
            Expect(seen["wrist" + side].position.y < seen["head"].position.y - 0.1f, $"from behind: your {side} hand is back on the gun");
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
