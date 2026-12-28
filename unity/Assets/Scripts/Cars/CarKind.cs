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

        // where you sit, from the ground in the middle of the car: how far back and how high the seat is, the floor, and the edge of the dashboard.
        // From tools/cars/details.py
        public float seatBack, seatHigh, floor, dash;

        // how it drives, see CarDrive
        public float mass, power;               // kilograms, and watts at the engine
        public float front;                     // share of the power that goes to the front wheels
        public float grip = 1.3f, rear = 1f;    // how well the tires hold (1: as much as the car weighs), and how much of that the rear ones do
        public float droop = 0.12f;             // metres the wheels hang down in the air. The more, the softer the springs
        public float topSpeed = 56f;            // metres a second
        public int spokes;                      // how often the wheel looks the same in one turn

        public static readonly CarKind[] All =
        {
            new CarKind
            {
                id = "falke", name = "Falke E3", about = "Boxy two-door from the eighties with wide arches", price = 35000, doors = 2,
                size = new Vector3(1.68f, 1.37f, 4.345f), under = 0.16f, belt = 0.90f, cabinBack = -1.35f, cabinFront = 0.55f, paint = new Color32(246, 16, 18, 255),
                seatBack = -0.17f, seatHigh = 0.485f, floor = 0.235f, dash = 0.50f,
                mass = 1200f, power = 150000f, front = 0f, rear = 0.97f, droop = 0.13f, topSpeed = 58f, spokes = 15,
            },
            new CarKind
            {
                id = "kaze", name = "Kaze S5", about = "Low coupe, made to go sideways", price = 45000, doors = 2,
                size = new Vector3(1.695f, 1.285f, 4.445f), under = 0.13f, belt = 0.86f, cabinBack = -1.35f, cabinFront = 0.45f, paint = new Color32(255, 184, 34, 255),
                seatBack = -0.17f, seatHigh = 0.400f, floor = 0.195f, dash = 0.49f,
                mass = 1240f, power = 184000f, front = 0f, rear = 0.93f, droop = 0.11f, topSpeed = 60f, spokes = 10,
            },
            new CarKind
            {
                id = "hoshi", name = "Hoshi RS9", about = "Four-door rally car with a big wing", price = 60000, doors = 4,
                size = new Vector3(1.77f, 1.45f, 4.49f), under = 0.14f, belt = 0.95f, cabinBack = -1.35f, cabinFront = 0.65f, paint = new Color32(40, 119, 223, 255),
                seatBack = -0.12f, seatHigh = 0.545f, floor = 0.235f, dash = 0.56f,
                mass = 1410f, power = 206000f, front = 0.45f, grip = 1.36f, droop = 0.12f, topSpeed = 62f, spokes = 6,
            },
        };

        // Reuse the local Falke's interaction rig and ownership slot. This
        // descriptor never enters the network catalogue or the save format.
        public static readonly CarKind Redline = new CarKind {
            id = "falke", name = "E30", doors = 2, price = All[0].price, paint = All[0].paint,
            size = new Vector3(1.74f,1.37f,4.345f), under=.16f, belt=.90f, cabinBack=-1.35f, cabinFront=.55f,
            seatBack=-.17f, seatHigh=.485f, floor=.235f, dash=.50f, mass=1200, power=147000, topSpeed=65.3f,
            front=0, spokes=15, droop=.122f
        };

        public static CarKind Get(string id) => Array.Find(All, k => k.id == id);
    }
}
