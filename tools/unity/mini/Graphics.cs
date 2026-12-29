// DeadSixGraphics draws with Unity's render pipeline, which the stand-in doesn't have: here it only remembers which look is chosen.
using UnityEngine;

namespace DeadSixGraphics
{
    public class WorldLook : MonoBehaviour
    {
        static readonly string[] Names = { "Original", "Enhanced", "Wet" };
        static int preset;
        public static string Label => Names[preset];
        public static void Cycle(int step) => Select((preset + step + Names.Length) % Names.Length);
        public static void Select(int value) { if (value >= 0 && value < Names.Length) preset = value; }
        public static void ToggleDisplay() { }
        public static void Attach(Camera camera) { }
        public static void Move(Camera camera) { }
        public static void FinishCar(DeadSix.Car car) { }
    }
}

namespace Redline
{
    /// <summary>A steering wheel on the desk. Nobody has one here.</summary>
    public static class PhysicalWheel
    {
        public static bool Calibrating => false;
        public static bool Read(ref DriverInput input) => false;
        public static string Poll(float speed) => null;
    }

    /// <summary>The mirrors are pictures from Unity's render pipeline, so here they're only there.</summary>
    public class E30Mirrors : MonoBehaviour { internal Material glass; }
}
