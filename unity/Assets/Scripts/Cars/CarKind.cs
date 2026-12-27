using System;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// The cars you can own. To add one: a line in All, and its model Resources/Cars/[id].gltf, made by tools/cars. The parts such a
    /// model needs are listed in Car.
    /// </summary>
    public class CarKind
    {
        public string id, name, about;
        public int price;
        public int doors;                       // two or four
        public Vector3 size;                    // wide, tall and long, in metres, without the mirrors
        public Color paint;                     // as you see it

        // what you bump into, seen from the side: the lower body, and the cabin on top of it
        public float under, belt;               // how high the body starts and how high the windows do
        public float cabinBack, cabinFront;     // from the middle of the car

        public static readonly CarKind[] All =
        {
            new CarKind
            {
                id = "falke", name = "Falke E3", about = "Boxy two-door from the eighties with wide arches", price = 35000, doors = 2,
                size = new Vector3(1.68f, 1.37f, 4.345f), under = 0.16f, belt = 0.90f, cabinBack = -1.35f, cabinFront = 0.55f, paint = new Color(0.76f, 0.03f, 0.04f),
            },
            new CarKind
            {
                id = "kaze", name = "Kaze S5", about = "Low coupe, made to go sideways", price = 45000, doors = 2,
                size = new Vector3(1.695f, 1.285f, 4.445f), under = 0.13f, belt = 0.86f, cabinBack = -1.35f, cabinFront = 0.45f, paint = new Color(0.90f, 0.80f, 0.04f),
            },
            new CarKind
            {
                id = "hoshi", name = "Hoshi RS9", about = "Four-door rally car with a big wing", price = 60000, doors = 4,
                size = new Vector3(1.77f, 1.45f, 4.49f), under = 0.14f, belt = 0.95f, cabinBack = -1.35f, cabinFront = 0.65f, paint = new Color(0.10f, 0.105f, 0.115f),
            },
        };

        public static CarKind Get(string id) => Array.Find(All, k => k.id == id);
    }
}
