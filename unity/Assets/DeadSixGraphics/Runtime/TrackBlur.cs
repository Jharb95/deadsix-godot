using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace DeadSixGraphics
{
    // Translational exposure from the car's velocity. The driver can pan
    // freely while parked without blurring the screen.
    [DisallowMultipleComponent]
    public sealed class TrackBlur : MonoBehaviour
    {
        public Camera source;
        public Transform vehicle;
        [Range(0f, 1f)] public float strength = .72f;
        [Range(2f, 18f)] public float maxPixels = 12f;

        Transform tracked;
        Rigidbody body;
        Material material;
        BlurPass pass;

        sealed class BlurPass : ScriptableRenderPass
        {
            public Material material;
            public Camera view;

            sealed class Data
            {
                public Material material;
                public TextureHandle color;
            }

            public BlurPass()
            {
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
                requiresIntermediateTexture = true;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                var camera = frameData.Get<UniversalCameraData>();
                var resources = frameData.Get<UniversalResourceData>();
                if (!material || camera.camera != view || resources.isActiveTargetBackBuffer ||
                    !resources.cameraDepthTexture.IsValid()) return;
                var color = resources.activeColorTexture;
                var desc = graph.GetTextureDesc(color);
                desc.name = "Track exposure";
                desc.clearBuffer = false;
                desc.msaaSamples = MSAASamples.None;
                var output = graph.CreateTexture(desc);
                using (var builder = graph.AddRasterRenderPass<Data>("Track speed blur", out var payload))
                {
                    payload.material = material;
                    payload.color = color;
                    builder.UseTexture(color, AccessFlags.Read);
                    builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                    builder.SetRenderAttachment(output, 0, AccessFlags.Write);
                    builder.SetRenderFunc(static (Data data, RasterGraphContext ctx) =>
                        Blitter.BlitTexture(ctx.cmd, data.color, new Vector4(1,1,0,0), data.material, 0));
                }
                // Stacked cameras must keep the shared persistent color target.
                if (camera.resolveFinalTarget) resources.cameraColor = output;
                else graph.AddBlitPass(output, color, Vector2.one, Vector2.zero, passName:"Track stack resolve");
            }
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Begin;

        void Begin(ScriptableRenderContext context, Camera camera)
        {
            if (!source || camera != source || !vehicle || strength <= 0 || Time.timeScale <= 0 ||
                camera.cameraType != CameraType.Game || camera.stereoEnabled || camera.orthographic) return;
            if (tracked != vehicle)
            {
                tracked = vehicle;
                body = vehicle.GetComponentInParent<Rigidbody>();
            }
            if (!body || body.isKinematic) return;
            Vector3 velocity = body.linearVelocity;
            if (velocity.sqrMagnitude <= 49f) return;
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset) ||
                !source.TryGetComponent<UniversalAdditionalCameraData>(out var data) ||
                data.renderType != CameraRenderType.Base || data.scriptableRenderer == null) return;
            if (!material)
            {
                var shader = Resources.Load<Shader>("DSG/Speed");
                if (!shader || !shader.isSupported)
                {
                    Debug.LogWarning("TrackBlur requires the DSG/Speed shader.", this);
                    enabled = false;
                    return;
                }
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                pass = new BlurPass { material = material };
            }
            float exposure = strength * Mathf.InverseLerp(7, 24, velocity.magnitude) / 60f;
            Vector3 travel = velocity * exposure;
            material.SetVector("_Travel", new Vector4(travel.x, travel.y, travel.z, maxPixels));
            material.SetMatrix("_CarSpace", vehicle.worldToLocalMatrix);
            pass.view = source;
            data.scriptableRenderer.EnqueuePass(pass);
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Begin;
            if (material) Destroy(material);
            material = null;
            pass = null;
            tracked = null;
            body = null;
        }
    }
}
