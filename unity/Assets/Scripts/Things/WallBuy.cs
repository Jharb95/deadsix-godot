using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// Something for sale, drawn in chalk on a wall: a gun, body armor ("vest") or an armor plate ("plate"). If you already
    /// have the gun, you buy ammunition for it instead.
    /// </summary>
    public class WallBuy : Usable
    {
        public string item = "m4";
        public int cost = 1200;

        /// <summary>Armor, not a gun.</summary>
        public bool Armor => Vest || Plate;
        bool Vest => item == "vest";
        bool Plate => item == "plate";
        string Name => Vest ? "Body Armor" : Plate ? "Armor Plate" : WeaponData.Get(item).name;

        void Awake()
        {
            Picture(transform, Looks.Chalk, new Vector3(0, 0, 0.006f), Armor ? new Vector2(1.3f, 1.2f) : new Vector2(1.5f, 0.95f));
            Words(transform, $"{Name}\n{cost}", new Vector3(0, Armor ? -0.4f : -0.27f, 0.012f), Armor ? 0.1f : 0.12f);
            if (Vest)
                Hang(1.45f, new Vector3(0, 0.2f, 0), 0f);
            else if (Plate)
            {
                Hang(1.6f, new Vector3(0.13f, 0.2f, 0), -9f);
                Hang(1.6f, new Vector3(-0.1f, 0.18f, 0.045f), 5f);
            }
            else
            {
                var gun = Model("Guns/" + item, transform);
                foreach (var name in new[] { "Lens" })
                    foreach (var r in gun.GetComponentsInChildren<Renderer>())
                        if (r.name == name)
                            r.enabled = false;
                var thick = LayGun(gun, Vector3.zero, 1.05f, 3.5f).x;
                gun.localPosition += new Vector3(0, 0.08f, Mathf.Max(0.06f, thick * 0.5f + 0.005f));        // a drum hangs clear of the wall
            }
        }

        /// <summary>Its back touches the wall and its middle is at `at`.</summary>
        void Hang(float size, Vector3 at, float tilt)
        {
            var m = Model("Things/" + item, transform);
            var box = Looks.Size(m, m);
            var turn = Calc.About(new Vector3(0, 0, 1), tilt * Mathf.Deg2Rad);
            var back = Axes.Flip(new Vector3(box.center.x, box.center.y, box.min.z));
            Axes.Put(m, new Place(at - turn * back * size, turn));
            m.localScale = Vector3.one * size;
        }

        public override string Prompt(Player p)
        {
            if (Vest)
                return p.vitals.vest ? "You're already wearing body armor" : $"Press E to buy Body Armor [{cost}]";
            if (Plate)
                return p.vitals.plates >= Vitals.MostPlates ? $"You can't carry any more plates ({Vitals.MostPlates})"
                    : $"Press E to buy an Armor Plate [{cost}]" + (p.vitals.vest ? "" : "   (goes in Body Armor)");
            return p.guns.Own(item) != null ? $"Press E for {Name} ammo [{Pay.Ammo}]" : $"Press E to buy {Name} [{cost}]";
        }

        public override void Use(Player p)
        {
            if (Vest && p.vitals.vest || Plate && p.vitals.plates >= Vitals.MostPlates || p.guns.left.Injecting)
            {
                Sfx.Play("deny", -4f);
                return;
            }
            var mine = Vest || Plate ? null : p.guns.Own(item);
            if (!p.Spend(mine != null ? Pay.Ammo : cost))
                return;
            Sfx.Play("buy", -3f);
            if (Vest)
                p.vitals.vest = true;                   // it comes empty: buy plates and press G
            else if (Plate)
                p.vitals.plates++;
            else if (mine != null)
                mine.Fill();
            else
                p.guns.Give(item);
        }
    }
}
