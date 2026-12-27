// Limbs that are shot off: every one, of every zombie and both soldiers. And pictures of them.
using System;
using System.Collections.Generic;
using System.Linq;
using DeadSix;
using UnityEngine;
using UnityEngine.InputSystem;

static partial class Program
{
    static readonly Limb[] AllLimbs = Enum.GetValues<Limb>().Where(l => l != Limb.None).ToArray();

    static ZombiesGame QuietDowntown()
    {
        UnityEngine.SceneManagement.SceneManager.LoadScene("Downtown");
        Until("zombies mode starts", () => Controls.enabled && Only<Player>());
        var game = Only<ZombiesGame>();
        game.Rounds.hold = true;
        var p = Only<Player>();
        p.vitals.god = true;
        p.move.Teleport(new Vector3(0, 0.1f, 6f), 180f);
        return game;
    }

    /// <summary>What the body and the limb must have between them. Returns the limb.</summary>
    static Severed CameOff(string who, Limb limb, Transform body)
    {
        Wait(0.02f);
        var all = UnityEngine.Object.FindObjectsByType<Severed>(FindObjectsInactive.Exclude);
        Expect(all.Length == 1 && all[0].limb == limb, $"{who} loses {limb}: {string.Join(", ", all.Select(x => x.limb))}");
        if (all.Length != 1)
            return null;
        var off = all[0];
        string[] Names(Transform of) => of.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => r.enabled).Select(r => r.name[..r.name.IndexOf('_')]).Distinct().OrderBy(x => x).ToArray();
        string[] on = Names(body), gone = Names(off.transform);
        var lost = Enumerable.Range(0, 10).Where(i => Limbs.Takes(limb, i)).ToArray();
        Expect(lost.Length == (limb is Limb.ArmL or Limb.ArmR or Limb.LegL or Limb.LegR ? 2 : 1), $"{limb} is {lost.Length} pieces");
        for (var i = 0; i < 10; i++)
        {
            Expect(on.Contains("part" + i) == !lost.Contains(i), $"{who} without {limb}: the body has {string.Join(" ", on)}");
            Expect(gone.Contains("part" + i) == lost.Contains(i), $"{who}'s {limb} has {string.Join(" ", gone)}");
        }
        Expect(on.Count(x => x.StartsWith("stump")) == 1 && on.Contains("stump" + (int)limb) && !on.Any(x => x.StartsWith("end")), $"one wound on the body: {string.Join(" ", on)}");
        Expect(gone.Count(x => x.StartsWith("end")) == 1 && gone.Contains("end" + (int)limb) && !gone.Any(x => x.StartsWith("stump")), $"one wound on the limb: {string.Join(" ", gone)}");
        foreach (var (root, r) in off.GetComponentsInChildren<SkinnedMeshRenderer>().Select(r => (off.transform, r)).Concat(body.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => r.enabled).Select(r => (body, r))))
            Expect(r.bones.All(b => b && b.IsChildOf(root)), $"{who} without {limb}: {r.name} follows the right bones");
        Expect(off.doll && off.doll.Main && off.GetComponentsInChildren<Rigidbody>().Length == (limb is Limb.LegL or Limb.LegR ? 3 : limb is Limb.ArmL or Limb.ArmR or Limb.ShinL or Limb.ShinR ? 2 : 1), $"{who}'s {limb} is a rag doll");
        Expect(off.transform.childCount > 0 && off.GetComponentsInChildren<Rigidbody>().All(b => b.isKinematic || !float.IsNaN(b.linearVelocity.x)), "it flies somewhere");
        return off;
    }

    static void LimbsOff()
    {
        // the pieces a bullet can hit know what they are
        Expect(Limbs.Of("head") == Limb.Head && Limbs.Of("upperarm02.L") == Limb.ArmL && Limbs.Of("wrist.R") == Limb.ForearmR && Limbs.Of("upperleg02.R") == Limb.LegR
            && Limbs.Of("foot.L") == Limb.ShinL && Limbs.Of("spine01") == Limb.None && Limbs.Of("root") == Limb.None, "bones and limbs");
        Vector3 x = Vector3.right;
        Expect(Limbs.At(Vector3.zero, 1.25f, x, false) == Limb.None && Limbs.At(Vector3.zero, 1.25f, x, true) == Limb.Head && Limbs.At(new Vector3(0.22f, 0.05f, 0), 1.25f, x, false) == Limb.ArmR
            && Limbs.At(new Vector3(-0.22f, -0.2f, 0), 1.25f, x, false) == Limb.ForearmL && Limbs.At(new Vector3(-0.1f, -0.5f, 0), 1.25f, x, false) == Limb.LegL && Limbs.At(new Vector3(0.1f, -0.95f, 0), 1.25f, x, false) == Limb.ShinR, "where bots hit");

        var game = QuietDowntown();
        Zombie Fresh(string kind)
        {
            foreach (var old in UnityEngine.Object.FindObjectsByType<Zombie>(FindObjectsInactive.Exclude))
                old.Vanish();
            Wait(0.1f);
            Expect(!Only<Severed>(), "no limb without its body");
            game.Make(kind, new Vector3(0, 0, 0));
            var z = Zombie.All[^1];
            Until($"the {kind} is up", () => z.OutOfGround);
            return z;
        }
        foreach (var kind in new[] { "walker", "runner", "brute", "boss" })
        {
            foreach (var limb in AllLimbs)
            {
                var z = Fresh(kind);
                for (var i = 0; i < 100 && z.Alive; i++)
                    z.TakeHit(1e6f, limb == Limb.Head, z.Feet + Vector3.up, Vector3.back, false, limb);
                CameOff(kind, limb, z.transform);
                Wait(0.3f);
            }
            var whole = Fresh(kind);
            for (var i = 0; i < 100 && whole.Alive; i++)
                whole.TakeHit(1e6f, false, whole.Feet + Vector3.up, Vector3.back);
            Expect(!whole.Alive && !Only<Severed>() && whole.GetComponentsInChildren<SkinnedMeshRenderer>().Any(r => r.enabled), $"a {kind} shot in the chest stays whole");
        }

        // only the last shot counts, and the limb goes when the body goes
        var last = Fresh("walker");
        last.TakeHit(1f, false, last.Feet + Vector3.up, Vector3.back, false, Limb.LegL);
        Expect(last.Alive && !Only<Severed>(), "a hit that doesn't kill takes nothing off");
        last.TakeHit(1e6f, false, last.Feet + Vector3.up, Vector3.back, false, Limb.ArmR);
        var arm = CameOff("walker", Limb.ArmR, last.transform);
        Wait(4.5f);
        Expect(last && arm, "both are still there after 4.5 s");
        var height = arm.transform.position.y;
        // without joints some parts keep falling here, and it waits for those a moment (up to 6.5 s)
        Until("it sinks together with the body", () => !last || !arm || arm.transform.position.y < height - 0.01f, 2.5f);
        Expect(last && arm, "both are still there while they sink");
        Until("the body is gone", () => !last, 5f);
        Wait(0.05f);
        Expect(!arm, "and so is the limb");

        // with a real bullet: aim at the arm
        var target = Fresh("walker");
        Zombie.frozen = true;
        var parts = target.GetComponentsInChildren<HitPart>();
        Expect(AllLimbs.All(l => parts.Any(h => h.limb == l)) && parts.Any(h => h.limb == Limb.None), "every limb can be hit, and the chest");
        var you = Only<Player>();
        var spot = parts.First(h => h.limb == Limb.ForearmL).GetComponent<Collider>().bounds.center;
        you.move.Teleport(spot + new Vector3(-0.9f, 0, 0) - Vector3.up * (spot.y - 0.1f), 90f);
        Wait(0.3f);
        for (var i = 0; i < 150 && target.Alive; i++)
        {
            spot = parts.First(h => h.limb == Limb.ForearmL).GetComponent<Collider>().bounds.center;
            var to = spot - you.head.position;
            you.move.yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            you.move.pitch = Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
            Mouse.current.rightButton.Set(true);
            Mouse.current.leftButton.Set(i > 10 && i % 4 < 2);
            Wait(0.1f);
        }
        Mouse.current.leftButton.Set(false);
        Mouse.current.rightButton.Set(false);
        Zombie.frozen = false;
        Expect(!target.Alive, "you shot it");
        CameOff("walker, with a real gun", target.Last.limb, target.transform);
        Console.WriteLine($"aimed at {Limb.ForearmL}, hit {target.Last.limb}");
        Expect(target.Last.limb is Limb.ForearmL or Limb.ArmL, "the arm you aimed at comes off");

        // the soldiers
        target.Vanish();
        Wait(0.05f);
        foreach (var look in new[] { "idf", "plo" })
            foreach (var limb in AllLimbs)
            {
                var s = SoldierFor(look, new Vector3(3, 0, 0));
                s.Fall(Vector3.back, limb == Limb.Head, limb);
                CameOff(look, limb, s.transform);
                Wait(0.2f);
                UnityEngine.Object.Destroy(s.gameObject);
                Wait(0.05f);
                Expect(!Only<Severed>(), "the limb goes with the soldier");
            }
    }

    static Soldier SoldierFor(string look, Vector3 at)
    {
        var s = Soldier.Make<Soldier>(0, look, look, false, at, 0f);
        Wait(0.1f);
        return s;
    }

    /// <summary>The moment it comes off, and lying on the ground. The rag dolls are laid down by hand, because there's no physics engine here.</summary>
    static void LimbsPictures(string folder)
    {
        UnityEngine.Animations.AnimationMixerPlayable.Moves = true;
        var game = QuietDowntown();
        void Scene(string name, Transform model, Action<Limb> kill, Limb limb)
        {
            var at = model.position;
            kill(limb);
            var off = Only<Severed>();
            foreach (var r in off.GetComponentsInChildren<SkinnedMeshRenderer>())
                r.enabled = !r.name.StartsWith("stump") && (!r.name.StartsWith("end") || r.name[3] - '0' == (int)limb);     // the rest is gone after this frame
            foreach (var d in UnityEngine.Object.FindObjectsByType<RagDoll>(FindObjectsInactive.Exclude))
                d.Freeze();
            var (cut, way) = (off.at, off.way);
            off.transform.position += way * 0.28f + Vector3.up * 0.05f;
            Picture.Write($"{folder}/{name}-off.json", at + new Vector3(limb is Limb.ArmL or Limb.LegL ? 1.3f : -1.3f, 1.5f, 2.4f), at + Vector3.up * 1.05f, 45f);
            // on the ground, next to the body
            off.transform.rotation = Quaternion.FromToRotation(way, new Vector3(0.7f, -0.05f, -0.7f).normalized) * off.transform.rotation;
            var middle = off.doll.Main ? off.doll.Main.position : off.transform.position;
            off.transform.position += at + new Vector3(0.7f, 0.09f, 0.8f) - middle;
            model.rotation = Quaternion.AngleAxis(-90f, model.right) * model.rotation;
            model.position = at + new Vector3(0, 0.16f, 0.9f);
            Picture.Write($"{folder}/{name}-ground.json", at + new Vector3(1.75f, 1.0f, 1.75f), at + new Vector3(0.65f, 0.1f, 0.5f), 45f);
        }
        foreach (var (look, limb) in new[] { ("idf", Limb.ArmL), ("plo", Limb.LegR) })
        {
            var s = SoldierFor(look, new Vector3(0, 0, 0));
            Scene($"{look}-{limb}", s.transform, l => s.Fall(Vector3.back, false, l), limb);
            UnityEngine.Object.Destroy(s.gameObject);
            Wait(0.1f);
        }
        foreach (var (kind, limb) in new[] { ("walker", Limb.ArmL), ("brute", Limb.ForearmR), ("runner", Limb.LegL), ("walker", Limb.Head), ("boss", Limb.ArmR) })
        {
            foreach (var old in UnityEngine.Object.FindObjectsByType<Zombie>(FindObjectsInactive.Exclude))
                old.Vanish();
            Wait(0.1f);
            game.Make(kind, new Vector3(0, 0, 0));
            var z = Zombie.All[^1];
            Until("it's up", () => z.OutOfGround);
            Wait(1f);
            Scene($"{kind}-{limb}", z.transform, l => { for (var i = 0; i < 100 && z.Alive; i++) z.TakeHit(1e6f, l == Limb.Head, z.Feet + Vector3.up, Vector3.back, false, l); }, limb);
        }
    }
}
