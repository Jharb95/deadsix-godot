using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>One gun's numbers. Spread and recoil are in radians.</summary>
    public class Weapon
    {
        public string id, name, kind;
        public float damage;
        public float head = 2f;             // a headshot does this many times more
        public float rpm;                   // rounds a minute
        public bool auto;                   // hold to fire
        public int mag, reserve;
        public float reload;                // seconds
        public float spread, aimSpread;     // from the hip, and aiming
        public float recoil;                // how far one shot climbs
        public float aimFov;                // zoom while aiming
        public float speed = 1f;            // how fast you walk with it
        public int pellets = 1;
        public int pierce = 1;              // how many zombies one bullet goes through
        public bool pump, scope, ring;      // ring: a holographic ring sight instead of a dot
        public bool OneHanded => kind == "Pistol";
        public bool LoadsShells => pump;
    }

    /// <summary>Every gun's stats in one place, so they're easy to tune. The same numbers as the Godot version.</summary>
    public static class WeaponData
    {
        public static readonly Weapon[] All =
        {
            new Weapon { id = "jericho", name = "Jericho 941", kind = "Pistol", damage = 32, head = 2.0f, rpm = 420, mag = 12, reserve = 72,
                reload = 1.8f, spread = 0.03f, aimSpread = 0.006f, recoil = 0.02f, aimFov = 66, speed = 1.08f },
            new Weapon { id = "glock", name = "Glock 18", kind = "Pistol", damage = 19, head = 1.8f, rpm = 1000, auto = true, mag = 20, reserve = 100,
                reload = 2.0f, spread = 0.05f, aimSpread = 0.016f, recoil = 0.009f, aimFov = 66, speed = 1.08f },
            new Weapon { id = "mp5", name = "MP5", kind = "SMG", damage = 24, head = 1.8f, rpm = 800, auto = true, mag = 30, reserve = 180,
                reload = 2.6f, spread = 0.04f, aimSpread = 0.009f, recoil = 0.007f, aimFov = 60, speed = 1.04f },
            new Weapon { id = "uzi", name = "Uzi", kind = "SMG", damage = 21, head = 1.8f, rpm = 950, auto = true, mag = 32, reserve = 192,
                reload = 2.2f, spread = 0.045f, aimSpread = 0.012f, recoil = 0.008f, aimFov = 62, speed = 1.06f },
            new Weapon { id = "m4", name = "M4A1", kind = "AR", damage = 28, rpm = 780, auto = true, mag = 30, reserve = 150,
                reload = 2.7f, spread = 0.035f, aimSpread = 0.005f, recoil = 0.011f, aimFov = 52, speed = 0.96f, ring = true },
            new Weapon { id = "ak47", name = "AK-47", kind = "AR", damage = 34, rpm = 600, auto = true, mag = 30, reserve = 150,
                reload = 3.0f, spread = 0.038f, aimSpread = 0.007f, recoil = 0.017f, aimFov = 52, speed = 0.95f },
            new Weapon { id = "scar", name = "SCAR-H", kind = "AR", damage = 45, rpm = 520, auto = true, mag = 20, reserve = 120,
                reload = 3.1f, spread = 0.035f, aimSpread = 0.005f, recoil = 0.021f, aimFov = 50, speed = 0.93f },
            new Weapon { id = "rpk", name = "RPK LMG", kind = "LMG", damage = 29, rpm = 720, auto = true, mag = 75, reserve = 225,
                reload = 4.9f, spread = 0.05f, aimSpread = 0.01f, recoil = 0.011f, aimFov = 54, speed = 0.87f },
            new Weapon { id = "m870", name = "M870", kind = "Shotgun", damage = 20, pellets = 10, head = 1.5f, rpm = 75, mag = 6, reserve = 36,
                reload = 5.6f, spread = 0.075f, aimSpread = 0.055f, recoil = 0.045f, aimFov = 66, speed = 0.98f, pump = true },
            new Weapon { id = "saiga", name = "Saiga-12", kind = "Shotgun", damage = 17, pellets = 9, head = 1.5f, rpm = 200, mag = 8, reserve = 48,
                reload = 3.4f, spread = 0.085f, aimSpread = 0.06f, recoil = 0.04f, aimFov = 66, speed = 0.96f },
            new Weapon { id = "aa12", name = "AA-12", kind = "Shotgun", damage = 13, pellets = 8, head = 1.5f, rpm = 300, auto = true, mag = 20, reserve = 60,
                reload = 4.2f, spread = 0.1f, aimSpread = 0.075f, recoil = 0.035f, aimFov = 66, speed = 0.92f },
            new Weapon { id = "svd", name = "SVD Dragunov", kind = "Sniper", damage = 82, head = 2.6f, rpm = 220, mag = 10, reserve = 50,
                reload = 3.4f, spread = 0.08f, aimSpread = 0.0015f, recoil = 0.03f, aimFov = 30, speed = 0.92f, scope = true, pierce = 2 },
            new Weapon { id = "barrett", name = "Barrett .50", kind = "Sniper", damage = 160, head = 3.0f, rpm = 60, mag = 5, reserve = 30,
                reload = 4.0f, spread = 0.09f, aimSpread = 0f, recoil = 0.06f, aimFov = 20, speed = 0.86f, scope = true, pierce = 3 },
        };

        static Dictionary<string, Weapon> byId;

        public static Weapon Get(string id)
        {
            if (byId == null)
            {
                byId = new Dictionary<string, Weapon>();
                foreach (var w in All)
                    byId[w.id] = w;
            }
            return byId[id];
        }
    }
}
