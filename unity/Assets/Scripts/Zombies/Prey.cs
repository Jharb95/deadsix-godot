using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>Somebody zombies come after: you, an AI teammate, or later a friend online.</summary>
    public interface IPrey
    {
        /// <summary>False while down or dead: then they go for somebody else.</summary>
        bool Up { get; }
        /// <summary>The ground between the feet.</summary>
        Vector3 Feet { get; }
        /// <summary>Metres a second.</summary>
        Vector3 Going { get; }
        bool InAir { get; }
        void Bite(float damage, Vector3 from, Zombie by);
        void Push(Vector3 by);
    }

    public static class Prey
    {
        /// <summary>Everybody zombies can go for. You're always the first one; a mode adds the others.</summary>
        public static readonly List<IPrey> All = new List<IPrey>();

        /// <summary>The nearest one who is up, or null.</summary>
        public static IPrey Nearest(Vector3 to)
        {
            IPrey best = null;
            var near = float.MaxValue;
            foreach (var p in All)
            {
                var far = (p.Feet - to).sqrMagnitude;
                if (!p.Up || far >= near)
                    continue;
                near = far;
                best = p;
            }
            return best;
        }
    }
}
