using UnityEngine;

namespace DeadSix
{
    /// <summary>The parking terminal in front of the motel: the way back home. Its screen faces along its own -z.</summary>
    public class ParkingTerminal : Usable
    {
        protected override Vector3 Spot => transform.TransformPoint(0, 1.35f, -0.20f);
        public override string Prompt(Player p) => "Press E to go home";
        public override void Use(Player p) => HubGame.Now.GoHome();
    }
}
