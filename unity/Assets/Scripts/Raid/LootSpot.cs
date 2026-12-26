using System;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// A place with loot. Put this on any shelf, cupboard or box you add to the city, and pick what's in it. Its blue arrow (z)
    /// points at whoever searches it. Untick "lootable" and it's only there to look at.
    /// </summary>
    public class LootSpot : MonoBehaviour
    {
        /// <summary>What you find in it, see Loot. The first ones bring their own model along when this object has none.</summary>
        public enum Holds { Crate, Duffel, Toolbox, Medical, Ammo, Register, Safe, Liquor, Medicine, Groceries, Drinks, Jewelry, Clothes, Tools, Electronics, Guns, Drawers, Deposit, Drill, Cash }

        const Holds LastModel = Holds.Safe;

        [Tooltip("Untick this and nobody can search it")] public bool lootable = true;
        [Tooltip("What kind of things are in it")] public Holds holds = Holds.Groceries;
        [Tooltip("What you need to open it")] public LockKind needs = LockKind.None;
        [Tooltip("More and better loot, and an alarm goes off")] public bool rich;
        [Tooltip("Its name on the screen. Empty: the usual one")] public string title = "";

        /// <summary>The editor shows it with the furniture it belongs to, or it's no longer in the game: no need to draw it twice.</summary>
        [NonSerialized] public bool shown;

        public string Kind => holds.ToString().ToLowerInvariant();

        /// <summary>Does this kind have a model of its own? The others are shelves and so on, which stand in the city.</summary>
        public static bool HasModel(Holds kind) => kind <= LastModel || kind == Holds.Drill;

        /// <summary>Is there something to see here already? Otherwise the game puts its own model there.</summary>
        public bool Looks => !HasModel(holds) || GetComponentInChildren<Renderer>();

        /// <summary>The middle of it, on the floor.</summary>
        public Vector3 Place
        {
            get
            {
                var at = transform.position;
                var all = GetComponentsInChildren<Renderer>();
                if (all.Length == 0)
                    return at;
                var b = all[0].bounds;
                foreach (var r in all)
                    b.Encapsulate(r.bounds);
                return new Vector3(b.center.x, b.min.y, b.center.z);
            }
        }

        public void Set(CityFile.Mark m)
        {
            transform.SetPositionAndRotation(m.at, Quaternion.Euler(0, m.yaw, 0));
            holds = Enum.TryParse<Holds>(m.name, true, out var h) ? h : Holds.Crate;
            (lootable, rich, needs) = (m.on, m.rich, Locks.Named(m.needs));
        }

        // what you see of it in the editor when you click it: green can be searched, gray can't
        void OnDrawGizmosSelected()
        {
            if (shown)
                return;
            Gizmos.matrix = Matrix4x4.TRS(Place, Quaternion.Euler(0, transform.eulerAngles.y, 0), Vector3.one);
            Gizmos.color = !lootable ? new Color(0.5f, 0.5f, 0.5f, 0.5f) : needs != LockKind.None ? Locks.colors[(int)needs] : new Color(0.3f, 1f, 0.4f);
            Gizmos.DrawWireCube(Vector3.up * 0.9f, new Vector3(1f, 1.8f, 0.45f));
            Gizmos.DrawLine(Vector3.up, Vector3.up + Vector3.forward * 0.8f);
        }
    }
}
