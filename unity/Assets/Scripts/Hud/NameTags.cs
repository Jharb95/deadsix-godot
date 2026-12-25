using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>Names that float above people's heads, through walls. Call Show for everybody every frame, and then Done.</summary>
    public class NameTags
    {
        readonly Hud hud;
        readonly Canvas canvas;
        readonly Transform holder;
        readonly List<Text> tags = new List<Text>();
        int used;

        public NameTags(Hud hud)
        {
            this.hud = hud;
            canvas = hud.GetComponent<Canvas>();
            holder = hud.Box("Names", Color.clear, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).transform;
        }

        public void Show(string name, Vector3 above, Color color)
        {
            var eye = Camera.main;
            if (!eye)
                return;
            var at = eye.WorldToScreenPoint(above);
            if (at.z < 0.5f)
                return;                         // behind you
            if (used == tags.Count)
            {
                var t = hud.Words("Name", 22, TextAnchor.LowerCenter, Vector2.zero, Vector2.zero, new Vector2(300, 30));
                t.rectTransform.pivot = new Vector2(0.5f, 0f);
                t.transform.SetParent(holder, false);
                tags.Add(t);
            }
            var tag = tags[used++];
            tag.enabled = true;
            tag.text = name;
            tag.color = color;
            tag.rectTransform.anchoredPosition = new Vector2(at.x, at.y) / canvas.scaleFactor;
        }

        public void Done()
        {
            for (var i = used; i < tags.Count; i++)
                tags[i].enabled = false;
            used = 0;
        }
    }
}
