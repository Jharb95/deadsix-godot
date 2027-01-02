using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// What a soldier wears. Every look has the same bones, so poses, grips, reloads and the shapes bullets hit are the same
    /// for all of them. A new look only needs a line here. The files are in Resources/Characters.
    /// </summary>
    public class SoldierLooks
    {
        public string body;             // what others see
        public string extra;            // something worn on top of it (with the same bones), or null
        public string arms;             // your own arms in first person
        public bool bare;               // no gloves: thinner fingers, which close further around what they hold

        /// <summary>The body, and what's worn on it.</summary>
        public string[] Files => extra == null ? new[] { "Characters/" + body } : new[] { "Characters/" + body, "Characters/" + extra };

        static readonly Dictionary<string, SoldierLooks> all = new Dictionary<string, SoldierLooks>
        {
            [""] = new SoldierLooks { body = "soldier", arms = "arms" },
            ["idf"] = new SoldierLooks { body = "soldier", extra = "armbands_blue", arms = "arms" },
            ["plo"] = new SoldierLooks { body = "plo", arms = "arms_plo" },
            // the base bodies, in underwear (tools/soldier/build_base.py). What they wear comes after a slash: "man/Block", see Wardrobe
            ["man"] = new SoldierLooks { body = "man", arms = "man_arms", bare = true },
            ["woman"] = new SoldierLooks { body = "woman", arms = "woman_arms", bare = true },
        };

        /// <summary>The body you picked for yourself, in the clothes you picked.</summary>
        public static string Mine => Prefs.outfit == "" ? Prefs.body : Prefs.body + "/" + Prefs.outfit;

        /// <summary>The body of somebody else: half of them are men and half women, each in one of the outfits, and the same one is always the same.</summary>
        public static string Other(int number) => ((number & 1) == 0 ? "man" : "woman") + "/" + Wardrobe.OutfitOf(number);

        public static SoldierLooks Get(string look) => all.TryGetValue(Wardrobe.Body(look), out var l) ? l : all[""];

        /// <summary>A new soldier in this look.</summary>
        public static GameObject Make(string look, Transform parent)
        {
            var l = Get(look);
            var model = Object.Instantiate(Resources.Load<GameObject>("Characters/" + l.body), parent, false);
            model.name = "Soldier";
            foreach (var file in l.Files)
                Limbs.Pieces(file);
            Far.Body(model, "Characters/" + l.body);
            if (l.extra != null)
                Wear(model, Resources.Load<GameObject>("Characters/" + l.extra));
            Wardrobe.Dress(model, look);
            return model;
        }

        /// <summary>Puts something on that was made for the same bones: it's hung on the soldier's own.</summary>
        public static Renderer[] Wear(GameObject model, GameObject extra)
        {
            var bones = Bones(model.transform);
            var worn = Object.Instantiate(extra);       // not on the model: its own bones only live until the end of this frame
            var skins = worn.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var skin in skins)
            {
                var mine = skin.bones;
                for (var i = 0; i < mine.Length; i++)
                    if (bones.TryGetValue(mine[i].name, out var same))
                        mine[i] = same;
                    else if (mine[i].parent && bones.TryGetValue(mine[i].parent.name, out var on))
                    {
                        // a bone of the piece's own (cloth that swings, see ClothSway): it moves over to the soldier's bone it hangs on
                        mine[i].SetParent(on, false);
                        bones[mine[i].name] = mine[i];
                    }
                skin.bones = mine;
                if (skin.rootBone && bones.TryGetValue(skin.rootBone.name, out var root))
                    skin.rootBone = root;
                skin.transform.SetParent(model.transform, false);
            }
            if (Application.isPlaying)
                Object.Destroy(worn);
            else
                Object.DestroyImmediate(worn);      // in the editor, outside play: Destroy refuses there, and the leftovers would stay in the open scene
            return skins;
        }

        public static Dictionary<string, Transform> Bones(Transform model)
        {
            var bones = new Dictionary<string, Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                bones[t.name] = t;
            return bones;
        }

        // the shapes bullets hit: measured on the normal soldier and the same for every look, to keep it fair
        static ZombieFile.Kind shapes;
        static Mesh[] meshes;

        public static ZombieFile.Part[] Parts(out Mesh[] made)
        {
            if (shapes == null || !meshes[0])
            {
                shapes = JsonUtility.FromJson<ZombieFile.Kind>(Resources.Load<TextAsset>("Data/soldier").text);
                meshes = System.Array.ConvertAll(shapes.parts, ZombieKind.Shape);
            }
            made = meshes;
            return shapes.parts;
        }
    }
}
