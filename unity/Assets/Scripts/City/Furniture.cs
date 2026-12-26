using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>Something you did to a piece of furniture in The Trenches.</summary>
    [Serializable]
    public class FurnitureChange
    {
        public const string Moved = "moved", Removed = "removed", Added = "added";

        public string id = "";                  // which piece: its model and where it first stood. For an added one: what it's a copy of
        public string what = Moved;
        public Vector3 at, size = Vector3.one;
        public Quaternion turn = Quaternion.identity;
        public int search = -1;                 // can it be searched: 1 yes, 0 no, -1 as it was

        /// <summary>The name of its model, which still works when the city got another piece in that place.</summary>
        public string Model => id.Split('@')[0];
        public Matrix4x4 Place => Matrix4x4.TRS(at, turn, size);
    }

    /// <summary>
    /// Everything you changed about the furniture. It's in a file of your own, Resources/City/my_furniture.json, which isn't
    /// in the project on GitHub until you put it there: getting a new version never touches it. The scene has none of this, so
    /// the game can melt moved furniture together with the rest (CityFile), and it costs nothing. Written by Editor/FurnitureEditor.cs.
    /// </summary>
    [Serializable]
    public class FurnitureChanges
    {
        public const string Name = "City/my_furniture", File = "Assets/Resources/City/my_furniture.json";

        public List<FurnitureChange> all = new List<FurnitureChange>();

        public static FurnitureChanges Read()
        {
#if UNITY_EDITOR
            var text = System.IO.File.Exists(File) ? System.IO.File.ReadAllText(File) : "";
#else
            var asset = Resources.Load<TextAsset>(Name);
            var text = asset ? asset.text : "";
#endif
            if (string.IsNullOrWhiteSpace(text))
                return new FurnitureChanges();
            try
            {
                var found = JsonUtility.FromJson<FurnitureChanges>(text);
                found.all ??= new List<FurnitureChange>();
                found.all.RemoveAll(c => c == null || string.IsNullOrEmpty(c.id));
                foreach (var c in found.all)
                {
                    var q = c.turn;
                    var long_ = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
                    c.turn = long_ < 0.01f ? Quaternion.identity : new Quaternion(q.x / long_, q.y / long_, q.z / long_, q.w / long_);
                    float Real(float x) => Mathf.Abs(x) < 0.01f ? 0.01f : x;            // flat things can't be worked with
                    c.size = new Vector3(Real(c.size.x), Real(c.size.y), Real(c.size.z));
                }
                return found;
            }
            catch (ArgumentException e)
            {
                Debug.LogError($"{File} can't be read, so the furniture stands where it first stood: {e.Message}");
                return null;                    // not the same as no changes: the editor must not write over it
            }
        }
    }
}
