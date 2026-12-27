using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace DeadSix
{
    /// <summary>
    /// BIG WELD: the giant who comes every fifth round.
    ///   swipe    close by, like any zombie but slower and much harder
    ///   slam     both fists into the ground: a shockwave that hits you unless you're in the air
    ///   charge   braces, then runs in a straight line. Into a wall = he's stunned and takes double damage
    ///   burn     raises his blowtorch and sweeps a few metres of fire after you. He turns slowly: run around him, or behind a wall
    ///   throw    tears a lump out of the ground and throws it if you keep away. The torch hangs on his belt meanwhile
    /// His steel mask stops bullets. Shoot it off (or wound him badly) and he goes berserk: faster, but now a headshot is
    /// a headshot. The same numbers as the Godot version's boss.gd, which has no blowtorch.
    /// </summary>
    public class Boss : Zombie
    {
        public const string Name = "BIG WELD";
        const float MaskShare = 0.22f;          // the mask takes this share of his health, in headshots
        const float MaskOffAt = 0.45f;          // or falls off by itself when he's down to this
        const float ThroughMask = 0.2f;         // how much of a hit on the mask he feels
        const float StunnedDamage = 2f, SkullDamage = 3f, NukeShare = 0.25f;
        const float WalkSpeed = 2.3f, BerserkSpeed = 4.3f, ChargeSpeed = 9f;
        const float Reach = 2.15f, SwipeReach = 2.9f;       // he starts a swing from here, and hits if you're still this close
        const float SwipeAt = 0.58f, SlamAt = 1f, GrabAt = 0.55f, ThrowAt = 1.25f;      // seconds into the move
        const float SwipeDamage = 55f, ChargeDamage = 65f;
        const float SlamReach = 5.5f, ChargeLong = 2.3f;
        const float BurnFrom = 0.95f, BurnTo = 3.5f, BurnDamage = 15f, BurnEvery = 0.45f;       // the fire comes out, and stops
        const float BurnTurn = 36f, BurnWide = 10f, Sweep = 15f;        // degrees: a second he turns, half the cone, left and right
        static readonly Vector2 slamDamage = new Vector2(75f, 25f);     // right under his fists, and at the edge
        static readonly Vector3 maskAt = new Vector3(0, 0.09f, 0.035f); // from the head bone, on the model
        static readonly string[] swings = { "Swipe_R", "Swipe_L", "Swipe_Both" };

        string act = "";                        // what he's doing, "" = walking around
        float actTime, actSpeed = 1f, mask, noWay;
        float slamWait = 4f, chargeWait = 7f, throwWait = 5f, burnWait = 3f, swipeWait;
        int swingsDone, swing;
        bool rammed;
        Vector3 aim;                            // where the charge is going
        Transform plate, rock;
        BossTorch torch;
        float swept, dip;                       // where the torch points: degrees to the right of straight ahead, and down
        readonly System.Collections.Generic.Dictionary<IPrey, float> burned = new System.Collections.Generic.Dictionary<IPrey, float>();
        BoneTurn[] spine;
        float stoop, lookUp, low;               // how far he's bent over, when he looks for a ceiling again, and how low that is

        public bool Masked { get; private set; } = true;
        public bool Berserk { get; private set; }
        /// <summary>The move he's in the middle of, or nothing.</summary>
        public string Doing => act;
        /// <summary>He's about to, or fire is coming out.</summary>
        public bool Burning => act == "burn" && actTime < BurnTo;
        public float Share => Mathf.Clamp01(health / most);

        public event System.Action MaskOff;
        /// <summary>He starts something: for friends online, whose Big Weld does it too (see Act).</summary>
        public event System.Action<string> Acts;
        public event System.Action<Vector3, Vector3> Threw;     // his rock: from where, to where

        protected override void Build(ZombieKind kind, Player target, bool runs, int round)
        {
            deep = 3.1f;
            riseTime = 1.6f;
            base.Build(kind, target, false, round);
            health = most = Rounds.BossHealth(round);
            mask = most * MaskShare;
            speed = WalkSpeed;
            body.radius = 0.45f;
            body.height = 2.1f;
            body.center = new Vector3(0, 1.05f, 0);
            spine = System.Array.ConvertAll(stoops, s => new BoneTurn(bones[s.bone], model));
            PutOnMask();
            torch = new BossTorch(model, bones);
            Sfx.PlayAt("boss_in", transform.position, 4f);
            Fx.GroundHit(transform.position, 2.2f);
        }

        void PutOnMask()
        {
            // the model still stands as it was made, so this is where the mask belongs on his face
            var head = bones["head"];
            plate = Instantiate(Resources.Load<GameObject>("Things/mask"), model, false).transform;
            plate.name = "Mask";
            plate.position = head.position + model.TransformVector(Axes.Flip(maskAt));
            plate.localScale = Vector3.one;
            plate.SetParent(head, true);
            DressMask(plate);
            // bullets that hit the mask count as hits on the head
            var hit = new GameObject("Hit mask") { layer = Layers.Hit };
            hit.transform.SetParent(plate, false);
            var box = hit.AddComponent<BoxCollider>();
            box.center = new Vector3(0, -0.005f, 0.03f);
            box.size = new Vector3(0.24f, 0.34f, 0.24f);
            AddShape(box, true, Limb.Head);
        }

        /// <summary>Something is still glowing behind the dark glass.</summary>
        static void DressMask(Transform mask)
        {
            var glass = Looks.Part(mask, "Lens_glass");
            glass.GetComponent<Renderer>().sharedMaterial = Looks.Solid(new Color(0.012f, 0.014f, 0.012f), 0f, 0.88f);
            var size = Looks.Size(glass, mask);
            var eyes = Looks.Quad("Embers", Looks.Embers, mask).transform;
            eyes.localPosition = size.center + new Vector3(0, 0, size.extents.z + 0.003f);
            eyes.localScale = new Vector3(size.size.x, size.size.y, 1f);
        }

        protected override void IsUp()
        {
            if (!Puppet)
                Begin("roar");
        }

        // ================================================================= with friends online
        protected override bool Busy => act != "";

        /// <summary>The host's Big Weld does this now.</summary>
        public void Act(string what)
        {
            if (!Alive)
                return;
            if (what == "mask")
                GoBerserk();
            else if (System.Array.IndexOf(moves, what) >= 0)
                Begin(what);
        }

        static readonly string[] moves = { "swipe", "charge", "roar", "slam", "throw", "brace", "stun", "burn" };

        protected override void Follow(float dt)
        {
            base.Follow(dt);
            if (act != "")
                Go(dt);
        }

        // ================================================================= too tall for doorways
        static readonly (string bone, float bend)[] stoops = { ("spine04", 14f), ("spine03", 16f), ("spine02", 14f), ("neck01", -16f), ("neck02", -14f) };

        /// <summary>Under a low ceiling he hunches over.</summary>
        protected override void Overlay(float dt)
        {
            base.Overlay(dt);
            if (!Alive)
                return;                         // the rag doll has those bones now
            lookUp -= dt;
            if (lookUp <= 0f)
            {
                lookUp = 0.15f;
                var from = transform.position + Vector3.up * 0.6f;
                low = Physics.Raycast(from, Vector3.up, out var roof, 3f, 1 << Layers.World) ? Mathf.Clamp01((2.95f - (roof.point.y - transform.position.y)) / 0.7f) : 0f;
            }
            stoop = Mathf.Lerp(stoop, low, Calc.Toward(6f, dt));
            Aim(dt);
            for (var i = 0; i < spine.Length; i++)
            {
                spine[i].Read();
                spine[i].Nod(stoop < 0.01f ? 0f : stoops[i].bend * stoop, i < 3 ? swept * 0.4f : 0f);       // the back turns along with the fire
            }
            var way = Quaternion.Euler(0, swept, 0) * transform.forward;
            way = way * Mathf.Cos(dip * Mathf.Deg2Rad) + Vector3.down * Mathf.Sin(dip * Mathf.Deg2Rad);
            torch.Update(dt, way, Burning && !frozen, Lit, act == "throw" && actTime < ThrowAt + 0.3f);
        }

        // ================================================================= the blowtorch
        bool Lit => act == "burn" && actTime >= BurnFrom && actTime < BurnTo && !frozen;

        /// <summary>
        /// The torch swings from right to left and back in front of him, the same on every computer, and he turns after you as fast
        /// as he can.
        /// </summary>
        void Aim(float dt)
        {
            var wide = act != "burn" || actTime >= BurnTo ? 0f : actTime < BurnFrom ? Calc.Smooth(0.2f, BurnFrom, actTime) : Mathf.Cos((actTime - BurnFrom) * 2.5f);
            swept = Mathf.Lerp(swept, Sweep * wide, Calc.Toward(14f, dt));
            var to = target.Feet + Vector3.up - torch.Nozzle;
            var down = Mathf.Atan2(-to.y, Mathf.Max(1.5f, new Vector2(to.x, to.z).magnitude)) * Mathf.Rad2Deg;
            dip = Mathf.Lerp(dip, Mathf.Clamp(down, -30f, 40f), Calc.Toward(5f, dt));
        }

        /// <summary>The host: whoever stands in the fire gets burned, again and again.</summary>
        void BurnWhoeverIsThere()
        {
            var from = transform.position + Vector3.up * 1.4f;
            var way = Quaternion.Euler(0, swept, 0) * transform.forward;
            var reach = BossTorch.Reach * Mathf.Clamp01((actTime - BurnFrom) / 0.5f);       // it takes a moment to get there
            foreach (var who in Prey.All.ToArray())
            {
                var to = who.Feet - transform.position;
                var high = Mathf.Abs(to.y);
                to.y = 0f;
                var near = to.magnitude;
                if (!who.Up || near > reach || high > 2.4f || burned.TryGetValue(who, out var last) && Time.time < last + BurnEvery)
                    continue;
                var aside = near < 0.8f ? 0f : Vector3.Angle(way, to) - Mathf.Atan2(0.4f, near) * Mathf.Rad2Deg;
                if (aside > BurnWide || Physics.Linecast(from, who.Feet + Vector3.up * 1.1f, 1 << Layers.World))
                    continue;
                burned[who] = Time.time;
                who.Bite(BurnDamage * Tuning.Of("zombie_damage"), Feet, this);
            }
        }

        // ================================================================= deciding
        protected override void Think(float dt)
        {
            var quick = dt * (Berserk ? 1.6f : 1f);
            slamWait -= quick;
            chargeWait -= quick;
            throwWait -= quick;
            burnWait -= quick;
            swipeWait -= quick;
            if (act != "")
            {
                Go(dt);
                return;
            }
            Choose(dt);
            var to = target.Feet - transform.position;
            var level = Mathf.Abs(to.y) < 1.8f;
            to.y = 0f;
            var near = to.magnitude;
            speed = Berserk ? BerserkSpeed : WalkSpeed;
            runs = Berserk;
            if (target.Up && Sees())
            {
                if (level && near < Reach && swipeWait <= 0f)
                {
                    Begin(slamWait <= 0f && swingsDone >= 2 ? "slam" : "swipe");       // every third swing is the big one
                    return;
                }
                if (level && near < 4.6f && slamWait <= 0f)
                {
                    Begin("slam");
                    return;
                }
                if (level && near > 2.2f && near < 7.5f && burnWait <= 0f)
                {
                    Begin("burn");
                    return;
                }
                if (level && near > 6f && near < 20f && chargeWait <= 0f && OpenRoad())
                {
                    Begin("brace");
                    return;
                }
                if (near > 5f && near < 32f && throwWait <= 0f && (near > 9f || noWay > 1.5f || !level))
                {
                    Begin("throw");
                    return;
                }
            }
            noWay = agent.isOnNavMesh && !agent.pathPending && agent.pathStatus != NavMeshPathStatus.PathComplete ? noWay + dt : 0f;
            Walk(dt, to, near);
        }

        bool Sees() => !Physics.Linecast(transform.position + Vector3.up * 1.7f, target.Feet + Vector3.up * 1.2f, 1 << Layers.World);

        /// <summary>Is there ground he can walk on all the way?</summary>
        bool OpenRoad() => agent.isOnNavMesh && !agent.Raycast(target.Feet, out _);

        void Begin(string what)
        {
            Acts?.Invoke(what);
            act = what;
            actTime = 0f;
            actSpeed = Berserk && (what == "slam" || what == "throw" || what == "brace") ? 1.12f : 1f;
            if (agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.velocity = Vector3.zero;
            }
            switch (what)
            {
                case "swipe":
                    swing = (swing + Random.Range(1, 3)) % 3;
                    clips.Play(swings[swing], 0.12f, 1f, false, true);
                    Say("boss_throw", 0f, Random.Range(0.95f, 1.1f));
                    break;
                case "charge":
                    rammed = false;
                    aim = target.Feet - transform.position;
                    aim.y = 0f;
                    aim = aim.normalized;
                    runs = true;
                    Say("boss_roar2", 3f, 1f);
                    if (Puppet)
                        act = "";               // he just runs
                    break;
                case "roar":
                    clips.Play("Roar", 0.15f, 1f, false, true);
                    Say("boss_roar1", 6f, Berserk ? 1.08f : 0.95f);
                    break;
                case "slam":
                    clips.Play("Slam", 0.15f, actSpeed, false, true);
                    Say("boss_throw", 2f, Random.Range(0.85f, 0.95f));
                    break;
                case "throw":
                    clips.Play("Throw", 0.15f, actSpeed, false, true);
                    Say("boss_throw", 2f, Random.Range(0.85f, 0.95f));
                    break;
                case "burn":
                    clips.Play("Idle", 0.25f, 1f, true);
                    Sfx.PlayAt("torch_valve", torch.Nozzle, 4f);        // your warning
                    Say("zombie_growl2", 5f, 0.55f);
                    break;
                case "brace":
                    clips.Play("Brace", 0.15f, actSpeed, false, true);
                    Say("boss_throw", 3f, 0.75f);
                    break;
                case "stun":
                    var into = transform.position + transform.forward * 0.8f + Vector3.up * 1.4f;
                    Sfx.PlayAt("boss_crash", into, 6f);
                    Fx.Dirt(transform.position + transform.forward * 0.6f);
                    Fx.Sparks(into + Vector3.up * 0.6f, -transform.forward);
                    Shake(1.4f, 18f);
                    clips.Play("Stun", 0.15f, 1f, false, true);
                    Say("zombie_groan3", 6f, 0.6f);
                    break;
            }
        }

        static float Long(string act) => act switch
        {
            "roar" => 2.2f,
            "slam" => 2f,
            "throw" => 1.9f,
            "brace" => 1f,
            "swipe" => 1.25f,
            "stun" => 3f,
            "burn" => BurnTo + 0.5f,
            _ => ChargeLong,
        };

        // ================================================================= doing it
        void Go(float dt)
        {
            var before = actTime;
            actTime += dt * actSpeed;
            bool Now(float at) => before < at && actTime >= at;
            var to = target.Feet - transform.position;
            var high = Mathf.Abs(to.y);
            to.y = 0f;
            if (!Puppet && (act == "brace" || act == "throw" && actTime < ThrowAt || (act == "swipe" || act == "slam") && actTime < 0.5f))
                Face(to, 5f * dt);
            switch (act)
            {
                case "burn" when !Puppet:
                    if (actTime < BurnFrom)
                        Face(to, 5f * dt);
                    else if (actTime < BurnTo)
                    {
                        if (to.sqrMagnitude > 0.01f)
                            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), (Berserk ? 1.4f : 1f) * BurnTurn * dt);
                        BurnWhoeverIsThere();
                    }
                    break;
                case "roar" when Now(0.65f):
                    Shake(0.8f, 20f);
                    break;
                case "swipe" when Now(SwipeAt):
                    if (!Puppet && to.magnitude < SwipeReach && high < 2.2f && Sees() && Vector3.Dot(transform.forward, to.normalized) > 0.2f)
                        target.Bite(SwipeDamage * Tuning.Of("zombie_damage"), Feet, this);
                    break;
                case "slam" when Now(SlamAt):
                    var at = transform.position + transform.forward * 1.5f;
                    Sfx.PlayAt("boss_slam", at, 6f);
                    Fx.GroundHit(at, SlamReach);
                    Shake(1.6f, 18f);
                    HitAround(at, SlamReach, slamDamage, true);
                    break;
                case "throw":
                    if (Now(GrabAt))
                        TakeRock();
                    if (Now(ThrowAt))
                        LetGo();
                    break;
                case "charge":
                    Charge(dt, to.magnitude, high);
                    break;
            }
            if (act != "" && actTime >= Long(act))
                Done();
        }

        void Done()
        {
            var was = act;
            act = "";
            if (Puppet)
                return;                         // the host says what comes next
            switch (was)
            {
                case "brace":
                    Begin("charge");
                    break;
                case "swipe":
                    swipeWait = Berserk ? 0.25f : 0.6f;
                    swingsDone++;
                    break;
                case "slam":
                    slamWait = 7f;
                    swipeWait = 0.4f;
                    swingsDone = 0;
                    break;
                case "throw":
                    throwWait = noWay < 1.5f ? 6f : 2.5f;
                    break;
                case "burn":
                    burnWait = 9f;
                    swipeWait = 0.3f;
                    break;
                case "charge":
                    chargeWait = 11f;
                    break;
            }
        }

        /// <summary>Straight ahead until something stops him.</summary>
        void Charge(float dt, float near, float high)
        {
            Face(aim, 10f * dt);
            Step(dt, ChargeSpeed * 0.8f);
            var was = transform.position;
            if (agent.isOnNavMesh)
                agent.Move(aim * (ChargeSpeed * dt));
            if (!rammed && near < 1.6f && high < 2.2f)
            {
                rammed = true;
                target.Bite(ChargeDamage * Tuning.Of("zombie_damage"), Feet, this);
            }
            var went = Vector3.Dot(transform.position - was, aim);
            if (actTime > 0.1f && Physics.Raycast(transform.position + Vector3.up * 1.2f, aim, 1.1f, 1 << Layers.World))
            {
                chargeWait = 11f;
                transform.rotation = Quaternion.LookRotation(aim);
                Begin("stun");
            }
            else if (went < ChargeSpeed * dt * 0.3f && actTime > 0.1f || rammed && actTime > 0.9f)
                actTime = ChargeLong;           // out of road, or he got you: he skids to a halt
        }

        /// <summary>Hurts everybody who is near enough with nothing in between. jump: not if they're in the air. The host decides that.</summary>
        public static void HitAround(Vector3 at, float reach, Vector2 damage, bool jump)
        {
            if (!Net.IsHost)
                return;
            foreach (var who in Prey.All)
            {
                var to = who.Feet - at;
                var high = Mathf.Abs(to.y);
                to.y = 0f;
                if (!who.Up || to.magnitude > reach || high > 2f || jump && who.InAir ||
                    Physics.Linecast(at + Vector3.up * 0.9f, who.Feet + Vector3.up * 0.9f, 1 << Layers.World))
                    continue;
                who.Bite(Mathf.Lerp(damage.x, damage.y, to.magnitude / reach) * Tuning.Of("zombie_damage"), at, null);
                who.Push(to.normalized * 7f + Vector3.up * 2.5f);
            }
        }

        void TakeRock()
        {
            Sfx.PlayAt("boss_rubble", transform.position, 2f, 1.2f);
            Fx.Dirt(transform.position + transform.forward * 0.9f);
            var hand = bones["wrist.R"];
            rock = BossRock.Make(hand);
            rock.localScale = Vector3.one / hand.lossyScale.x;          // as big as when it flies
            rock.localPosition = new Vector3(0, 0.16f, 0);
        }

        void LetGo()
        {
            var from = rock ? rock.position : transform.position + Vector3.up * 2.3f + transform.forward * 0.8f;
            DropRock();
            if (Puppet)
                return;
            // at where you're going to be, if you keep walking the way you are now. Change direction!
            var to = target.Feet;
            var going = target.Going;
            going.y = 0f;
            to += Vector3.ClampMagnitude(going, 7f) * (BossRock.Flight(Vector3.Distance(from, to)) * 0.75f);
            if (Physics.Raycast(to + Vector3.up, Vector3.down, out var ground, 7f, 1 << Layers.World))
                to = ground.point;
            BossRock.Throw(from, to);
            Threw?.Invoke(from, to);
        }

        void DropRock()
        {
            if (rock)
                Destroy(rock.gameObject);
            rock = null;
        }

        // ================================================================= damage
        /// <summary>A Nuke doesn't kill him, but he feels it.</summary>
        public bool TakeNuke()
        {
            (lastDir, lastHead, lastLimb) = (Vector3.zero, false, Limb.None);
            return Hurt(most * NukeShare);
        }

        public override bool TakeHit(float damage, bool head, Vector3 at, Vector3 dir, bool knife = false, Limb limb = Limb.None)
        {
            if (!Alive)
                return false;
            Struck(at, damage);
            var onMask = head && Masked;
            if (onMask)
            {
                Fx.Sparks(at, -dir);
                Sfx.PlayAt("boss_clang" + Random.Range(1, 4), at, -2f, Random.Range(0.93f, 1.07f));
            }
            else
            {
                Fx.Blood(at, dir, head);
                Sfx.PlayAt("zombie_hit" + Random.Range(1, 4), at, -6f, Random.Range(0.75f, 0.9f));
            }
            if (Puppet)
            {
                struck?.Invoke(this, damage, head, at, dir, knife, limb);
                return false;
            }
            if (anyHitKills)
                damage *= SkullDamage;          // Instant Kill doesn't kill him, it does this
            if (act == "stun")
                damage *= StunnedDamage;
            if (onMask)
            {
                mask -= damage;
                damage *= ThroughMask;
            }
            (lastDir, lastHead, lastLimb) = (dir, head, limb);
            return Hurt(damage);
        }

        bool Hurt(float damage)
        {
            health -= damage;
            if (health <= 0f)
            {
                Die();
                return true;
            }
            if (Masked && (mask <= 0f || health < most * MaskOffAt))
            {
                Acts?.Invoke("mask");
                GoBerserk();
                chargeWait = Mathf.Min(chargeWait, 1f);
                if (rising <= 0f)
                    Begin("roar");
            }
            return false;
        }

        void GoBerserk()
        {
            LoseMask();
            Berserk = true;
            DropRock();
            MaskOff?.Invoke();
        }

        void LoseMask()
        {
            if (!Masked)
                return;
            Masked = false;
            plate.GetComponentInChildren<BoxCollider>().enabled = false;
            plate.SetParent(null, true);
            var loose = new GameObject("Dropped mask") { layer = Layers.Loose };
            loose.transform.SetPositionAndRotation(plate.position, plate.rotation);
            plate.SetParent(loose.transform, true);
            var size = plate.lossyScale.x;
            loose.AddComponent<BoxCollider>().size = new Vector3(0.24f, 0.32f, 0.22f) * size;
            var solid = loose.AddComponent<Rigidbody>();
            solid.mass = 6f;
            solid.linearVelocity = transform.forward * 1.6f + Vector3.up * 3.2f;
            solid.angularVelocity = new Vector3(Random.Range(-6f, 6f), Random.Range(-4f, 4f), Random.Range(-6f, 6f));
            Destroy(loose, 40f);
            Sfx.PlayAt("boss_mask", transform.position + Vector3.up * 2.3f, 4f);
            Fx.Sparks(transform.position + Vector3.up * 2.3f, Vector3.up);
        }

        protected override void Die()
        {
            act = "";
            DropRock();
            LoseMask();
            torch.Drop(transform.forward * 0.8f + Vector3.up * 1.5f);
            Say("boss_roar2", 6f, 0.72f);
            base.Die();
        }

        // ================================================================= voice, shaking ground
        protected override void Speak()
        {
            groan = Random.Range(3f, 6f);
            if (act == "")
                Say("zombie_growl" + Random.Range(1, 6), 5f, Random.Range(0.55f, 0.65f));
        }

        void Shake(float power, float reach)
        {
            var k = power * Mathf.Clamp01(1f - Vector3.Distance(transform.position, you.transform.position) / reach);
            if (k > 0.02f && you.alive)
                you.guns.Shake(k, Random.value < 0.5f ? k : -k);
        }
    }

    /// <summary>A lump of ground Big Weld threw. It flies in an arc to one spot; stand clear of the dark patch.</summary>
    public class BossRock : MonoBehaviour
    {
        const float Speed = 17f, Reach = 2.2f;
        static readonly Vector2 damage = new Vector2(50f, 20f);
        static Mesh lump;

        Vector3 from, to, spin;
        float t, takes;
        Transform rock, shadow;

        /// <summary>Seconds in the air for a throw this far.</summary>
        public static float Flight(float distance) => Mathf.Clamp(distance / Speed, 0.45f, 1.6f);

        public static Transform Make(Transform parent)
        {
            if (!lump)
                lump = Shapes.Lump(0.43f, 5);
            var go = new GameObject("Rock", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = lump;
            go.GetComponent<MeshRenderer>().sharedMaterial = Looks.Solid(new Color(0.23f, 0.21f, 0.19f), 0f, 0.05f);
            return go.transform;
        }

        public static void Throw(Vector3 from, Vector3 to)
        {
            var r = new GameObject("Thrown rock").AddComponent<BossRock>();
            r.from = from;
            r.to = to;
            r.takes = Flight(Vector3.Distance(from, to));
            r.spin = new Vector3(Random.Range(170f, 400f), Random.Range(-170f, 170f), Random.Range(-230f, 230f));
            r.rock = Make(r.transform);
            r.rock.position = from;
            r.shadow = Looks.Quad("Shadow", Looks.Hole, r.transform).transform;
            r.shadow.SetPositionAndRotation(to + Vector3.up * 0.02f, Quaternion.Euler(90, 0, 0));
        }

        void Update()
        {
            t += Time.deltaTime / takes;
            var k = Mathf.Min(t, 1f);
            rock.position = Vector3.Lerp(from, to, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * (0.6f + Vector3.Distance(from, to) * 0.1f));
            rock.Rotate(spin * Time.deltaTime);
            shadow.localScale = Vector3.one * (Reach * Mathf.Lerp(0.5f, 1.5f, k));
            if (t < 1f)
                return;
            Sfx.PlayAt("boss_rubble", to + Vector3.up * 0.3f, 4f, Random.Range(0.9f, 1.05f));
            Fx.GroundHit(to, Reach);
            Boss.HitAround(to, Reach, damage, false);
            Destroy(gameObject);
        }
    }
}
