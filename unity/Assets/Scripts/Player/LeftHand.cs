using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace DeadSix
{
    /// <summary>
    /// What your left hand does besides holding the gun: the knife, putting a plate in your vest, and jabbing an injector
    /// into your leg (see StimMoves). Wrapping a bandage round it takes both hands (see BandageMoves). The gun is out of the way meanwhile and can't be used. The knife and the plate move as in the Godot version.
    /// </summary>
    public class LeftHand
    {
        const float PlateTime = 1.3f, PlateLocks = 0.8f;                    // seconds, and how far through it clicks into place

        /// <summary>How far through, where, and turned how (degrees). Seen from the eyes.</summary>
        readonly struct Key
        {
            public readonly float t;
            public readonly Vector3 at, turn;

            public Key(float t, Vector3 at, Vector3 turn)
            {
                this.t = t;
                this.at = at;
                this.turn = turn;
            }
        }

        // up from the belt, a look at it, then down into the front of the vest
        static readonly Key[] plateKeys =
        {
            new Key(0f, new Vector3(-0.10f, -0.42f, -0.36f), new Vector3(-30, 40, 20)),
            new Key(0.24f, new Vector3(-0.02f, -0.03f, -0.42f), new Vector3(4, 62, 4)),
            new Key(0.50f, new Vector3(-0.01f, -0.02f, -0.41f), new Vector3(0, 66, 0)),
            new Key(0.62f, new Vector3(0f, 0.01f, -0.36f), new Vector3(-8, 72, -3)),            // lifted over the edge of the vest
            new Key(0.80f, new Vector3(0f, -0.26f, -0.26f), new Vector3(-14, 80, 0)),           // pushed down into it
            new Key(1f, new Vector3(-0.05f, -0.42f, -0.30f), new Vector3(-14, 70, 0)),
        };
        readonly Player player;
        readonly Transform knife, plate;
        readonly StimMoves.Model injector;
        BandageMoves.Strip bandage;
        readonly Quaternion[] fromFingers = new Quaternion[Grips.Joints], lastFingers = new Quaternion[Grips.Joints];
        Place from, last;
        float cut = -1f, cutWait, plating = -1f, injecting = -1f;           // -1: not doing it. cut in seconds, the others 0..1
        float wrapping = -1f, letGo;                                        // how far the bandage is; 0..1 while you drop it halfway
        bool stab;
        IShootable victim;
        string perk;

        /// <summary>The knife went in: into whom, and did it kill?</summary>
        public event Action<IShootable, bool> Cut;

        public bool Busy => cut >= 0f || plating >= 0f || injecting >= 0f;
        /// <summary>Is this perk on its way into your leg right now?</summary>
        public bool Holds(string id) => Injecting && perk == id;
        public bool Injecting => injecting >= 0f;

        public LeftHand(Player player)
        {
            this.player = player;
            knife = Thing("knife", player.gunSpace, Layers.Gun);
            plate = Thing("plate", player.gunSpace, Layers.Gun);
            injector = new StimMoves.Model(player.gunSpace, Layers.Gun);
        }

        /// <summary>Whose sleeves the bandage goes round, one of SoldierLooks.</summary>
        public void Wear(string look)
        {
            bandage?.Remove();
            bandage = new BandageMoves.Strip(player.gunSpace, Layers.Gun, look);
        }

        /// <summary>A "knife" or "plate" to hold, or a "stim" (the injector), hidden until you show it.</summary>
        public static Transform Thing(string name, Transform space, int layer)
        {
            var size = name == "knife" ? 0.38f : 1f;
            var inside = name == "knife" ? new Place(new Vector3(0, 0, 0.04f), Calc.About(Vector3.up, Mathf.PI))
                : name == "plate" ? new Place(new Vector3(0.0125f, -0.29f, -0.02f), Calc.FromAxes(new Vector3(0, 0, 1), new Vector3(0, 1, 0), new Vector3(-1, 0, 0)))
                : StimMoves.Inside;
            var root = new GameObject("Hand " + name).transform;
            root.SetParent(space, false);
            var model = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("Things/" + name), root, false).transform;
            Axes.Put(model, inside);
            model.localScale = Vector3.one * size;
            Layers.Set(root.gameObject, layer);
            root.gameObject.SetActive(false);
            return root;
        }

        /// <summary>Shows everything once, so nothing has to load in the middle of a fight.</summary>
        public void ShowAll(bool on)
        {
            foreach (var t in new[] { knife, plate, injector.root })
            {
                t.gameObject.SetActive(on);
                Axes.Put(t, new Place(new Vector3(0, 0, -0.5f), Quaternion.identity));
            }
            if (on)
                bandage.ShowSomewhere(new Vector3(0, 0, -0.5f));
            else
                bandage.Hide();
        }

        // ================================================================= starting something
        public void Knife()
        {
            if (cutWait > 0f || injecting >= 0f || !player.vitals.alive)
                return;
            cutWait = KnifeMoves.Again;
            cut = 0f;
            plating = -1f;                      // drops what you were doing; you keep the plate
            from = last;
            Array.Copy(lastFingers, fromFingers, lastFingers.Length);
            player.guns.StopReload();
            Sfx.Play("knife_swing", -4f, Random.Range(0.95f, 1.1f));
            victim = Closest();
            stab = victim != null;
            player.guns.Shake(0f, stab ? -0.5f : -0.9f);                // your head leans into it
        }

        IShootable Closest()
        {
            IShootable best = null;
            var near = KnifeMoves.Reach + 0.4f;
            var eye = player.view.transform;
            foreach (var z in Shootables.All)
            {
                var to = z.Feet + Vector3.up - eye.position;
                if (!z.Alive || to.magnitude > near || Vector3.Dot(to.normalized, eye.forward) < 0.55f)
                    continue;
                near = to.magnitude;
                best = z;
            }
            return best;
        }

        public void Plate()
        {
            if (Busy || !player.vitals.CanUsePlate)
                return;
            plating = 0f;
            player.guns.StopReload();
            Sfx.Play("plate_out", -6f);
        }

        public void Inject(string id)
        {
            perk = id;
            injecting = 0f;
            player.guns.StopReload();
            injector.Paint(Looks.FromHex(Perks.Get(id).color));
        }

        /// <summary>You went down: drop everything.</summary>
        public void Stop() => cut = plating = injecting = -1f;

        // ================================================================= the bandage
        const float DropsIt = 0.16f;                                        // seconds until your hands are out of view when you stop halfway

        /// <summary>There's a bandage in your hands, so not a gun.</summary>
        public bool Wrapping => wrapping >= 0f;

        /// <summary>Every frame: how far along the bandage is, or -1 if you're not at it (any more).</summary>
        public void Wrap(float to, float dt)
        {
            if (to >= 0f)
            {
                foreach (var pull in BandageMoves.Pulls)
                    if (wrapping >= 0f && wrapping < pull && to >= pull)
                        Sfx.Play("rustle", -9f, Random.Range(1.25f, 1.45f));
                wrapping = to;
                letGo = 0f;
            }
            else if (wrapping >= 0f && (wrapping > 0.95f || (letGo += dt / DropsIt) >= 1f))
            {
                wrapping = -1f;
                bandage.Hide();
            }
        }

        // where the shoulders and elbows go, seen from the eyes: the elbows are out to the sides, so the left forearm lies flat
        static readonly Vector3 wrapShoulder = new Vector3(0.24f, -0.22f, 0.02f), wrapElbow = new Vector3(0.9f, 0.15f, 0.1f);
        static readonly Vector3 wrapShoulderL = new Vector3(-0.33f, -0.30f, -0.12f), wrapElbowL = new Vector3(-0.85f, 0.74f, -0.5f);

        /// <summary>Both arms, from the gun to the bandage. Everything seen from the eyes; swing: how much you bob as you walk.</summary>
        public void PoseWrap(ArmBones left, ArmBones right, Vector3 leftShoulder, Vector3 leftElbow, Hand onGunLeft, Hand onGunRight, Vector3 shoulder, Vector3 elbow, Vector3 swing)
        {
            var eyes = new Place(swing + Vector3.down * (0.36f * Calc.Ease(Mathf.Clamp01(letGo))), Quaternion.identity);
            var k = BandageMoves.InHands(wrapping);
            left.Reach(Vector3.Lerp(leftShoulder, wrapShoulderL, k), Grips.Blend(onGunLeft, BandageMoves.Left(wrapping, left.arm, eyes), k), Vector3.Lerp(leftElbow, wrapElbowL, k));
            var hand = BandageMoves.Right(wrapping, left.arm, right.arm, eyes, player.guns.Wears);
            right.Reach(Vector3.Lerp(shoulder, wrapShoulder, k), Grips.Blend(onGunRight, hand, k), Vector3.Lerp(elbow, wrapElbow, k));
            if (k > 0.5f)
                bandage.Show(wrapping, left.arm, eyes);
            else
                bandage.Hide();
        }

        // ================================================================= every frame
        public void Update(float dt)
        {
            cutWait -= dt;
            if (cut >= 0f)
            {
                var before = cut;
                cut += dt;
                if (stab && before < KnifeMoves.Hits && cut >= KnifeMoves.Hits)
                    GoesIn();
                if (cut >= KnifeMoves.Length(stab))
                    cut = -1f;
            }
            if (plating >= 0f)
            {
                var before = plating;
                plating += dt / PlateTime;
                if (before < PlateLocks && plating >= PlateLocks)
                {
                    player.vitals.UsePlate();
                    Sfx.Play("plate_in", -2f);
                }
                if (plating >= 1f)
                    plating = -1f;              // keep holding the key and the next one follows
            }
            if (injecting >= 0f)
            {
                var before = injecting;
                injecting += dt / StimMoves.Time;
                if (before < StimMoves.CapOff && injecting >= StimMoves.CapOff)
                    Sfx.Play("perk_cap", -5f);
                if (before < StimMoves.Jab && injecting >= StimMoves.Jab)
                {
                    Sfx.Play("perk_jab", -2f);
                    player.guns.Shake(0.7f, 0.5f);
                    player.GivePerk(perk);
                }
                if (injecting >= 1f)
                    injecting = -1f;
            }
            if (Controls.Knife)
                Knife();
            else if (Controls.Plate)
                Plate();
        }

        void GoesIn()
        {
            player.guns.Shake(0.45f, 0f);
            if (victim == null || !victim.Alive)
                return;
            var killed = victim.TakeHit(KnifeMoves.Damage, false, victim.Feet + Vector3.up * 1.2f, player.view.transform.forward, true);
            Sfx.Play("knife_hit", -2f);
            Cut?.Invoke(victim, killed);
        }

        // ================================================================= where everything is
        /// <summary>Lowers the gun out of the way.</summary>
        public void Lower(ref Vector3 at, ref Vector3 turn)
        {
            if (cut >= 0f)
            {
                var away = KnifeMoves.GunAway(cut, stab);
                at += new Vector3(0.06f, -0.28f, 0.05f) * away;
                turn += new Vector3(-0.5f, 0.2f, 0.3f) * away;
            }
            var down = There(plating, 0.16f, 0.18f);
            at += new Vector3(0.05f, -0.20f, 0.05f) * down;
            turn += new Vector3(-0.45f, 0.25f, 0.3f) * down;
            // for an injector it stays up in your right hand, moved aside
            var aside = There(injecting, 0.10f, 0.14f);
            at += StimMoves.GunAside * aside;
            turn += StimMoves.GunTurn * aside;
            if (Wrapping)
                at.y -= 0.30f * BandageMoves.GunAway(wrapping);
        }

        /// <summary>0 before and after, 1 in between; `into` and `outOf` are shares of the whole.</summary>
        static float There(float t, float into, float outOf) =>
            t < 0f ? 0f : Calc.Ease(Mathf.Clamp01(Mathf.Min(t / into, (1f - t) / outOf)));

        // for the soldiers you see doing it. t: 0..1; k: how far the hand has gone from the gun to the thing
        public static Hand Plate(float t, out Place at, out float k, out bool seen)
        {
            at = At(plateKeys, t);
            k = There(t, 0.10f, 0.14f);
            seen = t >= 0f && t < PlateLocks + 0.06f;
            return Grips.Get("m4", "L_mag");
        }

        /// <summary>What others see your left hand doing, and how far along it is.</summary>
        public Doing Now(out float progress)
        {
            if (Wrapping && letGo <= 0f)
            {
                progress = wrapping;
                return Doing.Bandage;
            }
            progress = cut >= 0f ? cut : plating >= 0f ? plating : injecting;
            return cut >= 0f ? Doing.Knife | (stab ? Doing.Stab : 0) : plating >= 0f ? Doing.Plate : injecting >= 0f ? Doing.Inject : 0;
        }

        static Place At(Key[] keys, float t)
        {
            var i = 0;
            while (i < keys.Length - 2 && t > keys[i + 1].t)
                i++;
            var k = Calc.Ease(Mathf.Clamp01((t - keys[i].t) / (keys[i + 1].t - keys[i].t)));
            return new Place(Vector3.Lerp(keys[i].at, keys[i + 1].at, k), Calc.Turn(Vector3.Lerp(keys[i].turn, keys[i + 1].turn, k) * Mathf.Deg2Rad));
        }

        /// <summary>Takes the hand from the gun to whatever it's holding instead. Everything seen from the eyes.</summary>
        public Hand Hold(Hand gun)
        {
            var hand = gun;
            var with = Plate(plating, out var at, out var k, out var seen);
            plate.gameObject.SetActive(seen);
            if (plating >= 0f)
            {
                Axes.Put(plate, at);
                hand = Grips.Blend(hand, new Hand(at * with.wrist, with.fingers), k);
            }
            injector.Show(injecting, Place.Zero);
            if (injecting >= 0f)
                hand = Grips.Blend(hand, StimMoves.Hold(injecting), StimMoves.InHand(injecting));
            knife.gameObject.SetActive(cut >= 0f && KnifeMoves.Seen(cut, stab));
            if (cut >= 0f)
            {
                at = KnifeMoves.At(cut, stab);
                Axes.Put(knife, at);
                var fist = Grips.Get("knife", "L");
                // leaves from wherever the hand was, even halfway through a reload, and goes back to the gun
                var start = cut < KnifeMoves.Length(stab) * 0.5f ? new Hand(from, fromFingers) : gun;
                hand = Grips.Blend(start, new Hand(at * fist.wrist, fist.fingers), KnifeMoves.InHand(cut, stab));
            }
            last = hand.wrist;
            Array.Copy(hand.fingers, lastFingers, lastFingers.Length);
            return hand;
        }
    }
}
