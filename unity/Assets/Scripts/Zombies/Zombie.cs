using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace DeadSix
{
    /// <summary>
    /// One zombie. Rises out of the ground, finds its way to the player, swings up close. Ported from the Godot
    /// version's zombie.gd with the same numbers. Still to come from there: the rag doll, the moving jaw, the head
    /// twitches and the swinging hair and shirts.
    /// </summary>
    public class Zombie : MonoBehaviour
    {
        const float Health = 150f;
        const float AttackRange = 1.35f;        // it starts a swing from here
        const float HitRange = 1.75f;           // and hits if you're still this close
        const float ArmsLength = 1.05f;         // it comes no closer than this, so you can see the swing coming
        const float Damage = 40f;
        const float AttackEvery = 1.4f;         // seconds from the start of one swing to the next
        const float RiseTime = 1.3f;
        // for walking zombies, and for running ones
        static readonly float[] swipeHits = { 0.32f, 0.26f };       // seconds into the swing when the hand reaches you
        static readonly float[] swipeEnds = { 0.8f, 0.7f };         // when it can walk again
        static readonly string[] swipes = { "Swipe_R", "Swipe_L", "Swipe_Both" };

        // Zombies take turns groaning, so a crowd doesn't turn into a wall of sound: this is when the next one may.
        static float nextVoice;

        public bool Alive { get; private set; } = true;
        public event Action<Zombie> Gone;

        ZombieKind kind;
        Player target;
        float health, speed, scale;
        bool runs;

        Transform model;
        ClipPlayer clips;
        NavMeshAgent agent;
        CapsuleCollider body;
        readonly List<Collider> shapes = new List<Collider>();
        ZombieFile.Gait gait;
        float rising = 1f, attack = -1f, attackWait, stagger, groan, repath, stepWas = -1f, deadFor, pace;
        int swipe, snarl, foot;

        public static Zombie Spawn(string kind, Vector3 at, Player target, bool runs)
        {
            var go = new GameObject("Zombie " + kind) { layer = Layers.Body };
            var to = target.transform.position - at;
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(new Vector3(to.x, 0, to.z)));
            var z = go.AddComponent<Zombie>();
            z.Build(ZombieKind.Get(kind), target, runs);
            return z;
        }

        void Build(ZombieKind kind, Player target, bool runs)
        {
            this.kind = kind;
            this.target = target;
            this.runs = runs;
            health = Health * kind.health;
            speed = (runs ? Random.Range(3.3f, 4.2f) : Random.Range(0.9f, 1.35f)) * kind.pace;
            scale = kind.scale * Random.Range(0.95f, 1.06f);

            var instance = Instantiate(kind.model, transform, false);
            model = instance.transform;
            model.localScale = Vector3.one * scale;
            if (!instance.TryGetComponent<Animator>(out var animator))
                animator = instance.AddComponent<Animator>();
            clips = new ClipPlayer(animator, kind.clips);

            // a bullet hits the shape of the body part itself, wherever the animation has put it
            var solid = gameObject.AddComponent<Rigidbody>();
            solid.isKinematic = true;
            var bones = new Dictionary<string, Transform>();
            foreach (var t in instance.GetComponentsInChildren<Transform>(true))
                bones[t.name] = t;
            for (var i = 0; i < kind.parts.Length; i++)
            {
                var go = new GameObject("Hit " + kind.parts[i].zone) { layer = Layers.Hit };
                go.transform.SetParent(bones[kind.parts[i].bone], false);
                var c = go.AddComponent<MeshCollider>();
                c.convex = true;
                c.sharedMesh = kind.shapes[i];
                shapes.Add(c);
                var part = go.AddComponent<HitPart>();
                part.zombie = this;
                part.head = kind.parts[i].zone == "head";
            }

            body = gameObject.AddComponent<CapsuleCollider>();
            body.radius = 0.32f;
            body.height = 1.75f;
            body.center = new Vector3(0, 0.875f, 0);
            body.enabled = false;               // not while it's still in the ground

            agent = gameObject.AddComponent<NavMeshAgent>();
            agent.radius = 0.4f;
            agent.height = 1.8f;
            agent.speed = speed;
            agent.acceleration = 30f;
            agent.stoppingDistance = ArmsLength;
            agent.updateRotation = false;
            agent.autoBraking = false;

            gait = PickGait();
            groan = Random.Range(1f, 6f);
            snarl = Random.Range(0, 3);
            model.localPosition = new Vector3(0, -1.9f, 0);
            clips.Play("Idle", 0f, 1f, true, false, Random.value);
            Sfx.PlayAt("dirt_rise", transform.position, -2f, Random.Range(0.85f, 1.1f));
            Fx.Dirt(transform.position);
        }

        void OnDestroy()
        {
            clips.Destroy();
            Gone?.Invoke(this);
        }

        /// <summary>This zombie's own walk (or run), out of the ones that suit its speed.</summary>
        ZombieFile.Gait PickGait()
        {
            var fits = new List<ZombieFile.Gait>();
            ZombieFile.Gait nearest = null;
            var off = float.MaxValue;
            foreach (var g in kind.gaits)
            {
                if (g.name.StartsWith("Run") != runs)
                    continue;
                var hurry = speed / (g.speed * scale);
                if (hurry > 0.7f && hurry < 1.45f)
                    fits.Add(g);
                if (Mathf.Abs(Mathf.Log(hurry)) >= off)
                    continue;
                off = Mathf.Abs(Mathf.Log(hurry));
                nearest = g;
            }
            return fits.Count > 0 ? fits[Random.Range(0, fits.Count)] : nearest;
        }

        void Update()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f)
                return;
            clips.Update(dt);
            if (!Alive)
            {
                LieDead(dt);
                return;
            }
            if (rising > 0f)
            {
                rising = Mathf.Max(0f, rising - dt / RiseTime);
                model.localPosition = new Vector3(0, -1.9f * rising * rising, 0);
                body.enabled = rising <= 0f;
                return;
            }
            groan -= dt;
            if (groan <= 0f)
                Speak();
            attackWait -= dt;
            stagger -= dt;

            var to = target.transform.position - transform.position;
            to.y = 0;
            var near = to.magnitude;
            if (attack >= 0f)
                Swing(dt, to, near);
            else if (target.alive && near < AttackRange && attackWait <= 0f && stagger <= 0f)
                StartSwing();
            else
                Walk(dt, to, near);
        }

        void Walk(float dt, Vector3 to, float near)
        {
            var go = target.alive && near > ArmsLength;
            agent.speed = speed * (stagger > 0f ? 0.25f : 1f);
            if (agent.isOnNavMesh)
            {
                agent.isStopped = !go;
                repath -= dt;
                if (go && repath <= 0f)
                {
                    repath = near < 15f ? 0.25f : 0.7f;
                    agent.SetDestination(target.transform.position);
                }
            }
            var going = agent.velocity;
            going.y = 0;
            Face(going.magnitude > 0.2f && near > 2f ? going : to, 7f * dt);
            if (stagger > 0f)
                return;                         // the flinch is still showing
            if (!go && going.magnitude < 0.2f)
            {
                if (!clips.Now.Contains("Swipe"))       // those already sway until the next swing
                    clips.Play("Idle", 0.25f, 1f, true);
                stepWas = -1f;
                return;
            }
            // the steps match how fast it's really moving, so the feet don't slide
            pace = Mathf.Lerp(pace, going.magnitude, Calc.Toward(8f, dt));
            clips.Play(gait.name, 0.25f, Mathf.Clamp(pace / (gait.speed * scale), 0.35f, 3f), true, false, Random.value);
            if (kind.name == "brute" || kind.name == "boss")
                HeavySteps();
        }

        /// <summary>A deep thud every time one of the brute's feet comes down.</summary>
        void HeavySteps()
        {
            var now = clips.Time;
            if (stepWas >= 0f)
                foreach (var at in gait.steps)
                    if (now >= stepWas ? at > stepWas && at <= now : at > stepWas || at <= now)
                    {
                        foot = (foot + Random.Range(1, 4)) % 4;         // never the same thud twice in a row
                        Sfx.PlayAt("brute_step" + (foot + 1), transform.position, runs ? 5f : 3f, Random.Range(0.92f, 1.05f));
                        break;
                    }
            stepWas = now;
        }

        void StartSwing()
        {
            attack = 0f;
            swipe = (swipe + Random.Range(1, 3)) % 3;       // never the same swing twice in a row
            clips.Play((runs ? "Run_" : "") + swipes[swipe], 0.1f, 1f, false, true);
            groan = Mathf.Max(groan, 1f);                   // don't groan over your own snarl
            snarl = (snarl + Random.Range(1, 3)) % 3;
            Sfx.SwipeAt("zombie_attack" + (snarl + 1), transform.position + Vector3.up * 1.6f, Random.Range(0.9f, 1.1f));
            if (agent.isOnNavMesh)
                agent.isStopped = true;
        }

        void Swing(float dt, Vector3 to, float near)
        {
            var kindOfSwing = runs ? 1 : 0;
            var before = attack;
            attack += dt;
            if (agent.isOnNavMesh)
                agent.velocity = Vector3.MoveTowards(agent.velocity, Vector3.zero, dt * (near < ArmsLength ? 60f : 10f));
            Face(to, 6f * dt);
            if (before < swipeHits[kindOfSwing] && attack >= swipeHits[kindOfSwing] && near < HitRange)
                target.TakeDamage(Damage);
            if (attack < swipeEnds[kindOfSwing])
                return;
            attackWait = AttackEvery - attack;
            attack = -1f;
        }

        void Face(Vector3 way, float amount)
        {
            if (way.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(new Vector3(way.x, 0, way.z)), amount);
        }

        /// <summary>Sprinters scream, close ones growl, the rest moan, one at a time.</summary>
        void Speak()
        {
            groan = Random.Range(3f, 8f);
            var near = Vector3.Distance(target.transform.position, transform.position);
            if (near > 45f)
                return;
            if (Time.time < nextVoice)
            {
                groan = Random.Range(0.8f, 3f);         // somebody else is at it: try again in a moment
                return;
            }
            nextVoice = Time.time + Random.Range(0.9f, 1.8f);
            var pitch = Random.Range(0.9f, 1.1f) * (kind.name == "brute" ? 0.9f : kind.name == "runner" ? 1.08f : 1f);
            if (runs && Random.value < 0.55f)
                Say("zombie_scream" + Random.Range(1, 5), -3f, pitch);
            else if (near < 7f)
                Say("zombie_growl" + Random.Range(1, 6), -3f, pitch);
            else
                Say("zombie_groan" + Random.Range(1, 9), -4f, pitch);
        }

        void Say(string sound, float loud, float pitch) => Sfx.PlayAt(sound, transform.position + Vector3.up * 1.6f, loud, pitch);

        /// <summary>Returns true if this hit killed it.</summary>
        public bool TakeHit(float damage, bool head, Vector3 at, Vector3 dir)
        {
            if (!Alive)
                return false;
            health -= damage;
            Fx.Blood(at, dir, head);
            if (health <= 0f)
            {
                Die();
                return true;
            }
            Sfx.PlayAt("zombie_hit" + Random.Range(1, 4), at, -6f, Random.Range(0.9f, 1.15f));
            if (rising <= 0f && attack < 0f && Random.value < 0.25f)
            {
                stagger = 0.3f;
                clips.Play("HitReact", 0.08f, 1.4f, false, true);
            }
            return false;
        }

        void Die()
        {
            Alive = false;
            body.enabled = false;
            agent.enabled = false;
            foreach (var c in shapes)
                c.enabled = false;
            clips.Play("Death", 0.1f, 1f, false, true);
            Say("zombie_death" + Random.Range(1, 4), -1f, Random.Range(0.85f, 1.1f));
        }

        void LieDead(float dt)
        {
            deadFor += dt;
            if (deadFor < 5f)
                return;
            model.localPosition += Vector3.down * (1.4f / 1.6f * dt);
            if (deadFor > 6.6f)
                Destroy(gameObject);
        }
    }
}
