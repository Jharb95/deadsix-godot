using UnityEngine;

namespace DeadSix
{
    /// <summary>What a container needs before you can search it.</summary>
    public enum LockKind { None, Drill, Green, Purple, Gold, Vault, Blast }

    /// <summary>
    /// Locks and what opens them, the way ROB RUN does it: green keys lie around in shops and houses and open green safes. In
    /// those you may find a purple key, and behind purple locks a gold one. A big safe takes a drill, which works by itself for a
    /// minute while everybody around hears it. A key and a drill work once.
    /// The bank's vault takes a bigger drill, a longer time, and then its door swings open, see VaultDoor.
    /// The bank's front door only opens for C4, which is hardly ever found: it's planted like a drill, and then goes off. See BankDoor.
    /// So does a hatch in the ground, but within a few seconds. See Hatch.
    /// </summary>
    public static class Locks
    {
        public const float DrillTime = 60f, VaultTime = 90f, FuseTime = 30f, HatchFuse = 5f;      // seconds. The bank's doors, and a hatch: that one is for getting away
        public const float SetUp = 3f, Turn = 1.2f;     // seconds to put the drill on, and to use a key

        /// <summary>How many seconds the drill for this lock takes.</summary>
        public static float TimeFor(LockKind l) => l == LockKind.Vault ? VaultTime : l == LockKind.Blast ? FuseTime : DrillTime;

        public static readonly Color[] colors = { Color.white, new Color(0.95f, 0.45f, 0.12f), new Color(0.10f, 0.75f, 0.22f), new Color(0.55f, 0.16f, 0.95f), new Color(1f, 0.70f, 0.10f), new Color(0.95f, 0.45f, 0.12f), new Color(0.9f, 0.1f, 0.06f) };

        /// <summary>The thing you need for it.</summary>
        public static string Item(LockKind l) => l == LockKind.None ? null : l == LockKind.Drill ? "drill" : l == LockKind.Vault ? "vault_drill" : l == LockKind.Blast ? "c4" : "key_" + l.ToString().ToLowerInvariant();

        /// <summary>Do you put something on it that needs time, a drill or C4? Otherwise it takes a key.</summary>
        public static bool Drilled(LockKind l) => l == LockKind.Drill || l == LockKind.Vault || l == LockKind.Blast;

        /// <summary>From how it's written in city.bytes.</summary>
        public static LockKind Named(string name) => System.Enum.TryParse<LockKind>(name, true, out var l) ? l : LockKind.None;

        /// <summary>Which list of Loot is behind it.</summary>
        public static string Table(string kind, LockKind l) => kind == "safe" && l != LockKind.None && l != LockKind.Green ? "safe " + l.ToString().ToLowerInvariant() : kind;
    }
}
