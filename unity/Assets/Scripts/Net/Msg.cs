using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// One message for the other computers: a name, then whatever you put in. Read it back in the same order.
    ///
    ///     Net.Send(new Msg("hurt").Put(damage).Put(from), id);
    ///     Net.FromHost("hurt", (by, m) => Hurt(m.Float(), m.Vector()));
    ///
    /// Reading past the end throws, and Net then drops the message, so nobody can crash your game with a broken one.
    /// </summary>
    public class Msg
    {
        public readonly ushort name;
        byte[] bytes;
        int end, at;

        public Msg(string name)
        {
            this.name = NameOf(name);
            bytes = new byte[64];
        }

        /// <summary>For reading. Starts at `from`.</summary>
        public Msg(ushort name, byte[] bytes, int from, int end)
        {
            this.name = name;
            this.bytes = bytes;
            this.end = end;
            at = from;
        }

        public byte[] Bytes => bytes;
        public int Length => end;
        public int Left => end - at;

        /// <summary>Names travel as two bytes instead of the whole word.</summary>
        public static ushort NameOf(string name)
        {
            var h = 2166136261u;
            foreach (var c in name)
                h = (h ^ c) * 16777619u;
            return (ushort)(h ^ h >> 16);
        }

        /// <summary>The same message, ready to be read from the start. For handing it to your own game.</summary>
        public Msg Again() => new Msg(name, bytes, 0, end);

        // ================================================================= writing
        void Room(int more)
        {
            if (end + more > bytes.Length)
                Array.Resize(ref bytes, Math.Max(bytes.Length * 2, end + more));
        }

        public Msg Put(byte v)
        {
            Room(1);
            bytes[end++] = v;
            return this;
        }

        public Msg Put(bool v) => Put((byte)(v ? 1 : 0));

        public Msg Put(ushort v) => Put((byte)v).Put((byte)(v >> 8));

        public Msg Put(int v)
        {
            Room(4);
            for (var i = 0; i < 4; i++)
                bytes[end++] = (byte)(v >> i * 8);
            return this;
        }

        public Msg Put(float v) => Put(BitConverter.SingleToInt32Bits(v));

        public Msg Put(Vector3 v) => Put(v.x).Put(v.y).Put(v.z);

        public Msg Put(string v) => Put(Encoding.UTF8.GetBytes(v ?? ""));

        public Msg Put(byte[] v)
        {
            Put(v.Length);
            Room(v.Length);
            Buffer.BlockCopy(v, 0, bytes, end, v.Length);
            end += v.Length;
            return this;
        }

        public Msg Put(IReadOnlyList<Vector3> v)
        {
            Put(v.Count);
            foreach (var p in v)
                Put(p);
            return this;
        }

        public Msg Put(IReadOnlyList<float> v)
        {
            Put(v.Count);
            foreach (var p in v)
                Put(p);
            return this;
        }

        /// <summary>A number between two others, in two bytes. For things sent many times a second.</summary>
        public Msg Small(float v, float low, float high) => Put((ushort)Mathf.RoundToInt(Mathf.Clamp01((v - low) / (high - low)) * 65535f));

        // ================================================================= reading
        void Need(int n)
        {
            if (n < 0 || at + n > end)
                throw new FormatException("the message is too short");
        }

        public Limb Limb()
        {
            var v = Byte();
            return v <= (byte)DeadSix.Limb.ShinR ? (Limb)v : DeadSix.Limb.None;
        }

        public byte Byte()
        {
            Need(1);
            return bytes[at++];
        }

        public bool Bool() => Byte() != 0;

        public ushort Short() => (ushort)(Byte() | Byte() << 8);

        public int Int()
        {
            Need(4);
            var v = 0;
            for (var i = 0; i < 4; i++)
                v |= bytes[at++] << i * 8;
            return v;
        }

        /// <summary>Never "not a number" or endless: those spread through everything they touch.</summary>
        public float Float()
        {
            var v = BitConverter.Int32BitsToSingle(Int());
            if (float.IsNaN(v) || float.IsInfinity(v))
                throw new FormatException("not a number");
            return v;
        }

        public Vector3 Vector() => new Vector3(Float(), Float(), Float());

        public string Text()
        {
            var n = Int();
            Need(n);
            at += n;
            return Encoding.UTF8.GetString(bytes, at - n, n);
        }

        public byte[] Block()
        {
            var n = Int();
            Need(n);
            var v = new byte[n];
            Buffer.BlockCopy(bytes, at, v, 0, n);
            at += n;
            return v;
        }

        public Vector3[] Vectors()
        {
            var n = Int();
            Need(n < 0 || n > 100000 ? -1 : n * 12);
            var v = new Vector3[n];
            for (var i = 0; i < n; i++)
                v[i] = Vector();
            return v;
        }

        public float[] Floats()
        {
            var n = Int();
            Need(n < 0 || n > 100000 ? -1 : n * 4);
            var v = new float[n];
            for (var i = 0; i < n; i++)
                v[i] = Float();
            return v;
        }

        public float Small(float low, float high) => low + Short() / 65535f * (high - low);
    }
}
