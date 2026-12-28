using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// What distance does to a bullet where people fight people: it hurts less, and it falls. Zombies mode doesn't use this.
    /// The damage steps and bullet speeds are Battlefield 6's for the gun most like ours, see WeaponData. Its damage drops in
    /// steps; here it slides from one to the next. The last point of each list (100 m and further) and the shotguns are our own.
    /// </summary>
    public static class Ballistics
    {
        // metres, and how much of the damage is left there
        public static readonly Vector2[]
            Pistol = { new(10, 1f), new(20, 0.80f), new(35, 0.68f), new(50, 0.56f), new(100, 0.40f) },         // P18
            Smg = { new(10, 1f), new(20, 0.80f), new(35, 0.68f), new(50, 0.56f), new(100, 0.40f) },            // PW5A3, its MP5
            Carbine = { new(10, 1f), new(20, 0.84f), new(35, 0.72f), new(50, 0.68f), new(100, 0.55f) },        // M4A1
            Rifle = { new(10, 1f), new(20, 0.82f), new(35, 0.64f), new(50, 0.61f), new(100, 0.50f) },          // NVO-228E and RPKM
            BigRifle = { new(20, 1f), new(35, 0.75f), new(50, 0.75f), new(100, 0.60f) },                       // AK4D
            Shot = { new(8, 1f), new(15, 0.65f), new(25, 0.35f), new(40, 0.20f) },
            Marksman = { new(35, 1f), new(50, 0.85f), new(100, 0.76f) },                                       // SVK-8.6
            Fifty = { new(100, 1f), new(200, 0.80f) };

        /// <summary>Twice the real pull: our longest streets are far shorter than Battlefield's maps, and you should notice it there.</summary>
        const float Gravity = 9.81f * 2f;
        const float Drag = 600f;                // metres: the air slows a bullet down, so at this distance it has taken twice as long

        /// <summary>How much of a bullet's damage is left this far from the gun, 0..1.</summary>
        public static float Left(Weapon w, float far)
        {
            var f = w.fades;
            if (f == null || far <= f[0].x)
                return 1f;
            for (var i = 1; i < f.Length; i++)
                if (far < f[i].x)
                    return Mathf.Lerp(f[i - 1].y, f[i].y, (far - f[i - 1].x) / (f[i].x - f[i - 1].x));
            return f[f.Length - 1].y;
        }

        static float Fallen(Weapon w, float far)
        {
            var time = far / w.bullet * (1f + far / Drag);
            return 0.5f * Gravity * time * time;
        }

        /// <summary>
        /// How many metres under the dot a bullet is. The sight is set for the distance w.zero, and up to there bullets land
        /// exactly on the dot, however close: that's a rule of this game.
        /// </summary>
        public static float Drop(Weapon w, float far) => far <= w.zero ? 0f : Fallen(w, far) - Fallen(w, w.zero) * far / w.zero;
    }
}
