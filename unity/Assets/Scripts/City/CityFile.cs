using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// Reads Resources/City/city.bytes, which tools/unity/pack_city.py writes, and melts it together into blocks: everything
    /// of one kind that stands in the same square of the city becomes one mesh. Nothing in here touches the scene, so it can
    /// run beside the game. The order of reading is the order of writing there.
    /// </summary>
    public class CityFile
    {
        const int Version = 4;
        public const int LootList = 2;              // goes up when loot is moved; gone and fresh say what changed since the first list
        public const float Square = 40f;            // metres

        [StructLayout(LayoutKind.Sequential)]
        public struct Corner
        {
            public Vector3 at;
            public uint normal;                     // four signed bytes
            public Color32 color;
            public Vector2 uv;
            public Color32 more;                    // look, room, how wide and how tall the window is
        }

        /// <summary>One mesh.</summary>
        public class Block
        {
            public int group, kind;                 // when it's drawn (see CityMap.Reach), and with which of the five materials
            public bool shadow;
            public Vector2Int square;
            public Corner[] corners;
            public int[] faces;
            public Bounds around;
            internal int filled, faced;
        }

        public struct Lamp
        {
            public Vector3 at, to;
            public Color color;
            public float power, reach, angle;       // angle 0: shines all around
        }

        public struct Mark
        {
            public Vector3 at;
            public float yaw;
            public string name;
            public bool rich;
            public string needs;                    // the lock on it, see Locks
            public bool on;                         // false: a shelf nobody can search
            public Color color;                     // of a car
        }

        public struct Solid
        {
            public Vector3 at, size;
            public Quaternion turn;
        }

        class Piece
        {
            public int kind, look;
            public Vector3[] at;
            public sbyte[] normal;
            public byte[] color, pane;
            public Vector2[] uv;
            public int[] faces;
        }

        class Shape
        {
            public Piece[] pieces;
            public Vector3 middle;
        }

        struct Thing
        {
            public int shape, room, group;
            public bool shadow, car;
            public Matrix4x4 place;
            public Color32 color;
            public Vector2Int square;
        }

        public int surfaces, models;                // how many pictures there are of each
        public Vector4[] looks, rooms;
        public Vector3Int outsideSize, insideSize;
        public byte[] outside, inside;              // the baked light: all red, all green, all blue
        public List<Block> blocks = new List<Block>();
        public Lamp[] lamps;
        public Solid[] solids;
        public Vector3[][] hulls, faces;            // the corners of solid shapes that aren't boxes, and loose triangles
        public Mark start;
        public Mark[] spawns, cops, exits, loot, cars;
        public Mark[] gone;                         // loot from the first list that isn't there any more
        public int[] fresh;                         // which loot wasn't in the first list
        public Mark[] places;                       // for the map. name: the picture, needs: what it's called

        BinaryReader r;

        bool newCars;                               // the cars in here are the old ones: leave them out

        public static CityFile Read(byte[] packed, bool newCars)
        {
            var all = new MemoryStream();
            using (var from = new GZipStream(new MemoryStream(packed), CompressionMode.Decompress))
                from.CopyTo(all);
            all.Position = 0;
            var f = new CityFile { r = new BinaryReader(all), newCars = newCars };
            f.ReadAll();
            f.r = null;
            return f;
        }

        // ================================================================= reading
        T[] Many<T>(int count) where T : struct
        {
            var a = new T[count];
            var bytes = MemoryMarshal.AsBytes(a.AsSpan());
            for (var done = 0; done < bytes.Length;)
            {
                var n = r.Read(bytes.Slice(done));
                if (n <= 0)
                    throw new EndOfStreamException("city.bytes stops too early");
                done += n;
            }
            return a;
        }

        Vector3 Three() => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        Vector3Int Whole() => new Vector3Int(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());

        void ReadAll()
        {
            var version = r.ReadInt32();
            if (version != Version)
                throw new InvalidDataException($"city.bytes is version {version}, and the game reads version {Version}: run tools/unity/pack_city.py");
            surfaces = r.ReadInt32();
            models = r.ReadInt32();
            looks = Many<Vector4>(r.ReadInt32() * 4);
            rooms = Many<Vector4>(r.ReadInt32() * 6);
            outsideSize = Whole();
            outside = r.ReadBytes(outsideSize.x * outsideSize.y * outsideSize.z * 3);
            insideSize = Whole();
            inside = r.ReadBytes(insideSize.x * insideSize.y * insideSize.z * 3);
            var shapes = new Shape[r.ReadInt32()];
            for (var i = 0; i < shapes.Length; i++)
                shapes[i] = ReadShape();
            var things = new Thing[r.ReadInt32()];
            for (var i = 0; i < things.Length; i++)
                things[i] = ReadThing(shapes);
            lamps = new Lamp[r.ReadInt32()];
            for (var i = 0; i < lamps.Length; i++)
                lamps[i] = new Lamp { at = Three(), to = Three(), color = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), power = r.ReadSingle(), reach = r.ReadSingle(), angle = r.ReadSingle() };
            solids = new Solid[r.ReadInt32()];
            for (var i = 0; i < solids.Length; i++)
                solids[i] = new Solid { at = Three(), turn = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), size = Three() };
            hulls = Loose();
            faces = Loose();
            start = new Mark { at = Three(), yaw = r.ReadSingle() };
            spawns = Marks();
            cops = Marks();
            exits = Marks();
            loot = Marks();
            cars = Marks(true);
            gone = Marks();
            fresh = Many<int>(r.ReadInt32());
            places = Marks();
            Melt(shapes, things);
        }

        Vector3[][] Loose()
        {
            var all = new Vector3[r.ReadInt32()][];
            for (var i = 0; i < all.Length; i++)
                all[i] = Many<Vector3>(r.ReadInt32());
            return all;
        }

        Mark[] Marks(bool colored = false)
        {
            var all = new Mark[r.ReadInt32()];
            for (var i = 0; i < all.Length; i++)
            {
                all[i] = new Mark { at = Three(), yaw = r.ReadSingle(), name = r.ReadString(), rich = r.ReadByte() != 0, needs = r.ReadString(), on = r.ReadByte() != 0 };
                if (colored)
                    all[i].color = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            }
            return all;
        }

        Shape ReadShape()
        {
            var s = new Shape { pieces = new Piece[r.ReadByte()] };
            Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
            for (var i = 0; i < s.pieces.Length; i++)
            {
                var p = s.pieces[i] = new Piece { kind = r.ReadByte(), look = r.ReadByte() };
                int n = r.ReadInt32(), k = r.ReadInt32();
                p.at = Many<Vector3>(n);
                p.normal = Many<sbyte>(n * 3);
                p.color = r.ReadBytes(n * 4);
                p.uv = Many<Vector2>(n);
                p.pane = r.ReadBytes(n * 2);
                p.faces = n < 65536 ? Array.ConvertAll(Many<ushort>(k), x => (int)x) : Many<int>(k);
                foreach (var v in p.at)
                {
                    low = Vector3.Min(low, v);
                    high = Vector3.Max(high, v);
                }
            }
            s.middle = (low + high) * 0.5f;
            return s;
        }

        Thing ReadThing(Shape[] shapes)
        {
            var t = new Thing { shape = r.ReadInt32(), room = r.ReadByte(), group = r.ReadByte() };
            var how = r.ReadByte();
            (t.shadow, t.car) = ((how & 1) != 0, (how & 2) != 0);
            var m = Matrix4x4.identity;
            for (var row = 0; row < 3; row++)
                for (var col = 0; col < 4; col++)
                    m[row, col] = r.ReadSingle();
            t.place = m;
            t.color = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
            var at = m.MultiplyPoint3x4(shapes[t.shape].middle);
            t.square = new Vector2Int(Mathf.FloorToInt(at.x / Square), Mathf.FloorToInt(at.z / Square));
            return t;
        }

        // ================================================================= melting together
        void Melt(Shape[] shapes, Thing[] things)
        {
            var found = new Dictionary<(int, int, bool, Vector2Int), Block>();
            var jobs = new List<(Thing thing, Piece piece, Block to, int corner, int face)>();
            foreach (var t in things.Where(t => !(t.car && newCars)))
                foreach (var p in shapes[t.shape].pieces)
                {
                    var key = (t.group, p.kind, t.shadow, t.square);
                    if (!found.TryGetValue(key, out var b))
                    {
                        found[key] = b = new Block { group = t.group, kind = p.kind, shadow = t.shadow, square = t.square };
                        blocks.Add(b);
                    }
                    jobs.Add((t, p, b, b.filled, b.faced));
                    b.filled += p.at.Length;
                    b.faced += p.faces.Length;
                }
            foreach (var b in blocks)
            {
                b.corners = new Corner[b.filled];
                b.faces = new int[b.faced];
            }
            Parallel.ForEach(jobs, j => Put(j.thing, j.piece, j.to, j.corner, j.face));
            Parallel.ForEach(blocks, b =>
            {
                Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
                foreach (var c in b.corners)
                {
                    low = Vector3.Min(low, c.at);
                    high = Vector3.Max(high, c.at);
                }
                b.around = new Bounds((low + high) * 0.5f, high - low);
            });
        }

        static uint Bytes(Vector3 n) =>
            (byte)(sbyte)(n.x * 127f) | (uint)(byte)(sbyte)(n.y * 127f) << 8 | (uint)(byte)(sbyte)(n.z * 127f) << 16;

        static void Put(Thing t, Piece p, Block to, int corner, int face)
        {
            var m = t.place;
            var plain = t.color.r == 255 && t.color.g == 255 && t.color.b == 255 && t.color.a == 255;
            for (var i = 0; i < p.at.Length; i++)
            {
                var n = m.MultiplyVector(new Vector3(p.normal[i * 3], p.normal[i * 3 + 1], p.normal[i * 3 + 2]));
                var c = new Color32(p.color[i * 4], p.color[i * 4 + 1], p.color[i * 4 + 2], p.color[i * 4 + 3]);
                if (!plain)
                    c = new Color32((byte)(c.r * t.color.r / 255), (byte)(c.g * t.color.g / 255), (byte)(c.b * t.color.b / 255), (byte)(c.a * t.color.a / 255));
                to.corners[corner + i] = new Corner
                {
                    at = m.MultiplyPoint3x4(p.at[i]),
                    normal = Bytes(n.normalized),
                    color = c,
                    uv = p.uv[i],
                    more = new Color32((byte)p.look, (byte)t.room, p.pane[i * 2], p.pane[i * 2 + 1]),
                };
            }
            var mirrored = m.determinant < 0f;
            for (var i = 0; i < p.faces.Length; i += 3)
            {
                to.faces[face + i] = corner + p.faces[i];
                to.faces[face + i + 1] = corner + p.faces[mirrored ? i + 2 : i + 1];
                to.faces[face + i + 2] = corner + p.faces[mirrored ? i + 1 : i + 2];
            }
        }
    }
}
