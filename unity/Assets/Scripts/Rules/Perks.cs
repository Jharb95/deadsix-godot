using System;
using System.Collections.Generic;

namespace DeadSix
{
    /// <summary>One boost you can buy from a machine. It lasts until you go down.</summary>
    public class Perk
    {
        public string id, name, does, doesTogether;     // together: with friends online, if it's another thing then
        public int cost, costTogether;
        public uint color;                              // 0xRRGGBB

        public int Cost(bool alone) => alone || costTogether == 0 ? cost : costTogether;
        public string Does(bool alone) => alone || doesTogether == null ? does : doesTogether;
    }

    public static class Perks
    {
        public static readonly Perk[] All =
        {
            new Perk { id = "skin", name = "THICK SKIN", cost = 2500, color = 0xE6211A, does = "Twice as much health" },
            new Perk { id = "hands", name = "QUICK HANDS", cost = 3000, color = 0x33CC40, does = "Reload twice as fast" },
            new Perk { id = "trigger", name = "HAIR TRIGGER", cost = 2000, color = 0xFF8014, does = "Every gun shoots a third faster" },
            new Perk { id = "wind", name = "SECOND WIND", cost = 500, color = 0x339EFF, does = "Go down and you get yourself back up",
                costTogether = 1500, doesTogether = "Help friends up twice as fast" },
            new Perk { id = "legs", name = "FRESH LEGS", cost = 2000, color = 0xFFD11F, does = "Walk and run faster" },
            new Perk { id = "pockets", name = "DEEP POCKETS", cost = 4000, color = 0xA84DF2, does = "Carry a third gun" },
        };

        public const float Reload = 2f, Fire = 1.33f, Speed = 1.14f;        // times as fast
        public const int MostWinds = 3;                 // how often Second Wind can be bought in one game on your own
        public const float Help = 2f;                   // with Second Wind you help others up this much faster
        public const float WindWait = 5f;               // seconds on the ground before it gets you up
        public const float WindHealth = 50f, WindSafe = 2f;     // what you get up with, and seconds nothing can hurt you then

        public static Perk Get(string id) => Array.Find(All, p => p.id == id);
    }

    /// <summary>Your health, body armor, perks and points. Armor goes first, health takes whatever gets through.</summary>
    public class Vitals
    {
        public const float Full = 100f, FullSkin = 200f;
        public const int VestPlates = 3, MostPlates = 5;        // how many fit in the vest, and how many spares you can carry
        public const float Plate = 50f;
        public const float RegenDelay = 2.6f;                  // seconds after the last hit
        public const float RegenRate = 45f;                    // health a second

        public float health = Full, armor, safe;
        public bool alive = true, vest;
        public bool god, endlessPoints;                 // for testing
        public bool heals = true;                       // health comes back by itself
        public int plates, points, windsBought;
        public readonly List<string> perks = new List<string>();
        /// <summary>For modes where you don't die right away. Called when your health is gone; true: you live on, with the health it gave you.</summary>
        public Func<bool> lastChance;
        float sinceHurt = 99f;

        public float Most => Has("skin") ? FullSkin : Full;
        public int GunSlots => Has("pockets") ? 3 : 2;

        public bool Has(string perk) => perks.Contains(perk);

        public void Tick(float dt)
        {
            sinceHurt += dt;
            safe = Math.Max(0f, safe - dt);
            if (heals && alive && sinceHurt > RegenDelay)
                health = Math.Min(Most, health + RegenRate * Most / Full * dt);
        }

        public enum Hurt { Nothing, Armor, ArmorBroke, Health, Down }

        public Hurt Damage(float amount)
        {
            if (!alive || god || safe > 0f || amount <= 0f)
                return Hurt.Nothing;
            sinceHurt = 0f;
            var soaked = Math.Min(armor, amount);
            armor -= soaked;
            amount -= soaked;
            if (amount <= 0f)
                return armor > 0f ? Hurt.Armor : Hurt.ArmorBroke;
            health -= amount;
            if (health > 0f)
                return soaked > 0f ? Hurt.ArmorBroke : Hurt.Health;
            health = 0f;
            if (lastChance != null && lastChance())
                return Hurt.Health;
            alive = false;
            return Hurt.Down;
        }

        public bool Spend(int n)
        {
            if (endlessPoints)
                return true;
            if (points < n)
                return false;
            points -= n;
            return true;
        }

        public bool CanUsePlate => alive && vest && plates > 0 && armor < VestPlates * Plate;

        public void UsePlate()
        {
            plates--;
            armor = Math.Min(VestPlates * Plate, armor + Plate);
        }

        public void Give(string perk)
        {
            if (Has(perk))
                return;
            perks.Add(perk);
            if (perk == "skin")
                health = Most;                          // all of it, right away
        }

        /// <summary>You went down: all perks are gone. Returns true if Second Wind was one of them.</summary>
        public bool LosePerks()
        {
            var wind = Has("wind");
            perks.Clear();
            return wind;
        }

        public void StandUp(float with)
        {
            alive = true;
            health = with;
            sinceHurt = 0f;
        }
    }
}
