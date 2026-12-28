using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>
    /// The round map in the top right corner. It turns with you, so forward is always up. The picture of the city is taken once
    /// from straight above, behind the loading screen. What's marked on it is up to the game mode: it adds itself to Marking
    /// and calls Dot, Arrow, Icon and so on from there. The same size and colors as the Godot version's minimap.gd.
    /// </summary>
    public class Minimap : MonoBehaviour
    {
        public const float Size = 276f;             // on a screen 1080 high
        const float Margin = 24f;
        const float Across = 46f;                   // how many metres of the world fit across it
        const float Edge = 0.42f * Size;            // marks further than this are off the map, or held at its edge
        const float Up = 80f;                       // metres above the ground the picture is taken from
        const float S = Size / 230f;                // the drawings were made for a map of 230 across

        static readonly int middle = Shader.PropertyToID("_Middle"), turn = Shader.PropertyToID("_Turn"), zoom = Shader.PropertyToID("_Zoom");

        /// <summary>Every frame: draw your marks now. The later ones are on top; you yourself come last.</summary>
        public event Action<Minimap> Marking;

        /// <summary>The picture itself, for a bigger map: how many metres it shows, and the place in its middle.</summary>
        public Texture Picture => picture;
        public float Metres => metres;
        public Vector3 Center => center;

        /// <summary>Below the map, for other things in that corner.</summary>
        public const float Bottom = Margin + Size;

        /// <summary>The color of your own arrow.</summary>
        public Color you = Color.white;

        Player player;
        Vector3 center;
        float metres, yaw;
        Vector3 here;
        RenderTexture picture;
        Material look;
        MapMarks marks;
        Hud hud;
        RawImage back;
        readonly Dictionary<object, Graphic> signs = new Dictionary<object, Graphic>();        // icons and letters, by whose they are
        readonly HashSet<object> used = new HashSet<object>();

        /// <summary>A map of this many metres across, around this place.</summary>
        public static Minimap Create(Hud hud, Player player, Vector3 center, float metres)
        {
            var m = hud.gameObject.AddComponent<Minimap>();
            m.hud = hud;
            m.player = player;
            m.center = center;
            m.metres = metres;
            m.look = new Material(Looks.Shader("Minimap"));
            m.back = hud.Icon(null, Vector2.one, new Vector2(-Margin, -Margin), Size);
            m.back.name = "Map";
            m.back.material = m.look;
            m.back.enabled = false;                 // until there's a picture
            var go = new GameObject("Marks", typeof(CanvasRenderer), typeof(MapMarks));
            go.transform.SetParent(m.back.transform, false);
            m.marks = go.GetComponent<MapMarks>();
            m.marks.raycastTarget = false;
            var r = m.marks.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = r.sizeDelta = Vector2.zero;
            return m;
        }

        /// <summary>Takes the picture. The light is made flat meanwhile, so do this while the screen is covered.</summary>
        public IEnumerator TakePicture()
        {
            var size = metres > 100f ? 2048 : 1024;
            picture = new RenderTexture(size, size, 24) { name = "Map from above", useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear };
            var cam = new GameObject("Map camera").AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(center + Vector3.up * Up, Quaternion.Euler(90, 0, 0));        // north is up
            cam.orthographic = true;
            cam.orthographicSize = metres * 0.5f;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.08f, 0.09f);
            cam.cullingMask = 1 << Layers.World;
            cam.targetTexture = picture;
            var (mode, color, fog) = (RenderSettings.ambientMode, RenderSettings.ambientLight, RenderSettings.fog);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.77f, 0.77f, 0.77f);
            RenderSettings.fog = false;
            yield return null;
            yield return null;
            RenderSettings.ambientMode = mode;
            RenderSettings.ambientLight = color;
            RenderSettings.fog = fog;
            cam.targetTexture = null;
            Destroy(cam.gameObject);
            back.texture = picture;
            back.enabled = true;
        }

        void OnDestroy()
        {
            if (picture)
                picture.Release();
            Destroy(picture);
            Destroy(look);
        }

        void LateUpdate()
        {
            if (!player)
                return;
            here = player.transform.position;
            yaw = player.transform.eulerAngles.y;
            look.SetVector(middle, new Vector4((here.x - center.x) / metres + 0.5f, (here.z - center.z) / metres + 0.5f, 0, 0));
            look.SetFloat(turn, yaw * Mathf.Deg2Rad);
            look.SetFloat(zoom, Across / metres);

            marks.Clear();
            used.Clear();
            Marking?.Invoke(this);
            Arrow(here, yaw, you, 9f);
            marks.SetVerticesDirty();
            foreach (var s in signs)
                s.Value.enabled = used.Contains(s.Key);
        }

        // ================================================================= what a mode marks on it
        /// <summary>Where this is on the map, from its middle. False if it's further away; then `at` is on the edge.</summary>
        public bool On(Vector3 world, out Vector2 at)
        {
            var to = Quaternion.Euler(0, -yaw, 0) * (world - here);
            at = new Vector2(to.x, to.z) * (Size / Across);
            if (at.magnitude <= Edge)
                return true;
            at = at.normalized * Edge;
            return false;
        }

        /// <summary>pinned: held at the edge when it's further away, so you know which way it is. Otherwise you don't see it then.</summary>
        public void Dot(Vector3 world, Color color, float size = 5f, bool pinned = false, float rim = 1.5f)
        {
            if (!On(world, out var at) && !pinned)
                return;
            if (rim > 0f)
                marks.Disc(at, (size + rim) * S, new Color(0, 0, 0, 0.6f * color.a));
            marks.Disc(at, size * S, color);
        }

        /// <summary>Somebody, and where they look (in degrees, like transform.eulerAngles.y).</summary>
        public void Arrow(Vector3 world, float yaw, Color color, float size = 7f, bool pinned = true)
        {
            if (!On(world, out var at) && !pinned)
                return;
            var turn = (yaw - this.yaw) * Mathf.Deg2Rad;
            marks.Arrow(at, turn, (size + 1.6f) * S, new Color(0, 0, 0, 0.7f));
            marks.Arrow(at, turn, size * S, color);
        }

        /// <summary>A dot when it's near. Further away: an arrow at the edge that shows which way it is.</summary>
        public void Pointer(Vector3 world, Color color)
        {
            if (On(world, out var at))
            {
                Dot(world, color, 6f);
                return;
            }
            var turn = Mathf.Atan2(at.x, at.y);
            marks.Arrow(at, turn, 13f * S, new Color(0, 0, 0, 0.7f));
            marks.Arrow(at, turn, 11f * S, color);
        }

        /// <summary>A waypoint. Always on the map: held at the edge when it's further away.</summary>
        public void Pin(Vector3 world, Color color)
        {
            On(world, out var at);
            marks.Pin(at, 7f * S, color);
        }

        /// <summary>Your car. Always on the map: further away it's held at the edge, with an arrow that points to it.</summary>
        public void Car(Vector3 world, Color color)
        {
            if (!On(world, out var at))
            {
                var way = at.normalized;
                marks.Arrow(at + way * 11f * S, Mathf.Atan2(way.x, way.y), 7.5f * S, new Color(0, 0, 0, 0.7f));
                marks.Arrow(at + way * 11f * S, Mathf.Atan2(way.x, way.y), 6f * S, Color.white);
                at -= way * 5f * S;
            }
            marks.Car(at, 10f * S, color);
        }

        /// <summary>A hatch in the ground, seen from above. Only within `reach` metres: it fades in as you come closer, and is held at the edge until it's on the map.</summary>
        public void Hatch(Vector3 world, bool open, Color color, float reach)
        {
            var far = new Vector2(world.x - here.x, world.z - here.z).magnitude;
            if (far > reach)
                return;
            var on = On(world, out var at);
            marks.Hatch(at, (on ? 10f : 7f) * S, open, color, Mathf.InverseLerp(reach, reach - 8f, far));
        }

        /// <summary>A line between two places, such as a route. Only the part near you is drawn.</summary>
        public void Line(Vector3 from, Vector3 to, Color color, float wide = 3f)
        {
            var one = On(from, out var a);
            if (On(to, out var b) || one)
                marks.Line(a, b, wide * S, color);
        }

        /// <summary>A gun for sale.</summary>
        public void Gun(Vector3 world, Color color)
        {
            if (!On(world, out var at))
                return;
            for (var i = 0; i < 2; i++)
            {
                var c = i == 0 ? new Color(0, 0, 0, 0.7f) : color;
                var by = at + (i == 0 ? new Vector2(1, -1) * S : Vector2.zero);
                marks.Box(by + new Vector2(0, 1) * S, new Vector2(16, 4) * S, c);           // barrel and body
                marks.Box(by + new Vector2(-0.5f, -3.5f) * S, new Vector2(3, 5) * S, c);    // grip
                marks.Box(by + new Vector2(4, -3) * S, new Vector2(2, 4) * S, c);           // magazine
            }
        }

        /// <summary>Body armor and plates.</summary>
        public void Shield(Vector3 world, Color color)
        {
            if (!On(world, out var at))
                return;
            marks.Shield(at, 1.18f * S, new Color(0, 0, 0, 0.7f));
            marks.Shield(at, S, color);
        }

        /// <summary>Two arrows up: the Temper Press. Always on the map.</summary>
        public void Upgrade(Vector3 world, Color color)
        {
            On(world, out var at);
            marks.Disc(at, 10f * S, new Color(0.25f, 0.10f, 0.02f, 0.9f));
            marks.Ring(at, 10f * S, 2f * S, color);
            foreach (var y in new[] { 4.5f, -0.5f })
            {
                var top = at + new Vector2(0, y) * S;
                marks.Line(at + new Vector2(-4.5f, y - 4f) * S, top, 2.2f * S, new Color(1f, 0.85f, 0.6f));
                marks.Line(top, at + new Vector2(4.5f, y - 4f) * S, 2.2f * S, new Color(1f, 0.85f, 0.6f));
            }
        }

        /// <summary>A disc with a ring and a letter in it. Always on the map. who: what it stands for, it keeps its own letter.</summary>
        public void Letter(object who, string letter, Vector3 world, Color fill, Color ring)
        {
            On(world, out var at);
            marks.Disc(at, 10f * S, fill);
            marks.Ring(at, 10f * S, 2f * S, ring);
            Text t;
            if (signs.TryGetValue(who, out var sign))
                t = (Text)sign;
            else
            {
                t = hud.Words("Map letter", 21, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40, 40));
                t.fontStyle = FontStyle.Bold;
                Keep(who, t);
            }
            t.text = letter;
            t.rectTransform.anchoredPosition = at;
            used.Add(who);
        }

        /// <summary>The boss: a welding mask. Always on the map, so you know which way he's coming from.</summary>
        public void Mask(Vector3 world)
        {
            On(world, out var at);
            marks.Disc(at, (10f + 2f * Mathf.Sin(Time.time * 5f)) * S, new Color(0.85f, 0.05f, 0.03f, 0.35f));
            marks.Disc(at, 7.5f * S, new Color(0.05f, 0.01f, 0.01f, 0.95f));
            marks.Ring(at, 7.5f * S, 2f * S, new Color(1f, 0.2f, 0.12f));
            marks.Box(at + new Vector2(0, 0.3f) * S, new Vector2(9f, 3.4f) * S, new Color(1f, 0.5f, 0.15f));
        }

        /// <summary>A picture from Resources, when it's near. who: what it stands for.</summary>
        public void Icon(object who, string path, Vector3 world, float size = 18f)
        {
            if (!On(world, out var at))
                return;
            if (!signs.TryGetValue(who, out var sign))
                Keep(who, sign = hud.Icon(path, new Vector2(0.5f, 0.5f), Vector2.zero, size * S));
            sign.rectTransform.anchoredPosition = at;
            used.Add(who);
        }

        /// <summary>A shop or another place in the city. A little further away it's held at the edge, smaller. Under all other marks.</summary>
        public void Place(object who, string path, Vector3 world)
        {
            const float Nearby = 60f;               // metres
            var on = On(world, out var at);
            var far = new Vector2(world.x - here.x, world.z - here.z).magnitude;
            if (far > Nearby)
                return;
            if (!signs.TryGetValue(who, out var sign))
            {
                Keep(who, sign = hud.Icon(path, new Vector2(0.5f, 0.5f), Vector2.zero, 26f * S));
                sign.transform.SetAsFirstSibling();
            }
            sign.rectTransform.anchoredPosition = at;
            sign.rectTransform.sizeDelta = Vector2.one * ((on ? 26f : 17f) * S);
            sign.color = new Color(1f, 1f, 1f, on ? 1f : 0.8f * Mathf.InverseLerp(Nearby, Nearby - 15f, far));
            used.Add(who);
        }

        void Keep(object who, Graphic sign)
        {
            sign.transform.SetParent(back.transform, false);
            signs[who] = sign;
        }
    }

    /// <summary>Simple flat shapes on the screen, drawn anew every frame.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class MapMarks : MaskableGraphic
    {
        const int Round = 20;                       // corners of a circle
        static readonly Vector2[] shield = { new Vector2(-6, 7), new Vector2(6, 7), new Vector2(6, -1), new Vector2(0, -8), new Vector2(-6, -1) };

        readonly List<UIVertex> corners = new List<UIVertex>();
        readonly List<int> faces = new List<int>();

        public void Clear()
        {
            corners.Clear();
            faces.Clear();
        }

        int Corner(Vector2 at, Color color)
        {
            var v = UIVertex.simpleVert;
            v.position = at;
            v.color = color;
            corners.Add(v);
            return corners.Count - 1;
        }

        void Face(int a, int b, int c)
        {
            faces.Add(a);
            faces.Add(b);
            faces.Add(c);
        }

        static Vector2 Way(float angle) => new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));

        public void Disc(Vector2 at, float size, Color color)
        {
            var middle = Corner(at, color);
            for (var i = 0; i < Round; i++)
                Corner(at + Way(i * Mathf.PI * 2f / Round) * size, color);
            for (var i = 0; i < Round; i++)
                Face(middle, middle + 1 + i, middle + 1 + (i + 1) % Round);
        }

        public void Ring(Vector2 at, float size, float wide, Color color)
        {
            var first = corners.Count;
            for (var i = 0; i < Round; i++)
            {
                var way = Way(i * Mathf.PI * 2f / Round);
                Corner(at + way * (size - wide * 0.5f), color);
                Corner(at + way * (size + wide * 0.5f), color);
            }
            for (var i = 0; i < Round; i++)
            {
                int a = first + i * 2, b = first + (i + 1) % Round * 2;
                Face(a, a + 1, b + 1);
                Face(a, b + 1, b);
            }
        }

        public void Line(Vector2 from, Vector2 to, float wide, Color color)
        {
            var along = (to - from).normalized;
            var side = new Vector2(-along.y, along.x) * (wide * 0.5f);
            var a = Corner(from - side, color);
            Corner(from + side, color);
            Corner(to + side, color);
            Corner(to - side, color);
            Face(a, a + 1, a + 2);
            Face(a, a + 2, a + 3);
        }

        public void Box(Vector2 middle, Vector2 size, Color color) =>
            Line(middle - new Vector2(size.x * 0.5f, 0), middle + new Vector2(size.x * 0.5f, 0), size.y, color);

        /// <summary>turn: clockwise from straight up, in radians.</summary>
        public void Arrow(Vector2 at, float turn, float size, Color color)
        {
            Vector2 ahead = Way(turn) * size, right = Way(turn + Mathf.PI * 0.5f) * size;
            var tip = Corner(at + ahead, color);
            Corner(at + right * 0.75f - ahead * 0.8f, color);
            Corner(at - ahead * 0.35f, color);
            Corner(at - right * 0.75f - ahead * 0.8f, color);
            Face(tip, tip + 1, tip + 2);
            Face(tip, tip + 2, tip + 3);
        }

        /// <summary>How high above its tip the middle of a pin's round head is, in times its size.</summary>
        public const float PinHead = 1.7f;

        /// <summary>A waypoint: a drop with a dark hole in it, its tip at this place. size: of the round part, from its middle.</summary>
        public void Pin(Vector2 at, float size, Color color, float alpha = 1f)
        {
            var middle = at + new Vector2(0, size * PinHead);
            var rim = Mathf.Max(size * 0.2f, 1.5f);
            var dark = new Color(0f, 0f, 0f, 0.9f * alpha);
            Drop(middle, size + rim, size * PinHead + rim * 1.6f, dark);
            Drop(middle, size, size * PinHead, new Color(color.r, color.g, color.b, alpha));
            Disc(middle, size * 0.42f, dark);
        }

        /// <summary>Your car, seen from the front, on a white disc with a ring in your color: the shops have white pictures on colors. size: of the disc, from its middle.</summary>
        public void Car(Vector2 at, float size, Color color, float alpha = 1f)
        {
            var dark = new Color(0f, 0f, 0f, 0.9f * alpha);
            var fill = new Color(1f, 1f, 1f, alpha);
            var k = size / 10f;
            Disc(at, size + Mathf.Max(size * 0.15f, 1.5f), dark);
            Disc(at, size, new Color(color.r, color.g, color.b, alpha));
            Disc(at, size * 0.84f, fill);
            k *= 0.88f;
            Cabin(at + new Vector2(0, 0.4f) * k, 5f * k, 3.4f * k, 4.6f * k, dark);
            Cabin(at + new Vector2(0, 1.4f) * k, 3.5f * k, 2.5f * k, 2.5f * k, fill);         // windshield
            Box(at + new Vector2(0, -1.4f) * k, new Vector2(13f, 4.2f) * k, dark);
            foreach (var side in new[] { -1f, 1f })
            {
                Box(at + new Vector2(side * 4.9f, -4.3f) * k, new Vector2(2.8f, 2.4f) * k, dark);       // tires
                Disc(at + new Vector2(side * 4.4f, -1.2f) * k, 1.1f * k, fill);                         // lamps
            }
        }

        /// <summary>Two steel doors in the ground, or an arrow down into the dark once they're open. size: of the disc, from its middle.</summary>
        public void Hatch(Vector2 at, float size, bool open, Color color, float alpha)
        {
            var dark = new Color(0.02f, 0.05f, 0.03f, 0.95f * alpha);
            var light = new Color(color.r, color.g, color.b, alpha);
            var k = size / 10f;
            Disc(at, size + 1.5f, dark);
            Ring(at, size - k, 2f * k, light);
            if (open)
            {
                Box(at + new Vector2(0, 2.2f) * k, new Vector2(2.6f, 5.6f) * k, light);
                Arrow(at + new Vector2(0, -2.2f) * k, Mathf.PI, 4.4f * k, light);
                return;
            }
            foreach (var side in new[] { -1f, 1f })
                Box(at + new Vector2(side * 2.6f, 0) * k, new Vector2(4.2f, 10f) * k, light);
            foreach (var side in new[] { -1f, 1f })
                Box(at + new Vector2(side * 1.5f, 0) * k, new Vector2(0.9f, 2.6f) * k, dark);      // the handles
        }

        /// <summary>Narrower at the top. wide and top: from the middle to the side.</summary>
        void Cabin(Vector2 foot, float wide, float top, float high, Color color)
        {
            var a = Corner(foot + new Vector2(-wide, 0), color);
            Corner(foot + new Vector2(-top, high), color);
            Corner(foot + new Vector2(top, high), color);
            Corner(foot + new Vector2(wide, 0), color);
            Face(a, a + 1, a + 2);
            Face(a, a + 2, a + 3);
        }

        /// <summary>A circle that runs out into a point this far below its middle.</summary>
        void Drop(Vector2 middle, float size, float down, Color color)
        {
            var side = Mathf.PI - Mathf.Acos(size / down);              // where the straight sides leave the circle, from the top
            var first = Corner(middle, color);
            Corner(middle + Vector2.down * down, color);
            for (var i = 0; i <= Round; i++)
                Corner(middle + Way(Mathf.Lerp(-side, side, (float)i / Round)) * size, color);
            for (var i = 1; i <= Round + 1; i++)
                Face(first, first + i, first + i + 1);
            Face(first, first + Round + 2, first + 1);
        }

        public void Shield(Vector2 at, float size, Color color)
        {
            var first = corners.Count;
            foreach (var p in shield)
                Corner(at + p * size, color);
            for (var i = 2; i < shield.Length; i++)
                Face(first, first + i - 1, first + i);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            mesh.AddUIVertexStream(corners, faces);
        }
    }
}
