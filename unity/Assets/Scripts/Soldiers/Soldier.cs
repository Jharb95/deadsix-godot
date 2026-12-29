using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace DeadSix
{
    /// <summary>
    /// Another player as you see them: the soldier, the gun they're holding, their footsteps, the places you can hit them, and
    /// falling over when they die. Moves smoothly between the updates their computer sends (about 20 a second). Bots are
    /// soldiers too, see Bot.
    /// </summary>
    public class Soldier : MonoBehaviour, IShootable
    {
        const float Sole = 0.02f;                   // thickness of the boot soles
        const float LowersAfter = 1.1f;             // seconds after the last shot before the gun goes back across the chest
        const float FlashTime = 0.06f;
        const float StepLength = 2.3f;              // metres between footsteps
        const float Sinks = 1.6f;                   // seconds it takes a body to sink into the ground
        public float lies = 7f;                     // and how long it lies there before that

        public int id;
        public string title = "Player";             // their name
        public bool Alive { get; private set; } = true;
        public Vector3 Feet => transform.position;
        public SoldierState now;                    // what their computer last said, or what the bot is doing
        public Vector3 Velocity { get; private set; }       // over the ground, in the world

        /// <summary>You hit them. What that does is up to the game: damage, head, knife, the way the bullet went, and the limb it hit.</summary>
        public Action<Soldier, float, bool, bool, Vector3, Limb> struck;

        protected SoldierBody body;
        protected GunModel gun;
        Transform model;
        Dictionary<string, Transform> bones;
        readonly Dictionary<Transform, Quaternion> rest = new Dictionary<Transform, Quaternion>();
        readonly List<GameObject> shapes = new List<GameObject>();
        protected bool down;                        // on their knees, without a gun: a teammate has to help them up
        bool wasDown;
        /// <summary>Nobody to shoot at: a long gun is held slanted across the chest, a pistol hangs in the right hand. Set it before they get a gun.</summary>
        public bool atEase;
        /// <summary>The car they sit in. Without one, somebody who sits isn't drawn.</summary>
        [NonSerialized] public Car ride;
        [NonSerialized] public bool passenger;
        /// <summary>They sit at a table.</summary>
        [NonSerialized] public SoldierBody.Chair chair;
        public bool silent;                         // no sounds: for the soldier that shows yourself
        string gunShown = "";
        int levelShown;
        float crouch, sinceShot = 99f, flash, walked, fallen;
        float knife = -1f, knifeHeard = -1f, reload = -1f, reloadHeard = -1f;
        Vector3 was, moved;

        /// <summary>A new soldier. T: Soldier for people, or a kind of Bot.</summary>
        public static T Make<T>(int id, string title, string look, bool foe, Vector3 at, float yaw) where T : Soldier
        {
            var go = new GameObject("Soldier " + title);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            var s = go.AddComponent<T>();
            s.id = id;
            s.title = title;
            s.now = new SoldierState { at = at, yaw = yaw, gun = "", progress = -1f };
            s.was = at;
            s.Build(look);
            s.Foe = foe;
            if (s.Person)
                people.Add(s);
            return s;
        }

        string look;
        Severed severed;

        void Build(string look)
        {
            this.look = look;
            model = SoldierLooks.Make(look, transform).transform;
            model.localPosition = new Vector3(0, Sole, 0);          // stands on the soles, not on the feet inside the boots
            bones = SoldierLooks.Bones(model);
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var room = skin.localBounds;                        // big enough for every pose: then it isn't worked out every frame, on screen or not
                room.Expand(1.6f);
                skin.localBounds = room;
                foreach (var b in skin.bones)
                    rest[b] = b.localRotation;
            }
            body = new SoldierBody(model, look);
        }

        bool foe;

        /// <summary>Can you hit them? Bullets pass through your own team.</summary>
        public bool Foe
        {
            get => foe;
            set
            {
                if (foe == value)
                    return;
                foe = value;
                Shootables.All.Remove(this);
                foreach (var s in shapes)
                    Destroy(s);
                shapes.Clear();
                if (!foe)
                    return;
                Shootables.All.Add(this);
                var parts = SoldierLooks.Parts(out var meshes);
                for (var i = 0; i < parts.Length; i++)
                {
                    var go = new GameObject("Hit " + parts[i].zone) { layer = Layers.Hit };
                    go.transform.SetParent(bones[parts[i].bone], false);
                    var c = go.AddComponent<MeshCollider>();
                    c.convex = true;
                    c.sharedMesh = meshes[i];
                    var p = go.AddComponent<HitPart>();
                    p.owner = this;
                    p.head = parts[i].zone == "head";
                    p.limb = Limbs.Of(parts[i].bone);
                    shapes.Add(go);
                }
            }
        }

        /// <summary>Everybody else who is a person, not a bot.</summary>
        protected static readonly List<Soldier> people = new List<Soldier>();
        /// <summary>Somebody plays this one.</summary>
        protected virtual bool Person => true;

        void OnDestroy()
        {
            Shootables.All.Remove(this);
            people.Remove(this);
            if (severed)
                Destroy(severed.gameObject);
        }

        /// <summary>What their computer says now.</summary>
        public void Hear(SoldierState s)
        {
            if (Vector3.Distance(transform.position, s.at) > 8f)            // just heard of them: put them there, don't slide them across the map
                transform.position = was = s.at;
            now = s;
        }

        /// <summary>Puts them somewhere right away.</summary>
        public virtual void Place(Vector3 at, float yaw)
        {
            now.at = was = at;
            now.yaw = yaw;
            transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
        }

        public void Arm(string id, int level = 0)
        {
            now.gun = id;
            now.level = level;
            if (gunShown == id && levelShown == level)
                return;
            gunShown = id;
            levelShown = level;
            if (gun != null)
                Destroy(gun.root);
            gun = null;
            if (id != "")
            {
                gun = new GunModel(WeaponData.Get(id), model, layer);
                if (level > 0)
                    gun.SetLevel(level);
                gun.root.SetActive(true);
            }
            Grip();
        }

        void Grip()
        {
            body.atEase = atEase;
            body.Hold(NoGun ? null : gun);
        }

        int layer = Layers.World;

        /// <summary>Which cameras see them, by the layer they're drawn on.</summary>
        public void DrawOn(int layer)
        {
            this.layer = layer;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                r.gameObject.layer = layer;
        }

        /// <summary>
        /// Somebody nobody can see right now doesn't have to be drawn or posed; that's a lot of work with a city full of people.
        /// They still walk, and they can't be hit by your bullets meanwhile.
        /// </summary>
        public void Hide(bool hidden) => model.gameObject.SetActive(!hidden && (!Sits || ride));

        /// <summary>For modes that dress soldiers up.</summary>
        public Transform Model => model;

        public Vector3 Muzzle => gun != null ? gun.muzzle.position : transform.position + Vector3.up * 1.4f;
        public Vector3 Eye => Sits && ride ? ride.HeadAt(passenger) : transform.position + Vector3.up * (Crawls ? 0.62f : Mathf.Lerp(1.6f, 1.05f, crouch));
        public Vector3 Chest => Sits && ride ? ride.HeadAt(passenger) - ride.transform.up * 0.42f : transform.position + Vector3.up * (Crawls ? 0.5f : Mathf.Lerp(1.25f, 0.8f, crouch));
        /// <summary>Where a name goes, above the head.</summary>
        public Vector3 Above => transform.position + Vector3.up * (Crawls ? 1.05f : Mathf.Lerp(2.15f, 1.75f, crouch));

        /// <summary>They fired: the flash, the sound and the kick.</summary>
        public void ShowShot(string with)
        {
            flash = FlashTime;
            sinceShot = 0f;
            body.Shot();
            if (!silent)
                Sfx.ShotAt(with, transform.position + Vector3.up * 1.4f);
        }

        public bool TakeHit(float damage, bool head, Vector3 at, Vector3 dir, bool knife = false, Limb limb = Limb.None)
        {
            Fx.Blood(at, dir, head || knife);
            struck?.Invoke(this, damage, head, knife, dir, limb);
            return false;                           // only the host knows whether that killed them
        }

        // ================================================================= every frame
        /// <summary>For bots: decide what to do, and change `now`.</summary>
        protected virtual void Think(float dt) { }
        /// <summary>For bots, after that: don't walk through people.</summary>
        protected virtual void KeepOff(float dt) { }

        void Update()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f)
                return;
            if (!Alive)
            {
                Sink(dt);
                return;
            }
            Think(dt);
            KeepOff(dt);
            if (rope != null)
                (now.at, now.speed, now.doing, now.pitch) = (rope.at, 0f, 0, 0f);
            if (Sits && !ride && model.gameObject.activeSelf)
                Hide(true);
            Arm(now.gun, now.level);
            transform.position = Vector3.Lerp(transform.position, now.at, dt * 14f);
            transform.rotation = Quaternion.Euler(0, Mathf.LerpAngle(transform.eulerAngles.y, now.yaw, dt * 14f), 0);
            crouch = Mathf.MoveTowards(crouch, now.crouch, dt * 7f);
            Animate(dt);
            Steps();
        }

        bool Is(Doing what) => (now.doing & what) != 0;
        /// <summary>Badly hurt, on hands and knees.</summary>
        public bool Crawls => Is(Doing.Crawl);
        /// <summary>In a car.</summary>
        public bool Sits => Is(Doing.Sit);
        /// <summary>Set: they hang on a rope, and that says where they are. Their gun is on their back.</summary>
        public Helicopter.Rider rope;
        bool NoGun => chair != null || down || Crawls || Sits || Is(Doing.Bandage);

        void Travel(float dt)
        {
            // the speed comes from their computer, the direction from where they're going
            moved = Vector3.Lerp(moved, (transform.position - was) / dt, dt * 12f);
            if (now.speed < 0.3f)
            {
                Velocity = moved = Vector3.zero;
                return;
            }
            var flat = new Vector3(moved.x, 0, moved.z);
            Velocity = (flat.magnitude > 0.2f ? flat.normalized : transform.forward) * now.speed;
        }

        void Animate(float dt)
        {
            sinceShot += dt;
            flash -= dt;
            Travel(dt);
            if (!model.gameObject.activeSelf)
                return;
            Sit(Sits && ride);
            body.rope = rope;
            body.chair = chair;
            body.velocity = new Vector2(-Vector3.Dot(Velocity, transform.right), Vector3.Dot(Velocity, transform.forward));
            body.crouch = crouch;
            body.pitch = now.pitch * Mathf.Deg2Rad;
            body.aiming = Is(Doing.Aim) || sinceShot < LowersAfter;
            body.sprinting = Is(Doing.Sprint);
            body.handsUp = Is(Doing.HandsUp);
            body.airborne = Is(Doing.InAir);
            body.empty = Is(Doing.Empty);
            body.plate = Is(Doing.Plate) ? now.progress : -1f;
            body.inject = Is(Doing.Inject) ? now.progress : -1f;
            body.bandage = Is(Doing.Bandage) ? now.progress : -1f;
            body.crawling = Crawls;
            if (NoGun != wasDown)
            {
                wasDown = NoGun;
                Grip();
            }
            Knife(dt);
            Reload(dt);
            body.Update(dt);
            if (Posed())
                body.Pose();
            if (gun == null)
                return;
            gun.root.SetActive(!NoGun);          // with their hands up it's on their back
            var cam = Camera.main;
            gun.ShowFlash(flash > 0f && !body.handsUp && !NoGun, cam ? cam.transform.position : Vector3.zero);
        }

        const float Size = 0.94f;                                   // of somebody in a car: these cars are low, and the soldiers tall
        float standing = 1f;

        /// <summary>How big they are when they stand. Your own eyes are a bit lower than a soldier's.</summary>
        public float Scale
        {
            set => model.localScale = Vector3.one * (standing = value);
        }

        /// <summary>0..1: a gun held at ease is held up into view, for yourself. up: how far you look up, in degrees.</summary>
        public void Lift(float by, Vector3 eyes, float up)
        {
            body.eyesUp = up;
            body.lift = by;
            body.eyes = Axes.Flip(model.InverseTransformPoint(eyes));
        }

        void Sit(bool sits)
        {
            if (sits != (body.seat != null))
            {
                model.localPosition = new Vector3(0, sits ? 0f : Sole, 0);
                model.localScale = Vector3.one * (sits ? Size : standing);
            }
            body.seat = sits ? ride.Seat(Size, passenger) : null;
        }

        /// <summary>Whoever sits in a car goes where it goes, after it has moved.</summary>
        void LateUpdate()
        {
            if (Alive && body.seat != null && ride)
                transform.SetPositionAndRotation(ride.transform.position, ride.transform.rotation);
            else if (Alive && rope != null)
                transform.SetPositionAndRotation(rope.at, rope.turn);
        }

        const float PoseHalf = 35f, PoseQuarter = 80f;              // metres from the camera: there every second frame does, and every fourth
        int turn = -1;                                              // so they don't all do it in the same frame

        bool Posed()
        {
            if (turn < 0)
                turn = Random.Range(0, 4);
            var cam = Camera.main;
            if (!cam || cam.fieldOfView < 40f)                      // looking through a scope: everybody is close
                return true;
            var far = (cam.transform.position - transform.position).sqrMagnitude;
            var every = far > PoseQuarter * PoseQuarter ? 4 : far > PoseHalf * PoseHalf ? 2 : 1;
            return (Time.frameCount + turn) % every == 0;
        }

        /// <summary>The knife is far too quick for 20 updates a second, so it runs by itself once it starts.</summary>
        void Knife(float dt)
        {
            var stab = Is(Doing.Stab);
            var length = KnifeMoves.Length(stab);
            if (!Is(Doing.Knife))
                knife = knifeHeard = -1f;
            else
            {
                if (knife < 0f)
                {
                    if (!silent)
                        Sfx.PlayAt("knife_swing", Chest, -6f);
                }
                knife = knife < 0f ? now.progress : knife + dt;
                if (now.progress != knifeHeard)
                {
                    knifeHeard = now.progress;
                    if (knife >= length && now.progress < length * 0.6f || Mathf.Abs(knife - now.progress) > length * 0.2f)
                        knife = now.progress;
                }
            }
            body.knife = knife < length ? knife : -1f;
            body.stabbing = stab;
        }

        /// <summary>The reload runs by itself between updates, and is nudged if it drifts from what they're really doing.</summary>
        void Reload(float dt)
        {
            if (Is(Doing.QuickHands))
                dt *= Perks.Reload;
            var before = reload;
            if (!Is(Doing.Reload) || gun == null)
                reload = -1f;
            else if (gun.stats.LoadsShells)
                Shells(dt);
            else
            {
                reload += dt / gun.stats.reload;
                if (before < 0f || Mathf.Abs(reload - now.progress) > 0.08f)
                    reload = now.progress;
                reload = Mathf.Clamp01(reload);
                if (before < ReloadMoves.Drop && reload >= ReloadMoves.Drop && reload < ReloadMoves.In && gun.mag && !silent)
                    DroppedMag.Spawn(gun.mag, gun.mag.position, gun.mag.rotation, Velocity * 0.6f + Vector3.down * 0.6f);
            }
            body.reload = reload;
        }

        /// <summary>One shell at a time: carry on through the step they're in, and go to the next when they do.</summary>
        void Shells(float dt)
        {
            var s = ShellReload.Step(reload);
            if (reload >= 0f)
                reload = Mathf.Min(reload + dt / ShellReload.Seconds(s), s + 0.999f);
            if (now.progress == reloadHeard && reload >= 0f)
                return;
            reloadHeard = now.progress;
            if (reload < 0f || ShellReload.Step(now.progress) != s || Mathf.Abs(reload - now.progress) > 0.2f)
                reload = Mathf.Max(now.progress, 0f);
        }

        void Steps()
        {
            var by = transform.position - was;
            was = transform.position;
            if (by.magnitude > 2f || Is(Doing.InAir) || Sits || rope != null)
                return;
            by.y = 0f;
            walked += by.magnitude;
            if (walked < StepLength)
                return;
            walked = 0f;
            if (crouch < 0.5f && !silent)
                Sfx.PlayAt("step" + Random.Range(1, 5), was, -9f, Random.Range(0.9f, 1.1f));
        }

        // ================================================================= dying
        /// <summary>They're dead: they drop where they stand and let go of the gun. The next life is a new soldier.</summary>
        /// <param name="dir">the way the bullet went</param>
        /// <param name="limb">what that bullet takes off</param>
        public void Fall(Vector3 dir, bool head, Limb limb = Limb.None)
        {
            if (!Alive)
                return;
            Alive = false;
            rope = body.rope = null;
            Hide(false);
            Sit(false);
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                skin.updateWhenOffscreen = true;                    // or it would vanish while lying down
            Foe = false;
            DropGun();
            body.Hold(null);
            var side = transform.right * Vector3.Dot(dir, transform.right);
            var parts = SoldierLooks.Parts(out var meshes);
            severed = Severed.Off(limb, model, bones, SoldierLooks.Get(look).Files);
            if (severed)
                RagDoll.Throw(severed, parts, meshes, rest, Velocity, dir);
            RagDoll.Start(model, parts, meshes, bones, rest, Velocity, side * 0.6f, head, severed);
        }

        void DropGun()
        {
            if (gun == null)
                return;
            gun.ShowFlash(false, Vector3.zero);
            var go = new GameObject("Dropped gun") { layer = Layers.Loose };
            var held = gun.root.transform;
            go.transform.SetPositionAndRotation(held.position, held.rotation);
            held.SetParent(go.transform, true);
            go.AddComponent<BoxCollider>().size = new Vector3(0.06f, 0.16f, 0.6f);
            var b = go.AddComponent<Rigidbody>();
            b.mass = 3f;
            b.linearVelocity = new Vector3(Random.Range(-0.6f, 0.6f), 0.8f, Random.Range(-0.6f, 0.6f));
            b.angularVelocity = new Vector3(Random.Range(-2f, 2f), Random.Range(-2f, 2f), Random.Range(-2f, 2f));
            Destroy(go, lies);
            gun = null;
        }

        void Sink(float dt)
        {
            fallen += dt;
            if (fallen < lies)
                return;
            transform.position += Vector3.down * (1.2f / Sinks * dt);
            if (severed)
                severed.Sink(1.2f / Sinks * dt);
            if (fallen > lies + Sinks)
                Destroy(gameObject);
        }
    }
}
