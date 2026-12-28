using UnityEngine;

namespace DeadSix
{
    /// <summary>Which things see and touch each other. The names are in Project Settings, Tags and Layers.</summary>
    public static class Layers
    {
        public const int World = 0;
        public const int Gun = 6;           // your own gun and arms: drawn by their own camera, over everything else
        public const int Body = 7;          // the player and the zombies: they bump into each other
        public const int Hit = 8;           // the shapes a bullet hits
        public const int Loose = 9;         // things that only touch the world, like a dropped magazine

        public const int People = 10;       // raids: everybody you see, so that body cam footage can leave them out
        public const int Ghosts = 11;       // and the soldiers in the footage
        public const int Glass = 12;        // panes: people and cars bump into them, bullets and eyes go through. See Pane

        public const int Shootable = 1 << World | 1 << Hit;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Setup()
        {
            for (var i = 0; i < 32; i++)
            {
                Physics.IgnoreLayerCollision(Hit, i, true);
                Physics.IgnoreLayerCollision(Gun, i, true);
                Physics.IgnoreLayerCollision(Loose, i, i != World);
            }
        }

        public static void Set(GameObject what, int layer)
        {
            foreach (var t in what.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = layer;
        }
    }
}
