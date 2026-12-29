using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DeadSixGraphics
{
    // Only swaps explicitly selected slots in Play mode. Physics materials,
    // meshes, textures and the source materials themselves are never edited.
    [DisallowMultipleComponent]
    public sealed class TrialSurfaces : MonoBehaviour
    {
        [Tooltip("An opaque road-only slot. A city atlas shared with walls is unsuitable.")]
        public Material roadSource;
        public Renderer[] roadRenderers = System.Array.Empty<Renderer>();
        [Range(0,1)] public float wetness = .55f;

        [Tooltip("Body paint only. Exclude windows, tyres and lamps.")]
        public Material paintSource;
        public Renderer[] paintRenderers = System.Array.Empty<Renderer>();
        [Tooltip("For player builds supply a Complex Lit material with clear coat and matching map keywords. For non-Lit paint this is a complete, manually mapped replacement.")]
        public Material coatTemplate;

        const string Complex = "Universal Render Pipeline/Complex Lit";
        readonly List<(Renderer renderer, int slot, Material before, Material after)> swaps = new();
        Texture2D detail;
        Material asphalt, enamel;
        float appliedWetness;

        void OnEnable() => Refresh();
        void OnDisable() => Restore();

        void Update()
        {
            if (asphalt && wetness != appliedWetness) SetWetness();
        }

        void SetWetness()
        {
            appliedWetness = wetness;
            // Reuse URP's per-material smoothness field as the water input.
            asphalt.SetFloat("_Smoothness", Mathf.Clamp01(wetness));
        }

        // Call once after dynamically spawned vehicles and roads have their
        // final renderer assignments. This also supports replacing a vehicle.
        public void Refresh()
        {
            if (!Application.isPlaying || !isActiveAndEnabled) return;
            Restore();
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset))
            {
                Debug.LogWarning("Surface trial requires an active URP asset.", this);
                return;
            }
            if (roadSource && roadRenderers != null && roadRenderers.Length > 0)
            {
                var shader = Resources.Load<Shader>("DSG/Asphalt");
                if (!shader || !shader.isSupported || !Opaque(roadSource))
                    Debug.LogWarning("Asphalt requires DSG/Asphalt and an opaque road slot.", this);
                else
                {
                    asphalt = new Material(shader) { name = "Trial asphalt", hideFlags = HideFlags.DontSave };
                    var tex = roadSource.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
                    if (roadSource.HasProperty(tex))
                    {
                        asphalt.SetTexture("_BaseMap", roadSource.GetTexture(tex));
                        asphalt.SetTextureScale("_BaseMap", roadSource.GetTextureScale(tex));
                        asphalt.SetTextureOffset("_BaseMap", roadSource.GetTextureOffset(tex));
                    }
                    var tint = roadSource.HasProperty("_BaseColor") ? "_BaseColor" : "_Color";
                    if (roadSource.HasProperty(tint)) asphalt.SetColor("_BaseColor", roadSource.GetColor(tint));
                    detail = MakeDetail();
                    asphalt.SetTexture("_DSGDetail", detail);
                    SetWetness();
                    Swap(roadRenderers, roadSource, asphalt);
                }
            }
            if (paintSource && paintRenderers != null && paintRenderers.Length > 0)
            {
                var shader = coatTemplate ? coatTemplate.shader : Shader.Find(Complex);
                bool compatible = paintSource.shader.name == "Universal Render Pipeline/Lit" ||
                                  paintSource.shader.name == Complex;
                if (!shader || shader.name != Complex || !shader.isSupported || !Opaque(paintSource) ||
                    (coatTemplate && !Opaque(coatTemplate)) || (!compatible && !coatTemplate))
                {
                    Debug.LogWarning("Paint skipped. Supply an opaque URP Complex Lit template matching the paint maps.", this);
                    return;
                }
                enamel = new Material(shader);
                // Directly retain all Lit texture references, UV transforms,
                // colour, workflow and detail keywords. A custom shader needs
                // an artist-provided mapping rather than a guessed conversion.
                enamel.CopyPropertiesFromMaterial(compatible ? paintSource : coatTemplate);
                enamel.hideFlags = HideFlags.DontSave;
                enamel.name = "Trial paint";
                // Add depth to the colour under the clear lacquer.
                var lacquer = enamel.GetColor("_BaseColor");
                enamel.SetColor("_BaseColor", new Color(lacquer.r*.87f, lacquer.g*.87f, lacquer.b*.87f, lacquer.a));
                enamel.SetFloat("_Metallic", Mathf.Max(.22f, enamel.GetFloat("_Metallic")));
                enamel.SetFloat("_ClearCoat", 1);
                enamel.SetFloat("_ClearCoatMask", .85f);
                enamel.SetFloat("_ClearCoatSmoothness", .94f);
                enamel.DisableKeyword("_CLEARCOATMAP");
                enamel.EnableKeyword("_CLEARCOAT");
                Swap(paintRenderers, paintSource, enamel);
            }
        }

        static bool Opaque(Material m) => m.renderQueue <= 2500 &&
            (!m.HasProperty("_Surface") || m.GetFloat("_Surface") == 0) &&
            !m.IsKeywordEnabled("_ALPHATEST_ON");

        void Swap(Renderer[] targets, Material source, Material trial)
        {
            int count = swaps.Count;
            foreach (var renderer in targets)
            {
                if (!renderer) continue;
                var slots = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i] != source) continue;
                    swaps.Add((renderer, i, source, trial));
                    slots[i] = trial;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = slots;
            }
            if (swaps.Count == count) Debug.LogWarning($"No matching slot for {source.name}. Check renderer references.", this);
        }

        void Restore()
        {
            foreach (var (renderer, slot, before, after) in swaps)
            {
                if (!renderer) continue;
                var slots = renderer.sharedMaterials;
                // A later change by the host game takes precedence.
                if (slot >= slots.Length || slots[slot] != after) continue;
                slots[slot] = before;
                renderer.sharedMaterials = slots;
            }
            swaps.Clear();
            if (asphalt) Destroy(asphalt);
            if (enamel) Destroy(enamel);
            if (detail) Destroy(detail);
            asphalt = enamel = null;
            detail = null;
        }

        // A single seamless linear map. RG holds signed height derivatives,
        // B is stone brightness, A is the basin field for the roughness map.
        // No project texture import, no disk writes and no global random state.
        static Texture2D MakeDetail()
        {
            const int n = 256;
            var map = new Texture2D(n,n,TextureFormat.RGBA32,true,true) {
                name = "Trial aggregate and hollows", hideFlags = HideFlags.DontSave,
                wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4
            };
            var rng = new System.Random(3612);
            var grid = new float[n*n];
            var pixels = new Color32[n*n];
            for (int i=0;i<grid.Length;i++) grid[i]=(float)rng.NextDouble();
            float At(int x,int y) => grid[(x & (n-1)) + n*(y & (n-1))];
            float Field(int x,int y,int period)
            {
                int u=x/period, v=y/period, width=n/period;
                int u1=(u+1)%width, v1=(v+1)%width;
                float sx=Mathf.SmoothStep(0,1,(x%period)/(float)period);
                float sy=Mathf.SmoothStep(0,1,(y%period)/(float)period);
                return Mathf.Lerp(Mathf.Lerp(At(u,v),At(u1,v),sx),Mathf.Lerp(At(u,v1),At(u1,v1),sx),sy);
            }
            for (int y=0;y<n;y++)
            for (int x=0;x<n;x++)
            {
                float hollow=.54f*Field(x,y,32)+.29f*Field(x,y,16)+.17f*Field(x,y,4);
                pixels[x+n*y]=new Color(.5f+.5f*(At(x-1,y)-At(x+1,y)),
                    .5f+.5f*(At(x,y-1)-At(x,y+1)),At(x,y),hollow);
            }
            map.SetPixels32(pixels);
            map.Apply(true,true);
            return map;
        }
    }
}
