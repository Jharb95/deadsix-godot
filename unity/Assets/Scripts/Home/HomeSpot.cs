using UnityEngine;

namespace DeadSix
{
    /// <summary>Something you can use at the home base: walk up to it and press E.</summary>
    public class HomeSpot : Usable
    {
        public enum What { Stash, Trader, Door, Workbench, Garage, Hideout }       // new ones at the end: scenes remember the number

        public What what;
        [Tooltip("How high you have to look, in metres")] public float tall = 1f;

        protected override Vector3 Spot => transform.position + Vector3.up * tall;

        /// <summary>The spots are inside the furniture, and each room is a place of its own: there's no wall to use them through.</summary>
        protected override bool Open(Vector3 eye) => true;

        public override string Prompt(Player p)
        {
            switch (what)
            {
                case What.Stash: return "Press E to open your stash";
                case What.Trader: return "Press E to buy and sell";
                case What.Door: return "Press E to go to The Trenches";
                case What.Garage: return "Press E to go to your garage";
                case What.Hideout: return "Press E to go back to your hideout";
                default: return "Workbench: crafting and building come later";
            }
        }

        public override void Use(Player p) => HomeGame.Now.Use(what);
    }
}
