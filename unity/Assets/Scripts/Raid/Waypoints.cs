using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>
    /// The squad's waypoints in the city itself, through walls: a pin in the color of whoever placed it, and how far it is. Like
    /// in ROB RUN a pin never leaves the screen. When you look somewhere else it stays on an oval around the middle, with a small
    /// white arrow that says which way to turn; at the bottom means it's behind you. Your own car has a sign that works the same way.
    /// </summary>
    public class Waypoints : MonoBehaviour
    {
        const float Up = 2f;                        // metres above the ground
        const float Oval = 0.37f;                   // half its size, as a share of the screen
        const float Pin = 9f;                       // on a screen 1080 high
        const float CarSign = 14f;
        const float AtCar = 5f;                     // metres: here you don't need the sign any more
        const float Line = 20f;
        const float Clear = 70f, Faint = 0.35f;     // this close to the crosshair you can see through it

        RaidGame game;
        RectTransform screen;
        MapMarks marks;
        Hud hud;
        readonly List<Text> far = new List<Text>();

        public static Waypoints Make(Hud hud, RaidGame game)
        {
            var w = hud.gameObject.AddComponent<Waypoints>();
            (w.hud, w.game, w.screen) = (hud, game, (RectTransform)hud.transform);
            var go = new GameObject("Waypoints", typeof(CanvasRenderer), typeof(MapMarks));
            go.transform.SetParent(hud.transform, false);
            go.transform.SetAsFirstSibling();       // under everything else on the screen
            w.marks = go.GetComponent<MapMarks>();
            w.marks.raycastTarget = false;
            var r = w.marks.rectTransform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = r.sizeDelta = Vector2.zero;
            return w;
        }

        void LateUpdate()
        {
            marks.Clear();
            var used = 0;
            if (game.Inside)
                foreach (var (who, at) in game.Marks)
                    Draw(at, game.MateColor(who), used++);
            if (game.MyCar && game.Me != null && Vector3.Distance(game.MyCar.transform.position, game.You.transform.position) > AtCar)
                Draw(game.MyCar.transform.position, game.MateColor(game.Me), used++, true);
            for (var i = used; i < far.Count; i++)
                far[i].enabled = false;
            marks.SetVerticesDirty();
        }

        void Draw(Vector3 place, Color color, int n, bool car = false)
        {
            var size = screen.rect.size;
            var on = OnScreen(game.You.view, place + Vector3.up * Up, size, out var turn);
            var alpha = Mathf.Lerp(Faint, 1f, on.magnitude / Clear);
            var up = car ? CarSign : Pin * MapMarks.PinHead;            // from the place to the middle of the sign
            if (car)
                marks.Car(on + Vector2.up * up, CarSign, color, alpha);
            else
                marks.Pin(on, Pin, color, alpha);
            if (turn is Vector2 way)
                marks.Arrow(on + Vector2.up * up + way * 32f, Mathf.Atan2(way.x, way.y), 7f, Color.white);
            if (n == far.Count)
            {
                var t = hud.Words("Waypoint", 18, TextAnchor.UpperCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120, 24));
                t.rectTransform.pivot = new Vector2(0.5f, 1f);
                t.transform.SetParent(marks.transform, false);
                far.Add(t);
            }
            var words = far[n];
            var to = place - game.You.transform.position;
            to.y = 0f;
            words.enabled = true;
            words.text = $"{to.magnitude:0} m";
            var light = car ? Color.white : Color.Lerp(color, Color.white, 0.5f);
            words.color = new Color(light.r, light.g, light.b, alpha);
            // below the pin, unless the arrow is there; and below the words of another one in the same direction
            var under = on + new Vector2(0, turn is Vector2 w && w.y < -0.5f ? -22f : -3f);
            for (var i = 0; i < n; i++)
            {
                var other = far[i].rectTransform.anchoredPosition;
                if (Mathf.Abs(other.x - under.x) < 60f && Mathf.Abs(other.y - under.y) < Line - 1f)
                    (under.y, i) = (other.y - Line, -1);                // it may be on top of an earlier one now
            }
            words.rectTransform.anchoredPosition = under;
        }

        /// <summary>Where a place is on the screen, from its middle. turn: which way to look for it, if it's held on the oval.</summary>
        public static Vector2 OnScreen(Camera view, Vector3 place, Vector2 size, out Vector2? turn)
        {
            var oval = size * Oval;
            float Out(Vector2 p) => new Vector2(p.x / oval.x, p.y / oval.y).magnitude;
            var to = view.transform.InverseTransformPoint(place);
            if (to.z > 0.05f)
            {
                var at = view.WorldToViewportPoint(place);
                var on = Vector2.Scale(new Vector2(at.x - 0.5f, at.y - 0.5f), size);
                if (Out(on) <= 1f)
                {
                    turn = null;
                    return on;
                }
            }
            // the further behind you, the lower
            var way = new Vector2(to.x, to.y + Mathf.Min(to.z, 0f));
            way = way.sqrMagnitude < 0.0001f ? Vector2.down : way.normalized;
            turn = way;
            return way / Out(way);
        }
    }
}
