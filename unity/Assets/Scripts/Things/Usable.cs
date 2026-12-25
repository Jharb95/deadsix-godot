using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>Something you can walk up to and use with E.</summary>
    public abstract class Usable : MonoBehaviour
    {
        const float Near = 2.3f;
        static readonly List<Usable> all = new List<Usable>();

        protected virtual void OnEnable() => all.Add(this);
        protected virtual void OnDisable() => all.Remove(this);

        /// <summary>The spot you have to be close to and looking at.</summary>
        protected virtual Vector3 Spot => transform.position;

        /// <summary>What it says on the screen, or nothing if there's nothing to do.</summary>
        public abstract string Prompt(Player p);

        public abstract void Use(Player p);

        /// <summary>What you would use right now, or null.</summary>
        public static Usable InReach(Player p)
        {
            Usable best = null;
            var near = Near;
            var eye = p.view.transform;
            foreach (var u in all)
            {
                var to = u.Spot - eye.position;
                if (to.magnitude > near || Vector3.Dot(to.normalized, eye.forward) < 0.35f || string.IsNullOrEmpty(u.Prompt(p)))
                    continue;
                near = to.magnitude;
                best = u;
            }
            return best;
        }

        // ================================================================= pieces to build them from
        // A Usable stands with its back to a wall: its own z axis (blue in the editor) points out into the room.
        // Positions are in the directions of the model files, see Axes.

        protected static Transform Model(string path, Transform parent) =>
            Instantiate(Resources.Load<GameObject>(path), parent, false).transform;

        protected static Light Lamp(Transform parent, Vector3 at, Color color, float bright, float reach)
        {
            var l = new GameObject("Light").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.localPosition = Axes.Flip(at);
            l.type = LightType.Point;
            l.color = color;
            l.intensity = bright;
            l.range = reach;
            l.shadows = LightShadows.None;
            return l;
        }

        /// <summary>A flat picture that faces the room.</summary>
        protected static MeshRenderer Picture(Transform parent, Material look, Vector3 at, Vector2 size)
        {
            var r = Looks.Quad("Picture", look, parent);
            r.transform.localPosition = Axes.Flip(at);
            r.transform.localRotation = Quaternion.Euler(0, 180, 0);        // pictures are looked at along their own z axis
            r.transform.localScale = new Vector3(size.x, size.y, 1f);
            return r;
        }

        protected static void Solid(Transform parent, Vector3 middle, Vector3 size)
        {
            var box = parent.gameObject.AddComponent<BoxCollider>();
            box.center = Axes.Flip(middle);
            box.size = size;
        }

        protected static void Words(Transform parent, string words, Vector3 at, float height)
        {
            var go = new GameObject("Words", typeof(Canvas), typeof(Text));
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = words;
            t.fontSize = 64;
            t.fontStyle = FontStyle.BoldAndItalic;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = new Color(0.95f, 0.95f, 0.9f, 0.95f);
            t.rectTransform.sizeDelta = new Vector2(900, 200);
            go.transform.localPosition = Axes.Flip(at);
            go.transform.localRotation = Quaternion.Euler(0, 180, 0);
            go.transform.localScale = Vector3.one * (height / 64f);
        }

        /// <summary>
        /// Puts a gun lying along a wall, its muzzle to the side, its middle at `middle` and `wide` metres long. Returns how
        /// thick and how tall it is then.
        /// </summary>
        protected static Vector2 LayGun(Transform gun, Vector3 middle, float wide, float biggest)
        {
            Axes.Put(gun, Place.Zero);
            gun.localScale = Vector3.one;
            var box = Looks.Size(gun, gun);
            var scale = Mathf.Min(wide / Mathf.Max(box.size.z, 0.2f), biggest);
            var turn = Calc.About(Vector3.up, Mathf.PI * 0.5f);
            Axes.Put(gun, new Place(middle - turn * Axes.Flip(box.center) * scale, turn));
            gun.localScale = Vector3.one * scale;
            return new Vector2(box.size.x, box.size.y) * scale;
        }

        /// <summary>A sound that never stops, that you hear when you're close.</summary>
        protected static void Hum(Transform parent, string sound, float loud, float far)
        {
            var s = parent.gameObject.AddComponent<AudioSource>();
            s.clip = Resources.Load<AudioClip>("Sounds/" + sound);
            s.loop = true;
            s.spatialBlend = 1f;
            s.dopplerLevel = 0f;
            s.volume = Calc.Loudness(loud);
            s.minDistance = 1.6f;
            s.maxDistance = far;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.Play();
        }
    }
}
