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
        static readonly Vector3 sprintAtPistol = new Vector3(0.03f, -0.03f, 0.04f), sprintTurnPistol = new Vector3(0.70f, 0.02f, 0.08f);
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
        const float KickSpeed = 0.7f;                   // how fast all of that kicks and settles; lower is slower
        const float PumpSpeed = 1.3f;                   // pumping takes 1 / this many seconds
        const float Pumped = 0.8f;                      // from here on the pump is home again after a shot
        const float Range = 400f;

        readonly Player player;
        readonly List<GunModel> guns = new List<GunModel>();
        readonly ArmRig arms;
        readonly ScopeView scope;
        int current;

        public float aim;                               // 0 from the hip .. 1 aiming
        public bool triggerDown, reloading;
        public float bloom;                             // extra spread from holding the trigger
        public bool endlessReserve = true;              // the shooting range never runs out of ammunition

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

        public GunModel Current => guns[current];
        public int Count => guns.Count;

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
                guns.Add(new GunModel(w, player.gunSpace));
            arms = new ArmRig(player.gunSpace);
            scope = new ScopeView(player.gunView);
            Show(Array.FindIndex(WeaponData.All, w => w.id == "m4"));
        }

        public void Show(int i)
        {
            current = (i + guns.Count) % guns.Count;
            for (var j = 0; j < guns.Count; j++)
                guns[j].root.SetActive(j == current);
            reloading = false;
            raise = 0f;
            pump = 1f;
            flash = 0f;
            cooldown = Mathf.Max(cooldown, 0.25f);
        }

        // ================================================================= shooting and reloading
        public void Update(float dt)
        {
            var g = Current;
            var s = g.stats;
            var step = Controls.NextGun;
            if (step != 0)
            {
                Show(current + step);
                return;
            }
            cooldown -= dt;
            flash -= dt;
            raise = Mathf.Min(1f, raise + dt * 3.2f);
            pump = Mathf.Min(1f, pump + dt * PumpSpeed);
            bloom = Mathf.MoveTowards(bloom, 0f, dt * 0.12f);
            if (pumpSoundIn > 0f && (pumpSoundIn -= dt) <= 0f)
                Sfx.Play(s.id + "_pump", -5f);
            climb = Vector2.Lerp(climb, Vector2.zero, Calc.Toward(cooldown <= 0f ? 5f : 1.5f, dt));

            var wantsAim = Controls.Aim && !player.move.sprinting && !reloading;
            aim = Mathf.MoveTowards(aim, wantsAim ? 1f : 0f, dt * 6.5f);
            triggerWas = triggerDown;
            triggerDown = Controls.Fire;
            if (Controls.Reload)
                StartReload();

            if (reloading && s.LoadsShells)
                LoadShells(dt, g);
            else if (reloading)
                ChangeMag(dt, g);
            else if (triggerDown && (s.auto || !triggerWas) && cooldown <= 0f && raise > 0.6f && !player.move.sprinting)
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
            if (!endlessReserve)
                g.reserve -= rounds;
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
            cooldown = 60f / s.rpm;
            g.inMag--;
            flash = 0.05f;
            Sfx.Shot(s.id);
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
            Fx.MuzzleLight(muzzle);
            Physics.SyncTransforms();           // the zombies' shapes follow their bones
            bool hit = false, head = false, killed = false;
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
            climb += new Vector2(Random.Range(-r, r) * 0.35f, r * Recovers);
            move.yaw += Random.Range(-r, r) * Drift * Mathf.Rad2Deg;
            move.Pitch(r * Stays * Mathf.Rad2Deg);
            kick = Mathf.Min(kick + 0.6f + r * 10f, 1.6f);
            kickRoll = Random.Range(-1f, 1f);
            Shove(s.recoil / ShoveFull, s.auto ? cooldown : 1f);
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
        static readonly List<Zombie> been = new List<Zombie>();
        static readonly IComparer<RaycastHit> nearest = Comparer<RaycastHit>.Create((a, b) => a.distance.CompareTo(b.distance));

        /// <summary>Follows one bullet until it stops. Returns where that is.</summary>
        static Vector3 Bullet(Vector3 from, Vector3 dir, Weapon s, ref bool hit, ref bool head, ref bool killed)
        {
            var count = Physics.RaycastNonAlloc(from, dir, hits, Range, Layers.Shootable, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, 0, count, nearest);
            been.Clear();
            for (var i = 0; i < count; i++)
            {
                var h = hits[i];
                if (h.collider.TryGetComponent<HitPart>(out var part))
                {
                    var z = part.zombie;
                    if (!z.Alive || been.Contains(z))
                        continue;
                    been.Add(z);
                    hit = true;
                    head |= part.head;
                    killed |= z.TakeHit(s.damage * (part.head ? s.head : 1f), part.head, h.point, dir);
                    if (been.Count >= s.pierce)
                        return h.point;
                    continue;
                }
                var steel = h.collider.GetComponentInParent<SteelTarget>();
                Fx.Impact(h.point, h.normal, h.collider.transform, steel);
                if (steel)
                {
                    steel.Struck(s.damage);
                    hit = true;
                }
                return h.point;
            }
            return from + dir * Range;
        }

        // ================================================================= where the gun is on the screen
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
            at += new Vector3(Mathf.Sin(move.bobTime) * 0.012f, -Mathf.Abs(Mathf.Cos(move.bobTime)) * 0.01f, 0) * bob;
            at += new Vector3(-sway.x, sway.y, 0) * (1f - aim * 0.8f);
            at.y -= move.landDip * 0.3f;
            // While aiming the gun must not tip up or turn by itself: bullets go to the middle of the
            // view, so the sight has to stay there. The climb you see is the view's own recoil.
            var turn = new Vector3(0, sway.x * 2f * loose, sway.x * 3f + kickRoll * kick * 0.02f);

            g.sprint = Mathf.Lerp(g.sprint, move.sprinting ? 1f : 0f, Calc.Toward(9f, dt));
            at += (pistol ? sprintAtPistol : sprintAt) * g.sprint;
            turn += (pistol ? sprintTurnPistol : sprintTurn) * g.sprint;
            if (pistol)
                turn += pistolTurn * (loose * (1f - g.sprint));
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
            arms.Pose(g, held, model, shown, pump, kick, reloading ? reloadEmpty : g.inMag <= 0);
            scope.Show(g, held, aim);
        }
    }
}
