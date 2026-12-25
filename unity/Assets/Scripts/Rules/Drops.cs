using System;
using System.Collections.Generic;

namespace DeadSix
{
    /// <summary>
    /// When a dead zombie leaves a power-up behind, and which one. Every kill that drops nothing makes the next one likelier:
    /// about 1 in every 20, without long dry spells. Nothing comes twice before everything has come once.
    /// </summary>
    public class Drops
    {
        public static readonly string[] Kinds = { "ammo", "double", "skull", "nuke" };
        public const int MostPerRound = 4;
        public const float Lasts = 30f;                 // seconds of double points or instant kill
        public const float Stays = 30f, BossStays = 60f;        // seconds before it disappears from the ground
        const double Chance = 0.01, Grows = 0.0025;

        readonly Random dice;
        readonly List<string> bag = new List<string>();
        int thisRound, dry;

        public Drops(Random dice) => this.dice = dice;

        public static string Name(string kind) => kind switch
        {
            "ammo" => "MAX AMMO",
            "double" => "DOUBLE POINTS",
            "skull" => "INSTANT KILL",
            "nuke" => "NUKE",
            _ => "FREE PERK",
        };

        public void NewRound() => thisRound = 0;

        /// <summary>A zombie died. Returns what it leaves behind, or null.</summary>
        public string Died()
        {
            if (thisRound >= MostPerRound)
                return null;
            dry++;
            if (dice.NextDouble() > Chance + Grows * dry)
                return null;
            if (bag.Count == 0)
                bag.AddRange(Kinds);
            var i = dice.Next(bag.Count);
            var kind = bag[i];
            bag.RemoveAt(i);
            dry = 0;
            thisRound++;
            return kind;
        }
    }

    /// <summary>What the Mystery Box gives.</summary>
    public class BoxLuck
    {
        public const int Cost = 950;
        public const string Teddy = "teddy";
        const int TeddyAfter = 4;                       // uses before the teddy bear can come
        const double TeddyChance = 0.17;
        // pistols aren't in it, except the automatic one
        public static readonly string[] Guns = { "mp5", "uzi", "m4", "ak47", "scar", "rpk", "m870", "saiga", "aa12", "svd", "barrett", "glock" };

        readonly Random dice;
        int uses;

        public BoxLuck(Random dice) => this.dice = dice;

        /// <summary>A gun you don't have yet, or the teddy bear.</summary>
        public string Roll(Predicate<string> has, bool canMove)
        {
            uses++;
            if (uses > TeddyAfter && canMove && dice.NextDouble() < TeddyChance)
                return Teddy;
            var left = Array.FindAll(Guns, g => !has(g));
            if (left.Length == 0)
                left = Guns;
            return left[dice.Next(left.Length)];
        }
    }
}
