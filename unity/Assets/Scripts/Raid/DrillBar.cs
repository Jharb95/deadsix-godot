using UnityEngine;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>
    /// A white bar with round ends that hangs under a drill at work and fills up until it's through. Only the squad that put
    /// the drill on sees it.
    /// </summary>
    public class DrillBar : MonoBehaviour
    {
        const float Wide = 500f, Tall = 56f, Rim = 8f;      // in dots of the canvas
        const float Under = 0.07f;                          // metres between the drill and the bar

        LootBox box;
        GameObject all;
        RectTransform fill;

        /// <summary>drill: what it hangs under, a child of the box. wide: in metres.</summary>
        public static DrillBar Make(LootBox box, Transform drill, float wide)
        {
            // on the box and not on the drill, which shakes; under the end that sticks out, so the drill isn't in front of it
            var size = Looks.Size(drill, box.transform);
            var bar = new GameObject("Drill bar").AddComponent<DrillBar>();
            bar.box = box;
            bar.transform.SetParent(box.transform, false);
            bar.transform.localPosition = new Vector3(size.center.x, box.IsHatch ? size.max.y + 0.22f : size.min.y - Under, size.max.z);      // over C4 on the ground
            bar.transform.localScale = Vector3.one * (wide / Wide);
            bar.all = new GameObject("Canvas", typeof(Canvas));
            bar.all.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            bar.all.transform.SetParent(bar.transform, false);
            Pill(bar.all.transform, "Back", Wide, Tall, new Color(0.02f, 0.022f, 0.026f, 0.72f));
            bar.fill = Pill(bar.all.transform, "Fill", Wide - Rim * 2f, Tall - Rim * 2f, Color.white);
            bar.fill.pivot = new Vector2(0f, 0.5f);         // it grows to the right
            bar.fill.anchoredPosition = new Vector2(Rim - Wide * 0.5f, 0f);
            bar.LateUpdate();
            return bar;
        }

        static RectTransform Pill(Transform on, string name, float wide, float tall, Color color)
        {
            var i = new GameObject(name, typeof(Image)).GetComponent<Image>();
            i.transform.SetParent(on, false);
            i.color = color;
            i.raycastTarget = false;
            Style.Round(i, tall * 0.5f);
            i.rectTransform.sizeDelta = new Vector2(wide, tall);
            return i.rectTransform;
        }

        public bool Shown => all.activeSelf;

        /// <summary>How full it is, 0 to 1.</summary>
        public float Full => Mathf.Clamp01(1f - (box.drilled - Time.time) / box.TakesFor);

        void LateUpdate()
        {
            var (game, view) = (box.game, box.game.View);
            var show = game.Me != null && game.Me.team == box.drilledBy && view;
            if (all.activeSelf != show)
                all.SetActive(show);
            if (!show)
                return;
            var tall = Tall - Rim * 2f;                     // it starts as a round dot
            fill.sizeDelta = new Vector2(Mathf.Lerp(tall, Wide - Rim * 2f, Full), tall);
            transform.rotation = Quaternion.LookRotation(transform.position - view.transform.position);
        }
    }
}
