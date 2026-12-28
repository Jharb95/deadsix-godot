using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace DeadSixGraphics
{
    /// <summary>A world-aligned patch of ground mist for one driving camera.</summary>
    [DisallowMultipleComponent]
    public sealed class TrialMist : MonoBehaviour
    {
        [Tooltip("The perspective Base camera used while driving. Leave blank to skip the pass.")]
        public Camera source;
        [Tooltip("World-space center of the mist, in metres.")]
        public Vector3 center = new Vector3(0f, 1.5f, 0f);
        [Tooltip("Full dimensions in world metres. Place the lower face at road height.")]
        public Vector3 size = new Vector3(80f, 3f, 110f);
        [Range(0f, .08f)] public float density = .018f;
        public Color tint = new Color(.63f, .70f, .76f);
        [Range(0f, 1f)] public float sunlight = .38f;
        [Range(4, 16)] public int steps = 8;

        Material mist;
        MistPass pass;
        readonly Plane[] frustum = new Plane[6];

        sealed class MistPass : ScriptableRenderPass
        {
            public Camera view;
            public Material material;

            sealed class PassData
            {
                public Material material;
            }

            public MistPass()
            {
                renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                var cameraData = frameData.Get<UniversalCameraData>();
                if (cameraData.camera != view || !material) return;
                var resources = frameData.Get<UniversalResourceData>();
                if (!resources.cameraDepthTexture.IsValid()) return;

                using (var builder = graph.AddRasterRenderPass<PassData>("Dead Six ground mist", out var payload))
                {
                    payload.material = material;
                    builder.UseTexture(resources.cameraDepthTexture, AccessFlags.Read);
                    if (resources.mainShadowsTexture.IsValid())
                        builder.UseTexture(resources.mainShadowsTexture, AccessFlags.Read);
                    // Fixed-function premultiplied blending preserves the
                    // existing opaque color. No extra camera-color copy.
                    builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                    builder.SetRenderFunc(static (PassData data, RasterGraphContext ctx) =>
                    {
                        ctx.cmd.DrawProcedural(Matrix4x4.identity, data.material, 0, MeshTopology.Triangles, 3, 1);
                    });
                }
            }
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Begin;

        void Begin(ScriptableRenderContext context, Camera camera)
        {
            // Restrict this pass to the selected Base camera. Never fall
            // back to Camera.main, which could be a gun or menu camera.
            if (!source || camera != source || source.orthographic ||
                source.cameraType != CameraType.Game || source.stereoEnabled ||
                density <= 0f || Mathf.Min(size.x, Mathf.Min(size.y, size.z)) <= 0f)
                return;
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset) ||
                !source.TryGetComponent<UniversalAdditionalCameraData>(out var data) ||
                data.renderType != CameraRenderType.Base || data.scriptableRenderer == null)
                return;
            GeometryUtility.CalculateFrustumPlanes(camera, frustum);
            if (!GeometryUtility.TestPlanesAABB(frustum, new Bounds(center, size))) return;

            if (!mist)
            {
                var shader = Resources.Load<Shader>("DSG/Mist");
                if (!shader || !shader.isSupported)
                {
                    Debug.LogWarning("TrialMist needs the DSG/Mist shader and URP desktop support.", this);
                    enabled = false;
                    return;
                }
                mist = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                pass = new MistPass { material = mist };
            }

            mist.SetVector("_BoxCenter", center);
            mist.SetVector("_HalfSize", size * .5f);
            mist.SetVector("_March", new Vector4(density, sunlight, Mathf.Clamp(steps, 4, 16), 0));
            mist.SetColor("_MistTint", tint);
            pass.view = source;
            data.scriptableRenderer.EnqueuePass(pass);
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Begin;
            if (mist) Destroy(mist);
            mist = null;
            pass = null;
        }
    }
}
