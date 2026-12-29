using UnityEngine;

namespace DeadSix
{
    // Right-hand handle has its own prompt and line-of-sight check. Car owns the left handle.
    public sealed class PassengerDoor : Usable
    {
        internal RaidGame raid;
        internal Car car;

        protected override Vector3 Spot => car.RightDoor;
        public override bool HasDot => raid && car && raid.CanRide(car);
        public override string Prompt(Player p) => HasDot ? "Press E to ride as passenger" : "";
        public override void Use(Player p)
        {
            if (HasDot && p == Player.Here && Vector3.Distance(p.view.transform.position, Spot) <= 2.3f && Open(p.view.transform.position))
                raid.RequestRide(car);
        }
    }
}
