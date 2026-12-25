using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace DeadSix
{
    /// <summary>
    /// What zombies sometimes leave behind: Max Ammo, Double Points, Instant Kill and the Nuke. The Welder always leaves a
    /// Max Ammo and a free perk. When something drops, and what, is decided in Rules/Drops.cs.
    /// </summary>
    public class PowerUps
    {
        const float NukeSpeed = 16f, NukeLongest = 2f;          // the blast rolls outwards this fast, and has reached everyone after this long
        const float NukeBreak = 4f;                             // no new zombies come for this many seconds

        readonly Player player;
        readonly Rounds rounds;
        readonly Drops drops = new Drops(new System.Random());
        readonly List<PowerUp> waiting = new List<PowerUp>();
        readonly Dictionary<string, float> left = new Dictionary<string, float>();
        readonly List<(Zombie who, float when, Vector3 from)> doomed = new List<(Zombie, float, Vector3)>();
        bool blasting;
        public bool follow;                                     // online, for guests: the host decides what drops and who takes it
        public bool nothingDrops;                               // for testing

        /// <summary>The ones lying around.</summary>
        public IReadOnlyList<PowerUp> Waiting => waiting;

        public event Action<PowerUp> Dropped;
        /// <summary>One is gone: did somebody take it?</summary>
        public event Action<PowerUp, bool> Went;
        /// <summary>Somebody walked over one: what kind.</summary>
        public event Action<string> Taken;

        public PowerUps(Player player, Rounds rounds)
        {
            this.player = player;
            this.rounds = rounds;
        }

        /// <summary>Seconds of double points or instant kill left, or 0.</summary>
        public float Left(string kind) => left.TryGetValue(kind, out var s) ? s : 0f;

        /// <summary>What this many points from a zombie are worth right now.</summary>
        public int Earned(int points) => Left("double") > 0f ? points * 2 : points;

        public void NewRound() => drops.NewRound();

        public void ZombieDied(Zombie z)
        {
            if (follow || blasting || nothingDrops)
                return;                                 // the ones a Nuke kills leave nothing
            if (z.IsBoss)
            {
                var spot = Reachable(z.Feet) ?? player.transform.position;
                var side = Quaternion.Euler(0, Random.value * 360f, 0) * Vector3.right * 0.8f;
                Drop("ammo", Reachable(spot + side) ?? spot, Drops.BossStays);
                Drop("perk", Reachable(spot - side) ?? spot, Drops.BossStays);
                return;
            }
            if (Reachable(z.Feet) is Vector3 at && drops.Died() is string kind)
                Drop(kind, at, Drops.Stays);
        }

        /// <summary>The ground nearest to `at`, or nothing if you can't walk there.</summary>
        Vector3? Reachable(Vector3 at)
        {
            var way = new NavMeshPath();
            if (!NavMesh.SamplePosition(at, out var there, 2f, NavMesh.AllAreas) ||
                !NavMesh.SamplePosition(player.transform.position, out var here, 3f, NavMesh.AllAreas) ||
                !NavMesh.CalculatePath(here.position, there.position, NavMesh.AllAreas, way) || way.status != NavMeshPathStatus.PathComplete)
                return null;
            var top = there.position + Vector3.up * 0.8f;
            return Physics.Raycast(top, Vector3.down, out var ground, 2f, 1 << Layers.World) ? ground.point : there.position;
        }

        int lastId;

        public void Drop(string kind, Vector3 at, float stays) => Drop(++lastId, kind, at, stays);

        public void Drop(int id, string kind, Vector3 at, float stays)
        {
            var p = PowerUp.Make(kind, at, stays);
            p.id = id;
            waiting.Add(p);
            Dropped?.Invoke(p);
        }

        /// <summary>For guests: the host says this one is gone.</summary>
        public void Go(int id, bool taken)
        {
            var p = waiting.Find(x => x.id == id);
            if (p)
                Go(p, taken);
        }

        void Go(PowerUp p, bool taken)
        {
            waiting.Remove(p);
            Went?.Invoke(p, taken);
            if (taken)
                Use(p.kind, p.transform.position);
            p.Go(taken);
        }

        static bool Reaches(IPrey who, PowerUp p)
        {
            var to = who.Feet - p.transform.position;
            return who.Up && !(who is Mate) && Mathf.Abs(to.y) < 1.8f && new Vector2(to.x, to.z).magnitude < PowerUp.Reach;
        }

        public void Tick(float dt)
        {
            foreach (var kind in Drops.Kinds)
                if (left.TryGetValue(kind, out var s))
                {
                    var now = s - dt;
                    if (now <= 0f)
                    {
                        left.Remove(kind);
                        Sfx.Play("power_end", -8f);
                        continue;
                    }
                    if (Mathf.CeilToInt(now) < Mathf.CeilToInt(s) && s <= 6f)
                        Sfx.Play("power_tick", -10f);
                    left[kind] = now;
                }
            Zombie.anyHitKills = Left("skull") > 0f;

            for (var i = follow ? -1 : waiting.Count - 1; i >= 0; i--)
            {
                var p = waiting[i];
                var taken = Prey.All.Exists(who => Reaches(who, p));
                if (taken || p.left <= 0f)
                    Go(p, taken);
            }

            for (var i = doomed.Count - 1; i >= 0; i--)
            {
                var (who, when, from) = doomed[i];
                when -= dt;
                doomed[i] = (who, when, from);
                if (when > 0f)
                    continue;
                doomed.RemoveAt(i);
                if (!who || !who.Alive)
                    continue;
                var away = who.Feet - from;
                away.y = 0f;
                blasting = true;
                if (who is Boss boss)
                    boss.TakeNuke();
                else
                    who.TakeHit(1e9f, false, who.Feet + Vector3.up * 1.1f, away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward);
                blasting = false;
            }
        }

        void Use(string kind, Vector3 at)
        {
            Sfx.Play("power_" + kind, -3f);
            Taken?.Invoke(kind);
            switch (kind)
            {
                case "ammo":
                    player.guns.FillAll();
                    break;
                case "nuke":
                    Fx.Blast(at, NukeSpeed * NukeLongest, NukeLongest);
                    player.guns.Shake(1.5f, 0f);
                    player.Earn(Earned(Pay.Nuke));
                    rounds.Pause(NukeBreak);
                    foreach (var z in Zombie.All)
                        if (z.Alive && !z.Puppet)
                            doomed.Add((z, Mathf.Min(Vector3.Distance(z.Feet, at) / NukeSpeed, NukeLongest), at));
                    break;
                case "perk":
                    var lacks = Array.FindAll(Perks.All, p => !player.vitals.Has(p.id) && !player.guns.left.Holds(p.id));
                    if (lacks.Length == 0)
                        player.Earn(Pay.AllPerks);
                    else
                        player.GivePerk(lacks[Random.Range(0, lacks.Length)].id);
                    break;
                default:
                    left[kind] = Drops.Lasts;
                    break;
            }
        }
    }

    /// <summary>One power-up waiting to be picked up: a gold model floating and turning in a green glow.</summary>
    public class PowerUp : MonoBehaviour
    {
        public const float Reach = 1.3f;                // how close you have to walk, in metres
        const float Height = 0.95f, Blink = 8f, Halo = 1.25f;

        public string kind;
        public int id;
        public float left;                              // seconds until it's gone
        Transform model;
        MeshRenderer glow;
        Light lamp;
        float age, turn;

        public static PowerUp Make(string kind, Vector3 at, float stays)
        {
            var p = new GameObject("Power-up " + kind).AddComponent<PowerUp>();
            p.transform.position = at;
            p.kind = kind;
            p.left = stays;
            p.turn = Random.value * 360f;
            p.model = Instantiate(Resources.Load<GameObject>("Things/drop_" + kind), p.transform, false).transform;
            var gold = Looks.Solid(new Color(1f, 0.72f, 0.25f), 1f, 0.72f);
            foreach (var r in p.model.GetComponentsInChildren<Renderer>())
                r.sharedMaterial = gold;
            p.glow = Looks.Quad("Glow", Looks.Glow(new Color(0.35f, 1.3f, 0.15f, 0.55f)), p.transform);
            p.glow.transform.localPosition = Vector3.up * Height;
            p.lamp = new GameObject("Light").AddComponent<Light>();
            p.lamp.transform.SetParent(p.transform, false);
            p.lamp.transform.localPosition = Vector3.up * Height;
            p.lamp.type = LightType.Point;
            p.lamp.color = new Color(0.4f, 1f, 0.2f);
            p.lamp.range = 4.5f;
            p.lamp.shadows = LightShadows.None;
            Sfx.Loop(p.gameObject, "power_hum", -8f, 3f, 22f);
            Sfx.PlayAt("power_drop", at + Vector3.up * Height, 0f);
            p.Update();
            return p;
        }

        void Update()
        {
            var dt = Time.deltaTime;
            age += dt;
            left -= dt;
            // it doesn't turn evenly: it drifts, hangs for a moment and swings on, tipping as it goes
            turn += dt * (1.7f + 1.5f * Mathf.Sin(age * 1.9f)) * Mathf.Rad2Deg;
            var pop = Mathf.Max(0.01f, 1f - Mathf.Pow(1f - Mathf.Clamp01(age / 0.35f), 3f));
            model.localPosition = Vector3.up * (Height + Mathf.Sin(age * 1.6f) * 0.05f);
            model.localRotation = Quaternion.Euler(Mathf.Sin(age * 1.3f) * 14f, turn, Mathf.Sin(age * 0.9f + 1f) * 9f);
            model.localScale = Vector3.one * pop;
            var burst = 1f + 1.2f * Mathf.Exp(-age * 5f);           // bright as it appears
            glow.transform.localScale = Vector3.one * (Halo * pop * burst);
            if (Camera.main)
                glow.transform.rotation = Camera.main.transform.rotation;
            var seen = left > Blink || Mathf.Repeat(left * Mathf.Lerp(5.5f, 1.6f, left / Blink), 1f) > 0.4f;
            model.gameObject.SetActive(seen);
            glow.enabled = seen;
            lamp.intensity = (1.5f + 0.25f * Mathf.Sin(age * 7f)) * burst * (seen ? 1f : 0.15f);
        }

        public void Go(bool taken)
        {
            if (taken)
                Fx.PowerBurst(transform.position + Vector3.up * Height);
            Destroy(gameObject);
        }
    }
}
