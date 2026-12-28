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
        public float bullet = 500f;         // how fast it flies, in metres a second
        public float zero = 50f;            // metres: up to here bullets land on the dot, further away they fall under it
        public Vector2[] fades;             // the damage that's left far away. Both only count against people, see Ballistics
        public bool pump, scope, ring;      // ring: a holographic ring sight instead of a dot
        public Color look = Color.white;    // its name on the screen, and the tint of the steel, after an upgrade
        public Weapon Copy() => (Weapon)MemberwiseClone();
        public bool OneHanded => kind == "Pistol";
        public bool LoadsShells => pump;
    }

    /// <summary>Every gun's stats in one place, so they're easy to tune. The same numbers as the Godot version.</summary>
    public static class WeaponData
    {
        public static readonly Weapon[] All =
        {
            new Weapon { id = "jericho", name = "Jericho 941", kind = "Pistol", damage = 32, head = 2.0f, rpm = 420, mag = 12, reserve = 72,
                reload = 1.8f, spread = 0.03f, aimSpread = 0.006f, recoil = 0.02f, aimFov = 66, speed = 1.08f,
                bullet = 350, zero = 25, fades = Ballistics.Pistol },
            new Weapon { id = "glock", name = "Glock 18", kind = "Pistol", damage = 19, head = 1.8f, rpm = 1000, auto = true, mag = 20, reserve = 100,
                reload = 2.0f, spread = 0.05f, aimSpread = 0.016f, recoil = 0.009f, aimFov = 66, speed = 1.08f,
                bullet = 350, zero = 25, fades = Ballistics.Pistol },
            new Weapon { id = "mp5", name = "MP5", kind = "SMG", damage = 24, head = 1.8f, rpm = 800, auto = true, mag = 30, reserve = 180,
                reload = 2.6f, spread = 0.04f, aimSpread = 0.009f, recoil = 0.007f, aimFov = 60, speed = 1.04f,
                bullet = 432, zero = 40, fades = Ballistics.Smg },
            new Weapon { id = "uzi", name = "Uzi", kind = "SMG", damage = 21, head = 1.8f, rpm = 950, auto = true, mag = 32, reserve = 192,
                reload = 2.2f, spread = 0.045f, aimSpread = 0.012f, recoil = 0.008f, aimFov = 62, speed = 1.06f,
                bullet = 400, zero = 40, fades = Ballistics.Smg },
            new Weapon { id = "m4", name = "M4A1", kind = "AR", damage = 28, rpm = 780, auto = true, mag = 30, reserve = 150,
                reload = 2.7f, spread = 0.035f, aimSpread = 0.005f, recoil = 0.011f, aimFov = 52, speed = 0.96f, ring = true,
                bullet = 504, zero = 50, fades = Ballistics.Carbine },
            new Weapon { id = "ak47", name = "AK-47", kind = "AR", damage = 34, rpm = 600, auto = true, mag = 30, reserve = 150,
                reload = 3.0f, spread = 0.038f, aimSpread = 0.007f, recoil = 0.017f, aimFov = 52, speed = 0.95f,
                bullet = 670, zero = 50, fades = Ballistics.Rifle },
            new Weapon { id = "scar", name = "SCAR-H", kind = "AR", damage = 45, rpm = 520, auto = true, mag = 20, reserve = 120,
                reload = 3.1f, spread = 0.035f, aimSpread = 0.005f, recoil = 0.021f, aimFov = 50, speed = 0.93f,
                bullet = 720, zero = 50, fades = Ballistics.BigRifle },
            new Weapon { id = "rpk", name = "RPK LMG", kind = "LMG", damage = 29, rpm = 720, auto = true, mag = 75, reserve = 225,
                reload = 4.9f, spread = 0.05f, aimSpread = 0.01f, recoil = 0.011f, aimFov = 54, speed = 0.87f,
                bullet = 837, zero = 50, fades = Ballistics.Rifle },
            new Weapon { id = "m870", name = "M870", kind = "Shotgun", damage = 20, pellets = 10, head = 1.5f, rpm = 75, mag = 6, reserve = 36,
                reload = 5.6f, spread = 0.075f, aimSpread = 0.055f, recoil = 0.045f, aimFov = 66, speed = 0.98f, pump = true,
                bullet = 400, zero = 20, fades = Ballistics.Shot },
            new Weapon { id = "saiga", name = "Saiga-12", kind = "Shotgun", damage = 17, pellets = 9, head = 1.5f, rpm = 200, mag = 8, reserve = 48,
                reload = 3.4f, spread = 0.085f, aimSpread = 0.06f, recoil = 0.04f, aimFov = 66, speed = 0.96f,
                bullet = 400, zero = 20, fades = Ballistics.Shot },
            new Weapon { id = "aa12", name = "AA-12", kind = "Shotgun", damage = 13, pellets = 8, head = 1.5f, rpm = 300, auto = true, mag = 20, reserve = 60,
                reload = 4.2f, spread = 0.1f, aimSpread = 0.075f, recoil = 0.035f, aimFov = 66, speed = 0.92f,
                bullet = 400, zero = 20, fades = Ballistics.Shot },
            new Weapon { id = "svd", name = "SVD Dragunov", kind = "Sniper", damage = 82, head = 2.6f, rpm = 220, mag = 10, reserve = 50,
                reload = 3.4f, spread = 0.08f, aimSpread = 0.0015f, recoil = 0.03f, aimFov = 30, speed = 0.92f, scope = true, pierce = 2,
                bullet = 640, zero = 75, fades = Ballistics.Marksman },
            new Weapon { id = "barrett", name = "Barrett .50", kind = "Sniper", damage = 160, head = 3.0f, rpm = 60, mag = 5, reserve = 30,
                reload = 4.0f, spread = 0.09f, aimSpread = 0f, recoil = 0.06f, aimFov = 20, speed = 0.86f, scope = true, pierce = 3,
                bullet = 1025, zero = 100, fades = Ballistics.Fifty },
        };

        /// <summary>What the Temper Press does to a gun, one line for each level. The first is a gun as you buy it.</summary>
        public class Level
        {
            public string mark;
            public float damage, mag, reserve;      // times the gun's own numbers
            public int cost;
            public Color color;
        }

        public static readonly Level[] Levels =
        {
            new Level { mark = "", damage = 1, mag = 1, reserve = 1, color = Color.white },
            new Level { mark = " Mk II", damage = 2, mag = 1.25f, reserve = 1.5f, cost = 5000, color = new Color(1f, 0.78f, 0.36f) },
            new Level { mark = " Mk III", damage = 3, mag = 1.5f, reserve = 1.75f, cost = 10000, color = new Color(0.86f, 0.55f, 1f) },
            new Level { mark = " Mk IV", damage = 4, mag = 1.75f, reserve = 2, cost = 20000, color = new Color(0.35f, 0.80f, 1f) },
        };

        public static int TopLevel => Levels.Length - 1;

        public static Weapon Upgraded(string id, int level)
        {
            var w = Get(id);
            if (level == 0)
                return w;
            var up = Levels[level];
            w = w.Copy();
            w.name += up.mark;
            w.damage *= up.damage;
            w.mag = Mathf.CeilToInt(w.mag * up.mag);
            w.reserve = Mathf.CeilToInt(w.reserve * up.reserve);
            w.look = up.color;
            return w;
        }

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
