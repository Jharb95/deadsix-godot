using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DeadSix
{
    /// <summary>
    /// The Trenches: puts what's in Resources/City into the scene while the screen is black, and shows only what's near
    /// enough to see. The scene itself is nearly empty, see Editor/CityBuilder.cs. The city comes from the Godot version;
    /// tools/unity/README.md says how to copy it again after changing it there.
    /// </summary>
    public class CityMap : MonoBehaviour
    {
        /// <summary>The city you're in, or null.</summary>
        public static CityMap Now;

        public const float Wide = 480f;
        const string Folder = "City/";
        const float StreetLamp = 6.5f, OtherLamp = 3f;      // Unity's lamps fade faster with distance: this much brighter, so the ground is lit the same
        const float LampsOn = 110f;                         // metres
        const string CarFolder = Folder + "Cars/";
        const float CarsNear = 0.12f, CarsFar = 0.006f;     // how much of the screen's height a car takes up when it changes to the simple one (about 23 metres away), and when it goes
        const float FrameTime = 0.02f;                      // seconds of work before the loading screen gets a turn

        // from how far each group of things is drawn, in metres from its square: always, medium things, what's indoors, and
        // models with a simple version for further away. The same numbers are in tools/unity/draw_city.py
        static readonly Vector2[] Reach = { new Vector2(0, 9999), new Vector2(0, 130), new Vector2(0, 65), new Vector2(0, 30), new Vector2(30, 130), new Vector2(30, 9999) };
        const int Small = 2, Kinds = 5;

        public CityFile file { get; private set; }
        public Material[] looks { get; private set; }
        public CityFile.Mark start;
        public CityFile.Mark[] spawns, cops, exits, loot, gone, places;
        public int[] fresh;
        public VaultDoor vault { get; private set; }        // of the bank
        public BankDoor bank { get; private set; }          // its front door
        public readonly List<Pane> panes = new List<Pane>();   // glass that breaks when it's shot
        public int added;                                   // the last ones of loot came with furniture somebody copied in the editor

        readonly List<(Rect square, Vector2 reach, Renderer look)> shown = new List<(Rect, Vector2, Renderer)>();
        readonly Dictionary<int, List<Stock>> stock = new Dictionary<int, List<Stock>>();
        readonly HashSet<int> bare = new HashSet<int>();    // which loot's shelves look empty now
        readonly List<Light> lamps = new List<Light>();
        readonly List<Object> made = new List<Object>();
        float look;

        void Awake() => Now = this;

        void OnDestroy()
        {
            if (Now == this)
                Now = null;
            Clear();
        }

        /// <summary>Takes away everything Load put there.</summary>
        public void Clear()
        {
            void Gone(Object o)
            {
                if (Application.isPlaying)
                    Destroy(o);
                else
                    DestroyImmediate(o);                    // while editing, see Editor/CityBuilder.cs
            }
            for (var i = transform.childCount - 1; i >= 0; i--)
                Gone(transform.GetChild(i).gameObject);
            foreach (var o in made)
                Gone(o);
            made.Clear();
            shown.Clear();
            stock.Clear();
            bare.Clear();
            lamps.Clear();
            panes.Clear();
        }

        /// <summary>A new object in the city. While editing it's only there to look at: it isn't listed or saved.</summary>
        GameObject New(string name, params Type[] parts) => Put(new GameObject(name, parts));

        GameObject Put(GameObject go)
        {
            go.transform.SetParent(transform, false);
            if (!Application.isPlaying)
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    t.gameObject.hideFlags = HideFlags.HideAndDontSave;
            return go;
        }

        /// <summary>For the picture of the map: the same light everywhere.</summary>
        public static void Flat(bool on) => Shader.SetGlobalFloat("_CityFlat", on ? 1f : 0f);

        // ================================================================= loading
        public IEnumerator Load()
        {
            Clear();
            foreach (var left in FindObjectsByType<FurniturePiece>(FindObjectsInactive.Include))
                if (Application.isPlaying)                  // from the editor; they're in the blocks below
                    Destroy(left.gameObject);
            var packed = Resources.Load<TextAsset>(Folder + "city").bytes;
            var newCars = Resources.Load<GameObject>(CarFolder + "car_sedan");
            var (changes, apart) = (FurnitureChanges.Read(), !Application.isPlaying);
            var read = Task.Run(() => CityFile.Read(packed, newCars, changes, apart));
            Loading.Step("Reading the city", 0.06f);
            while (!read.IsCompleted)
                yield return null;
            file = read.Result;                             // says what went wrong, if something did
            (start, spawns, cops, exits, loot) = (file.start, file.spawns, file.cops, file.exits, file.loot);
            (gone, fresh, places) = (file.gone, file.fresh, file.places);
            added = file.added;
            Loading.Step("Pictures of walls and streets", 0.12f);
            yield return null;
            Pictures();
            yield return null;
            var clock = Time.realtimeSinceStartup;
            looks = Materials();
            var done = 0;
            var meshes = new Dictionary<CityFile.Block, Mesh>();
            foreach (var b in file.blocks)
            {
                meshes[b] = Show(b);
                done++;
                if (Time.realtimeSinceStartup - clock < FrameTime)
                    continue;
                Loading.Step("Buildings", Mathf.Lerp(0.2f, 0.45f, (float)done / file.blocks.Count));
                yield return null;
                clock = Time.realtimeSinceStartup;
            }
            Loading.Step("Walls and floors to stand on", 0.46f);
            yield return null;
            if (Application.isPlaying)
                foreach (var w in file.windows)
                    panes.Add(Pane.Make(New("Pane").transform, w, w.parts.Select(q => (meshes[q.block], q.first, q.block.faces.AsSpan(q.first, q.count).ToArray()))));
            file.blocks.Clear();
            Solids();
            Lamps();
            vault = VaultDoor.Make(file.moving, this);
            bank = BankDoor.Make(file.moving, this);
            Loading.Step("Parked cars", 0.55f);
            yield return null;
            if (newCars)
                Cars();
            if (Application.isPlaying)
                Showroom();
            See(start.at);
        }

        void Pictures()
        {
            Stack("_CitySurfaces", "surface{0:00}_albedo", file.surfaces);
            Stack("_CitySurfaceDetail", "surface{0:00}_detail", file.surfaces);
            Stack("_CityModels", "model{0:00}_albedo", file.models);
            Stack("_CityModelDetail", "model{0:00}_detail", file.models);
            foreach (var (name, picture) in new[] { ("_CityPatches", "patches"), ("_CitySkyPicture", "sky") })
                Shader.SetGlobalTexture(name, Resources.Load<Texture2D>(Folder + picture));
            Volume("_CityOutside", file.outsideSize, file.outside);
            Volume("_CityInside", file.insideSize, file.inside);
            Shader.SetGlobalVectorArray("_CityLook", Fill(file.looks, 128 * 4));     // LOOKS and ROOMS in CityLook.hlsl
            Shader.SetGlobalVectorArray("_CityRoom", Fill(file.rooms, 48 * 6));
            Flat(false);
        }

        static Vector4[] Fill(Vector4[] from, int size)
        {
            if (from.Length > size)
                throw new Exception("CityLook.hlsl has no room for this many looks or rooms");
            Array.Resize(ref from, size);
            return from;
        }

        /// <summary>Pictures of the same size on top of each other: then one material can use all of them.</summary>
        void Stack(string name, string each, int count)
        {
            Texture2DArray all = null;
            for (var i = 0; i < count; i++)
            {
                var one = Resources.Load<Texture2D>(Folder + string.Format(each, i));
                if (all == null)
                {
                    all = new Texture2DArray(one.width, one.height, count, one.graphicsFormat, TextureCreationFlags, one.mipmapCount)
                    {
                        name = name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8,
                    };
                    made.Add(all);
                }
                Graphics.CopyTexture(one, 0, all, i);
                Resources.UnloadAsset(one);
            }
            Shader.SetGlobalTexture(name, all);
        }

        const UnityEngine.Experimental.Rendering.TextureCreationFlags TextureCreationFlags = UnityEngine.Experimental.Rendering.TextureCreationFlags.MipChain;

        void Volume(string name, Vector3Int size, byte[] light)
        {
            var n = size.x * size.y * size.z;
            var dots = new Color32[n];
            for (var i = 0; i < n; i++)
                dots[i] = new Color32(light[i], light[n + i], light[2 * n + i], 255);
            var t = new Texture3D(size.x, size.y, size.z, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            t.SetPixels32(dots);
            t.Apply(false, true);
            made.Add(t);
            Shader.SetGlobalTexture(name, t);
        }

        Material[] Materials()
        {
            var all = new Material[Kinds];
            var shader = Resources.Load<Shader>(Folder + "City");
            for (var i = 0; i < Kinds; i++)                         // solid, windows, with holes, glass, water
            {
                var m = all[i] = new Material(shader) { name = "City " + i };
                made.Add(m);
                var through = i >= 3;
                m.SetFloat("_Kind", i);
                m.SetFloat("_From", (float)(through ? BlendMode.SrcAlpha : BlendMode.One));
                m.SetFloat("_To", (float)(through ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
                m.SetFloat("_Depth", through ? 0f : 1f);
                m.SetFloat("_Sides", (float)(i == 2 || i == 3 ? CullMode.Off : CullMode.Back));
                m.renderQueue = (int)(through ? RenderQueue.Transparent : i == 2 ? RenderQueue.AlphaTest : RenderQueue.Geometry) - (i == 4 ? 10 : 0);
            }
            return all;
        }

        static readonly VertexAttributeDescriptor[] corner =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm8, 4),
        };

        public static Mesh MeshOf(CityFile.Block b)
        {
            const MeshUpdateFlags quick = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds;
            var mesh = new Mesh { name = $"City {b.square} {b.group} {b.kind}" };
            mesh.SetVertexBufferParams(b.corners.Length, corner);
            mesh.SetVertexBufferData(b.corners, 0, 0, b.corners.Length, 0, quick);
            mesh.SetIndexBufferParams(b.faces.Length, IndexFormat.UInt32);
            mesh.SetIndexBufferData(b.faces, 0, 0, b.faces.Length, quick);
            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, b.faces.Length), quick);
            mesh.bounds = b.around;
            return mesh;
        }

        Mesh Show(CityFile.Block b)
        {
            var mesh = MeshOf(b);
            foreach (var g in b.goods)
            {
                if (!stock.TryGetValue(g.loot, out var mine))
                    mine = stock[g.loot] = new List<Stock>();
                mine.Add(new Stock { mesh = mesh, open = g.open, first = g.first, faces = b.faces.AsSpan(g.first, g.count).ToArray() });
                if (g.open)
                    mine[mine.Count - 1].Show(false);
            }
            mesh.UploadMeshData(b.goods.Count == 0 && b.glass.Count == 0);      // the others change once somebody loots a shelf in them, or shoots out a pane
            made.Add(mesh);
            var go = New(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = looks[b.kind];
            r.shadowCastingMode = b.shadow && b.kind == 0 && b.group != Small ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            var size = CityFile.Square;
            if (b.group != 0)
                shown.Add((new Rect(b.square.x * size, b.square.y * size, size, size), Reach[b.group], r));
            return mesh;
        }

        /// <summary>The pane whose middle is there, or null.</summary>
        public Pane PaneAt(Vector3 middle)
        {
            Pane best = null;
            var near = 0.15f * 0.15f;
            foreach (var p in panes)
                if ((p.Middle - middle).sqrMagnitude < near)
                    (best, near) = (p, (p.Middle - middle).sqrMagnitude);
            return best;
        }

        /// <summary>A part that moves by itself. outside: you can see it from down the street.</summary>
        public Transform ShowMoving(CityFile.Moving m, bool outside = false)
        {
            var whole = New(m.name).transform;
            whole.SetPositionAndRotation(m.at, m.turn);
            const float near = 4f;
            foreach (var b in m.blocks)
            {
                var mesh = MeshOf(b);
                mesh.UploadMeshData(true);
                made.Add(mesh);
                var go = New(m.name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(whole, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = looks[b.kind];
                r.shadowCastingMode = ShadowCastingMode.Off;            // indoors, where the moon doesn't shine
                r.lightProbeUsage = LightProbeUsage.Off;
                shown.Add((new Rect(m.at.x - near, m.at.z - near, near * 2f, near * 2f), Reach[outside ? 1 : Small], r));
            }
            return whole;
        }

        /// <summary>Solid all around the points, and in the scene for as long as the city is.</summary>
        public Mesh Hull(Vector3[] points)
        {
            var mesh = HullOf(points);
            made.Add(mesh);
            return mesh;
        }

        public static Mesh HullOf(Vector3[] points)
        {
            var mesh = new Mesh { name = "Solid" };
            mesh.vertices = points;
            var faces = new int[(points.Length - 2) * 3];               // a hull is worked out from the corners: any triangles will do
            for (var i = 0; i < faces.Length; i++)
                faces[i] = i % 3 == 0 ? 0 : i / 3 + i % 3;
            mesh.triangles = faces;
            mesh.RecalculateBounds();
            return mesh;
        }

        // ================================================================= shelves that are looted
        /// <summary>What's on one shelf, as a part of a mesh that has the whole block in it.</summary>
        class Stock
        {
            public Mesh mesh;
            public bool open;                                   // shows when the shelf is empty, not when it's full
            public int first;
            public int[] faces;

            /// <summary>Faces without a size aren't drawn, and everything else stays as it is.</summary>
            public void Show(bool on) =>
                mesh.SetIndexBufferData(on ? faces : new int[faces.Length], 0, first, faces.Length, MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds);
        }

        /// <summary>Shows a shelf empty or full. at: where its loot is. False: there's nothing on it that you can see.</summary>
        public bool ShowGoods(string kind, Vector3 at, bool full)
        {
            var i = Array.FindIndex(loot ?? Array.Empty<CityFile.Mark>(), m => m.name == kind && !m.away && (m.at - at).sqrMagnitude < 0.01f);
            if (i < 0 || !stock.TryGetValue(i, out var mine))
                return false;
            if (full ? bare.Remove(i) : bare.Add(i))
                foreach (var s in mine)
                    s.Show(full != s.open);
            return true;
        }

        /// <summary>What you and bullets bump into. Boxes that are turned the same way share one object: six thousand would be a lot.</summary>
        void Solids()
        {
            var holders = new Dictionary<Vector4, Transform>();
            foreach (var s in file.solids)
            {
                Vector4 Round(float k) => new Vector4(Mathf.Round(s.turn.x * k), Mathf.Round(s.turn.y * k), Mathf.Round(s.turn.z * k), Mathf.Round(s.turn.w * k)) / k;
                var key = Round(s.turn.w < 0f ? -100000f : 100000f);
                if (!holders.TryGetValue(key, out var holder))
                {
                    holder = holders[key] = New("Solid").transform;
                    holder.localRotation = s.turn;
                }
                var box = holder.gameObject.AddComponent<BoxCollider>();
                box.center = Quaternion.Inverse(holder.localRotation) * s.at;
                box.size = s.size;
            }
            foreach (var points in file.hulls)
                Shape(points, true);
            foreach (var points in file.faces)
                Shape(points, false);
        }

        void Shape(Vector3[] points, bool hull)
        {
            var mesh = hull ? Hull(points) : null;
            if (!hull)
            {
                mesh = new Mesh { name = "Solid" };
                mesh.vertices = points;
                var faces = new int[points.Length];
                for (var i = 0; i < faces.Length; i++)
                    faces[i] = i;
                mesh.triangles = faces;
                mesh.RecalculateBounds();
                made.Add(mesh);
            }
            var go = New("Solid shape");
            var c = go.AddComponent<MeshCollider>();
            c.convex = hull;
            c.sharedMesh = mesh;
        }

        void Lamps()
        {
            foreach (var l in file.lamps)
            {
                var light = New("Lamp").AddComponent<Light>();
                light.transform.position = l.at;
                var spot = l.angle > 0f;
                if (spot)
                {
                    light.transform.rotation = Quaternion.FromToRotation(Vector3.forward, l.to);
                    light.spotAngle = l.angle * 2f;
                    light.innerSpotAngle = l.angle * 0.7f;
                }
                light.type = spot ? LightType.Spot : LightType.Point;
                light.color = l.color;
                light.intensity = l.power * (spot ? StreetLamp : OtherLamp);
                light.range = l.reach;
                light.shadows = LightShadows.None;
                lamps.Add(light);
            }
        }

        // ================================================================= cars
        /// <summary>
        /// Every parked car is a copy of a model in Resources/City/Cars, painted in its own color. A model has a Near and a Far
        /// version, its body paint is a material called Paint, and Plate is its number plate: there are eight, handed out in turn.
        /// </summary>
        void Cars()
        {
            var paints = new Dictionary<(Material, Color), Material>();
            var plates = new Dictionary<(Material, int), Material>();
            var number = -1;
            foreach (var c in file.cars)
            {
                if (c.name == "podium")
                    continue;
                number = (number + 1) % 8;
                var from = Resources.Load<GameObject>(CarFolder + c.name);
                if (!from)
                    from = Resources.Load<GameObject>(CarFolder + "car_sedan");
                var car = Put(Instantiate(from, c.at, Quaternion.Euler(0, c.yaw, 0)));
                car.name = c.name;
                if (Application.isPlaying)
                    CarGlass.On(car, Resources.Load<GameObject>(CarFolder + c.name) ? c.name : "car_sedan", true);
                foreach (var r in car.GetComponentsInChildren<Renderer>(true))
                {
                    var all = r.sharedMaterials;
                    for (var i = 0; i < all.Length; i++)
                    {
                        if (all[i] && all[i].name.StartsWith("Plate"))
                        {
                            if (!plates.TryGetValue((all[i], number), out var plate))
                            {
                                plate = plates[(all[i], number)] = new Material(all[i]);
                                var picture = Resources.Load<Texture2D>(CarFolder + "plate_" + number);
                                if (picture)
                                    plate.SetTexture(plate.HasTexture("baseColorTexture") ? "baseColorTexture" : "_BaseMap", picture);
                                made.Add(plate);
                            }
                            all[i] = plate;
                        }
                        if (!all[i] || !all[i].name.StartsWith("Paint"))
                            continue;
                        if (!paints.TryGetValue((all[i], c.color), out var paint))
                        {
                            paint = paints[(all[i], c.color)] = new Material(all[i]);
                            var color = paint.HasColor("baseColorFactor") ? "baseColorFactor" : "_BaseColor";
                            paint.SetColor(color, paint.GetColor(color) * c.color.gamma);          // the city's colors are linear, a material wants them as seen
                            made.Add(paint);
                        }
                        all[i] = paint;
                    }
                    r.sharedMaterials = all;
                }
                Transform near = null, far = null;
                foreach (var t in car.GetComponentsInChildren<Transform>(true))
                    (near, far) = (t.name == "Near" ? t : near, t.name == "Far" ? t : far);
                if (!near || !far)
                    continue;
                car.AddComponent<LODGroup>().SetLODs(new[]
                {
                    new LOD(CarsNear, near.GetComponentsInChildren<Renderer>()), new LOD(CarsFar, far.GetComponentsInChildren<Renderer>()),
                });
            }
        }

        // the front row from left to right, then the two behind it: never the same car next to each other
        static readonly int[] onPodiums = { 0, 1, 2, 0, 2, 1 };

        /// <summary>The dealership: a car you can buy on every podium. They stay there when you do; yours waits in the garage.</summary>
        void Showroom()
        {
            var n = 0;
            foreach (var c in file.cars.Where(c => c.name == "podium"))
            {
                var stand = New("Podium").transform;
                stand.SetPositionAndRotation(c.at, Quaternion.Euler(0, c.yaw, 0));
                CarForSale.Put(stand, CarKind.All[onPodiums[n++ % onPodiums.Length] % CarKind.All.Length]);
            }
        }

        // ================================================================= what's near
        void Update()
        {
            look -= Time.deltaTime;
            var eye = Camera.main;
            if (look > 0f || !eye || shown.Count == 0)
                return;
            look = 0.1f;
            See(eye.transform.position);
        }

        /// <summary>Another camera that's looking at the city, such as a body cam.</summary>
        public Vector3? alsoFrom;
        /// <summary>How much daylight there is out of doors, 0 to 1: Free Roam's clock (RoamWeather). Everywhere else it's night.</summary>
        internal float Day { get; set; }

        public void See(Vector3 from)
        {
            foreach (var (square, reach, r) in shown)
            {
                float Far(Vector3 eye) => new Vector2(Mathf.Max(square.xMin - eye.x, eye.x - square.xMax, 0f), Mathf.Max(square.yMin - eye.z, eye.z - square.yMax, 0f)).magnitude;
                var far = alsoFrom is Vector3 other ? Mathf.Min(Far(from), Far(other)) : Far(from);
                r.enabled = far >= reach.x && far < reach.y || reach.x > 0f && far == reach.x;
            }
            foreach (var l in lamps)
                l.enabled = (l.transform.position - from).sqrMagnitude < LampsOn * LampsOn || alsoFrom is Vector3 other && (l.transform.position - other).sqrMagnitude < LampsOn * LampsOn;
            SetAmbient(from);
        }

        // Keep a single ambient sample for the frame, including after travel.
        internal void SetAmbient(Vector3 from)
        {
            var here = LightAt(from);
            bool outsideByDay = Day > 0f && file != null && file.RoomAt(from, out _) == 0;
            if (outsideByDay)
                here = Color.Lerp(here, new Color(.55f, .63f, .76f), Mathf.Clamp01(here.b / .56f) * Day);
            RenderSettings.ambientSkyColor = here * 1.15f;
            RenderSettings.ambientEquatorColor = here;
            RenderSettings.ambientGroundColor = here * (outsideByDay ? .54f : .55f);
        }

        /// <summary>How much light there is at a place, from the sky and from lamps that aren't real ones. The same sums as in CityLook.hlsl.</summary>
        public Color LightAt(Vector3 at)
        {
            if (file == null)
                return Color.gray;
            var i = file.RoomAt(at, out var cell);
            if (i > 0)
            {
                var room = Cell(file.inside, file.insideSize, cell);
                return Sum(Mathf.Max(room.x, 0.14f), room.y, room.z, file.rooms[i * 6 + 4], file.rooms[i * 6 + 5]);
            }
            var c = Cell(file.outside, file.outsideSize, cell);
            return Sum(c.x, c.y, c.z, file.rooms[4], file.rooms[5]);
        }

        static Color Sum(float sky, float warm, float white, Vector4 lamp, Vector4 other) =>
            (Vector4)(new Vector3(0.23f, 0.32f, 0.56f) * sky + ((Vector3)lamp * warm + (Vector3)other * white) * 1.5f);

        static Vector3 Cell(byte[] light, Vector3Int size, Vector3 at)
        {
            int x = Mathf.Clamp((int)at.x, 0, size.x - 1), y = Mathf.Clamp((int)at.y, 0, size.y - 1), z = Mathf.Clamp((int)at.z, 0, size.z - 1);
            int n = size.x * size.y * size.z, i = (z * size.y + y) * size.x + x;
            float r = light[i] / 255f, g = light[n + i] / 255f, b = light[2 * n + i] / 255f;
            return new Vector3(r * r, g * g, b * b);
        }
    }
}
