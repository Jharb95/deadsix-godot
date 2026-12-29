using System.Linq;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// The counter of Gold &amp; Pawn in The Trenches: the only place that buys what you find. Muzz: "It shouldn't be that easy. I
    /// feel like the player should have some risk", so selling isn't done at the hideout any more. You stand here with your bag
    /// open while the raid goes on around you, and what you're paid is cash in that bag (Items.Roll) until you're out.
    /// </summary>
    public class PawnCounter : Usable
    {
        const float Out = 0.45f;                    // metres from the till to your side of the counter
        const float High = 0.1f;                    // over the top of the counter, where the till stands
        const float Near = 14f;                     // the till has to be this close to the middle of the shop

        RaidGame raid;

        public override string Prompt(Player p) =>
            raid.cop ? "" : raid.kit.Loot.Any(s => !Items.Money(s.id)) ? $"Press E to sell at {Items.Pawn}" : $"{Items.Pawn}: you carry nothing to sell";

        public override void Use(Player p) => raid.Pawn();

        /// <summary>Puts it in the pawn shop of this city, next to the till on its counter. Null if the city has no pawn shop.</summary>
        public static PawnCounter Make(RaidGame raid, CityMap city)
        {
            if (!(Place(city) is (Vector3 at, float yaw)))
                return null;
            var c = new GameObject("Pawn shop counter").AddComponent<PawnCounter>();
            c.transform.SetParent(raid.transform, false);
            c.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            c.raid = raid;
            return c;
        }

        /// <summary>
        /// Where you sell, and which way that looks: at the edge of the counter in front of the shop's till, on the customers' side.
        /// From there this is nearer than the till, so E sells. Whoever wants what's in the till has to go round behind the counter,
        /// where the till is nearer.
        /// </summary>
        public static (Vector3 at, float yaw)? Place(CityMap city)
        {
            var shops = city.places.Where(p => p.name == "pawnshop").ToArray();
            if (shops.Length == 0)
                return null;
            var shop = shops[0].at;
            var tills = city.loot.Where(l => l.name == "register" && !l.away && Flat(l.at - shop) < Near).OrderBy(l => Flat(l.at - shop)).ToArray();
            if (tills.Length == 0)
                return null;
            // a till faces whoever opens it: the customers stand behind its back
            var customers = Quaternion.Euler(0, tills[0].yaw + 180f, 0);
            return (tills[0].at + customers * Vector3.forward * Out + Vector3.up * High, customers.eulerAngles.y);
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
    }
}
