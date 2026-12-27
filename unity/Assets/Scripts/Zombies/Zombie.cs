using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace DeadSix
{
    /// <summary>
    /// One zombie. Rises out of the ground, finds its way to the player, swings up close, and drops like a rag
    /// doll. Ported from the Godot version's zombie.gd with the same numbers. Still to come from there: the swinging hair and
    /// shirts.
    /// </summary>
    public class Zombie : MonoBehaviour, IShootable
    {
        const float AttackRange = 1.35f;        // it starts a swing from here
        const float HitRange = 1.75f;           // and hits if you're still this close
        const float ArmsLength = 1.05f;         // it comes no closer than this, so you can see the swing coming
        const float Damage = 40f;
        const float AttackEvery = 1.4f;         // seconds from the start of one swing to the next
        // for walking zombies, and for running ones
        static readonly float[] swipeHits = { 0.32f, 0.26f };       // seconds into the swing when the hand reaches you
        static readonly float[] swipeEnds = { 0.8f, 0.7f };         // when it can walk again
        static readonly string[] swipes = { "Swipe_R", "Swipe_L", "Swipe_Both" };

        // Zombies take turns groaning, so a crowd doesn't turn into a wall of sound: this is when the next one may.
        static float nextVoice;

        /// <summary>In the editor that stays from the last time you pressed Play, but the clock starts at 0 again.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Fresh() => nextVoice = 0f;

        /// <summary>Every zombie on the map, dead ones too until they're gone.</summary>
        public static readonly List<Zombie> All = new List<Zombie>();
        /// <summary>Instant Kill is on.</summary>
        public static bool anyHitKills;
        /// <summary>For testing: they stand still, once they're out of the ground.</summary>
        public static bool frozen;
        /// <summary>Where a zombie that got stuck can come up again; set by the game.</summary>
        public static Func<Vector3?> newSpot;

        /// <summary>Online, on a friend's computer: you hit one of the host's zombies. Which one, damage, head, where, which way, knife, limb.</summary>
        public static Action<Zombie, float, bool, Vector3, Vector3, bool, Limb> struck;

        public int id;                          // online: its number, the same on every computer
        /// <summary>The host decides everything it does (see Hear); here it only looks like it.</summary>
        public bool Puppet { get; private set; }
        public string Kind => kind.name;
        public float Size => scale;
        public bool Runs => runs;

        public bool Alive { get; private set; } = true;
        public bool IsBoss => this is Boss;
        public Vector3 Feet => transform.position;
        public event Action<Zombie> Gone, Fell;

        protected ZombieKind kind;
        protected Player you;
        protected IPrey target;                 // who it's after right now, see Prey
        float choose;                           // until it looks for somebody nearer
        protected float health, most, speed, scale;
        protected bool runs;

        protected Transform model;
        protected ClipPlayer clips;
        protected NavMeshAgent agent;
        protected CapsuleCollider body;
        protected readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        readonly List<Collider> shapes = new List<Collider>();
        readonly Dictionary<Transform, Quaternion> rest = new Dictionary<Transform, Quaternion>();      // how the bones are turned without an animation
        Animator animator;
        ZombieFace face;
        RagDoll doll;
        protected Vector3 lastDir;              // the last hit: the way it went, and was it in the head?
        protected bool lastHead;
        protected Vector3 lastAt;               // where it was, how hard, and when
        protected float lastDamage, lastWhen = -9f;
        protected Limb lastLimb;                // and what comes off, if that hit killed it
        Severed severed;
        ZombieFile.Gait gait;
        bool gaitRuns;
        Vector3 stuckAt;
        float stuckFor;
        protected float rising = 1f;
        protected float groan;
        float attack = -1f, attackWait, stagger, repath, stepWas = -1f, deadFor, sinking, pace;
        protected float deep = 1.9f, riseTime = 1.3f;       // how far under the ground it starts, and how long it takes to come up
        int swipe, snarl, foot;
        readonly ZombieFeet feet = new ZombieFeet();
        float floor;                                        // how high the ground under it is

        /// <summary>One that the host has. size: how big that one is.</summary>
        public static Zombie Copy(int id, string kind, Vector3 at, Player you, bool runs, int round, float size)
        {
            var z = Spawn(kind, at, you, runs, round, true);
            z.id = id;
            z.scale = size;
            z.model.localScale = Vector3.one * size;
            return z;
        }

        public static Zombie Spawn(string kind, Vector3 at, Player target, bool runs, int round = 1, bool puppet = false)
        {
            var go = new GameObject("Zombie " + kind) { layer = Layers.Body };
            var to = (Prey.Nearest(at) ?? target).Feet - at;
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(new Vector3(to.x, 0, to.z)));
            var z = kind == "boss" ? go.AddComponent<Boss>() : go.AddComponent<Zombie>();
            z.Puppet = puppet;
            z.Build(ZombieKind.Get(kind), target, runs, round);
            z.agent.enabled = !puppet;
            All.Add(z);
            Shootables.All.Add(z);
            return z;
        }

        protected virtual void Build(ZombieKind kind, Player target, bool runs, int round)
        {
            this.kind = kind;
            you = target;
            this.target = Prey.Nearest(transform.position) ?? target;
            this.runs = runs;
            health = most = Rounds.Health(round) * kind.health;
            speed = (runs ? Random.Range(3.3f, 4.2f) : Random.Range(0.9f, 1.35f)) * kind.pace;
            scale = kind.scale * Random.Range(0.95f, 1.06f);

            var instance = Instantiate(kind.model, transform, false);
            model = instance.transform;
            model.localScale = Vector3.one * scale;
            if (!instance.TryGetComponent(out animator))
                animator = instance.AddComponent<Animator>();
            clips = new ClipPlayer(animator, kind.clips);

            // a bullet hits the shape of the body part itself, wherever the animation has put it
            var solid = gameObject.AddComponent<Rigidbody>();
            solid.isKinematic = true;
            foreach (var t in instance.GetComponentsInChildren<Transform>(true))
                bones[t.name] = t;
            foreach (var skin in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (var b in skin.bones)
                    rest[b] = b.localRotation;
            face = new ZombieFace(bones, model, kind.name == "brute" || kind.name == "boss");
            for (var i = 0; i < kind.parts.Length; i++)
            {
                var go = new GameObject("Hit " + kind.parts[i].zone) { layer = Layers.Hit };
                go.transform.SetParent(bones[kind.parts[i].bone], false);
                var c = go.AddComponent<MeshCollider>();
                c.convex = true;
                c.sharedMesh = kind.shapes[i];
                AddShape(c, kind.parts[i].zone == "head", Limbs.Of(kind.parts[i].bone));
                if (kind.parts[i].bone.StartsWith("foot"))
                    feet.Add(bones, kind.parts[i].bone, kind.shapes[i].vertices);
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

            heardAt = transform.position;
            heardYaw = transform.eulerAngles.y;
            gait = PickGait();
            groan = Random.Range(1f, 6f);
            snarl = Random.Range(0, 3);
            stuckAt = transform.position;
            floor = Ground();
            model.localPosition = new Vector3(0, floor - transform.position.y - deep, 0);
            clips.Play("Idle", 0f, 1f, true, false, Random.value);
            Fx.Dirt(transform.position);
        }

        protected void AddShape(Collider c, bool head, Limb limb)
        {
            shapes.Add(c);
            var part = c.gameObject.AddComponent<HitPart>();
            part.owner = this;
            part.head = head;
            part.limb = limb;
        }

        void OnDestroy()
        {
            All.Remove(this);
            Shootables.All.Remove(this);
            clips?.Destroy();
            if (severed)
                Destroy(severed.gameObject);
            Gone?.Invoke(this);
        }

        /// <summary>This zombie's own walk (or run), out of the ones that suit its speed.</summary>
        ZombieFile.Gait PickGait()
        {
            gaitRuns = runs;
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
            if (Alive)
                feet.Undo();
            if (frozen && Alive && rising <= 0f)
            {
                if (agent.isOnNavMesh)
                {
                    agent.isStopped = true;
                    agent.velocity = Vector3.zero;
                }
                return;
            }
            if (!doll)
                clips.Update(dt);
            if (!Alive)
            {
                LieDead(dt);
                return;
            }
            if (rising > 0f)
            {
                rising = Mathf.Max(0f, rising - dt / riseTime);
                body.enabled = rising <= 0f;
                if (rising <= 0f)
                    IsUp();
                return;
            }
            groan -= dt;
            if (groan <= 0f)
                Speak();
            if (target is Component who && !who)
                target = Prey.Nearest(transform.position) ?? you;       // they left the game
            if (Puppet)
                Follow(dt);
            else
                Think(dt);
        }

        /// <summary>After the animation: what moves on top of it.</summary>
        void LateUpdate()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f)
                return;
            if (Alive)
                Stand(dt);
            Overlay(dt);
        }

        /// <summary>
        /// Puts its feet on the ground. The walkable surface Unity makes is only roughly as high as the real one: it cuts
        /// corners between the street and the sidewalk, and there zombies were up to their ankles in it. The legs do the rest, see
        /// ZombieFeet: never lift the whole zombie for a foot, or it bobs with every step.
        /// </summary>
        void Stand(float dt)
        {
            var ground = Ground();
            // the body goes up and down smoothly, like somebody taking a step; a big difference means it was put somewhere else
            floor = Mathf.Abs(ground - floor) > 0.6f ? ground : Mathf.Lerp(floor, ground, Calc.Toward(ground > floor ? 9f : 12f, dt));
            model.localPosition = new Vector3(0, floor - transform.position.y - Buried, 0);
            var cam = Camera.main;
            var seen = !cam || (cam.transform.position - transform.position).sqrMagnitude < FeetSeen * FeetSeen;
            feet.Update(dt, floor, scale, rising <= 0f && seen, transform.forward);
        }

        const float FeetSeen = 35f;                         // metres: further away nobody sees its feet

        /// <summary>How far under the ground it still is while it climbs out.</summary>
        float Buried => deep * rising * rising;

        /// <summary>How high the ground really is where it stands.</summary>
        float Ground() => Physics.Raycast(transform.position + Vector3.up * 0.9f, Vector3.down, out var hit, 1.6f, 1 << Layers.World, QueryTriggerInteraction.Ignore)
            ? hit.point.y : transform.position.y;

        protected virtual void Overlay(float dt) =>
            face.Update(dt, Alive && rising <= 0f && !frozen && (clips.Now.StartsWith("Walk") || clips.Now.StartsWith("Run")) && !clips.Now.Contains("Swipe"));

        protected virtual void IsUp() { }

        protected virtual void Think(float dt)
        {
            attackWait -= dt;
            stagger -= dt;
            Choose(dt);

            var to = target.Feet - transform.position;
            to.y = 0;
            var near = to.magnitude;
            if (attack >= 0f)
                Swing(dt, to, near);
            else if (target.Up && near < AttackRange && attackWait <= 0f && stagger <= 0f)
                StartSwing();
            else
                Walk(dt, to, near);
        }

        /// <summary>Goes for whoever is nearest.</summary>
        protected void Choose(float dt)
        {
            choose -= dt;
            if (choose > 0f || attack >= 0f)
                return;
            choose = Random.Range(0.4f, 0.6f);
            var nearest = Prey.Nearest(transform.position);
            if (nearest == null || nearest == target)
                return;
            target = nearest;
            repath = 0f;
        }

        /// <summary>False while it's still climbing out.</summary>
        public bool OutOfGround => rising <= 0f;

        protected void Walk(float dt, Vector3 to, float near)
        {
            var go = target.Up && near > ArmsLength;
            agent.speed = speed * Tuning.Of("zombie_speed") * (stagger > 0f ? 0.25f : 1f);
            if (agent.isOnNavMesh)
            {
                agent.isStopped = !go;
                repath -= dt;
                if (go && repath <= 0f)
                {
                    repath = near < 15f ? 0.25f : 0.7f;
                    agent.SetDestination(target.Feet);
                }
            }
            Unstick(dt, near);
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
            Step(dt, going.magnitude);
        }

        /// <summary>Wedged somewhere for a long time: it digs itself in and comes up somewhere else.</summary>
        void Unstick(float dt, float near)
        {
            stuckFor += dt;
            if (stuckFor < 7f)
                return;
            if (near > 6f && Vector3.Distance(transform.position, stuckAt) < Mathf.Min(1f, Tuning.Of("zombie_speed")) && newSpot?.Invoke() is Vector3 spot)
            {
                agent.Warp(spot);
                rising = 1f;
                body.enabled = false;
                Fx.Dirt(spot);
            }
            stuckFor = 0f;
            stuckAt = transform.position;
        }

        /// <summary>The steps match how fast it's really moving, so the feet don't slide.</summary>
        protected void Step(float dt, float going)
        {
            if (gaitRuns != runs)
                gait = PickGait();
            pace = Mathf.Lerp(pace, going, Calc.Toward(8f, dt));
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

        // ================================================================= with friends online
        const byte InGround = 1, Runner = 2, Odd = 4, Giant = 8;
        const float Slowest = 0f, Fastest = 5f;         // how fast animations play

        Vector3 heardAt, going;
        float heardYaw;
        int turn = -1;                                  // whether the animation it's showing was an odd one, so it notices the next one

        /// <summary>Host: what the others need to draw this one, about 15 times a second.</summary>
        public Msg Put(Msg m)
        {
            var flags = (rising > 0f ? InGround : 0) | (runs ? Runner : 0) | (clips.Started % 2 == 1 ? Odd : 0) | (IsBoss ? Giant : 0);
            m.Put((ushort)id).Put((byte)flags).Put(transform.position).Small(Mathf.Repeat(transform.eulerAngles.y, 360f), 0f, 360f)
                .Put((byte)Mathf.Max(0, Array.IndexOf(kind.moves, clips.Now))).Small(frozen && rising <= 0f ? 0f : clips.Speed, Slowest, Fastest);
            return IsBoss ? m.Small(health / most, 0f, 1f) : m;
        }

        /// <summary>Reads what Put wrote. The zombie can be null, if it isn't here (any more).</summary>
        public static void Hear(Func<int, Zombie> find, Msg m)
        {
            var z = find(m.Short());
            var flags = m.Byte();
            var at = m.Vector();
            var yaw = m.Small(0f, 360f);
            var move = m.Byte();
            var speed = m.Small(Slowest, Fastest);
            var share = (flags & Giant) != 0 ? m.Small(0f, 1f) : 1f;
            if (z && z.Alive && z.Puppet)
                z.Hear(flags, at, yaw, z.kind.moves[Mathf.Min(move, z.kind.moves.Length - 1)], speed, share);
        }

        void Hear(byte flags, Vector3 at, float yaw, string move, float speed, float share)
        {
            health = most * share;
            (heardAt, heardYaw) = (at, yaw);
            runs = (flags & Runner) != 0;
            if (rising > 0f)
                return;
            if (Vector3.Distance(transform.position, at) > 4f)
            {
                transform.position = at;                // it dug itself in and came up somewhere else
                if ((flags & InGround) != 0)
                {
                    rising = 1f;
                    body.enabled = false;
                    Fx.Dirt(at);
                    return;
                }
            }
            if (!Busy)
                Show(move, speed, flags & Odd);
        }

        /// <summary>Big Weld is in the middle of a move of his own.</summary>
        protected virtual bool Busy => false;

        void Show(string move, float speed, int odd)
        {
            var swings = move.Contains("Swipe");
            var walk = swings ? null : Array.Find(kind.gaits, g => g.name == move);
            var fresh = odd != turn || clips.Now != move;
            turn = odd;
            if (walk != null)
            {
                if (clips.Now != move)
                    stepWas = -1f;
                gait = walk;
                clips.Play(move, 0.25f, speed, true, false, Random.value);
            }
            else if (move == "Idle")
                clips.Play(move, 0.25f, speed, true);
            else if (fresh)
            {
                clips.Play(move, 0.1f, speed, false, true);
                if (swings)
                    Snarl();
            }
            if (walk == null)
                stepWas = -1f;
        }

        /// <summary>Goes where the host says it is.</summary>
        protected virtual void Follow(float dt)
        {
            var was = transform.position;
            transform.position = Vector3.Lerp(was, heardAt, Calc.Toward(12f, dt));
            transform.rotation = Quaternion.Euler(0, Mathf.LerpAngle(transform.eulerAngles.y, heardYaw, Calc.Toward(12f, dt)), 0);
            going = Vector3.Lerp(going, (transform.position - was) / dt, Calc.Toward(10f, dt));
            if (clips.Now == gait.name && (kind.name == "brute" || kind.name == "boss"))
                HeavySteps();
        }

        /// <summary>The host says it's dead.</summary>
        public void Fall(Vector3 dir, bool head, Limb limb)
        {
            if (!Alive)
                return;
            (lastDir, lastHead, lastLimb) = (dir, head, limb);
            if (Time.time - lastWhen > 0.6f)            // it wasn't you: something ordinary, in the chest or the head
                Struck(transform.position + Vector3.up * ((head ? 1.65f : 1.25f) * scale), 30f);
            Die();
        }

        /// <summary>The way the last hit went, whether it was in the head, and which limb that would take off.</summary>
        public (Vector3 dir, bool head, Limb limb) Last => (lastDir, lastHead, lastLimb);

        void StartSwing()
        {
            attack = 0f;
            swipe = (swipe + Random.Range(1, 3)) % 3;       // never the same swing twice in a row
            clips.Play((runs ? "Run_" : "") + swipes[swipe], 0.1f, Tuning.Of("swipe_speed"), false, true);
            Snarl();
            if (agent.isOnNavMesh)
                agent.isStopped = true;
        }

        void Snarl()
        {
            groan = Mathf.Max(groan, 1f);                   // don't groan over your own snarl
            snarl = (snarl + Random.Range(1, 3)) % 3;
            var pitch = Random.Range(0.9f, 1.1f);
            Sfx.SwipeAt("zombie_attack" + (snarl + 1), transform.position + Vector3.up * 1.6f, pitch);
            face.Say("zombie_attack" + (snarl + 1), pitch);
        }

        void Swing(float dt, Vector3 to, float near)
        {
            var kindOfSwing = runs ? 1 : 0;
            var before = attack;
            attack += dt * Tuning.Of("swipe_speed");
            if (agent.isOnNavMesh)
                agent.velocity = Vector3.MoveTowards(agent.velocity, Vector3.zero, dt * (near < ArmsLength ? 60f : 10f));
            Face(to, 6f * dt);
            if (before < swipeHits[kindOfSwing] && attack >= swipeHits[kindOfSwing] && near < HitRange)
                target.Bite(Damage * Tuning.Of("zombie_damage"), Feet, this);
            if (attack < swipeEnds[kindOfSwing])
                return;
            attackWait = Mathf.Max(0f, AttackEvery * Tuning.Of("swipe_gap") - attack / Tuning.Of("swipe_speed"));
            attack = -1f;
        }

        protected void Face(Vector3 way, float amount)
        {
            if (way.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(new Vector3(way.x, 0, way.z)), amount);
        }

        /// <summary>Sprinters scream, close ones growl, the rest moan, one at a time.</summary>
        protected virtual void Speak()
        {
            groan = Random.Range(3f, 8f);
            var near = Vector3.Distance(you.transform.position, transform.position);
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
            else if (clips.Now == "Idle" && Random.value < 0.5f)
                Say("zombie_breath" + Random.Range(1, 4), -6f, pitch);
            else
                Say("zombie_groan" + Random.Range(1, 9), -4f, pitch);
        }

        protected void Say(string sound, float loud, float pitch)
        {
            Sfx.PlayAt(sound, transform.position + Vector3.up * 1.6f, loud, pitch);
            face.Say(sound, pitch);
        }

        /// <summary>Remembers the last hit: if it kills, that pushes the body.</summary>
        protected void Struck(Vector3 at, float damage) => (lastAt, lastDamage, lastWhen) = (at, damage, Time.time);

        /// <summary>Returns true if this hit killed it.</summary>
        public virtual bool TakeHit(float damage, bool head, Vector3 at, Vector3 dir, bool knife = false, Limb limb = Limb.None)
        {
            if (!Alive)
                return false;
            Struck(at, damage);
            if (Puppet)
            {
                Fx.Blood(at, dir, head);
                Sfx.PlayAt("zombie_hit" + Random.Range(1, 4), at, -6f, Random.Range(0.9f, 1.15f));
                struck?.Invoke(this, damage, head, at, dir, knife, limb);
                return false;                           // only the host knows whether that killed it
            }
            health -= anyHitKills ? most * 10f : damage;
            (lastDir, lastHead, lastLimb) = (dir, head, limb);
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

        protected virtual void Die()
        {
            Alive = false;
            health = 0f;
            var moving = Puppet ? going : agent.enabled ? agent.velocity : Vector3.zero;
            body.enabled = false;
            agent.enabled = false;
            foreach (var c in shapes)
                c.enabled = false;
            if (Buried < 0.1f)
                Drop(new Vector3(moving.x, 0, moving.z));
            else                                    // still half in the ground: that can't fall over
                clips.Play("Death", 0.1f, 1f, false, true);
            Say("zombie_death" + Random.Range(1, 4), -1f, Random.Range(0.85f, 1.1f));
            Fell?.Invoke(this);
        }

        void Drop(Vector3 moving)
        {
            animator.enabled = false;               // the body parts do the moving now
            clips.Destroy();
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                skin.updateWhenOffscreen = true;    // or it would vanish while lying down
            var side = transform.right * Vector3.Dot(lastDir, transform.right);
            severed = Severed.Off(lastLimb, model, bones, "Zombies/" + kind.name);
            if (severed)
                RagDoll.Throw(severed, kind.parts, kind.shapes, rest, moving, lastDir).LetLoose();
            doll = RagDoll.Start(model, kind.parts, kind.shapes, bones, rest, moving, side * 0.6f, lastHead, severed);
            doll.LetLoose();
            // the way the bullet went, but never forwards: they always go down on their back
            var push = lastDir - transform.forward * Mathf.Max(0f, Vector3.Dot(lastDir, transform.forward));
            if (push.sqrMagnitude > 0.01f)
                doll.Hit(lastAt, push, lastDamage);
        }

        /// <summary>Gone at once, without dying.</summary>
        public void Vanish()
        {
            Alive = false;
            Destroy(gameObject);
        }

        void LieDead(float dt)
        {
            deadFor += dt;
            if (deadFor < 5f || sinking <= 0f && deadFor < 6.5f && doll && doll.Moving)     // not while it's still in the air from a shot
                return;
            sinking += dt;
            if (doll)
                doll.Freeze();
            model.localPosition += Vector3.down * (deep * 0.46f * dt);
            if (severed)
                severed.Sink(deep * 0.46f * dt);
            if (sinking > 1.6f)
                Destroy(gameObject);
        }
    }
}
