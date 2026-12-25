using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// The Temper Press: hand over the gun you're holding and points, and it comes back stronger, with a bigger magazine and
    /// a new look. Three times per gun; prices and strength are in WeaponData.Levels. If you don't take it, it comes back to
    /// you by itself, so a gun is never lost.
    /// </summary>
    public class GunPress : Usable
    {
        const float Work = 3.6f, ReadyTime = 25f;
        static readonly float[] hits = { 0.95f, 1.65f, 2.35f };         // seconds into the work that the ram comes down
        const float Drop = 0.185f;                                      // how far, in metres

        Transform ram, spring, needle, lever, show;
        Vector3 hearth, gauge, leverPivot, springTop;
        Light lamp;
        // online: one gun at a time, and the host says whose
        /// <summary>For guests: you've handed over this gun and paid for this level. Answer with Begin, or Refuse.</summary>
        [System.NonSerialized] public System.Action<string, int> ask;
        public event System.Action<string, int> Started;                // you put in this gun, for this level
        public event System.Action Emptied;                             // you have it back

        Player owner;                                                   // null: a friend
        string gun;
        int level;
        float t;
        bool working, ready;
        (Player who, string gun, int level) asked;                      // handed over, and waiting for the host's answer
        Vector2 size;

        protected override Vector3 Spot => transform.TransformPoint(new Vector3(0, 1.05f, 0.25f));

        void Awake()
        {
            var model = Model("Things/press", transform);
            ram = Looks.Part(model, "Ram");
            spring = Looks.Part(model, "Spring");
            needle = Looks.Part(model, "Needle");
            lever = Looks.Part(model, "Lever");
            Vector3 At(string name) => Axes.Read(Looks.Part(model, name), model).at;
            hearth = At("Hearth");
            gauge = At("Gauge");
            leverPivot = At("LeverPivot");
            springTop = At("SpringTop");
            lamp = Lamp(transform, new Vector3(0, 1.30f, 0.62f), new Color(1f, 0.50f, 0.18f), 1.1f, 4.5f);
            var coil = Looks.Quad("Hot coil", Looks.Glow(new Color(3f, 0.8f, 0.12f)), transform);
            coil.transform.localPosition = Axes.Flip(hearth + Vector3.down * 0.012f);
            coil.transform.localRotation = Quaternion.Euler(90, 0, 0);
            coil.transform.localScale = new Vector3(1.4f, 0.2f, 1f);
            Solid(transform, new Vector3(0.08f, 0.95f, 0), new Vector3(1.62f, 1.9f, 0.5f));
        }

        public override string Prompt(Player p)
        {
            if (ready && owner)
                return "Press E to take your " + WeaponData.Upgraded(gun, level).name;
            if (working || ready || asked.who)
                return "";
            var g = p.guns.Current;
            if (g.loan)
                return "You can't upgrade a borrowed gun";
            if (g.level >= WeaponData.TopLevel)
                return $"The {g.stats.name} can't get any stronger";
            var up = WeaponData.Levels[g.level + 1];
            return $"Press E to upgrade to {WeaponData.Upgraded(g.stats.id, g.level + 1).name} [{up.cost}]   {up.damage:0}x damage, bigger magazine";
        }

        public override void Use(Player p)
        {
            if (p.guns.left.Busy)
                return;
            if (working || asked.who || ready && !owner)
                return;
            if (ready)
            {
                GiveBack();
                return;
            }
            var g = p.guns.Current;
            if (g.loan || g.level >= WeaponData.TopLevel)
            {
                Sfx.Play("deny", -4f);
                return;
            }
            if (!p.Spend(WeaponData.Levels[g.level + 1].cost))
                return;
            Sfx.Play("buy", -3f);
            var to = g.level + 1;
            p.guns.HandOver(g);
            if (ask != null)
            {
                asked = (p, g.stats.id, to);
                ask(g.stats.id, to);
                return;
            }
            Begin(g.stats.id, to, p);
            Started?.Invoke(gun, level);
        }

        public bool Free => !working && !ready;

        /// <summary>The host says no: a friend was first. You get your gun and your points back.</summary>
        public void Refuse()
        {
            var (who, what, to) = asked;
            asked = default;
            if (!who)
                return;
            who.guns.Take(what, to - 1);
            who.Earn(WeaponData.Levels[to].cost);
            Sfx.Play("deny", -4f);
        }

        /// <summary>It starts. by: you, or null if it's a friend's gun.</summary>
        public void Begin(string what, int to, Player by)
        {
            Empty();
            owner = by;
            gun = what;
            level = to;
            if (by)
                asked = default;
            working = true;
            t = 0f;
            Sfx.PlayAt("press_start", transform.position + Vector3.up, -2f);

            // the gun lies on its side in the hearth, muzzle to the left
            show = new GameObject("Gun in the press").transform;
            show.SetParent(transform, false);
            var m = Model("Guns/" + gun, show);
            Looks.Temper(m.gameObject, WeaponData.Levels[level].color);
            size = LayGun(m, Vector3.zero, 1.02f, 1.35f);
        }

        /// <summary>Somebody has their gun back.</summary>
        public void Empty()
        {
            working = ready = false;
            if (show)
                Destroy(show.gameObject);
            show = null;
        }

        void GiveBack()
        {
            if (owner.guns.left.Busy)
                return;                                 // your hands are full: in a moment
            Empty();
            Emptied?.Invoke();
            owner.guns.Take(gun, level);
            Sfx.Play("buy", -5f, 0.8f);
        }

        void Update()
        {
            var flicker = 1f + 0.06f * Mathf.Sin(Time.time * 11f) + 0.04f * Mathf.Sin(Time.time * 29f);
            lamp.intensity = Mathf.Lerp(1f, 2.4f, working ? Calc.Smooth(0f, 0.8f, t) : 0f) * flicker;
            if (!working && !ready)
                return;
            var before = t;
            t += Time.deltaTime;
            if (ready)
            {
                Stand(Mathf.Clamp01(t / 0.7f));
                if (t >= ReadyTime && owner && owner.alive)
                    GiveBack();
                return;
            }
            float down = 0f, pressure = 0f;
            foreach (var hit in hits)
            {
                // comes down fast, stops dead on the gun, goes back up on its springs
                down = Mathf.Max(down, t < hit ? Calc.Smooth(hit - 0.16f, hit, t) : 1f - Calc.Smooth(hit + 0.10f, hit + 0.45f, t));
                pressure = Mathf.Max(pressure, Calc.Smooth(hit - 0.05f, hit + 0.02f, t) * (1f - Calc.Smooth(hit + 0.08f, hit + 0.5f, t)));
                if (before >= hit || t < hit)
                    continue;
                var at = transform.TransformPoint(Axes.Flip(hearth + new Vector3(0, 0.04f, 0.05f)));
                Sfx.PlayAt("press_hit", at, 0f, Random.Range(0.95f, 1.05f));
                Fx.Sparks(at, transform.forward + Vector3.up * 0.5f);
            }
            Stand(0f);
            Pose(down, pressure);
            if (t < Work)
                return;
            working = false;
            ready = true;
            t = 0f;
            Pose(0f, 0f);
            Sfx.PlayAt("press_done", transform.position + Vector3.up, -2f);
        }

        /// <summary>0 = lying in the hearth, 1 = standing up so you can see it.</summary>
        void Stand(float k)
        {
            k = Calc.Ease(k);
            var up = Mathf.Lerp(size.x * 0.5f + 0.012f, size.y * 0.5f + 0.05f + Mathf.Sin(t * 2f) * 0.008f * k, k);
            Axes.Put(show, new Place(hearth + new Vector3(0, up, 0.06f * k), Calc.About(Vector3.right, -Mathf.PI * 0.5f * (1f - k))));
        }

        void Pose(float down, float pressure)
        {
            ram.localPosition = new Vector3(0, -Drop * down, 0);
            // the springs hang from the top and stretch with the ram
            var stretch = 1f + Drop * down / (springTop.y - 1.24f);
            spring.localScale = new Vector3(1, stretch, 1);
            spring.localPosition = new Vector3(0, springTop.y * (1f - stretch), 0);
            Turn(needle, gauge, new Vector3(0, 0, 1), Mathf.Lerp(125f, -95f, pressure));
            Turn(lever, leverPivot, Vector3.right, -24f * Mathf.Sin(down * Mathf.PI * 0.5f));
        }

        static void Turn(Transform part, Vector3 about, Vector3 axis, float degrees)
        {
            var turn = Calc.About(axis, degrees * Mathf.Deg2Rad);
            Axes.Put(part, new Place(about - turn * about, turn));
        }
    }
}
