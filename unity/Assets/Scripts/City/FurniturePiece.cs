using System;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// A piece of furniture of The Trenches while you're editing: move it, turn it, copy it or delete it like anything else.
    /// Only there in the editor. What you change is kept in a file, see FurnitureChanges.
    /// </summary>
    [SelectionBase, DisallowMultipleComponent]
    public class FurniturePiece : MonoBehaviour
    {
        [HideInInspector] public string id = "";                // empty: not furniture itself, only something to keep it in
        [Tooltip("Can players search it?")] public bool lootable;
        [HideInInspector] public bool first;                    // was it lootable before you changed it
        [HideInInspector] public string holds = "";             // what's in it; empty: it never has loot
        [HideInInspector] public int round;                     // which time the editor made them
        [HideInInspector] public int room;                      // the light its shape has now

        // green can be searched, gray can't, the same as LootSpot
        void OnDrawGizmos()
        {
            if (holds == "")
                return;
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            Gizmos.color = lootable ? new Color(0.3f, 1f, 0.4f) : new Color(0.5f, 0.5f, 0.5f, 0.5f);
            Gizmos.DrawWireCube(Vector3.up * 0.9f, new Vector3(1f, 1.8f, 0.45f));
            Gizmos.DrawLine(Vector3.up, Vector3.up + Vector3.forward * 0.8f);
        }
    }
}
