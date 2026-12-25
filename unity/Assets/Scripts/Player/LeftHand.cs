using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace DeadSix
{
    /// <summary>
    /// What your left hand does besides holding the gun: the knife, putting a plate in your vest, and jabbing an injector
    /// into your leg. The gun is lowered meanwhile and can't be used. The same movements as the Godot version.
    /// </summary>
    public class LeftHand
    {
        const float PlateTime = 1.3f, PlateLocks = 0.8f;                    // seconds, and how far through it clicks into place
        const float InjectTime = 2.3f, CapOff = 0.36f, Jab = 0.58f;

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
        // up from the hatch, a look at the label, the cap flicked off, then up and hard down into the left leg
        static readonly Key[] injectKeys =
        {
            new Key(0f, new Vector3(-0.12f, -0.42f, -0.34f), new Vector3(10, 0, 10)),
            new Key(0.15f, new Vector3(-0.035f, -0.075f, -0.36f), new Vector3(12, -70, -14)),
            new Key(0.32f, new Vector3(-0.030f, -0.070f, -0.35f), new Vector3(14, -58, -10)),
            new Key(0.38f, new Vector3(-0.030f, -0.080f, -0.35f), new Vector3(20, -58, -8)),    // cap off
            new Key(0.50f, new Vector3(-0.060f, -0.010f, -0.33f), new Vector3(6, -40, -4)),     // lifted
            new Key(0.58f, new Vector3(-0.100f, -0.165f, -0.32f), new Vector3(-8, -30, 6)),     // in the leg
            new Key(0.78f, new Vector3(-0.100f, -0.160f, -0.32f), new Vector3(-6, -30, 6)),
            new Key(0.86f, new Vector3(-0.12f, -0.26f, -0.30f), new Vector3(0, -30, 10)),
            new Key(1f, new Vector3(-0.16f, -0.46f, -0.24f), new Vector3(0, -30, 10)),
        };
        // an injector is held in the fist the knife is held in, needle where the blade is
        static readonly Place injectorInHand = new Place(new Vector3(0, -0.051f, 0),
            Calc.FromAxes(new Vector3(1, 0, 0), new Vector3(0, 0, -1), new Vector3(0, 1, 0)));

        readonly Player player;
        readonly Transform knife, plate, injector;
        readonly GameObject cap, needle;
        readonly Quaternion[] fromFingers = new Quaternion[Grips.Joints], lastFingers = new Quaternion[Grips.Joints];
        Place from, last;
        float cut = -1f, cutWait, plating = -1f, injecting = -1f;           // -1: not doing it. cut in seconds, the others 0..1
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
            injector = Thing("injector", player.gunSpace, Layers.Gun);
            cap = Looks.Part(injector, "Cap").gameObject;
            needle = Looks.Part(injector, "Needle").gameObject;
        }

        /// <summary>A "knife", "plate" or "injector" to hold, hidden until you show it.</summary>
        public static Transform Thing(string name, Transform space, int layer)
        {
            var size = name == "knife" ? 0.38f : 1f;
            var inside = name == "knife" ? new Place(new Vector3(0, 0, 0.04f), Calc.About(Vector3.up, Mathf.PI))
                : name == "plate" ? new Place(new Vector3(0.0125f, -0.29f, -0.02f), Calc.FromAxes(new Vector3(0, 0, 1), new Vector3(0, 1, 0), new Vector3(-1, 0, 0)))
                : new Place(new Vector3(0, -0.088f, 0), Quaternion.identity);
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
            foreach (var t in new[] { knife, plate, injector })
            {
                t.gameObject.SetActive(on);
                Axes.Put(t, new Place(new Vector3(0, 0, -0.5f), Quaternion.identity));
            }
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
            Looks.Tint(cap, Looks.FromHex(Perks.Get(id).color));
        }

        /// <summary>You went down: drop everything.</summary>
        public void Stop() => cut = plating = injecting = -1f;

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
                injecting += dt / InjectTime;
                if (before < CapOff && injecting >= CapOff)
                    Sfx.Play("perk_cap", -5f);
                if (before < Jab && injecting >= Jab)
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
            var down = Mathf.Max(There(plating, 0.16f, 0.18f), There(injecting, 0.10f, 0.12f));
            at += new Vector3(0.05f, -0.20f, 0.05f) * down;
            turn += new Vector3(-0.45f, 0.25f, 0.3f) * down;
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

        public static Hand Injector(float t, out Place at, out float k, out bool seen)
        {
            at = At(injectKeys, t);
            k = There(t, 0.06f, 0.12f);
            seen = t >= 0.03f && t < 0.86f;
            var fist = Grips.Get("knife", "L");
            return new Hand(injectorInHand * fist.wrist, fist.fingers);
        }

        /// <summary>What others see your left hand doing, and how far along it is.</summary>
        public Doing Now(out float progress)
        {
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
            with = Injector(injecting, out at, out k, out seen);
            injector.gameObject.SetActive(seen);
            if (injecting >= 0f)
            {
                Axes.Put(injector, at);
                cap.SetActive(injecting < CapOff);
                needle.SetActive(injecting >= Jab - 0.05f);
                hand = Grips.Blend(hand, new Hand(at * with.wrist, with.fingers), k);
            }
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
