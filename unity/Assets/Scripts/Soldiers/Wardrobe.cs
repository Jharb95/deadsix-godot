using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// The clothes of the base bodies (the man and the woman, see SoldierLooks). Every piece is a model of its own in
    /// Resources/Characters/Clothes, cut for each body by tools/soldier/build_clothes.py, that hangs on the body's bones. So a body
    /// can wear any of them: one piece for each place (top, bottom, feet, hat, face, neck), each in one of its colours.
    ///
    /// A look says what is worn after a slash: "man/Block" is the man in the outfit called Block, "woman/hoodie:2+pants+shoes"
    /// the woman in the hoodie's third colour, sweatpants and sneakers. "man" alone is the bare body.
    ///
    /// Where a piece covers the skin, the skin isn't drawn: then nothing can come through the cloth in any pose. Each point of a
    /// body says which pieces cover it (the model's second set of picture places, x: a sum of the pieces' numbers).
    /// The pieces and outfits are listed in Resources/Data/wardrobe.json, written by the same tool.
    /// </summary>
    public static class Wardrobe
    {
        [System.Serializable]
        public class Piece
        {
            public string name, slot, label;
            public int hides;               // its number among the ones the body's points are marked with, 0: covers no skin
            public string[] without;        // parts of the body that aren't drawn with it: its hair under a hat
            public bool thick;              // a chain needs its wider cut over this
            public bool fits;               // comes in that wider cut too
            public bool arms;               // has sleeves that you see on your own arms
            public string[] shades;         // its colours, like #40424A. The first is the one the model has
            public Way[] ways;              // sneakers: a colourway for each shade, that dyes every material of the shoe
        }

        /// <summary>One colourway of a piece made of several colours: what each of its materials gets, like "Sole=#F1F0EC".</summary>
        [System.Serializable]
        public class Way
        {
            public string name;
            public string[] paint;
        }

        [System.Serializable]
        public class Outfit
        {
            public string name;
            public string[] wears;          // piece, or piece:number of its shade
        }

        [System.Serializable]
        class Book
        {
            public Piece[] pieces;
            public Outfit[] outfits;
        }

        static Book book;

        static Book All => book ??= JsonUtility.FromJson<Book>(Resources.Load<TextAsset>("Data/wardrobe").text);

        public static Piece[] Pieces => All.pieces;
        public static Outfit[] Outfits => All.outfits;

        /// <summary>The outfit somebody else wears: the same one always has the same.</summary>
        public static string OutfitOf(int number) => Outfits[(((number >> 1) % Outfits.Length) + Outfits.Length) % Outfits.Length].name;

        /// <summary>The look without what is worn: "man/Block" is "man".</summary>
        public static string Body(string look)
        {
            var slash = look.IndexOf('/');
            return slash < 0 ? look : look.Substring(0, slash);
        }

        /// <summary>Does this look say what is worn?</summary>
        public static bool Dressed(string look) => look.IndexOf('/') >= 0;

        /// <summary>The pieces of a look, and the shade of each: one for each place, the later one if two are named for it.</summary>
        public static List<(Piece piece, int shade)> Worn(string look)
        {
            var worn = new List<(Piece, int)>();
            var slash = look.IndexOf('/');
            if (slash < 0 || slash == look.Length - 1)
                return worn;
            var said = look.Substring(slash + 1);
            var outfit = System.Array.Find(Outfits, o => o.name == said);
            foreach (var word in outfit != null ? outfit.wears : said.Split('+'))
            {
                var colon = word.IndexOf(':');
                var name = colon < 0 ? word : word.Substring(0, colon);
                var piece = System.Array.Find(Pieces, p => p.name == name);
                if (piece == null)
                    continue;
                var shade = colon >= 0 && int.TryParse(word.Substring(colon + 1), out var n) ? n : 0;
                worn.RemoveAll(w => w.Item1.slot == piece.slot);
                worn.Add((piece, shade));
            }
            return worn;
        }

        /// <summary>Puts on a body what its look says. model: the body, just made (SoldierLooks.Make).</summary>
        public static void Dress(GameObject model, string look)
        {
            var worn = Worn(look);
            if (worn.Count == 0)
                return;
            var body = Body(look);
            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var thick = worn.Exists(w => w.piece.thick);
            var hides = 0;
            foreach (var (piece, shade) in worn)
            {
                var from = Resources.Load<GameObject>($"Characters/Clothes/{piece.name}{(piece.fits && thick ? "_thick" : "")}_{body}");
                if (!from)
                    continue;
                foreach (var cloth in SoldierLooks.Wear(model, from))
                    Shade(cloth, piece, shade);
                hides |= piece.hides;
                if (piece.without != null)
                    foreach (var skin in skins)
                        if (System.Array.Exists(piece.without, part => skin.name.StartsWith(part)))
                            skin.forceRenderingOff = true;
            }
            Cover(Skin(skins), hides);
            ClothSway.Find(model);
        }

        /// <summary>The skin itself among a body's parts (eyes, brows and hair are others): the one with the most points.</summary>
        static SkinnedMeshRenderer Skin(SkinnedMeshRenderer[] parts)
        {
            SkinnedMeshRenderer most = null;
            foreach (var p in parts)
                if (p.sharedMesh && (!most || p.sharedMesh.vertexCount > most.sharedMesh.vertexCount))
                    most = p;
            return most;
        }

        /// <summary>The sleeves of a look on your own arms (ArmRig). model: the arms, just made.</summary>
        public static void DressArms(GameObject model, string look)
        {
            var body = Body(look);
            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var hides = 0;
            foreach (var (piece, shade) in Worn(look))
            {
                hides |= piece.hides;
                var from = piece.arms ? Resources.Load<GameObject>($"Characters/Clothes/{piece.name}_{body}_arms") : null;
                if (!from)
                    continue;
                foreach (var cloth in SoldierLooks.Wear(model, from))
                    Shade(cloth, piece, shade);
            }
            Cover(Skin(skins), hides);
        }

        // ---------------------------------------------------------------- colours
        static readonly Dictionary<(Material, string), Material> dyed = new Dictionary<(Material, string), Material>();

        /// <summary>A piece in one of its colours: its materials called Main take it, Main2 (cuffs and bands) a little darker.</summary>
        static void Shade(Renderer cloth, Piece piece, int shade)
        {
            if (piece.shades == null || shade <= 0 || shade >= piece.shades.Length)
                return;
            var all = cloth.sharedMaterials;
            if (piece.ways != null && shade < piece.ways.Length)
            {
                for (var i = 0; i < all.Length; i++)
                    if (all[i] && Paint(piece.ways[shade], all[i].name) is string to)
                        all[i] = Dyed(all[i], to, 1f);
                cloth.sharedMaterials = all;
                return;
            }
            var hex = piece.shades[shade];
            for (var i = 0; i < all.Length; i++)
            {
                if (!all[i] || !all[i].name.StartsWith("Main"))
                    continue;
                all[i] = Dyed(all[i], hex, all[i].name.StartsWith("Main3") ? 0.6f : all[i].name.StartsWith("Main2") ? 0.9f : 1f);      // seams, bands
            }
            cloth.sharedMaterials = all;
        }

        /// <summary>A material in another colour (like #40424A), a little darker if dim is under 1. The same one each time.</summary>
        static Material Dyed(Material from, string hex, float dim)
        {
            if (!dyed.TryGetValue((from, hex), out var mine) || !mine)
            {
                var color = Looks.FromHex(System.Convert.ToUInt32(hex.TrimStart('#'), 16));
                mine = new Material(from) { name = from.name };
                mine.SetColor(mine.HasColor("baseColorFactor") ? "baseColorFactor" : "_BaseColor", new Color(color.r * dim, color.g * dim, color.b * dim, 1f));
                dyed[(from, hex)] = mine;
            }
            return mine;
        }

        /// <summary>The colour a colourway gives the material of this name, or null if it leaves it alone.</summary>
        static string Paint(Way way, string material)
        {
            if (way.paint == null)
                return null;
            foreach (var p in way.paint)
            {
                var eq = p.IndexOf('=');
                if (eq > 0 && material.Length >= eq && string.CompareOrdinal(material, 0, p, 0, eq) == 0
                    && (material.Length == eq || !char.IsLetterOrDigit(material[eq])))
                    return p.Substring(eq + 1);
            }
            return null;
        }

        // ---------------------------------------------------------------- the skin under the clothes
        static readonly Dictionary<(Mesh, int), Mesh> cut = new Dictionary<(Mesh, int), Mesh>();

        /// <summary>Doesn't draw the triangles of a skin whose three corners are all under one of these pieces.</summary>
        static void Cover(SkinnedMeshRenderer skin, int hides)
        {
            if (hides == 0 || !skin || !skin.sharedMesh)
                return;
            var whole = skin.sharedMesh;
            var says = skin.GetComponent<Covered>();
            if (!says)
                says = skin.gameObject.AddComponent<Covered>();
            says.hides = hides;
            if (cut.TryGetValue((whole, hides), out var left) && left)
            {
                skin.sharedMesh = left;
                return;
            }
            if (!whole.isReadable)
                return;
            var under = whole.uv2;
            if (under == null || under.Length != whole.vertexCount)
                return;
            var mask = new int[under.Length];
            for (var i = 0; i < mask.Length; i++)
                mask[i] = Mathf.RoundToInt(under[i].x) & hides;
            left = Object.Instantiate(whole);
            left.name = whole.name;
            var kept = new List<int>();
            for (var part = 0; part < whole.subMeshCount; part++)
            {
                var corners = whole.GetTriangles(part);
                kept.Clear();
                for (var i = 0; i + 2 < corners.Length; i += 3)
                    if (mask[corners[i]] == 0 || mask[corners[i + 1]] == 0 || mask[corners[i + 2]] == 0)
                    {
                        kept.Add(corners[i]);
                        kept.Add(corners[i + 1]);
                        kept.Add(corners[i + 2]);
                    }
                left.SetTriangles(kept, part, false);
            }
            cut[(whole, hides)] = left;
            skin.sharedMesh = left;
        }
    }

    /// <summary>On a skin: which pieces of clothing are over it (a sum of their numbers), see Wardrobe.</summary>
    public class Covered : MonoBehaviour
    {
        public int hides;
    }
}
