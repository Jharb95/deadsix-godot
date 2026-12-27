// Rag dolls with real physics: PhysX, which Unity uses too, in a program of its own (dolls.mjs). Only bodies under a RagDoll.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using DeadSix;
using UnityEngine;
using UnityEngine.InputSystem;

static class RealDolls
{
    static Process engine;
    static int last;
    static readonly Dictionary<int, Rigidbody> all = new Dictionary<int, Rigidbody>();
    static readonly HashSet<Collider> world = new HashSet<Collider>();
    static readonly HashSet<Joint> joints = new HashSet<Joint>();

    /// <summary>modules: a node_modules folder with physx-js-webidl in it.</summary>
    public static void Start(string modules)
    {
        engine = Process.Start(new ProcessStartInfo("node", new[] { Environment.GetEnvironmentVariable("DEADSIX_TOOLS") + "/dolls.mjs", Path.GetFullPath(modules) }) { RedirectStandardInput = true, RedirectStandardOutput = true });
        Physics.DollStep = Step;
    }

    public static void Stop() { engine.StandardInput.Close(); engine.WaitForExit(); }

    static float[] A(Vector3 v) => new[] { v.x, v.y, v.z };
    static float[] Pose(Vector3 p, Quaternion q) { q = q.normalized; return new[] { p.x, p.y, p.z, q.x, q.y, q.z, q.w }; }
    static float[] Points(MeshCollider c, Vector3 size) => c.sharedMesh.vertices.Distinct().SelectMany(p => A(Vector3.Scale(p, size))).ToArray();

    static object Shape(MeshCollider c, Rigidbody on)
    {
        var turn = Quaternion.Inverse(on.rotation);
        return new { points = Points(c, c.transform.lossyScale), at = Pose(turn * (c.transform.position - on.position), turn * c.transform.rotation) };
    }

    static object Made(Joint j)
    {
        var axis = j.axis.normalized;
        var side = j is CharacterJoint c ? Vector3.ProjectOnPlane(c.swingAxis, axis).normalized : Vector3.Cross(axis, Mathf.Abs(axis.x) < 0.7f ? Vector3.right : Vector3.up).normalized;
        var frame = Quaternion.LookRotation(Vector3.Cross(axis, side), side);
        var size = j.connectedBody.transform.lossyScale;
        return new
        {
            on = j.GetComponent<Rigidbody>().held, to = j.connectedBody.held, here = Pose(Vector3.Scale(j.anchor, j.transform.lossyScale), frame), there = Pose(Vector3.Scale(j.there, size), j.turned * frame),
            hinge = j is HingeJoint h ? h.limits.max * Mathf.Deg2Rad : 0f,
            twist = (j as CharacterJoint)?.highTwistLimit.limit * Mathf.Deg2Rad, swing = (j as CharacterJoint)?.swing1Limit.limit * Mathf.Deg2Rad,
        };
    }

    static void Step(float dt)
    {
        var fresh = new List<object>();
        var near = new List<object>();
        var bodies = UnityEngine.Object.FindObjectsByType<RagDoll>(FindObjectsInactive.Exclude).SelectMany(d => d.GetComponentsInChildren<Rigidbody>()).Where(b => !b.isKinematic).Distinct().ToArray();
        foreach (var b in bodies.Where(b => b.held == 0))
        {
            b.held = ++last;
            all[last] = b;
            b.told = true;
            var shapes = b.GetComponentsInChildren<MeshCollider>().Where(c => c.enabled && c.gameObject.layer == Layers.Loose && c.GetComponentInParent<Rigidbody>() == b).Select(c => Shape(c, b)).ToArray();
            fresh.Add(new { id = last, at = Pose(b.position, b.rotation), shapes, b.mass, rounds = b.solverIterations, most = b.maxAngularVelocity, ahead = b.collisionDetectionMode == CollisionDetectionMode.ContinuousSpeculative });
            foreach (var c in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude))
                if (c.enabled && !c.isTrigger && c.gameObject.layer == 0 && (c.bounds.center - b.position).magnitude < c.bounds.extents.x + 5f && world.Add(c))
                    if (c is BoxCollider x)
                        near.Add(new { at = Pose(x.transform.position, x.transform.rotation), box = A(Vector3.Scale(x.size, x.transform.lossyScale) * 0.5f).Select(MathF.Abs), off = Pose(Vector3.Scale(x.center, x.transform.lossyScale), Quaternion.identity) });
                    else if (c is MeshCollider { convex: true } m)
                        near.Add(new { at = Pose(m.transform.position, m.transform.rotation), points = Points(m, m.transform.lossyScale) });
        }
        var gone = all.Where(b => !b.Value || b.Value.isKinematic).Select(b => b.Key).ToArray();
        foreach (var id in gone)
        {
            if (all[id])
                all[id].held = 0;
            all.Remove(id);
        }
        engine.StandardInput.WriteLine(JsonSerializer.Serialize(new
        {
            dt, gone, fresh, world = near,
            joints = bodies.SelectMany(b => b.GetComponents<Joint>()).Where(joints.Add).Select(Made).ToArray(),
            now = all.Select(x => new
            {
                id = x.Key, slow = x.Value.linearDamping, stiff = x.Value.angularDamping, v = x.Value.told ? A(x.Value.linearVelocity) : null, w = A(x.Value.angularVelocity),
                pushes = x.Value.pushes.Select(p => new { f = A(p.f), at = p.at is Vector3 at ? A(at) : null, p.turn, how = (int)p.how }).ToArray(),
            }).ToArray(),
        }));
        foreach (var said in JsonDocument.Parse(engine.StandardOutput.ReadLine() ?? throw new Exception("The physics stopped")).RootElement.EnumerateArray())
        {
            float[] N(string what) => said.GetProperty(what).EnumerateArray().Select(n => n.GetSingle()).ToArray();
            var b = all[said.GetProperty("id").GetInt32()];
            float[] at = N("at"), v = N("v"), w = N("w"), com = N("com");
            b.position = new Vector3(at[0], at[1], at[2]);
            b.rotation = new Quaternion(at[3], at[4], at[5], at[6]);
            b.centerOfMass = new Vector3(com[0], com[1], com[2]);
            b.pushes.Clear();
            b.Now(new Vector3(v[0], v[1], v[2]), new Vector3(w[0], w[1], w[2]), said.GetProperty("sleeps").GetBoolean());
        }
    }
}

static partial class Program
{
    /// <summary>How zombies fall, with real physics. modules: a node_modules folder with physx-js-webidl. folder: for pictures of it.</summary>
    static void Dolls(string modules, string folder)
    {
        RealDolls.Start(modules);
        UnityEngine.Animations.AnimationMixerPlayable.Moves = true;
        var game = QuietDowntown();
        var you = Only<Player>();
        Dictionary<string, Transform> b = null;
        Vector3 at = default;
        Zombie Fresh(string kind)
        {
            foreach (var old in UnityEngine.Object.FindObjectsByType<Zombie>(FindObjectsInactive.Exclude))
                old.Vanish();
            Wait(0.1f);
            game.Make(kind, Vector3.zero);
            var z = Zombie.All[^1];
            Until("it's up", () => z.OutOfGround);
            Wait(1f);
            at = z.Feet;
            b = z.GetComponentsInChildren<Transform>().GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            return z;
        }
        void Film(string name, int i)
        {
            if (folder != null && i is 0 or 2 or 4 or 6 or 8 or 10 or 14 or 20 or 30 or 45)
                Picture.Write($"{folder}/{name}-{i:00}.json", at + new Vector3(4.4f, 1.6f, -0.2f), at + new Vector3(0, 0.6f, -1f), 45f);
        }
        float Fastest(Zombie z) => z.GetComponentsInChildren<Rigidbody>().Where(r => !r.isKinematic).Select(r => r.linearVelocity.magnitude).DefaultIfEmpty().Max();
        // the zombie faces you and you shoot along this
        var from = Vector3.back;
        var slid = new Dictionary<string, float>();
        foreach (var (kind, name, damage, bullets, limb, way) in new[] { ("walker", "pistol", 32f, 1, Limb.None, from), ("walker", "ak", 34f, 1, Limb.None, from), ("walker", "shotgun", 20f, 10, Limb.None, from), ("walker", "barrett", 160f, 1, Limb.None, from),
            ("walker", "head", 480f, 1, Limb.Head, from), ("runner", "leg", 34f, 1, Limb.LegL, from), ("walker", "behind", 34f, 1, Limb.None, Vector3.forward), ("walker", "side", 160f, 1, Limb.None, Vector3.right), ("brute", "ak", 34f, 1, Limb.None, from),
            ("boss", "barrett", 160f, 1, Limb.None, from), ("walker", "nuke", 1e9f, 1, Limb.None, from) })
        {
            var z = Fresh(kind);
            while (z.Alive)
                z.TakeHit(damage, limb == Limb.Head, limb == Limb.Head ? b["head"].position : limb == Limb.LegL ? b["lowerleg01.L"].position : at + Vector3.up * 1.25f, way, false, limb);
            var doll = z.GetComponentInChildren<RagDoll>();
            for (var i = 1; i < bullets; i++)
                doll.Hit(at + Vector3.up * (0.9f + 0.06f * i), way, damage);
            var top = Fastest(z);
            Wait(0.0001f);
            var start = string.Join(" ", new[] { "root", "spine04", "spine02", "neck02" }.Select(n => $"{b[n].GetComponent<Rigidbody>()?.linearVelocity.z:0.0}"));
            var said = $"{kind,-7}{name,-8} ";
            for (var i = 0; i <= 45; i++)
            {
                Film($"{kind}-{name}", i);
                if (i is 2 or 4 or 6 or 10 or 20 or 45)
                    said += $"| {i / 10f:0.0}s hip {b["root"].position.y - at.y:0.00} head {b["head"].position.y - at.y:0.00} ";
                top = Mathf.Max(top, Fastest(z));
                if (i == 20)
                {
                    var up = Vector3.Cross(b["upperarm01.L"].position - b["upperarm01.R"].position, b["spine02"].position - b["root"].position).normalized.y;
                    said += $"back {Mathf.Abs(up):0.0} ";
                    Expect(b["root"].position.y - at.y < 0.35f * z.transform.GetChild(0).localScale.y && b["spine02"].position.y - at.y < 0.6f, $"{kind} {name} lies on the ground");
                    Expect(b["spine02"].position.z < b["root"].position.z + 0.15f || way != from, $"{kind} {name} fell backwards");
                }
                Wait(0.1f);
            }
            var far = b["root"].position - at;
            slid[kind + name] = new Vector2(far.x, far.z).magnitude;
            Expect(top < 14f && slid[kind + name] < 4f && far.y > -0.2f, $"{kind} {name} doesn't fly off: {top:0.0} m/s, {far}");
            Console.WriteLine($"{said}| start {start} | fastest {top:0.0} m/s, moved {far.x:0.0} {far.z:0.0}");
        }
        Expect(slid["walkershotgun"] > slid["walkerpistol"] + 0.2f, "a shotgun throws it further than a pistol");

        // bodies on the ground, shot with a real gun
        var dead = Fresh("walker");
        dead.TakeHit(1e6f, false, at + Vector3.up * 1.25f, from);
        Wait(2f);
        Expect(Fastest(dead) < 0.1f, $"it lies still: {Fastest(dead)}");
        var lay = new Dictionary<Rigidbody, Vector3>();
        void Lies() { lay.Clear(); foreach (var r in dead.GetComponentsInChildren<Rigidbody>()) lay[r] = r.position; }
        string Moved() => string.Join(", ", lay.OrderByDescending(x => (x.Key.position - x.Value).magnitude).Take(3).Select(x => $"{x.Key.name} {(x.Key.position - x.Value).magnitude:0.00} m"));
        Lies();
        you.move.Teleport(at + new Vector3(0, 0.1f, 2.5f), 180f);
        Wait(0.2f);
        void Aim()
        {
            var to = b["spine02"].position - you.head.position;
            you.move.yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            you.move.pitch = Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
        }
        var most = 0f;
        for (var i = 0; i < 30; i++)
        {
            Aim();
            Mouse.current.rightButton.Set(true);
            Mouse.current.leftButton.Set(i > 8 && i % 6 < 2);
            Film("shot", i);
            Wait(0.05f);
            most = Mathf.Max(most, Fastest(dead));
        }
        Mouse.current.leftButton.Set(false);
        Mouse.current.rightButton.Set(false);
        Console.WriteLine($"shot on the ground: up to {most:0.0} m/s, {Moved()}");
        Expect(most is > 0.4f and < 8f, "bullets move a body on the ground");
        Until("the body is gone", () => !dead, 8f);

        // and walked through
        dead = Fresh("walker");
        dead.TakeHit(1e6f, false, at + Vector3.up * 1.25f, from);
        Wait(2f);
        Lies();
        you.move.Teleport(b["foot.L"].position + new Vector3(0, 0.1f, 1f), 180f);
        most = 0f;
        Keyboard.current.wKey.Set(true);
        for (var i = 0; i < 25; i++)
        {
            Wait(0.05f);
            most = Mathf.Max(most, Fastest(dead));
        }
        Keyboard.current.wKey.Set(false);
        Console.WriteLine($"walked through: up to {most:0.0} m/s, {Moved()}");
        Expect(most is > 0.2f and < 5f, "your feet move a body on the ground");
        RealDolls.Stop();
    }
}
