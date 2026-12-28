using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// The garage behind the red door of the hideout, where your cars stand. You buy them at the dealership in The Trenches.
    /// The room is part of the scene Home and can be changed there like everything else; Editor/GarageBuilder.cs made it. The cars
    /// come when you press Play, each on its own ParkingSpot.
    /// </summary>
    public class Garage : MonoBehaviour
    {
        /// <summary>Cars are sold at the dealership in The Trenches. With this on, the ones you don't have yet are for sale here too.</summary>
        public static bool sells = false;

        [Tooltip("The door between the hideout and here")] public SwingDoor door;
        [Tooltip("Everything in the garage. Only there while you can see it")] public Transform room;
        [Tooltip("Everything in the hideout. Not there while you're in the garage with the door shut")] public Transform hideout;

        public readonly List<Car> cars = new List<Car>();
        readonly Dictionary<Car, ParkingSpot> spots = new Dictionary<Car, ParkingSpot>();
        HomeGame home;
        Player player;

        public void Park(HomeGame game)
        {
            home = game;
            foreach (var spot in room.GetComponentsInChildren<ParkingSpot>())
            {
                var kind = System.Array.Find(CarKind.All, k => k.id == spot.car);
                if (kind == null)
                {
                    Debug.LogWarning($"There is no car called \"{spot.car}\", so {spot.name} stays empty.");
                    continue;
                }
                var yours = Profile.Me.Owns(kind.id);
                if (!yours && !sells)
                    continue;
                var car = Car.Make(kind, Vector3.zero, 0f, room, yours);
                car.transform.SetPositionAndRotation(spot.transform.position, spot.transform.rotation);
                cars.Add(car);
                spots[car] = spot;
                if (!yours)
                    CarForSale.On(car).Sold = Sold;
            }
        }

        void Sold(CarForSale sale)
        {
            sale.car.open = true;
            Destroy(sale);
            home.Tell($"The {sale.car.kind.name} is yours. Press E at the driver's door to get in.");
        }

        /// <summary>From now on only what you can see is there: walls don't stop the graphics card from drawing what's behind them.</summary>
        public void Begin(Player p)
        {
            player = p;
            Show();
        }

        void Update()
        {
            if (player)
                Show();
        }

        void Show()
        {
            bool there = door.Behind(player.transform.position), both = !door.Shut;
            if ((there || both) != room.gameObject.activeSelf)
            {
                room.gameObject.SetActive(there || both);
                if (room.gameObject.activeSelf)
                    Arrive();
            }
            if (hideout && (!there || both) != hideout.gameObject.activeSelf)
                hideout.gameObject.SetActive(!there || both);
        }

        void Arrive()
        {
            foreach (var c in cars)                     // back in its place, wherever you left it
                if (c.Drive)
                    c.Drive.Place(spots[c].transform.position, spots[c].transform.rotation);
            Physics.SyncTransforms();
            if (cars.Count == 0)
                home.Tell("No cars yet. Harbor City Motors in The Trenches sells them.");
        }
    }
}
