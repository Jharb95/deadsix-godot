using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeadSixGraphics
{
    /// <summary>Connect the optional graphics trial to the garage test lot and one car.</summary>
    [DisallowMultipleComponent]
    public sealed class TrackSurfaceBinder : MonoBehaviour
    {
        [Tooltip("Optional reference to Garage/Test track. The garage can hide this object when its doors close.")]
        public Transform trackRoot;

        const string Lit = "Universal Render Pipeline/Lit";
        const string Complex = "Universal Render Pipeline/Complex Lit";
        Material paintMapping;

        // Call once after Car.Make, then on a vehicle change or repaint.
        // Include inactive objects so both LODs and the closed lot are ready.
        public void Bind(TrialSurfaces surfaces, Transform carRoot)
        {
            if (!Application.isPlaying || !surfaces) return;
            // Restore the original shared slots before inspecting the next car.
            bool active = surfaces.isActiveAndEnabled;
            if (active) surfaces.enabled = false;
            try
            {
                surfaces.roadSource = surfaces.paintSource = null;
                surfaces.roadRenderers = surfaces.paintRenderers = Array.Empty<Renderer>();
                if (paintMapping)
                {
                    if (surfaces.coatTemplate == paintMapping) surfaces.coatTemplate = null;
                    Destroy(paintMapping);
                    paintMapping = null;
                }
                if (!trackRoot)
                {
                    var scene = carRoot ? carRoot.gameObject.scene : gameObject.scene;
                    if (scene.isLoaded)
                        foreach (var root in scene.GetRootGameObjects())
                            if (root.name == "Garage")
                            {
                                trackRoot = root.transform.Find("Test track");
                                break;
                            }
                }
                BindLot(surfaces);
                if (carRoot) BindPaint(surfaces, carRoot);
            }
            finally
            {
                // TrialSurfaces.OnEnable applies the new assignment. If the
                // comparison is currently off it stays off until the next toggle.
                if (active && surfaces) surfaces.enabled = true;
            }
        }

        void BindLot(TrialSurfaces surfaces)
        {
            var lot = trackRoot ? trackRoot.Find("Lot") : null;
            var patches = new List<Renderer>(3);
            if (lot)
            {
                // TrackBuilder.Lot puts three thin asphalt boxes under Lot.
                // Leave the concrete apron, ramp, line paint and city alone.
                foreach (Transform child in lot)
                {
                    if (child.name != "Asphalt" || !child.TryGetComponent<MeshRenderer>(out var renderer))
                        continue;
                    var slots = renderer.sharedMaterials;
                    if (slots.Length != 1 || !slots[0] || slots[0].name != "Downtown asphalt" ||
                        slots[0].shader.name != Lit || slots[0].renderQueue > 2500) continue;
                    if (!surfaces.roadSource) surfaces.roadSource = slots[0];
                    if (slots[0] == surfaces.roadSource) patches.Add(renderer);
                }
            }
            surfaces.roadRenderers = patches.ToArray();
            if (patches.Count == 0)
                Debug.LogWarning("No matching Test track/Lot/Asphalt road slots. Leaving the ground alone.", this);
        }

        Transform painted;
        public void BindPaintOnly(TrialSurfaces surfaces, Transform target)
        {
            painted=target;
            BindPaint(surfaces,target);
        }
        void LateUpdate()
        {
            if (painted is not null && !painted) Destroy(gameObject);
        }
        void BindPaint(TrialSurfaces surfaces, Transform carRoot)
        {
            var panels = new List<Renderer>();
            Material paint = null;
            foreach (var renderer in carRoot.GetComponentsInChildren<Renderer>(true))
            {
                // Car.Paint shares a per-car Paint instance between body
                // panels, doors and both LODs. Never recolour a parts atlas.
                foreach (var slot in renderer.sharedMaterials)
                {
                    if (!slot || !slot.name.StartsWith("Paint", StringComparison.Ordinal) ||
                        slot.renderQueue > 2500 || slot.IsKeywordEnabled("_ALPHATEST_ON")) continue;
                    if (!paint) paint = slot;
                    if (slot != paint) continue;
                    panels.Add(renderer);
                    break;
                }
            }
            if (!paint)
            {
                Debug.LogWarning("No opaque Paint material under the supplied car.", this);
                return;
            }
            if (paint.shader.name != Lit && paint.shader.name != Complex)
            {
                // The three glTF paint materials are solid colours, double
                // sided and texture free. Their metalness and roughness differ.
                var shader = Shader.Find(Complex);
                if (!shader || !shader.isSupported ||
                    !(paint.HasColor("baseColorFactor") || paint.HasColor("_BaseColor")))
                {
                    Debug.LogWarning($"Cannot map {paint.shader.name} to URP Complex Lit. Keeping original paint.", this);
                    return;
                }
                paintMapping = new Material(shader) { name = "Trial glTF body mapping", hideFlags = HideFlags.DontSave };
                var tint = paint.GetColor(paint.HasColor("baseColorFactor") ? "baseColorFactor" : "_BaseColor");
                paintMapping.SetColor("_BaseColor", tint);
                float metal = paint.HasFloat("metallicFactor") ? paint.GetFloat("metallicFactor") :
                              paint.HasFloat("_Metallic") ? paint.GetFloat("_Metallic") : .08f;
                float smooth = paint.HasFloat("roughnessFactor") ? 1f-paint.GetFloat("roughnessFactor") :
                               paint.HasFloat("_Smoothness") ? paint.GetFloat("_Smoothness") : .83f;
                paintMapping.SetFloat("_Metallic", Mathf.Clamp01(metal));
                paintMapping.SetFloat("_Smoothness", Mathf.Clamp01(smooth));
                paintMapping.SetFloat("_Cull", (float)CullMode.Off);
                surfaces.coatTemplate = paintMapping;
            }
            surfaces.paintSource = paint;
            surfaces.paintRenderers = panels.ToArray();
        }

        void OnDestroy()
        {
            if (paintMapping) Destroy(paintMapping);
        }
    }
}
