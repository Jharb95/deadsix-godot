using System.Linq;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// The red numbers on the timer of a planted C4: they count down the seconds that are left, like the bar under it fills up, and
    /// reach 00:00 as it goes off. The two dots between them blink once a second. Everybody sees them, not only the squad that planted it.
    /// The model's display is empty: these are lit bars put on it, seven for each number.
    /// </summary>
    public class FuseClock : MonoBehaviour
    {
        // in millimetres of the model, see c4() in tools/raid/props.py: where each number starts, and how tall and how far out it is
        static readonly float[] starts = { -31f, -17f, 6f, 20f };
        const float Foot = 14f, High = 19f, Out = 67.5f;
        // the bars that are lit for 0 to 9: a top, b top right, c bottom right, d bottom, e bottom left, f top left, g middle
        static readonly string[] lit = { "abcdef", "bc", "abged", "abgcd", "fgbc", "afgcd", "afgedc", "abc", "abcdefg", "abcdfg" };

        LootBox box;
        readonly MeshRenderer[,] bars = new MeshRenderer[4, 7];
        readonly MeshRenderer[] dots = new MeshRenderer[2];
        int shown = -1;

        /// <summary>c4: the model, a child of the box.</summary>
        public static FuseClock Make(LootBox box, Transform c4)
        {
            var clock = new GameObject("Clock").AddComponent<FuseClock>();
            clock.box = box;
            clock.transform.SetParent(c4, false);
            var look = Looks.Beam(new Color(2.4f, 0.14f, 0.05f));
            float wide = High * 0.52f, thick = High * 0.13f, half = High * 0.5f;
            for (var i = 0; i < 4; i++)
            {
                var x = starts[i];
                clock.bars[i, 0] = clock.Bar(look, x, x + wide, Foot + High - thick, Foot + High);
                clock.bars[i, 1] = clock.Bar(look, x + wide - thick, x + wide, Foot + half, Foot + High);
                clock.bars[i, 2] = clock.Bar(look, x + wide - thick, x + wide, Foot, Foot + half);
                clock.bars[i, 3] = clock.Bar(look, x, x + wide, Foot, Foot + thick);
                clock.bars[i, 4] = clock.Bar(look, x, x + thick, Foot, Foot + half);
                clock.bars[i, 5] = clock.Bar(look, x, x + thick, Foot + half, Foot + High);
                clock.bars[i, 6] = clock.Bar(look, x, x + wide, Foot + half - thick * 0.5f, Foot + half + thick * 0.5f);
            }
            clock.dots[0] = clock.Bar(look, -1.9f, 1.9f, 17.1f, 20.9f);
            clock.dots[1] = clock.Bar(look, -1.9f, 1.9f, 26.1f, 29.9f);
            clock.Update();
            return clock;
        }

        /// <summary>A lit bar on the display, from x0 to x1 and from u0 to u1 in millimetres of the model, with a small gap around it.</summary>
        MeshRenderer Bar(Material look, float x0, float x1, float u0, float u1)
        {
            const float gap = 0.3f;
            var r = Looks.Quad("Bar", look, transform);
            r.transform.localPosition = Axes.Flip(new Vector3((x0 + x1) * 0.5f, Out, -(u0 + u1) * 0.5f) * 0.001f);
            r.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);     // flat on the display, like its light
            r.transform.localScale = new Vector3(x1 - x0 - gap * 2f, u1 - u0 - gap * 2f, 1000f) * 0.001f;
            return r;
        }

        /// <summary>The seconds it shows: a started second counts, so it says 00:30 at first and 00:00 only when it goes off.</summary>
        public static int Seconds(float left) => Mathf.Clamp(Mathf.CeilToInt(left - 0.001f), 0, 99 * 60 + 59);

        /// <summary>Are the two dots lit? For the first half of every second, and when it's over.</summary>
        public static bool Dots(float left) => left <= 0f || left - Mathf.Floor(left) > 0.5f;

        /// <summary>What the lit bars say, such as 00:30. A number nobody could read is a question mark.</summary>
        public string Reads
        {
            get
            {
                var text = "";
                for (var i = 0; i < 4; i++)
                {
                    var on = "";
                    for (var k = 0; k < 7; k++)
                        if (bars[i, k].enabled)
                            on += (char)('a' + k);
                    var n = System.Array.FindIndex(lit, l => l.Length == on.Length && on.All(l.Contains));
                    text += (i == 2 ? ":" : "") + (n < 0 ? "?" : n.ToString());
                }
                return text;
            }
        }

        void Update()
        {
            var left = Mathf.Max(box.drilled - Time.time, 0f);
            var dotted = Dots(left);
            foreach (var d in dots)
                d.enabled = dotted;
            var seconds = Seconds(left);
            if (seconds == shown)
                return;
            shown = seconds;
            var numbers = new[] { seconds / 600, seconds / 60 % 10, seconds % 60 / 10, seconds % 10 };
            for (var i = 0; i < 4; i++)
                for (var k = 0; k < 7; k++)
                    bars[i, k].enabled = lit[numbers[i]].IndexOf((char)('a' + k)) >= 0;
        }
    }
}
