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
        const int Version = 9;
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
            public List<Goods> goods = new List<Goods>();
            internal int filled, faced;
        }

        /// <summary>The part of a block's faces that's on one shelf, and gone once somebody took everything. Or that only shows then.</summary>
        public struct Goods
        {
            public bool open;                       // only shows once it's empty: the drawers somebody left open
            public int loot, first, count;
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
            public Vector3 was;                     // loot: where it stood before you moved the furniture
            public bool moved, away;                // loot: along with the furniture, or gone with it
            public int search;                      // loot: 1 you said it can be searched, 0 you said it can't, -1 nothing
        }

        /// <summary>A piece of furniture that can be moved in the editor.</summary>
        public class Item
        {
            public string id, model, where;         // where: the part of the building it's in
            public Matrix4x4 was, now;
            public int loot;                        // what you find in it; -1: nothing
            public int search = -1;
            public bool copy, away;
            public bool spare;                      // stands nowhere, but you can add it in the editor
            public Vector3[][] hulls;               // what's solid and isn't a box, around its own 0, 0, 0
            public List<int> things = new List<int>(), solids = new List<int>();

            public bool Moved => now != was;
        }

        /// <summary>Something in the city that moves by itself: the parts of the bank's vault door. Its shape is around its own 0, 0, 0.</summary>
        public class Moving
        {
            public string name;
            public Vector3 at;
            public Quaternion turn;
            public List<Block> blocks;
        }

        public struct Solid
        {
            public Vector3 at, size;
            public Quaternion turn;
        }

        class Piece
        {
            public int kind, look;
            public int stock;                       // 1: can be taken, the shelf itself can't. 2, 3, 4: ways it can look once it's empty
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
            public int shape, room, group, loot;    // loot: whose goods these are; -1: nobody's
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
        public bool[] lootOn;                       // which loot could be searched before you changed anything
        public Mark[] gone;                         // loot from the first list that isn't there any more
        public int[] fresh;                         // which loot wasn't in the first list
        public Mark[] places;                       // for the map. name: the picture, needs: what it's called
        public int added;                           // how many of the loot, at the end, came with furniture you copied
        public List<Item> items = new List<Item>();
        public List<Moving> moving = new List<Moving>();

        BinaryReader r;
        Shape[] shapes;                             // these three only while editing
        Thing[] things;
        Solid[] solidsWere;

        bool newCars;                               // the cars in here are the old ones: leave them out

        /// <summary>apart: leaves the furniture out of the blocks and the solids, for the editor, which shows every piece on its own.</summary>
        public static CityFile Read(byte[] packed, bool newCars, FurnitureChanges changes = null, bool apart = false)
        {
            var all = new MemoryStream();
            using (var from = new GZipStream(new MemoryStream(packed), CompressionMode.Decompress))
                from.CopyTo(all);
            all.Position = 0;
            var f = new CityFile { r = new BinaryReader(all), newCars = newCars };
            f.ReadAll(changes, apart);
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

        void ReadAll(FurnitureChanges changes, bool apart)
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
            shapes = new Shape[r.ReadInt32()];
            for (var i = 0; i < shapes.Length; i++)
                shapes[i] = ReadShape();
            things = new Thing[r.ReadInt32()];
            for (var i = 0; i < things.Length; i++)
                things[i] = ReadThing();
            var parts = new (string name, Thing thing)[r.ReadInt32()];
            for (var i = 0; i < parts.Length; i++)
                parts[i] = (r.ReadString(), ReadThing());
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
            ReadItems();
            solidsWere = solids;
            lootOn = loot.Select(m => m.on).ToArray();
            if (changes != null)
                Change(changes);
            Arrange(out var stands, apart);
            Melt(shapes, stands);
            foreach (var (name, thing) in parts)
            {
                var m = thing.place;
                moving.Add(new Moving
                {
                    name = name, at = m.GetColumn(3), turn = Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1)),
                    blocks = Alone(new[] { thing }, m.inverse, thing.room),
                });
            }
            if (!apart)
                (shapes, things, solidsWere) = (null, null, null);
        }

        void ReadItems()
        {
            var n = r.ReadInt32();
            for (var i = 0; i < n; i++)
            {
                var t = new Item { id = r.ReadString(), model = r.ReadString(), where = r.ReadString() };
                t.was = t.now = Place();
                t.loot = r.ReadInt32();
                r.ReadInt32();                      // what it stands on
                t.spare = t.away = r.ReadByte() != 0;
                t.hulls = Loose();
                items.Add(t);
            }
            for (var i = 0; i < things.Length; i++)
                if (r.ReadInt32() is var item && item >= 0)
                    items[item].things.Add(i);
            for (var i = 0; i < solids.Length; i++)
                if (r.ReadInt32() is var item && item >= 0)
                    items[item].solids.Add(i);
            for (var i = 0; i < loot.Length; i++)
                (loot[i].was, loot[i].search) = (loot[i].at, -1);
        }

        // ================================================================= what you changed in the editor
        void Change(FurnitureChanges changes)
        {
            var byId = items.ToDictionary(t => t.id);
            var byModel = new Dictionary<string, Item>();
            foreach (var t in items)
                byModel.TryAdd(t.model, t);
            foreach (var c in changes.all)
            {
                var known = byId.TryGetValue(c.id, out var t);
                if (c.what == FurnitureChange.Removed)
                {
                    if (known)
                        t.away = true;
                }
                else if (known && c.what == FurnitureChange.Moved)
                    (t.now, t.search) = (c.Place, c.search);
                else if (known || byModel.TryGetValue(c.Model, out t))      // a copy, or the city changed and what you moved isn't in it any more
                    items.Add(new Item
                    {
                        id = t.id, model = t.model, where = t.where, was = t.was, now = c.Place, loot = t.loot, search = c.search, copy = true,
                        things = t.things, solids = t.solids, hulls = t.hulls,
                    });
            }
        }

        /// <summary>Puts everything where it belongs now.</summary>
        void Arrange(out Thing[] stands, bool apart)
        {
            var own = new bool[things.Length];
            var solid = new bool[solids.Length];
            foreach (var t in items)
            {
                foreach (var i in t.things)
                    own[i] = true;
                foreach (var i in t.solids)
                    solid[i] = true;
            }
            var all = things.Where((t, i) => !own[i]).ToList();
            var hard = solids.Where((s, i) => !solid[i]).ToList();
            var odd = hulls.ToList();
            var found = loot.ToList();
            foreach (var t in items)
            {
                var mine = t.loot;
                if (t.loot >= 0 && (t.away || t.copy || t.Moved || t.search >= 0))
                    mine = Loot(t, found);
                if (apart || t.away)
                    continue;
                var by = t.now * t.was.inverse;
                foreach (var i in t.things)
                {
                    var thing = t.Moved || t.copy ? Moved(things[i], by, RoomAt(Middle(t))) : things[i];
                    thing.loot = mine;
                    all.Add(thing);
                }
                hard.AddRange(SolidsOf(t));
                odd.AddRange(t.hulls.Select(h => Array.ConvertAll(h, t.now.MultiplyPoint3x4)));
            }
            hulls = odd.ToArray();
            stands = all.ToArray();
            solids = hard.ToArray();
            loot = found.ToArray();
        }

        /// <summary>Returns which loot it is now.</summary>
        int Loot(Item t, List<Mark> found)
        {
            var m = loot[t.loot];
            var by = t.now * t.was.inverse;
            var ahead = t.now.MultiplyVector(Vector3.forward);
            var before = t.was.MultiplyVector(Vector3.forward);
            m.at = by.MultiplyPoint3x4(m.at);
            m.yaw += (Mathf.Atan2(ahead.x, ahead.z) - Mathf.Atan2(before.x, before.z)) * Mathf.Rad2Deg;
            (m.moved, m.away, m.search) = (t.Moved, t.away, t.search);
            if (t.search >= 0)
                m.on = t.search == 1;
            if (t.copy)
            {
                m.was = m.at;
                found.Add(m);
                added++;
                return found.Count - 1;
            }
            found[t.loot] = m;
            return t.loot;
        }

        static Vector3 Middle(Item t) => t.now.MultiplyPoint3x4(Vector3.zero) + Vector3.up * 0.3f;

        Thing Moved(Thing t, Matrix4x4 by, int room)
        {
            t.place = by * t.place;
            t.room = room;
            t.square = SquareOf(t);
            return t;
        }

        Vector2Int SquareOf(Thing t)
        {
            var at = t.place.MultiplyPoint3x4(shapes[t.shape].middle);
            return new Vector2Int(Mathf.FloorToInt(at.x / Square), Mathf.FloorToInt(at.z / Square));
        }

        /// <summary>What you bump into, where the piece is now.</summary>
        public IEnumerable<Solid> SolidsOf(Item t)
        {
            foreach (var i in t.solids)
            {
                var s = solidsWere[i];
                if (t.Moved)
                {
                    var bigger = t.now.lossyScale;
                    var was = t.was.lossyScale;
                    s.at = (t.now * t.was.inverse).MultiplyPoint3x4(s.at);
                    s.size = Vector3.Scale(s.size, new Vector3(Mathf.Abs(bigger.x / was.x), Mathf.Abs(bigger.y / was.y), Mathf.Abs(bigger.z / was.z)));
                    s.turn = t.now.rotation * Quaternion.Inverse(t.was.rotation) * s.turn;
                }
                yield return s;
            }
        }

        /// <summary>What a piece looks like from nearby, with its own 0, 0, 0: a mesh for each of the materials it uses. For the editor.</summary>
        public List<Block> Alone(Item t, int room)
        {
            const int middling = 4;                 // from here on: the simple versions for far away
            return Alone(t.things.Select(i => things[i]).Where(x => x.group < middling).ToArray(), t.was.inverse, room);
        }

        List<Block> Alone(Thing[] mine, Matrix4x4 back, int room)
        {
            for (var i = 0; i < mine.Length; i++)
                (mine[i].place, mine[i].room, mine[i].group, mine[i].shadow, mine[i].square) = (back * mine[i].place, room, 0, true, Vector2Int.zero);
            var before = blocks;
            blocks = new List<Block>();
            Melt(shapes, mine);
            var made = blocks;
            blocks = before;
            return made;
        }

        /// <summary>Two pieces with the same words here look the same.</summary>
        public string LookOf(Item t) => t.model + string.Concat(t.things.Select(i => " " + things[i].shape + things[i].color));

        /// <summary>Which building's own light a place has. 0: the light outside. cell: where in that light.</summary>
        public int RoomAt(Vector3 at, out Vector3 cell)
        {
            var p = new Vector3(-at.x, at.y, at.z);                 // the light is kept in Godot's directions
            for (var i = 6; i < rooms.Length && rooms[i + 1].w > 0.5f; i += 6)
            {
                Vector4 home = rooms[i], corner = rooms[i + 1], first = rooms[i + 2], cells = rooms[i + 3];
                float s = Mathf.Sin(-home.w), k = Mathf.Cos(-home.w), x = p.x - home.x, z = p.z - home.z;
                var q = (new Vector3(x * k + z * s, p.y - home.y, z * k - x * s) - (Vector3)corner) * 2f;
                if (q.x > 0f && q.y > -1f && q.z > 0f && q.x < cells.x && q.y < cells.y && q.z < cells.z)
                {
                    cell = q + (Vector3)first;
                    return i / 6;
                }
            }
            cell = (p - new Vector3(-264, -4, -224)) * 0.5f;
            return 0;
        }

        public int RoomAt(Vector3 at) => RoomAt(at, out _);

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
                var p = s.pieces[i] = new Piece { kind = r.ReadByte(), look = r.ReadByte(), stock = r.ReadByte() };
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

        Thing ReadThing()
        {
            var t = new Thing { shape = r.ReadInt32(), room = r.ReadByte(), group = r.ReadByte(), loot = -1 };
            var how = r.ReadByte();
            (t.shadow, t.car) = ((how & 1) != 0, (how & 2) != 0);
            t.place = Place();
            t.color = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
            t.square = SquareOf(t);
            return t;
        }

        Matrix4x4 Place()
        {
            var m = Matrix4x4.identity;
            for (var row = 0; row < 3; row++)
                for (var col = 0; col < 4; col++)
                    m[row, col] = r.ReadSingle();
            return m;
        }

        // ================================================================= melting together
        void Melt(Shape[] shapes, Thing[] things)
        {
            var found = new Dictionary<(int, int, bool, Vector2Int), Block>();
            var jobs = new List<(Thing thing, Piece piece, Block to, int corner, int face)>();
            foreach (var t in things.Where(t => !(t.car && newCars)))
                foreach (var p in shapes[t.shape].pieces)
                {
                    if (p.stock > 1 && (t.loot < 0 || t.loot % 3 != p.stock - 2))
                        continue;                       // neighbours don't all look alike
                    var key = (t.group, p.kind, t.shadow, t.square);
                    if (!found.TryGetValue(key, out var b))
                    {
                        found[key] = b = new Block { group = t.group, kind = p.kind, shadow = t.shadow, square = t.square };
                        blocks.Add(b);
                    }
                    jobs.Add((t, p, b, b.filled, b.faced));
                    if (p.stock > 0 && t.loot >= 0)
                        b.goods.Add(new Goods { open = p.stock > 1, loot = t.loot, first = b.faced, count = p.faces.Length });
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
