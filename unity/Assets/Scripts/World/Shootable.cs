using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>Anything alive that bullets and the knife can hurt: zombies, soldiers, other players.</summary>
    public interface IShootable
    {
        bool Alive { get; }
        /// <summary>Where it stands: the ground between its feet.</summary>
        Vector3 Feet { get; }
        /// <summary>Something hit it. Returns true if that killed it. limb: what comes off if it does.</summary>
        bool TakeHit(float damage, bool head, Vector3 at, Vector3 dir, bool knife = false, Limb limb = Limb.None);
    }

    /// <summary>One shape a bullet can hit, on the layer Layers.Hit. Usually one for each bone.</summary>
    public class HitPart : MonoBehaviour
    {
        public IShootable owner;
        public bool head;
        public Limb limb;                   // what comes off if this hit kills
    }

    public static class Shootables
    {
        /// <summary>Everything the knife can reach. Add yourself when you appear, and take yourself off when you're gone.</summary>
        public static readonly List<IShootable> All = new List<IShootable>();
    }
}
