// Writes down everything the cameras would see at this moment, for tools/unity/picture.mjs to draw. That's not how Unity
// draws it (other light, other colors), but it shows whether everything is where it should be.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using UnityEngine.UI;

namespace UnityEngine
{
    public static class Picture
    {
        static float[] V(Vector3 v) => new[] { v.x, v.y, v.z };
        static float[] C(Color c) => new[] { c.r, c.g, c.b, c.a };
        static float[] Place(Transform t) => new[] { t.TransformPoint(Vector3.zero), t.TransformPoint(Vector3.right), t.TransformPoint(Vector3.up), t.TransformPoint(Vector3.forward) }
            .SelectMany((p, i) => V(i == 0 ? p : p - t.position)).ToArray();

        static object Look(Material m)
        {
            if (!m)
                return null;
            var picture = m.Values.OfType<Texture2D>().FirstOrDefault();
            return new
            {
                name = m.name,
                shader = m.shader.name,
                color = C(m.Values.OfType<Color>().Append(m.color).First()),
                file = picture?.from,
                shines = m.Values.Count(v => v is Color) > 1 ? C(m.Values.OfType<Color>().ElementAt(1)) : null,
                edge = m.shader.name.EndsWith("/Mountains") ? m.Values.OfType<Texture2D>().Last().from : null,
                own = m.HasProperty(Shader.PropertyToID("baseColorFactor")) && (picture is null || picture.name == "from the model"),
                model = picture?.model,         // for a shape made in code that wears a model's material
                dots = picture?.from == null && picture?.dots != null ? picture.dots.SelectMany(C).ToArray() : null,
            };
        }

        /// <summary>Everything in the scene, seen through the game's own cameras, or from "eye" towards "to" if given.</summary>
        public static void Write(string file, Vector3? eye = null, Vector3? to = null, float fov = 45f)
        {
            var things = new List<object>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude).Where(r => r.enabled && !r.forceRenderingOff && r.shadowCastingMode != Rendering.ShadowCastingMode.ShadowsOnly))
            {
                var skin = r as SkinnedMeshRenderer;
                var mesh = skin ? skin.sharedMesh : r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null;
                if (!mesh)
                    continue;
                things.Add(new
                {
                    name = r.name,
                    layer = r.gameObject.layer,
                    at = Place(r.transform),
                    from = mesh.from,
                    shape = mesh.from == null ? mesh.name : null,
                    points = mesh.from == null ? mesh.points.SelectMany(V).ToArray() : null,
                    faces = mesh.from == null ? mesh.triangles : null,
                    uv = mesh.from == null ? mesh.uvs?.SelectMany(u => new[] { u.x, u.y }).ToArray() : null,
                    colors = mesh.from == null ? mesh.colors?.SelectMany(C).ToArray() : null,
                    looks = r.sharedMaterials.Select(Look).ToArray(),
                    bones = skin ? skin.bones.Select(Place).ToArray() : null,
                    hides = r.TryGetComponent<DeadSix.Covered>(out var under) ? under.hides : 0,       // the skin under clothes, see Wardrobe
                });
            }
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude).Where(c => c.enabled && c.renderMode == RenderMode.WorldSpace))
                InTheWorld(c, things);
            var puffs = Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude).Select(p => new
            {
                look = Look(p.GetComponent<ParticleSystemRenderer>().sharedMaterial),
                all = p.Now().Select(n => new { at = V(n.at), n.size, n.turn, color = C(n.color) }).ToArray(),
            }).Where(p => p.all.Length > 0).ToArray();
            var cameras = eye is Vector3 e
                ? new[] { new { at = V(e), way = V((to.Value - e).normalized), up = V(Vector3.up), fov, layers = ~(1 << DeadSix.Layers.Gun) } }
                : Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude).Where(c => c.enabled).OrderBy(c => c.depth)
                    .Select(c => new { at = V(c.transform.position), way = V(c.transform.forward), up = V(c.transform.up), fov = c.fieldOfView, layers = c.cullingMask == 0 ? -1 : c.cullingMask }).ToArray();
            var lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude).Where(l => l.enabled)
                .Select(l => new { type = l.type.ToString(), at = V(l.transform.position), way = V(l.transform.forward), color = C(l.color), power = l.intensity, l.range, angle = l.spotAngle, shadows = l.shadows != LightShadows.None }).ToArray();
            var words = new List<object>();
            if (eye == null)
                foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude).Where(c => c.enabled && c.renderMode == RenderMode.ScreenSpaceOverlay).OrderBy(c => c.sortingOrder))
                    Flat((RectTransform)c.transform, new Vector2(0, 0), words);
            var all = new
            {
                things, cameras, lights, words, puffs,
                sky = RenderSettings.skybox?.shader.name,
                around = C(RenderSettings.ambientMode == Rendering.AmbientMode.Flat ? RenderSettings.ambientLight : RenderSettings.ambientEquatorColor),
                back = C(RenderSettings.fogColor),
            };
            File.WriteAllText(file, JsonSerializer.Serialize(all));
        }

        /// <summary>The round pictures of a canvas that hangs in the world, such as the bar under a drill. Not its words.</summary>
        static void InTheWorld(Canvas c, List<object> things)
        {
            var up = 0;
            foreach (var i in c.GetComponentsInChildren<Image>().Where(i => i.enabled))
            {
                var r = i.rectTransform;
                var (wide, tall) = (r.sizeDelta.x, r.sizeDelta.y);
                var middle = r.anchoredPosition + Vector2.Scale(new Vector2(0.5f, 0.5f) - r.pivot, r.sizeDelta);
                var round = i.type == Image.Type.Sliced ? Mathf.Min(32f / i.pixelsPerUnitMultiplier, tall * 0.5f, wide * 0.5f) : 0f;
                var points = new List<Vector3> { new Vector3(middle.x, middle.y, -up) };
                var faces = new List<int>();
                const int around = 64;
                for (var n = 0; n < around; n++)
                {
                    var a = (n + 0.5f) * Mathf.PI * 2f / around;
                    var (x, y) = (Mathf.Cos(a), Mathf.Sin(a));
                    points.Add(new Vector3(middle.x + x * round + Mathf.Sign(x) * (wide * 0.5f - round), middle.y + y * round + Mathf.Sign(y) * (tall * 0.5f - round), -up));
                    faces.AddRange(new[] { 0, (n + 1) % around + 1, n + 1 });
                }
                things.Add(new
                {
                    name = i.name, layer = c.gameObject.layer, at = Place(c.transform), shape = i.name,
                    points = points.SelectMany(V).ToArray(), faces = faces.ToArray(), uv = points.SelectMany(p => new[] { 0.5f, 0.5f }).ToArray(),
                    looks = new[] { new { name = i.name, shader = "DeadSix/Stain", color = C(i.color), file = (string)null, own = false, dots = (float[])null } },
                    bones = (object)null, from = (string)null,
                });
                up++;
            }
        }

        /// <summary>The round map: what it shows a picture of.</summary>
        static object Map()
        {
            var p = Object.FindFirstObjectByType<DeadSix.Player>();
            return new { at = V(p.transform.position), yaw = p.move.yaw, across = 46f };
        }

        static void Flat(RectTransform t, Vector2 low, List<object> to)
        {
            var size = t.rect;
            var shows = !t.TryGetComponent<Mask>(out var mask) || mask.showMaskGraphic;
            foreach (var g in t.GetComponents<Graphic>().Where(g => g.enabled && shows))
                to.Add(new
                {
                    x = low.x, y = 1080 - low.y - size.height, w = size.width, h = size.height,
                    color = C(g.color),
                    text = (g as Text)?.text, size = (g as Text)?.fontSize, wrap = g is Text { horizontalOverflow: HorizontalWrapMode.Wrap }, bold = (g as Text)?.fontStyle.ToString(), side = (g as Text)?.alignment.ToString(),
                    file = ((g as RawImage)?.texture as Texture2D)?.from,
                    part = g is RawImage raw ? new[] { raw.uvRect.x, raw.uvRect.y, raw.uvRect.width, raw.uvRect.height } : null,
                    font = (g as Text)?.font?.name, space = (g as Text)?.lineSpacing,
                    round = g is Image { type: Image.Type.Sliced } i ? 32f / i.pixelsPerUnitMultiplier : g is RawImage && t.parent.TryGetComponent<Mask>(out _) ? 32f / t.parent.GetComponent<Image>().pixelsPerUnitMultiplier : 0f, rim = g.name == "Rim",
                    picture = g is RawImage,
                    marks = (g as MaskableGraphic)?.mesh.drawn,
                    map = g.name == "Map" ? Map() : null,
                    cut = t.TryGetComponent<RectMask2D>(out _),
                });
            foreach (Transform k in t)
                if (k is RectTransform r && k.gameObject.activeSelf)
                {
                    var own = r.rect;
                    var anchor = new Vector2(Mathf.Lerp(r.anchorMin.x, r.anchorMax.x, r.pivot.x) * size.width, Mathf.Lerp(r.anchorMin.y, r.anchorMax.y, r.pivot.y) * size.height);
                    Flat(r, low + anchor + r.anchoredPosition - Vector2.Scale(new Vector2(own.width, own.height), r.pivot), to);
                }
        }
    }
}
