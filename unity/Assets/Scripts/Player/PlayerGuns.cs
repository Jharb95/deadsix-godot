using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace DeadSix
{
    /// <summary>
    /// The gun in your hands: firing, recoil, reloading, aiming, and how it moves. Ported from the Godot version's
    /// player.gd with the same numbers.
    ///
    /// Two rules to keep: while aiming, the gun never tips or turns by itself (only your view climbs), and
    /// bullets land exactly where the dot is.
    /// </summary>
    public class PlayerGuns
    {
        // seen from the eyes: x right, y up, -z forward. Turns in radians.
        static readonly Vector3 pistolTurn = new Vector3(0.05f, 0.05f, 0.10f);
        static readonly Vector3 sprintAt = new Vector3(-0.04f, -0.04f, 0.02f), sprintTurn = new Vector3(-0.25f, 0.55f, 0.25f);
        const float PistolArmsOut = 0.13f;              // pistols are aimed with the arms stretched further out
        static readonly Vector3 reloadAt = new Vector3(-0.06f, 0.055f, -0.06f), reloadTurn = new Vector3(0.38f, 0.12f, -0.50f);
        static readonly Vector3 tubeAt = new Vector3(-0.13f, 0.10f, -0.20f), tubeTurn = new Vector3(0.55f, 0.22f, -1.05f);
        static readonly Vector3 portAt = new Vector3(-0.10f, 0.03f, -0.06f), portTurn = new Vector3(0.20f, 0.30f, 1.05f);
        static readonly Vector3 longGunOut = new Vector3(-0.01f, 0.015f, -0.12f);

        // the climb of the view, which you control
        const float Recovers = 0.85f;                   // upward kick that settles back down by itself
        const float Stays = 0.6f;                       // upward kick you have to pull back down with the mouse
        const float Drift = 0.3f;                       // most it can wander left or right, which stays too
        // the push of a shot, which springs back
        const float ShoveFull = 0.045f;                 // the recoil that counts as one full shove
        const float ShoveGun = 0.085f;                  // the gun slides back into the shoulder, in metres
        const float ShoveTip = 0.15f;                   // the barrel jumps up (from the hip only), in radians
        const float ShoveTipPistol = 3f;                // and this many times more in one hand
        const float ShoveHead = 0.04f;                  // your head is pushed back, in metres
        const float ShoveView = 0.028f;                 // the view snaps up and comes straight back, in radians
        const float ShoveRoll = 0.022f;                 // and rocks to one side, in radians
        const float ShoveBody = 0.7f;                   // you're knocked back a step, in metres a second
        public const float KickSpeed = 0.7f;                   // how fast all of that kicks and settles; lower is slower
        public const float PumpSpeed = 1.3f;                   // pumping takes 1 / this many seconds
        const float Pumped = 0.8f;                      // from here on the pump is home again after a shot
        const float Range = 400f;
        const float Piece = 25f;                        // a falling bullet is followed in straight pieces this long, in metres

        readonly Player player;
        readonly Dictionary<string, GunModel> rack = new Dictionary<string, GunModel>();       // every gun there is, ready to be picked up
        readonly List<GunModel> guns = new List<GunModel>();                                    // the ones you carry
        public readonly LeftHand left;
        ArmRig arms;
        string wears = "";
        readonly ScopeView scope;
        int current;

        public float aim;                               // 0 from the hip .. 1 aiming
        public bool triggerDown, reloading;
        public float bloom;                             // extra spread from holding the trigger
        public bool endlessReserve = true;              // the shooting range never runs out of ammunition

        /// <summary>Put away: your hands are busy, up, or on a steering wheel.</summary>
        public bool stowed
        {
            get => handsBusy || player.move.seat;
            set => handsBusy = value;
        }
        bool handsBusy;
        /// <summary>You give yourself up: both hands come up empty. Whoever lets you sets it; put the gun away too.</summary>
        public bool handsUp;
        float givenUp;                                  // seconds into it, see SurrenderMoves
        /// <summary>How far along you are with a bandage, 0..1, or -1. Whoever lets you use one sets it every frame; put the gun away too.</summary>
        public float bandage = -1f;
        /// <summary>0: in your hands, 1: over your shoulder and on your back. Whoever puts it there sets it; put it away too.</summary>
        public float slung
        {
            get => onBack;
            set
            {
                if (value >= 1f != onBack >= 1f)
                    player.gunView.enabled = value < 1f;            // your hands are busy, and you see those on your own body
                onBack = value;
            }
        }
        float onBack;
        /// <summary>Bullets hurt less far away, and fall. For modes where people fight people; zombies mode leaves it off.</summary>
        public bool ballistics;
        public bool endlessMag;                         // for testing

        bool triggerWas, reloadEmpty, reloadStop;
        float cooldown, reload, raise = 1f, kick, kickRoll, pump = 1f, pumpSoundIn = -1f, flash;
        int nextCue;
        Vector2 climb;                                  // radians: x to the left, y up
        Vector2 sway, shellLean;

        readonly RecoilSpring shoveGun = new RecoilSpring(3.6f * KickSpeed, 0.6f);
        readonly RecoilSpring shoveTip = new RecoilSpring(3.0f * KickSpeed, 0.5f);
        readonly RecoilSpring shoveView = new RecoilSpring(4.0f * KickSpeed, 0.6f);
        readonly RecoilSpring shoveRoll = new RecoilSpring(4.0f * KickSpeed, 0.4f);
        readonly RecoilSpring[] springs;

        /// <summary>You hit something: was it the head, and did it kill?</summary>
        public event Action<bool, bool> Hit;
        /// <summary>A bullet went into someone: was it the head, did it kill, and was it this shot's first in them?</summary>
        public event Action<IShootable, bool, bool, bool> Struck;
        /// <summary>A bullet stopped here, in a wall, a window or the ground. Once for each pellet.</summary>
        public event Action<Vector3> Landed;

        /// <summary>A shot was fired, once for each pull of the trigger, however many pellets.</summary>
        public event Action<Weapon> Fired;
        /// <summary>Rounds went out of your reserve and into a gun: which gun, and how many.</summary>
        public event Action<GunModel, int> TookReserve;

        public GunModel Current => guns[current];
        public int Count => guns.Count;
        /// <summary>The guns you carry, with what's in them (inMag, reserve, level).</summary>
        public IReadOnlyList<GunModel> Carried => guns;

        // what your eyes should do, in degrees and metres
        public float ViewUp => (climb.y + shoveView.value * ShoveView) * Mathf.Rad2Deg;
        public float ViewSide => -climb.x * Mathf.Rad2Deg;
        public float HeadRoll => shoveRoll.value * ShoveRoll * Mathf.Rad2Deg;
        public float HeadBack => shoveView.value * ShoveHead;
        public float AimFov => Mathf.Min(Prefs.fieldOfView, Current.stats.aimFov * Prefs.fieldOfView / 80f);
        public float LookSlowdown => Mathf.Lerp(1f, Prefs.AimMouseSpeed * AimFov / Prefs.fieldOfView, aim);

        public PlayerGuns(Player player)
        {
            this.player = player;
            springs = new[] { shoveGun, shoveTip, shoveView, shoveRoll };
            foreach (var w in WeaponData.All)
                guns.Add(rack[w.id] = new GunModel(w, player.gunSpace));
            left = new LeftHand(player);
            left.Cut += (z, killed) => Hit?.Invoke(false, killed);
            arms = new ArmRig(player.gunSpace, wears);
            left.Wear(wears);
            scope = new ScopeView(player.gunView);
            Show(Array.FindIndex(WeaponData.All, w => w.id == "m4"));
        }

        public string Wears => wears;

        /// <summary>Which sleeves and gloves you see on yourself, one of SoldierLooks.</summary>
        public void Wear(string look)
        {
            if (look == wears || SoldierLooks.Get(look).arms == SoldierLooks.Get(wears).arms && !Wardrobe.Dressed(look) && !Wardrobe.Dressed(wears))
                return;
            wears = look;
            arms.Remove();
            arms = new ArmRig(player.gunSpace, look);
            left.Wear(look);
        }

        // ================================================================= what you carry
        /// <summary>Carry only these, full of ammunition. The first one is in your hands.</summary>
        public void Carry(params string[] ids)
        {
            guns.Clear();
            foreach (var id in ids)
                guns.Add(Fresh(id, 0));
            Show(0);
        }

        /// <summary>One gun with exactly this much ammunition, added to what you carry.</summary>
        public GunModel Add(string id, int level, int inMag, int reserve)
        {
            var g = Fresh(id, level);
            g.inMag = Mathf.Min(inMag, g.stats.mag);
            g.reserve = reserve;
            if (!guns.Contains(g))
                guns.Add(g);
            return g;
        }

        /// <summary>Exactly these guns with exactly this ammunition. With an empty list you get a borrowed pistol without ammunition.</summary>
        public void Carry(IEnumerable<(string id, int level, int inMag, int reserve)> these)
        {
            guns.Clear();
            foreach (var g in these)
                Add(g.id, g.level, g.inMag, g.reserve);
            if (guns.Count == 0)
                Add("jericho", 0, 0, 0).loan = true;
            Show(0);
        }

        GunModel Fresh(string id, int level)
        {
            var g = rack[id];
            g.loan = false;
            g.SetLevel(level);
            return g;
        }

        /// <summary>The gun you carry of this kind, if it's really yours.</summary>
        public GunModel Own(string id) => guns.Find(g => g.stats.id == id && !g.loan);

        /// <summary>A new gun, or more ammunition if you already have it.</summary>
        public void Give(string id)
        {
            var mine = Own(id);
            if (mine != null)
            {
                mine.Fill();
                Show(guns.IndexOf(mine));
                return;
            }
            Take(id, 0);
        }

        /// <summary>
        /// Puts a gun in your hands: in place of a borrowed pistol, or in a free spot, or otherwise in place of the gun
        /// you're holding.
        /// </summary>
        public void Take(string id, int level)
        {
            var at = guns.FindIndex(g => g.stats.id == id);
            if (at < 0)
                at = guns.FindIndex(g => g.loan);
            if (at < 0 && guns.Count >= player.vitals.GunSlots)
                at = current;
            if (at >= 0)
                guns[at].root.SetActive(false);
            var g = Fresh(id, level);
            if (at < 0)
            {
                at = guns.Count;
                guns.Add(g);
            }
            guns[at] = g;
            Show(at);
        }

        /// <summary>The Temper Press has this gun now. If it was your only one, you get a pistol to hold on to.</summary>
        public void HandOver(GunModel g)
        {
            g.root.SetActive(false);
            guns.Remove(g);
            if (guns.Count == 0)
            {
                guns.Add(Fresh("jericho", 0));
                guns[0].loan = true;
            }
            Show(0);
        }

        /// <summary>Only so many fit in your pockets.</summary>
        public void DropExtra()
        {
            while (guns.Count > player.vitals.GunSlots)
            {
                guns[guns.Count - 1].root.SetActive(false);
                guns.RemoveAt(guns.Count - 1);
            }
            if (current >= guns.Count)
                Show(guns.Count - 1);
        }

        /// <summary>Max Ammo. A reload you're in the middle of still has to be finished.</summary>
        public void FillAll()
        {
            foreach (var g in guns)
            {
                var had = g.inMag;
                g.Fill();
                if (reloading && g == Current)
                    g.inMag = had;
            }
        }

        public void StopReload() => reloading = false;

        void PutAway()
        {
            reloading = false;
            left.Stop();
        }

        /// <summary>Knocks your view, for things other than your own shots.</summary>
        public void Shake(float view, float roll)
        {
            shoveView.Hit(view);
            shoveRoll.Hit(roll);
        }

        public void Show(int i)
        {
            current = (i + guns.Count) % guns.Count;
            foreach (var g in rack.Values)
                g.root.SetActive(g == Current);
            reloading = false;
            raise = 0f;
            pump = 1f;
            flash = 0f;
            cooldown = Mathf.Max(cooldown, 0.25f);
        }

        // ================================================================= shooting and reloading
        public void Update(float dt)
        {
            if (stowed)
                PutAway();
            left.Wrap(bandage, dt);
            givenUp = SurrenderMoves.Next(givenUp, handsUp && stowed && player.alive, dt);
            var g = Current;
            var s = g.stats;
            var step = Controls.NextGun;
            var place = Controls.GunPlace;
            if (!left.Busy && !stowed && (step != 0 && guns.Count > 1 || place > 0 && place <= guns.Count && place - 1 != current))
            {
                Show(place > 0 ? place - 1 : current + step);
                return;
            }
            if (!stowed)
                left.Update(dt);
            var quick = player.vitals.Has("trigger") ? Perks.Fire : 1f;
            var hands = player.vitals.Has("hands") ? Perks.Reload : 1f;
            cooldown -= dt;
            flash -= dt;
            raise = Mathf.MoveTowards(raise, (stowed || left.Wrapping || givenUp > 0.3f) && onBack <= 0f ? 0f : 1f, dt * 3.2f);
            pump = Mathf.Min(1f, pump + dt * PumpSpeed * quick);
            bloom = Mathf.MoveTowards(bloom, 0f, dt * 0.12f);
            if (pumpSoundIn > 0f && (pumpSoundIn -= dt) <= 0f)
                Sfx.Play(s.id + "_pump", -5f);
            climb = Vector2.Lerp(climb, Vector2.zero, Calc.Toward(cooldown <= 0f ? 5f : 1.5f, dt));

            var wantsAim = Controls.Aim && !stowed && !player.move.sprinting && !reloading && !left.Busy;
            aim = Mathf.MoveTowards(aim, wantsAim ? 1f : 0f, dt * 6.5f);
            triggerWas = triggerDown;
            triggerDown = Controls.Fire;
            if (Controls.Reload && !left.Busy && !stowed)
                StartReload();

            if (reloading && s.LoadsShells)
                LoadShells(dt * hands, g);
            else if (reloading)
                ChangeMag(dt * hands, g);
            else if (triggerDown && (s.auto || !triggerWas) && cooldown <= 0f && raise > 0.6f && !stowed && givenUp <= 0f && !player.move.sprinting && !left.Busy)
            {
                if (g.inMag > 0)
                    Fire(g);
                else
                {
                    if (!triggerWas)
                        Sfx.Play(s.id + "_dry", -6f);
                    StartReload();
                }
            }
            g.ShowFlash(flash > 0f, aim);
        }

        void StartReload()
        {
            var g = Current;
            if (reloading || g.inMag >= g.stats.mag || g.reserve <= 0)
                return;
            reloading = true;
            reloadEmpty = g.inMag <= 0;
            reloadStop = false;
            nextCue = 0;
            reload = g.stats.LoadsShells ? (reloadEmpty ? ShellReload.Open : ShellReload.Reach) : 0f;
        }

        void ChangeMag(float dt, GunModel g)
        {
            var before = reload;
            reload += dt / g.stats.reload;
            if (before < ReloadMoves.Drop && reload >= ReloadMoves.Drop)
                DropMag(g);
            // what it sounds like, in time with the hands. The bolt only has to be worked when the gun was shot empty.
            if (nextCue == 0 && reload > ReloadMoves.Out)
                Cue(g, "_out");
            if (nextCue == 1 && reload > 0.63f)
                Cue(g, "_in");
            if (nextCue == 2 && reload > 0.84f && reloadEmpty)
                Cue(g, "_bolt");
            if (reload < 1f)
                return;
            var take = Mathf.Min(g.stats.mag - g.inMag, g.reserve);
            g.inMag += take;
            Spend(g, take);
            reloading = false;
        }

        void Cue(GunModel g, string sound)
        {
            Sfx.Play(g.stats.id + sound, -5f, Random.Range(0.97f, 1.03f));
            nextCue++;
        }

        void Spend(GunModel g, int rounds)
        {
            if (endlessReserve)
                return;
            g.reserve -= rounds;
            TookReserve?.Invoke(g, rounds);
        }

        /// <summary>
        /// The shotgun's reload. Every shell counts as soon as it's in, so nothing is lost if you swap guns.
        /// Fire stops it: the shell in your hand still goes in, then you shoot.
        /// </summary>
        void LoadShells(float dt, GunModel g)
        {
            if (pump < Pumped)
                return;                         // finish pumping the last shot first
            if (triggerDown && !triggerWas)
                reloadStop = true;
            var before = reload;
            var now = ShellReload.Advance(before, dt, Mathf.Min(g.stats.mag - g.inMag, g.reserve), reloadStop);
            bool Passes(float at) => before < at && (now >= at || now < 0f);
            if (Passes(ShellReload.Open + 0.10f))
                Sfx.Play(g.stats.id + "_open", -5f);
            if (Passes(ShellReload.Close + 0.55f))
                Sfx.Play(g.stats.id + "_close", -5f);
            if (ShellReload.WentIn(before, now))
            {
                g.inMag++;
                Spend(g, 1);
                Sfx.Play($"{g.stats.id}_shell{g.inMag % 2 + 1}", -5f, Random.Range(0.96f, 1.04f));
            }
            if (now >= 0f)
            {
                reload = now;
                return;
            }
            reloading = false;
            if (reloadStop && g.inMag > 0)
                Fire(g);
        }

        /// <summary>How far along the reload you see is, or -1.</summary>
        float ReloadShown => !reloading ? -1f : !Current.stats.LoadsShells ? Mathf.Clamp01(reload) : pump >= Pumped ? reload : -1f;

        /// <summary>What others see your hands doing, and how far along it is.</summary>
        public Doing Now(out float progress)
        {
            // "when you put your hands up, there isn't an animation for it when you're viewing the character in third person" (Muzz):
            // only the raid told the others, so the soldier you watch from behind never heard of it
            if (handsUp && stowed)
            {
                progress = -1f;
                return Doing.HandsUp;
            }
            var d = left.Now(out progress);
            if (d == 0 && ReloadShown >= 0f)
            {
                d = Doing.Reload;
                progress = ReloadShown;
            }
            if (aim > 0.3f)
                d |= Doing.Aim;
            if (reloading ? reloadEmpty : Current.inMag <= 0)
                d |= Doing.Empty;
            if (player.vitals.Has("hands"))
                d |= Doing.QuickHands;
            return d;
        }

        void DropMag(GunModel g)
        {
            if (!g.mag)
                return;
            DroppedMag.Spawn(g.mag, InWorld(g.mag.position), g.mag.rotation, player.move.velocity * 0.7f + Vector3.down * 0.9f);
        }

        /// <summary>
        /// The gun is drawn by its own camera with a narrower view. This gives the place in the world where something has to
        /// be so that it shows up in the same spot, and at the same size, as on the gun.
        /// </summary>
        Vector3 InWorld(Vector3 onGun)
        {
            var eye = player.view.transform;
            var p = eye.InverseTransformPoint(onGun);
            p.z *= Mathf.Tan(player.gunView.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(player.view.fieldOfView * 0.5f * Mathf.Deg2Rad);
            return eye.TransformPoint(p);
        }

        // ================================================================= one shot
        void Fire(GunModel g)
        {
            var s = g.stats;
            var move = player.move;
            cooldown = 60f / s.rpm / (player.vitals.Has("trigger") ? Perks.Fire : 1f);
            if (!endlessMag)
                g.inMag--;
            flash = 0.05f;
            Sfx.Shot(s.id);
            Fired?.Invoke(s);
            if (s.pump)
            {
                pump = 0f;
                pumpSoundIn = 0.30f / PumpSpeed;
            }

            // spread: wider when moving or jumping, tighter crouched or aiming
            var spread = Spread;
            bloom = Mathf.Min(bloom + s.recoil * 0.5f, 0.06f);

            var eye = player.view.transform;
            var muzzle = InWorld(g.muzzle.position);
            Fx.MuzzleLight(muzzle, eye.forward);
            Physics.SyncTransforms();           // the zombies' shapes follow their bones
            bool hit = false, head = false, killed = false;
            struck.Clear();
            for (var i = 0; i < s.pellets; i++)
            {
                var a = Random.value * Calc.Tau;
                var m = Mathf.Sqrt(Random.value) * spread;
                var dir = (eye.forward + eye.right * (Mathf.Cos(a) * m) + eye.up * (Mathf.Sin(a) * m)).normalized;
                var end = Bullet(eye.position, dir, s, ref hit, ref head, ref killed);
                if (i == 0 || i % 3 == 0)
                    Fx.Tracer(muzzle, end);
            }
            if (hit)
                Hit?.Invoke(head, killed);

            // recoil: part of it recovers by itself, the rest stays (pull down to control it)
            var r = s.recoil * Mathf.Lerp(1f, 0.55f, aim) * Mathf.Lerp(1f, 0.8f, move.crouch);
            var up = r * Tuning.Of("recoil");
            climb += new Vector2(Random.Range(-up, up) * 0.35f, up * Recovers);
            move.yaw += Random.Range(-up, up) * Drift * Mathf.Rad2Deg;
            move.Pitch(up * Stays * Mathf.Rad2Deg);
            kick = Mathf.Min(kick + (0.6f + r * 10f) * Tuning.Of("kick"), 1.6f * Mathf.Max(1f, Tuning.Of("kick")));
            kickRoll = Random.Range(-1f, 1f);
            Shove(s.recoil / ShoveFull * Tuning.Of("kick"), s.auto ? cooldown : 1f);
        }

        /// <summary>How far off a shot can go right now, in radians.</summary>
        public float Spread
        {
            get
            {
                var s = Current.stats;
                var moving = Mathf.Clamp01(player.move.Speed / PlayerMove.WalkSpeed);
                var hip = s.spread * (1f + moving * 0.7f + (player.move.grounded ? 0f : 1.2f));
                // aimed shots stay on the sight, however long you hold the trigger
                return Mathf.Lerp(hip, s.aimSpread, aim) * Mathf.Lerp(1f, 0.8f, player.move.crouch) + bloom * (1f - aim);
            }
        }

        /// <summary>
        /// The push of a shot: gun into the shoulder, head and view knocked back, and for the big guns your whole body too.
        /// gap: seconds until the next shot. Slow springs pile up under quick shots, so those push less each.
        /// </summary>
        void Shove(float power, float gap)
        {
            var body = ShoveBody * power * power;       // squared: you only notice it on big guns
            power *= Mathf.Lerp(KickSpeed, 1f, Mathf.Clamp01(gap / 0.4f));
            shoveGun.Hit(power);
            shoveTip.Hit(power);
            shoveView.Hit(power);
            shoveRoll.Hit(power * Random.Range(0.5f, 1f) * (Random.value < 0.5f ? 1f : -1f));
            player.move.velocity -= player.transform.forward * body;
        }

        static readonly RaycastHit[] hits = new RaycastHit[64];
        static readonly List<IShootable> been = new List<IShootable>(), struck = new List<IShootable>();
        static readonly IComparer<RaycastHit> nearest = Comparer<RaycastHit>.Create((a, b) => a.distance.CompareTo(b.distance));

        /// <summary>Follows one bullet until it stops. Returns where that is.</summary>
        Vector3 Bullet(Vector3 from, Vector3 dir, Weapon s, ref bool hit, ref bool head, ref bool killed)
        {
            been.Clear();
            RagDoll last = null;
            var car = new CarGlass.Pass();
            var at = from;
            for (var gone = 0f; gone < Range;)
            {
                // straight up to where the sight is set for, then along the curve
                var next = !ballistics ? Range : gone < s.zero ? s.zero : Mathf.Min(gone + Piece, Range);
                var to = from + dir * next;
                if (ballistics)
                    to += Vector3.down * Ballistics.Drop(s, next);
                if (Flies(from, at, to, s, ref last, ref car, ref hit, ref head, ref killed, out var end))
                    return end;
                at = to;
                gone = next;
            }
            return at;
        }

        /// <summary>One straight piece of a bullet's way. Returns true if it stops there, and where.</summary>
        bool Flies(Vector3 gun, Vector3 from, Vector3 to, Weapon s, ref RagDoll last, ref CarGlass.Pass car, ref bool hit, ref bool head, ref bool killed, out Vector3 end)
        {
            var dir = (to - from).normalized;
            var count = Physics.RaycastNonAlloc(from, dir, hits, Vector3.Distance(from, to), Layers.Shootable | 1 << Layers.Loose | 1 << Layers.Glass, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, 0, count, nearest);
            for (var i = 0; i < count; i++)
            {
                var h = hits[i];
                if (CarGlass.EndsBefore(ref car, from, dir, h.distance, out var inside))
                {
                    // it came in through a window and is stuck in a seat or a door
                    end = inside.point;
                    Landed?.Invoke(end);
                    return true;
                }
                end = h.point;
                var damage = s.damage * (ballistics ? Ballistics.Left(s, Vector3.Distance(gun, h.point)) : 1f);
                if (h.collider.TryGetComponent<HitPart>(out var part))
                {
                    var z = part.owner;
                    if (!z.Alive || been.Contains(z))
                        continue;
                    been.Add(z);
                    hit = true;
                    head |= part.head;
                    var fell = z.TakeHit(damage * (part.head ? s.head : 1f), part.head, h.point, dir, false, part.limb);
                    killed |= fell;
                    Struck?.Invoke(z, part.head, fell, !struck.Contains(z));
                    struck.Add(z);
                    if (been.Count >= s.pierce)
                        return true;
                    continue;
                }
                if (h.collider.gameObject.layer == Layers.Glass)
                {
                    // a pane cracks or comes down, and the bullet goes on
                    if (h.collider.TryGetComponent<Pane>(out var pane))
                        pane.Shot(h.point, dir);
                    continue;
                }
                if (h.collider.gameObject.layer == Layers.Loose)
                {
                    // a body on the ground: it jerks and bleeds, and the bullet goes on. Other loose things are too small to matter
                    if (h.collider.TryGetComponent<DeadPart>(out var dead) && dead.doll != last)
                    {
                        last = dead.doll;
                        last.Hit(h.point, dir, damage);
                        Fx.Blood(h.point, dir, false);
                        Sfx.PlayAt("zombie_hit" + Random.Range(1, 4), h.point, -10f, Random.Range(0.8f, 1f));
                    }
                    continue;
                }
                // a car: through a window it flies on, into the car and maybe out the other side. Its metal stops it
                if (CarGlass.GoesOn(ref car, h, from, dir, true, out var metal))
                    continue;
                Fx.Impact(h.point, h.normal, h.collider.transform, metal);
                Landed?.Invoke(h.point);
                return true;
            }
            if (CarGlass.EndsBefore(ref car, from, dir, Vector3.Distance(from, to), out var stuck))
            {
                end = stuck.point;
                Landed?.Invoke(end);
                return true;
            }
            end = to;
            return false;
        }

        // ================================================================= where the gun is on the screen
        /// <summary>The muzzle goes up, and the gun over your right shoulder.</summary>
        void Shoulder(ref Vector3 at, ref Vector3 turn)
        {
            if (onBack <= 0f)
                return;
            var up = Calc.Smooth(0f, 0.55f, onBack);
            var back = Calc.Smooth(0.35f, 1f, onBack);
            at += new Vector3(0.02f, 0.07f, 0.02f) * up + new Vector3(0.20f, 0.16f, 0.62f) * back;
            turn += new Vector3(0.95f, 0.25f, -0.35f) * up + new Vector3(0.7f, 0.2f, 0f) * back;
        }

        public void PlaceGun(float dt)
        {
            foreach (var spring in springs)
                spring.Update(dt);
            var g = Current;
            var move = player.move;
            var pistol = g.stats.OneHanded;
            kick = Mathf.MoveTowards(kick, 0f, dt * 7f * KickSpeed);
            var mouse = Vector2.ClampMagnitude(new Vector2(Controls.Look.x, -Controls.Look.y) / dt * 0.00002f, 0.05f);
            sway = Vector2.Lerp(sway, mouse, Calc.Toward(8f, dt));

            var eased = Calc.Ease(aim);
            var loose = 1f - eased;
            var bob = Mathf.Clamp(move.Speed / PlayerMove.WalkSpeed, 0f, 1.5f) * (1f - aim * 0.9f) * (move.grounded ? 1f : 0.2f);
            var at = Vector3.Lerp(g.hip, g.aim - new Vector3(0, 0, pistol ? PistolArmsOut : 0f), eased);
            var swing = new Vector3(Mathf.Sin(move.bobTime) * 0.012f, -Mathf.Abs(Mathf.Cos(move.bobTime)) * 0.01f, 0) * bob;
            swing += new Vector3(-sway.x, sway.y, 0) * (1f - aim * 0.8f);
            swing.y -= move.landDip * 0.3f;
            at += swing;
            // While aiming the gun must not tip up or turn by itself: bullets go to the middle of the
            // view, so the sight has to stay there. The climb you see is the view's own recoil.
            var turn = new Vector3(0, sway.x * 2f * loose, sway.x * 3f + kickRoll * kick * 0.02f);

            g.sprint = Mathf.Lerp(g.sprint, move.sprinting ? 1f : 0f, Calc.Toward(9f, dt));
            if (pistol)
            {
                PistolRun.At(move.bobTime, out var runAt, out var runTurn);
                at = Vector3.Lerp(at, runAt + new Vector3(-sway.x, sway.y - move.landDip * 0.3f, 0), g.sprint);
                turn = Vector3.Lerp(turn + pistolTurn * loose, runTurn, g.sprint);
            }
            else
            {
                at += sprintAt * g.sprint;
                turn += sprintTurn * g.sprint;
            }
            var away = g.sprint;

            // reload: dip, tilt, jolt
            var shown = ReloadShown;
            var shells = shown >= 0f && g.stats.LoadsShells;
            shellLean = Vector2.Lerp(shellLean, shells ? ShellReload.Lean(shown) : Vector2.zero, Calc.Toward(11f, dt));
            at += tubeAt * shellLean.x + portAt * shellLean.y;
            turn += tubeTurn * shellLean.x + portTurn * shellLean.y;
            away = Mathf.Max(away, Mathf.Min(shellLean.x + shellLean.y, 1f));
            if (shown >= 0f)
            {
                var jolt = shells ? ShellReload.Jolt(shown) : ReloadMoves.Jolt(shown, reloadEmpty);
                if (!shells)
                {
                    var tilt = ReloadMoves.Tilt(shown);
                    at += reloadAt * tilt;
                    turn += reloadTurn * tilt;
                    away = Mathf.Max(away, tilt);
                }
                at += new Vector3(0, jolt.x, jolt.y);
                turn.x += jolt.x * 2f;
            }
            if (!pistol)
                at += longGunOut * away;
            // raise after a swap
            var up = 1f - Calc.Ease(raise);
            at.y -= up * 0.25f;
            turn.x -= up * 0.6f;
            if (pump < 1f)
                at.z += Mathf.Sin(pump * Mathf.PI) * 0.015f;
            left.Lower(ref at, ref turn);
            Shoulder(ref at, ref turn);
            if (!player.alive)
                at.y -= 0.5f;

            // where the hands want the gun is smoothed; the shove goes on top, so it keeps its snap
            g.heldAt = Vector3.Lerp(g.heldAt, at, Calc.Toward(22f, dt));
            g.heldTurn = Vector3.Lerp(g.heldTurn, turn, Calc.Toward(18f, dt));
            var slide = shoveGun.value * Mathf.Lerp(ShoveGun, g.slideAim, aim);
            if (aim > 0.5f)
                slide = Mathf.Min(slide, g.slideMost);
            var tip = shoveTip.value * ShoveTip * (pistol ? ShoveTipPistol : 1f) * loose;
            var held = new Place(g.heldAt + new Vector3(0, 0, slide), Calc.Turn(g.heldTurn + new Vector3(tip, 0, 0)));
            var model = g.Hold(held);
            arms.Pose(g, held, model, shown, pump, kick, reloading ? reloadEmpty : g.inMag <= 0, left, swing, givenUp, Mathf.Clamp01(move.Speed / PlayerMove.WalkSpeed));
            scope.Show(g, held, aim);
        }
    }
}
