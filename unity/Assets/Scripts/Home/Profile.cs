using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// What is yours between raids: money, the stash at the home base, and what you're wearing. Saved as home.json in the
    /// game's own folder on this computer (Application.persistentDataPath).
    /// </summary>
    [Serializable]
    public class Profile
    {
        public const int StashSize = 60;
        const int Version = 1;
        public static readonly string[] Roles = { "squad", "rival", "cop" };

        [Serializable]
        public class Stats
        {
            public int raids, escaped, died, arrested, best;       // best: the most you ever came out richer
        }

        public int version = Version;
        public int cash = 2500;
        public Stack[] stash = new Stack[StashSize];
        public Kit kit = new Kit();
        public Stats stats = new Stats();
        public int atTable;                         // chips of yours on a table in the casino, see CasinoTable
        public string[] cars = new string[0];       // the ones you own, see CarKind
        public string car = "?";                    // the one you drive into the city. "": on foot, "?": not chosen yet
        public string role = "squad";               // what you want to be in the city, see RaidGame.SlotFor
        public bool mates = true;                   // two bots in your squad
        public int skill = 1;                       // of the bots, see PvpBot.Skills
        public bool inRaid;                         // you're in the city right now. If the game is closed there, you get back what you brought in

        /// <summary>Something to tell you at the home base.</summary>
        [NonSerialized] public string news;

        static Profile me;
        public static Profile Me => me ??= Open();

        static string Place => Path.Combine(Application.persistentDataPath, "home.json");

        static Profile Open()
        {
            #if DS_STUDIO_CHECK
            if (Net.LocalRaidTest)
            {
                var temporary = new Profile();
                temporary.FirstTime();
                return temporary;
            }
#endif
            Profile p = null;
            if (File.Exists(Place))
                try
                {
                    p = JsonUtility.FromJson<Profile>(File.ReadAllText(Place));
                }
                catch (Exception e)
                {
                    // don't write over a file that might still be saved by hand
                    Debug.LogWarning("Couldn't read the home base: " + e.Message);
                    File.Copy(Place, Place + ".broken", true);
                }
            if (p == null)
            {
                p = new Profile();
                p.FirstTime();
            }
            else
            {
                p.cash = Mathf.Max(p.cash, 0);
                p.stash = Kit.CheckAll(p.stash, StashSize);
                p.kit = (p.kit ?? new Kit()).Checked();
                p.stats ??= new Stats();
                p.cars = (p.cars ?? new string[0]).Where(id => CarKind.Get(id) != null).Distinct().ToArray();
                if (p.car != "" && !p.Owns(p.car))
                    p.car = p.cars.FirstOrDefault() ?? "?";
                p.skill = Mathf.Clamp(p.skill, 0, PvpBot.Skills.Length - 1);
                if (!Roles.Contains(p.role))
                    p.role = Roles[0];
                if (p.atTable > 0)
                {
                    p.cash += p.atTable;
                    p.news = $"The game closed while you sat at a table. Your {Ui.Money(p.atTable)} in chips is back in your cash.";
                }
                p.atTable = 0;
                if (p.inRaid)
                    p.news = "The game closed in the middle of a raid. You're back with what you brought in, without the loot.";
            }
            p.Save();
            return p;
        }

        /// <summary>
        /// Reads the file again. In the editor everything static stays from the last time you pressed Play, with whatever that raid
        /// left behind in it.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Forget() => me = null;

        void FirstTime()
        {
            kit.worn = new[] { Stack.Loaded("mp5"), Stack.Loaded(Kit.FreePistol), new Stack { id = "vest", n = 1, armor = 50f }, Stack.Of("bag_small") };
            kit.pockets = new[] { Stack.Of("ammo_9mm", 120), Stack.Of("bandage", 3), Stack.Of("plate"), null };
            kit.pack = new Stack[kit.PackSize];
            foreach (var s in new[] { Stack.Loaded("m870"), Stack.Of("ammo_12g", 40), Stack.Loaded("ak47"), Stack.Of("ammo_762", 90), Stack.Of("vest"),
                Stack.Of("bag_small"), Stack.Of("bandage", 5), Stack.Of("plate", 3) })
                Store(s);
        }

        /// <summary>raid: you're going into the city, or still there.</summary>
        public void Save(bool raid = false)
        {
            inRaid = raid;
#if DS_STUDIO_CHECK
            if (Net.LocalRaidTest) return;
#endif
            string words;
            try
            {
                words = JsonUtility.ToJson(this, true);
            }
            finally
            {
                // Unity can't write "nothing here": it puts an empty thing in every free slot, in the file and in the lists themselves
                foreach (var list in new[] { stash, kit.worn, kit.pockets, kit.pack })
                    Kit.ThrowOutNothings(list);
            }
            try
            {
                // written next to it first: a crash halfway leaves the old one whole
                File.WriteAllText(Place + ".tmp", words);
                if (File.Exists(Place))
                    File.Replace(Place + ".tmp", Place, null);
                else
                    File.Move(Place + ".tmp", Place);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Couldn't save the home base: " + e.Message);
            }
        }

        /// <summary>Into the stash. Returns how many didn't fit.</summary>
        public int Store(Stack s) => Kit.Fill(stash, s, s.Alone ? s.n : Kit.Pile(stash, s, s.n));

        /// <summary>You always have something to shoot with.</summary>
        public void Arm()
        {
            if (kit.worn[0] != null || kit.worn[1] != null)
                return;
            kit.Set("sidearm", 0, Stack.Loaded(Kit.FreePistol));
            if (kit.Count("ammo_9mm") < 36)
                kit.Add(Stack.Of("ammo_9mm", 36));
        }

        // ================================================================= the trader
        /// <summary>Buys something into your stash. Returns why not, or null.</summary>
        public string Buy(string id, int n)
        {
            var cost = Items.Price(id) * n;
            if (cash < cost)
                return "You can't afford that";
            var s = Items.Kind(id) == "gun" ? Stack.Loaded(id) : Stack.Of(id, n);
            var left = Store(s);
            if (left > 0)
            {
                Kit.Out(stash, id, n - left);       // all or nothing
                return "Your stash is full. Sell something first";
            }
            cash -= cost;
            Save();
            return null;
        }

        public bool Owns(string car) => cars.Contains(car);

        /// <summary>The car you go into the city with, or null.</summary>
        public CarKind Drives => Owns(car) ? CarKind.Get(car) : null;

        /// <summary>Buys a car, for your garage. Returns why not, or null.</summary>
        public string BuyCar(string id)
        {
            var kind = CarKind.Get(id);
            if (kind == null || Owns(id))
                return "You already have that one";
            if (cash < kind.price)
                return "You can't afford that";
            cash -= kind.price;
            cars = cars.Append(id).ToArray();
            if (car == "?")
                car = id;                           // your first
            Save(inRaid);
            return null;
        }

        public void Sell(Func<Stack, bool> which)
        {
            for (var i = 0; i < stash.Length; i++)
            {
                if (stash[i] == null || !which(stash[i]))
                    continue;
                cash += Items.Worth(stash[i]);
                stash[i] = null;
            }
            Save();
        }
    }
}
