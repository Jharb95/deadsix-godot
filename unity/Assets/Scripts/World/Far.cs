using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// People and their guns have more than a hundred thousand triangles together. From about 17 metres on you can't tell them
    /// from a version with fifteen thousand, so that's what is drawn then: "(name)_far", made by "pack.py far". Aiming down a scope
    /// brings the full version back, because what counts is how large they are on the screen.
    /// </summary>
    public static class Far
    {
        const float Simple = 0.07f;                 // of the screen's height, for somebody 2 metres tall
        const float Gone = 0.002f;
        const float Person = 2f;

        /// <summary>A person: the simple version hangs on the same bones, so it moves by itself.</summary>
        public static void Body(GameObject model, string path)
        {
            var from = Resources.Load<GameObject>(path + "_far");
            if (!from)
                return;
            var near = model.GetComponentsInChildren<Renderer>(true);
            var far = SoldierLooks.Wear(model, from);
            Share(near, far);
            Switch(model, near, far, Person, Vector3.up);
        }

        /// <summary>A gun somebody else is holding. root: what gets switched. model: where the parts are.</summary>
        public static void Gun(GameObject root, Transform model, string path)
        {
            var from = Resources.Load<GameObject>(path + "_far");
            if (!from)
                return;
            var near = model.GetComponentsInChildren<Renderer>(true);
            var go = Object.Instantiate(from, model, false);
            go.name = "Far";
            var far = go.GetComponentsInChildren<Renderer>(true);
            Share(near, far);
            Switch(root, near, far, Person, Vector3.zero);
        }

        /// <summary>The same materials for both, by name: whatever tints one, tints the other.</summary>
        static void Share(Renderer[] near, Renderer[] far)
        {
            var known = new Dictionary<string, Material>();
            foreach (var m in near.SelectMany(r => r.sharedMaterials))
                if (m)
                    known[m.name] = m;
            foreach (var r in far)
                r.sharedMaterials = r.sharedMaterials.Select(m => m && known.TryGetValue(m.name, out var same) ? same : m).ToArray();
        }

        static void Switch(GameObject on, Renderer[] near, Renderer[] far, float size, Vector3 middle)
        {
            var g = on.AddComponent<LODGroup>();
            g.SetLODs(new[] { new LOD(Simple, near), new LOD(Gone, far) });
            g.localReferencePoint = middle;         // set by hand: working it out would take the arms along, and change with every pose
            g.size = size;
        }
    }
}
