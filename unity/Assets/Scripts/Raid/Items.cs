using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DeadSix
{
    /// <summary>Some of one thing: three bandages, or a gun with 12 rounds in it. An empty slot is null.</summary>
    [Serializable]
    public class Stack
    {
        public string id;
        public int n;
        public int mag;                 // guns: rounds in the magazine. A winning ticket: what it pays. A cash roll: the money in it
        public float armor;             // vests: what's left of the plates

        public Stack Copy(int count = -1) => new Stack { id = id, n = count < 0 ? n : count, mag = mag, armor = armor };

        /// <summary>Guns and vests are never put on top of each other, since every one is different.</summary>
        public bool Alone => Items.Kind(id) == "gun" || Items.Kind(id) == "vest" || Items.Priced(id);

        public static Stack Of(string id, int n = 1) => new Stack { id = id, n = n };
        public static Stack Loaded(string gun) => new Stack { id = gun, n = 1, mag = WeaponData.Get(gun).mag };

        public Msg Put(Msg m) => m.Put(id).Put((ushort)n).Put((ushort)mag).Put(armor);
        /// <summary>Null if another computer sent something that doesn't exist.</summary>
        public static Stack Read(Msg m) => Items.Check(new Stack { id = m.Text(), n = m.Short(), mag = m.Short(), armor = m.Float() });

        public static Msg PutAll(Msg m, List<Stack> all)
        {
            m.Put((byte)all.Count);
            foreach (var s in all)
                s.Put(m);
            return m;
        }

        public static List<Stack> ReadAll(Msg m)
        {
            var all = new List<Stack>();
            for (var left = (int)m.Byte(); left > 0; left--)
                if (Read(m) is Stack s)
                    all.Add(s);
            return all;
        }
    }

    /// <summary>
    /// Everything you can carry in a raid. To add something: a line in All, a picture Resources/Raid/item_[id].png, and a place
    /// to find it in Loot.
    /// </summary>
    public static class Items
    {
        public const float Markup = 1.6f;           // buying costs this many times what selling brings in
        /// <summary>
        /// What the pawn shop in The Trenches pays you with: one roll of bills that holds any amount, in your bag like everything
        /// else. Whoever kills you finds it, the police take it, and it only becomes money of yours once you're out of the city.
        /// </summary>
        public const string Roll = "roll";
        public const string Pawn = "Gold & Pawn";            // the sign over its door
        public const int RollMost = 50000;          // in one roll: what's sent to other computers stops at 65535

        public class Item
        {
            public string id, name;
            /// <summary>
            /// valuable: only worth money. material and food: the same for now, building, crafting, hunger and thirst will use
            /// them. ammo: for the guns with it in AmmoOf. ticket: you can scratch it, see ScratchTicket. heal, plate, vest, bag: what they say. key and tool: they open a safe,
            /// see Locks. Guns are in WeaponData.
            /// </summary>
            public string kind;
            public int value;                       // what one sells for
            public int most;                        // how many fit in one slot
            public float heal, time;                // health it gives back, and the seconds that takes
            public int slots;                       // backpacks: how much fits in them
        }

        static Item New(string id, string name, string kind, int value, int most) => new Item { id = id, name = name, kind = kind, value = value, most = most };

        static Item Heal(string id, string name, int value, int most, float heal, float time)
        {
            var i = New(id, name, "heal", value, most);
            (i.heal, i.time) = (heal, time);
            return i;
        }

        static Item Bag(string id, string name, int value, int slots)
        {
            var i = New(id, name, "bag", value, 1);
            i.slots = slots;
            return i;
        }

        public static readonly Item[] All =
        {
            New("cash", "Cash", "valuable", 100, 20),
            New("cash_bundle", "Cash bundle", "valuable", 1000, 10),
            New("gold", "Gold bar", "valuable", 2400, 2),
            New("watch", "Watch", "valuable", 1100, 1),
            New("jewelry", "Jewelry", "valuable", 850, 2),
            New("laptop", "Laptop", "valuable", 700, 1),
            New("phone", "Phone", "valuable", 320, 2),
            New("wallet", "Wallet", "valuable", 180, 3),
            New("liquor", "Whiskey", "valuable", 160, 3),
            New("medicine", "Prescription pills", "valuable", 220, 3),
            New("ticket", "Lottery ticket", "ticket", 60, 5),
            New(Tickets.Winner, "Winning ticket", "valuable", 0, 1),
            New(Roll, "Cash roll", "valuable", 0, 1),
            New("key_green", "Green key", "key", 300, 3),
            New("key_purple", "Purple key", "key", 1000, 3),
            New("key_gold", "Gold key", "key", 2600, 3),
            New("drill", "Mini drill", "tool", 1000, 1),
            New("vault_drill", "Bank vault drill", "tool", 5000, 1),
            New("c4", "C4", "tool", 15000, 1),
            New("scrap", "Scrap metal", "material", 40, 20),
            New("electronics", "Electronics", "material", 120, 10),
            New("cloth", "Cloth", "material", 30, 20),
            New("water", "Water", "food", 25, 5),
            New("food", "Canned stew", "food", 35, 5),
            Heal("bandage", "Bandage", 60, 5, 35f, 2.2f),
            Heal("painkillers", "Painkillers", 90, 3, 20f, 1f),
            Heal("medkit", "Medkit", 260, 1, 100f, 4.2f),
            New("ammo_9mm", "9 mm", "ammo", 2, 120),
            New("ammo_556", "5.56", "ammo", 4, 90),
            New("ammo_762", "7.62", "ammo", 5, 90),
            New("ammo_12g", "12 gauge", "ammo", 6, 40),
            New("ammo_50", ".50", "ammo", 25, 20),
            New("plate", "Armor plate", "plate", 200, 3),
            New("vest", "Body armor", "vest", 600, 1),
            Bag("bag_small", "Backpack", 250, 12),
            Bag("bag_large", "Large backpack", 900, 24),
        };

        public static readonly Dictionary<string, string> AmmoOf = new Dictionary<string, string>
        {
            ["jericho"] = "ammo_9mm", ["glock"] = "ammo_9mm", ["mp5"] = "ammo_9mm", ["uzi"] = "ammo_9mm", ["m4"] = "ammo_556",
            ["ak47"] = "ammo_762", ["scar"] = "ammo_762", ["rpk"] = "ammo_762", ["svd"] = "ammo_762",
            ["m870"] = "ammo_12g", ["saiga"] = "ammo_12g", ["aa12"] = "ammo_12g", ["barrett"] = "ammo_50",
        };

        static readonly Dictionary<string, int> gunValue = new Dictionary<string, int>
        {
            ["jericho"] = 150, ["glock"] = 500, ["m870"] = 700, ["uzi"] = 900, ["mp5"] = 1000, ["m4"] = 1700, ["ak47"] = 1600,
            ["saiga"] = 1900, ["scar"] = 2400, ["aa12"] = 2600, ["rpk"] = 2600, ["svd"] = 3000, ["barrett"] = 5200,
        };

        static readonly Dictionary<string, Item> known = Learn();

        static Dictionary<string, Item> Learn()
        {
            var all = All.ToDictionary(i => i.id);
            foreach (var w in WeaponData.All)
                all[w.id] = New(w.id, w.name, "gun", gunValue.TryGetValue(w.id, out var v) ? v : 800, 1);
            return all;
        }

        public static IEnumerable<Item> Everything => known.Values;
        public static bool Has(string id) => id != null && known.ContainsKey(id);
        public static Item Get(string id) => known[id];
        public static string Kind(string id) => known[id].kind;
        public static string Title(string id) => known[id].name;
        public static int Most(string id) => known[id].most;
        public static int Price(string id) => Mathf.CeilToInt(known[id].value * Markup);
        /// <summary>What a whole stack sells for.</summary>
        public static int Worth(Stack s) => s == null ? 0 : Priced(s.id) ? s.mag : known[s.id].value * s.n;
        /// <summary>Every one has its own worth, written on it.</summary>
        public static bool Priced(string id) => id == Tickets.Winner || id == Roll;
        /// <summary>Bills: nobody has to buy these from you. Out of the city they count as money right away.</summary>
        public static bool Money(string id) => id == Roll || id == "cash" || id == "cash_bundle";
        public static int Total(IEnumerable<Stack> all) => all.Sum(Worth);
        public static Texture2D Picture(string id) => Resources.Load<Texture2D>("Raid/item_" + (id == Roll ? "cash_bundle" : id));
        public static bool Quick(string id) => Kind(id) == "ammo" || Kind(id) == "heal" || Kind(id) == "plate";

        /// <summary>Something read from a file or sent by another computer: null if it isn't real, and never more than fits.</summary>
        public static Stack Check(Stack s)
        {
            if (s == null || !Has(s.id) || s.n < 1)
                return null;
            var kind = Kind(s.id);
            return new Stack
            {
                id = s.id,
                n = Mathf.Min(s.n, Most(s.id)),
                mag = kind == "gun" ? Mathf.Clamp(s.mag, 0, WeaponData.Get(s.id).mag) : s.id == Tickets.Winner ? Tickets.Real(s.mag) : s.id == Roll ? Mathf.Clamp(s.mag, 1, RollMost) : 0,
                armor = kind == "vest" && s.armor > 0f ? Mathf.Min(s.armor, Vitals.VestPlates * Vitals.Plate) : 0f,
            };
        }

        /// <summary>One line about it, for the bag and the trader.</summary>
        public static string About(Stack s)
        {
            var item = Get(s.id);
            switch (item.kind)
            {
                case "gun": return $"Uses {Title(AmmoOf[s.id])} ammo. {s.mag} in the magazine";
                case "ammo": return "For " + string.Join(", ", AmmoOf.Where(a => a.Value == s.id).Select(a => Title(a.Key)));
                case "heal": return $"Gives back {item.heal:0} health. Press H to use it";
                case "plate": return "Hold G to put it in your armor";
                case "vest": return $"{s.armor:0} of {Vitals.VestPlates * Vitals.Plate:0} armor left. Holds {Vitals.VestPlates} plates";
                case "bag": return $"{item.slots} more places to put things";
                case "ticket": return "Right click it and scratch it. About one in four wins";
                case "valuable" when s.id == Tickets.Winner: return $"Pays {Ui.Money(s.mag)} at {Pawn} in The Trenches";
                case "valuable" when s.id == Roll: return $"{Ui.Money(s.mag)} from the pawn shop. It's yours once you get out of the city with it";
                case "valuable" when Money(s.id): return "Money. It's yours once you get out of the city with it";
                case "valuable": return $"{Pawn} in The Trenches buys it";
                case "key": return $"Opens one {Title(s.id).Split(' ')[0].ToLowerInvariant()} safe";
                case "tool" when s.id == "vault_drill": return $"Opens the bank's vault in {Locks.VaultTime:0} seconds. Everybody nearby hears it";
                case "tool" when s.id == "c4": return $"Blows open the bank's front door {Locks.FuseTime:0} seconds after you plant it, or a hidden escape hatch after {Locks.HatchFuse:0}. Stand back";
                case "tool": return $"Opens one big safe in {Locks.DrillTime:0} seconds. Everybody nearby hears it";
                case "food": return $"{Pawn} buys it, for now";
                default: return $"{Pawn} buys it. Or keep it for building later";
            }
        }
    }
}
