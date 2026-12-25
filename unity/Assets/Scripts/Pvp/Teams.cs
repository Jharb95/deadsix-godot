using UnityEngine;

namespace DeadSix
{
    /// <summary>The two PvP teams. Change names and colors here; everything else reads them from this list.</summary>
    public class Teams
    {
        public string name;
        public string side;             // what you're told when you join
        public string look;             // one of SoldierLooks
        public Color color;

        public static readonly Teams[] All =
        {
            new Teams { name = "IDF", side = "blue", look = "idf", color = new Color(0.36f, 0.66f, 1f) },
            new Teams { name = "PLO", side = "red", look = "plo", color = new Color(1f, 0.36f, 0.30f) },
        };
    }
}
