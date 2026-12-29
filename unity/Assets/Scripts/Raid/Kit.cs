using System;
using System.Collections.Generic;
using System.Linq;

namespace DeadSix
{
    /// <summary>
    /// What you carry: worn things (one slot each), four pockets, and a backpack. The same class is what you pack at home and
    /// what you walk around with in the city.
    /// </summary>
    [Serializable]
    public class Kit
    {
        public static readonly string[] Worn = { "primary", "sidearm", "vest", "bag" };
        public const int Pockets = 4;
        public const string FreePistol = "jericho";         // you never leave home without at least this

        public Stack[] worn = new Stack[Worn.Length], pockets = new Stack[Pockets], pack = new Stack[0];

        public event Action Changed;

        /// <summary>Call it after changing a stack yourself.</summary>
        public void Tell() => Changed?.Invoke();

        // ================================================================= the slots, by name: a worn one, "pockets" or "pack"
        static int WornAt(string where) => Array.IndexOf(Worn, where);
        Stack[] List(string where) => where == "pockets" ? pockets : pack;

        public Stack At(string where, int i = 0)
        {
            var w = WornAt(where);
            var list = w >= 0 ? worn : List(where);
            i = w >= 0 ? w : i;
            return i < list.Length ? list[i] : null;
        }

        public void Set(string where, int i, Stack s)
        {
            var w = WornAt(where);
            if (w >= 0)
                worn[w] = s;
            else
                List(where)[i] = s;
            if (where == "bag")
                FitPack();
        }

        public void Put(string where, int i, Stack s)
        {
            Set(where, i, s);
            Tell();
        }

        public int PackSize => worn[3] != null ? Items.Get(worn[3].id).slots : 0;

        /// <summary>Which worn slot this belongs in, or null.</summary>
        public static string PlaceFor(string id)
        {
            switch (Items.Kind(id))
            {
                case "gun": return WeaponData.Get(id).OneHanded ? "sidearm" : "primary";
                case "vest": return "vest";
                case "bag": return "bag";
                default: return null;
            }
        }

        /// <summary>May this go in that slot? s: null for emptying it.</summary>
        public bool Fits(string where, Stack s)
        {
            if (s == null)
                return where != "bag" || pack.All(p => p == null);
            if (WornAt(where) < 0)
                return true;
            return PlaceFor(s.id) == where && (where != "bag" || pack.Count(p => p != null) <= Items.Get(s.id).slots);
        }

        /// <summary>The backpack changed size: move what's in it together. Fits made sure there's room.</summary>
        void FitPack()
        {
            var size = PackSize;
            if (pack.Length > size)
                pack = pack.Where(p => p != null).ToArray();
            Array.Resize(ref pack, size);
        }

        // ================================================================= putting in and taking out
        /// <summary>Puts a stack away: on top of the same things first, then in free slots. Returns how many didn't fit.</summary>
        public int Add(Stack s)
        {
            var left = s.n;
            foreach (var list in new[] { pockets, pack })
                left = Pile(list, s, left);
            // small things you need quickly go in the pockets, the rest in the bag
            foreach (var list in Items.Quick(s.id) ? new[] { pockets, pack } : new[] { pack, pockets })
                left = Fill(list, s, left);
            Tell();
            return left;
        }

        /// <summary>
        /// Something new: to that slot if it's empty, or else where you wear it, or else where there's room. where: null if it
        /// doesn't matter. Returns how many didn't fit.
        /// </summary>
        public int PutIn(Stack s, string where, int slot)
        {
            if (where == null)
                (where, slot) = (PlaceFor(s.id), 0);
            if (where != null && At(where, slot) == null && Fits(where, s) && (where != "pack" || slot < pack.Length))
            {
                Put(where, slot, s.Copy());
                return 0;
            }
            return Add(s);
        }

        /// <summary>On top of the same things. Returns how many are left.</summary>
        public static int Pile(Stack[] list, Stack s, int left)
        {
            foreach (var have in list)
            {
                if (left <= 0 || have == null || have.id != s.id || have.Alone)
                    continue;
                var by = Math.Min(left, Items.Most(s.id) - have.n);
                have.n += by;
                left -= by;
            }
            return left;
        }

        /// <summary>In empty slots. Returns how many are left.</summary>
        public static int Fill(Stack[] list, Stack s, int left)
        {
            for (var i = 0; i < list.Length && left > 0; i++)
            {
                if (list[i] != null)
                    continue;
                list[i] = s.Copy(Math.Min(left, Items.Most(s.id)));
                left -= list[i].n;
            }
            return left;
        }

        public int Count(string id) => pockets.Concat(pack).Sum(s => s != null && s.id == id ? s.n : 0);

        /// <summary>Uses up n of something, from the last ones first. Returns how many there really were.</summary>
        public int Take(string id, int n)
        {
            var left = n;
            foreach (var list in new[] { pockets, pack })
                left = Out(list, id, left);
            if (left < n)
                Tell();
            return n - left;
        }

        /// <summary>Takes this many out of a list. Returns how many it still needed.</summary>
        public static int Out(Stack[] list, string id, int left)
        {
            for (var i = list.Length - 1; i >= 0 && left > 0; i--)
            {
                if (list[i] == null || list[i].id != id)
                    continue;
                var by = Math.Min(left, list[i].n);
                list[i].n -= by;
                left -= by;
                if (list[i].n <= 0)
                    list[i] = null;
            }
            return left;
        }

        /// <summary>
        /// Money in your hand, from the pawn shop: on a roll you already have, or as a new one. Returns the rolls there was no
        /// room for.
        /// </summary>
        public List<Stack> Pay(int money)
        {
            foreach (var s in pockets.Concat(pack))
            {
                if (money <= 0 || s == null || s.id != Items.Roll)
                    continue;
                var by = Math.Min(money, Items.RollMost - s.mag);
                s.mag += by;
                money -= by;
            }
            var none = new List<Stack>();
            for (; money > 0; money -= Math.Min(money, Items.RollMost))
            {
                var roll = new Stack { id = Items.Roll, n = 1, mag = Math.Min(money, Items.RollMost) };
                if (Fill(pack, roll, 1) > 0 && Fill(pockets, roll, 1) > 0)
                    none.Add(roll);
            }
            Tell();
            return none;
        }

        /// <summary>You're out of the city: the bills you carry are money now. Returns how much.</summary>
        public int Bank() => Bank(pockets) + Bank(pack);

        public static int Bank(Stack[] list)
        {
            var money = 0;
            for (var i = 0; i < list.Length; i++)
            {
                if (list[i] == null || !Items.Money(list[i].id))
                    continue;
                money += Items.Worth(list[i]);
                list[i] = null;
            }
            return money;
        }

        public List<Stack> Everything => worn.Concat(pockets).Concat(pack).Where(s => s != null).ToList();
        public List<Stack> Loot => pockets.Concat(pack).Where(s => s != null).ToList();

        /// <summary>
        /// An arrest: the bag is emptied, and anything stolen comes out of your pockets. You keep what you wear, and the ammo,
        /// plates and bandages in your pockets. Returns what they took.
        /// </summary>
        public List<Stack> Confiscate()
        {
            var gone = pack.Where(s => s != null).ToList();
            Array.Clear(pack, 0, pack.Length);
            for (var i = 0; i < pockets.Length; i++)
            {
                if (pockets[i] == null || Items.Quick(pockets[i].id))
                    continue;
                gone.Add(pockets[i]);
                pockets[i] = null;
            }
            Tell();
            return gone;
        }

        /// <summary>After reading it from a file: only real things, in slots where they belong.</summary>
        public Kit Checked()
        {
            var k = new Kit();
            for (var i = 0; i < Worn.Length && worn != null && i < worn.Length; i++)
                if (Items.Check(worn[i]) is Stack s && PlaceFor(s.id) == Worn[i])
                    k.worn[i] = s;
            k.pockets = CheckAll(pockets, Pockets);
            k.pack = CheckAll(pack, k.PackSize);
            return k;
        }

        /// <summary>Free slots are null. This makes them so again after Unity filled them with things that don't exist.</summary>
        public static void ThrowOutNothings(Stack[] list)
        {
            for (var i = 0; i < list.Length; i++)
                if (list[i] != null && string.IsNullOrEmpty(list[i].id))
                    list[i] = null;
        }

        public static Stack[] CheckAll(Stack[] from, int size)
        {
            var all = Array.ConvertAll(from ?? new Stack[0], Items.Check);
            Array.Resize(ref all, size);
            return all;
        }

        /// <summary>The gear the police hand out. It isn't yours.</summary>
        public static Kit Police() => new Kit
        {
            worn = new[] { Stack.Loaded("m4"), Stack.Loaded("glock"), new Stack { id = "vest", n = 1, armor = 100f }, null },
            pockets = new[] { Stack.Of("ammo_556", 90), Stack.Of("ammo_9mm", 60), Stack.Of("bandage", 3), Stack.Of("plate", 2) },
        };
    }
}
