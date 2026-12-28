using System;
using UnityEngine;

namespace DeadSix
{
    // Minimal local bindings for CarDrive. Keep these out of the full game's Assets.
    public sealed class Car : MonoBehaviour
    {
        [NonSerialized] public CarKind kind;
    }

    static class Layers
    {
        public const int World = 0, Body = 7;
    }

    static class Calc
    {
        public static float Toward(float perSecond, float delta) => 1f - Mathf.Exp(-perSecond * delta);
    }

    // CarDrive.Report refers to the game's message type. This project only simulates the local driver.
    public sealed class Msg
    {
        static NotSupportedException Offline() => new NotSupportedException("Car Lab has no network session.");
        public Msg Put(Vector3 _) => throw Offline();
        public Msg Put(byte _) => throw Offline();
        public Msg Small(float value, float low, float high) => throw Offline();
        public float Small(float low, float high) => throw Offline();
        public Vector3 Vector() => throw Offline();
        public byte Byte() => throw Offline();
    }
}
