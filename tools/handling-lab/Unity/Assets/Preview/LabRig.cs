using UnityEngine;

namespace DeadSix
{
    // Same wheel centres and three chassis boxes in both the benchmark and the player.
    internal static class LabRig
    {
        public static void Ground()
        {
            var box = new GameObject("Road surface").AddComponent<BoxCollider>();
            box.transform.position = new Vector3(75, -.5f, 90);
            box.size = new Vector3(800, 1, 950);
        }

        static (float track, float radius, float front, float rear) Dimensions(string id)
        {
            switch(id)
            {
                case "falke": return (0.7175f, 0.310f, 1.428f, -1.137f);
                case "kaze": return (0.7220f, 0.311f, 1.312f, -1.213f);
                case "hoshi": return (0.7575f, 0.318f, 1.407f, -1.217f);
                default: throw new System.ArgumentException("No chassis for " + id);
            }
        }

        public static CarDrive Spawn(CarKind kind, HandlingSetup setup)
        {
            var car = new GameObject(kind.name).AddComponent<Car>();
            car.kind = kind;
            var (half, radius, front, rear) = Dimensions(kind.id);
            var hubs = new Vector3[4];
            for(int i=0;i<4;i++) hubs[i] = new Vector3(i%2==0 ? -half : half, radius, i<2 ? front : rear);
            void Box(float low, float high, float back, float nose, float width)
            {
                var box = car.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, (low+high)/2, (back+nose)/2);
                box.size = new Vector3(width, high-low, nose-back);
            }
            var clear = kind.under + .20f;
            Box(clear, kind.belt, -kind.size.z/2, kind.size.z/2, kind.size.x);
            Box(kind.under+.06f, clear, rear+radius, front-radius, kind.size.x*.5f);
            Box(kind.belt, kind.size.y, kind.cabinBack, kind.cabinFront, kind.size.x*.76f);
            var drive = car.gameObject.AddComponent<CarDrive>();
            drive.Build(car, hubs);
            drive.Wake();
            if(setup.useAuthoredCenter || setup.response != 0f) drive.ApplySetup(setup);
            drive.driven = true;
            return drive;
        }

        public static float Roll(CarDrive drive) =>
            Mathf.Asin(Mathf.Clamp((drive.Body.rotation * Vector3.right).y, -1, 1)) * Mathf.Rad2Deg;

        public static float Slip(CarDrive drive)
        {
            var local = Quaternion.Inverse(drive.Body.rotation) * drive.Velocity;
            return Mathf.Atan2(local.x, Mathf.Max(.1f, Mathf.Abs(local.z))) * Mathf.Rad2Deg;
        }
    }
}
