using System.Collections;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// A dented vending machine full of combat injectors. Pay, one drops into the hatch, and you jab it into your leg. Which
    /// boost it sells is `perk`; the list is in Rules/Perks.cs.
    /// </summary>
    public class PerkMachine : Usable
    {
        const float FlapTime = 0.9f;

        public string perk = "skin";

        Transform flap;
        Vector3 hinge;
        Light front, inside;
        float flapping = 9f, stutter = 5f;

        protected override Vector3 Spot => transform.TransformPoint(new Vector3(0, 1.1f, 0.30f));

        void Awake()
        {
            var info = Perks.Get(perk);
            var color = Looks.FromHex(info.color);
            var model = Model("Things/machine", transform);
            flap = Looks.Part(model, "Flap");
            hinge = Axes.Read(Looks.Part(model, "FlapHinge"), model).at;
            // the glass is hardly there, so it's left out; the sign is a lit picture where the model has it
            Looks.Part(model, "Lens_glass").gameObject.SetActive(false);
            var sign = Looks.Part(model, "Lens_sign");
            var box = Looks.Size(sign, transform);
            sign.gameObject.SetActive(false);
            Picture(transform, Looks.Lit(Resources.Load<Texture2D>("Things/sign_" + perk), 1.6f),
                Axes.Flip(new Vector3(box.center.x, box.center.y, box.max.z + 0.002f)), new Vector2(box.size.x, box.size.y));
            Looks.Tint(Looks.Part(model, "Caps").gameObject, Color.Lerp(color, Color.white, 0.08f));
            Solid(transform, new Vector3(0, 0.92f, 0), new Vector3(0.78f, 1.84f, 0.62f));
            front = Lamp(transform, new Vector3(0, 1.45f, 0.75f), Color.Lerp(color, Color.white, 0.25f), 0.9f, 3.6f);
            inside = Lamp(transform, new Vector3(-0.08f, 1.36f, 0.17f), new Color(0.92f, 0.97f, 1f), 0.8f, 0.95f);
        }

        void Start() => StartCoroutine(HumSoon());

        IEnumerator HumSoon()
        {
            yield return null;                          // the sounds are loaded in the first frame
            Sfx.Loop(gameObject, "perk_hum", -6f, 1.6f, 12f);
        }

        static bool Alone => !Net.Online;

        static bool SoldOut(Player p, string perk) => perk == "wind" && Alone && p.vitals.windsBought >= Perks.MostWinds;

        public override string Prompt(Player p)
        {
            var info = Perks.Get(perk);
            if (p.guns.left.Injecting)
                return "";
            if (p.vitals.Has(perk))
                return "You already have " + info.name;
            return SoldOut(p, perk) ? "Sold out" : $"Press E for {info.name} [{info.Cost(Alone)}]   {info.Does(Alone)}";
        }

        public override void Use(Player p)
        {
            if (p.vitals.Has(perk) || SoldOut(p, perk) || p.guns.left.Busy)
            {
                Sfx.Play("deny", -4f);
                return;
            }
            if (!p.Spend(Perks.Get(perk).Cost(Alone)))
                return;
            if (perk == "wind" && Alone)
                p.vitals.windsBought++;
            Sfx.Play("buy", -5f);
            Vend();
            Used?.Invoke(this);
            p.guns.left.Inject(perk);
        }

        /// <summary>You bought something here.</summary>
        public event System.Action<PerkMachine> Used;

        /// <summary>An injector drops into the hatch, for you or for a friend.</summary>
        public void Vend()
        {
            Sfx.PlayAt("perk_vend", transform.position + Vector3.up * 0.6f, 1f, Random.Range(0.97f, 1.03f));
            flapping = -0.28f;                          // it first has to fall
        }

        void Update()
        {
            // tired electronics: now and then the light stutters
            stutter -= Time.deltaTime;
            if (stutter < -0.35f)
                stutter = Random.Range(4f, 15f);
            var on = stutter < 0f && Mathf.Repeat(stutter * 23f, 2f) < 1f ? 0.35f : 1f;
            front.intensity = 0.9f * on;
            inside.intensity = 0.8f * on;
            if (flapping >= FlapTime)
                return;
            flapping += Time.deltaTime;
            // knocked open by the injector and your hand, then it slaps back and forth
            var k = Mathf.Clamp01(flapping / FlapTime);
            var open = Mathf.Sin(k * Mathf.PI * 3f) * Mathf.Exp(-k * 3.2f) * 62f;
            var turn = Calc.About(Vector3.right, (k < 0.34f ? Mathf.Abs(open) : open * 0.6f) * Mathf.Deg2Rad);
            Axes.Put(flap, new Place(hinge - turn * hinge, turn));
        }
    }
}
