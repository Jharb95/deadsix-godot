using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// A small white dot on everything you can search or use, like in GTA 6. It fades in when you come near and only shows what
    /// you can see from where you stand, so it never gives anything away from afar or through a wall.
    /// </summary>
    public class SearchDots : MonoBehaviour
    {
        const float Far = 6.5f, Near = 5f;          // metres: it starts to show at Far, and is all there at Near
        const float Small = 3.2f, Large = 5f;       // half its size on a screen 1080 high, and that of the one you'd use now
        const float Fade = 6f;                      // a second
        const float Every = 0.15f;                  // seconds between looking around

        class Seen
        {
            public bool there;
            public float shown, size = Small;
        }

        Player player;
        RectTransform screen;
        MapMarks marks;
        Usable now;
        float lookIn;
        int asked = -1;
        readonly Dictionary<Usable, Seen> dots = new Dictionary<Usable, Seen>();
        readonly List<Usable> gone = new List<Usable>();

        public static SearchDots Make(Hud hud, Player player)
        {
            var d = hud.gameObject.AddComponent<SearchDots>();
            d.player = player;
            d.screen = (RectTransform)hud.transform;
            var go = new GameObject("Search dots", typeof(CanvasRenderer), typeof(MapMarks));
            go.transform.SetParent(hud.transform, false);
            go.transform.SetAsFirstSibling();       // under everything else on the screen
            d.marks = go.GetComponent<MapMarks>();
            d.marks.raycastTarget = false;
            var r = d.marks.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = r.sizeDelta = Vector2.zero;
            return d;
        }

        /// <summary>Call this every frame in which they may show. inReach: what E would use right now, or null.</summary>
        public void Show(Usable inReach)
        {
            now = inReach;
            asked = Time.frameCount;
        }

        /// <summary>How many there are on the screen.</summary>
        public int Count { get; private set; }
        public bool IsOn(Usable u) => dots.TryGetValue(u, out var d) && d.shown > 0f;

        void LateUpdate()
        {
            marks.Clear();
            Count = 0;
            if (asked == Time.frameCount && player && player.view)
                Draw(player.view);
            else
                dots.Clear();
            marks.SetVerticesDirty();
        }

        void Draw(Camera view)
        {
            var eye = view.transform.position;
            if ((lookIn -= Time.deltaTime) <= 0f)
            {
                lookIn = Every;
                LookAround(eye);
            }
            gone.Clear();
            foreach (var pair in dots)
            {
                var (thing, d) = (pair.Key, pair.Value);
                if (!thing || (!d.there && d.shown <= 0f))
                {
                    gone.Add(thing);
                    continue;
                }
                d.shown = Mathf.MoveTowards(d.shown, d.there ? 1f : 0f, Fade * Time.deltaTime);
                d.size = Mathf.MoveTowards(d.size, thing == now ? Large : Small, 14f * Time.deltaTime);
                var at = view.WorldToViewportPoint(thing.Dot);
                var bright = d.shown * Mathf.Clamp01((Far - Vector3.Distance(eye, thing.Dot)) / (Far - Near));
                if (at.z < 0.05f || at.x < 0f || at.x > 1f || at.y < 0f || at.y > 1f || bright <= 0f)
                    continue;
                var on = Vector2.Scale(new Vector2(at.x - 0.5f, at.y - 0.5f), screen.rect.size);
                marks.Disc(on, d.size + 1.4f, new Color(0f, 0f, 0f, 0.45f * bright));
                marks.Disc(on, d.size, new Color(1f, 1f, 1f, 0.95f * bright));
                Count++;
            }
            foreach (var thing in gone)
                dots.Remove(thing);
        }

        void LookAround(Vector3 eye)
        {
            foreach (var d in dots.Values)
                d.there = false;
            foreach (var u in Usable.All)
            {
                if (!u.HasDot || (u.transform.position - eye).sqrMagnitude > (Far + 2f) * (Far + 2f) || (u.Dot - eye).sqrMagnitude > Far * Far)
                    continue;
                if (string.IsNullOrEmpty(u.Prompt(player)) || Hidden(eye, u))
                    continue;
                if (!dots.TryGetValue(u, out var d))
                    dots[u] = d = new Seen();
                d.there = true;
            }
        }

        /// <summary>Is something of the building in between? The thing itself doesn't count.</summary>
        static bool Hidden(Vector3 eye, Usable u) =>
            Physics.Linecast(eye, u.DotSeen, out var hit, 1 << Layers.World) && !hit.collider.transform.IsChildOf(u.transform) && !u.transform.IsChildOf(hit.collider.transform);
    }
}
