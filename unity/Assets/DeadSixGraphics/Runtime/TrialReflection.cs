using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DeadSixGraphics
{
    // One horizontal plane per driving camera. Submit before SRP starts
    // rendering the frame so the request never nests inside another render.
    [DisallowMultipleComponent, DefaultExecutionOrder(10000)]
    public sealed class TrialReflection : MonoBehaviour
    {
        public Camera source;
        public float planeHeight;
        [Tooltip("Include scenery and vehicles. Exclude roads, UI, weapons and effects where layers allow.")]
        public LayerMask reflectionLayers = ~(1 << 5);
        [Range(0, 1)] public float strength = .55f;
        [Range(128, 1024)] public int maxWidth = 640;
        [Range(1, 60)] public int maxUpdatesPerSecond = 30;
        [Range(.005f, .2f)] public float clipOffset = .04f;

        static readonly int Image = Shader.PropertyToID("_DSGReflection");
        static readonly int VP = Shader.PropertyToID("_DSGReflectionVP");
        static readonly int Strength = Shader.PropertyToID("_DSGReflectionStrength");
        readonly UniversalRenderPipeline.SingleCameraRequest request = new UniversalRenderPipeline.SingleCameraRequest();
        Camera mirror, capturedFor, bound;
        RenderTexture target;
        Matrix4x4 projection, previousVP;
        Texture previousTexture;
        float previousStrength;
        double nextCapture;
        bool capturing;

        void OnEnable()
        {
            nextCapture = 0;
            RenderPipelineManager.beginCameraRendering += BeginCamera;
            RenderPipelineManager.endCameraRendering += EndCamera;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeginCamera;
            RenderPipelineManager.endCameraRendering -= EndCamera;
            Restore();
            if (mirror)
            {
                mirror.targetTexture = null;
                Destroy(mirror.gameObject);
                mirror = null;
            }
            ReleaseTexture();
        }

        void ReleaseTexture()
        {
            capturedFor = null;
            request.destination = null;
            if (!target) return;
            target.Release();
            Destroy(target);
            target = null;
        }

        bool CanCapture()
        {
            if (!source || source == mirror || !source.isActiveAndEnabled || source.stereoEnabled ||
                source.cameraType != CameraType.Game || strength <= 0 || reflectionLayers.value == 0 ||
                source.transform.position.y <= planeHeight + clipOffset ||
                !(RenderPipelineManager.currentPipeline is UniversalRenderPipeline)) return false;
            return !source.TryGetComponent<UniversalAdditionalCameraData>(out var data) ||
                   data.renderType == CameraRenderType.Base;
        }

        void LateUpdate()
        {
            if (capturing) return;
            if (!CanCapture()) { capturedFor = null; return; }
            if (capturedFor == source && target && target.IsCreated() &&
                Time.unscaledTimeAsDouble < nextCapture) return;

            capturing = true;
            capturedFor = null;
            try
            {
                if (!mirror)
                {
                    var go = new GameObject("Dead Six wet road reflection") { hideFlags = HideFlags.HideAndDontSave };
                    mirror = go.AddComponent<Camera>();
                    mirror.enabled = false;
                    var data = mirror.GetUniversalAdditionalCameraData();
                    data.renderType = CameraRenderType.Base;
                    data.renderPostProcessing = false;
                    data.renderShadows = false;
                    data.allowXRRendering = false;
                    data.requiresDepthOption = CameraOverrideOption.Off;
                    data.requiresColorOption = CameraOverrideOption.Off;
                }
                int width = Mathf.Clamp(source.pixelWidth / 2, 64, Mathf.Clamp(maxWidth, 128, 1024));
                int height = Mathf.Clamp(Mathf.RoundToInt(width / Mathf.Max(.01f, source.aspect)), 32, 1024);
                if (!target || !target.IsCreated() || target.width != width || target.height != height)
                {
                    ReleaseTexture();
                    var format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)
                        ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32;
                    target = new RenderTexture(width, height, 24, format)
                    {
                        name = "Dead Six road reflection",
                        hideFlags = HideFlags.HideAndDontSave,
                        useMipMap = true, autoGenerateMips = false,
                        filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp
                    };
                    if (!target.Create()) throw new System.InvalidOperationException("Cannot allocate reflection texture.");
                    request.destination = target;
                }

                // Reflect the eye and forward direction. Negating reflected up
                // gives a proper rotation, keeping backface culling unchanged.
                // Projecting the plane through this same camera accounts for
                // the reversal without ever changing GL.invertCulling.
                Transform eye = source.transform;
                Vector3 pos = eye.position;
                pos.y = 2 * planeHeight - pos.y;
                Vector3 up = Vector3.up;
                mirror.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(
                    Vector3.Reflect(eye.forward, up), -Vector3.Reflect(eye.up, up)));
                mirror.clearFlags = source.clearFlags == CameraClearFlags.Skybox
                    ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
                mirror.backgroundColor = source.backgroundColor;
                mirror.cullingMask = source.cullingMask & reflectionLayers.value;
                mirror.allowHDR = source.allowHDR;
                mirror.allowMSAA = false;
                mirror.nearClipPlane = source.nearClipPlane;
                mirror.farClipPlane = source.farClipPlane;
                mirror.orthographic = source.orthographic;
                mirror.orthographicSize = source.orthographicSize;
                mirror.fieldOfView = source.fieldOfView;
                mirror.aspect = source.aspect;
                mirror.projectionMatrix = source.nonJitteredProjectionMatrix;
                Matrix4x4 view = mirror.worldToCameraMatrix;
                Vector3 n = view.MultiplyVector(up);
                Vector3 point = view.MultiplyPoint3x4(up * (planeHeight + Mathf.Max(.005f, clipOffset)));
                mirror.projectionMatrix = mirror.CalculateObliqueMatrix(new Vector4(n.x, n.y, n.z, -Vector3.Dot(n, point)));

                if (!RenderPipeline.SupportsRenderRequest(mirror, request))
                    throw new System.NotSupportedException("URP single-camera requests unavailable.");
                RenderPipeline.SubmitRenderRequest(mirror, request);
                target.GenerateMips();
                var gpu = GL.GetGPUProjectionMatrix(mirror.projectionMatrix, true);
                // Convert raster-space Y to texture-space Y for raw clip.xy / w.
                if (SystemInfo.graphicsUVStartsAtTop) gpu.SetRow(1, -gpu.GetRow(1));
                projection = gpu * view;
                capturedFor = source;
                nextCapture = Time.unscaledTimeAsDouble + 1.0 / Mathf.Clamp(maxUpdatesPerSecond, 1, 60);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("Planar reflection disabled. " + ex.Message, this);
                enabled = false;
            }
            finally { capturing = false; }
        }

        void BeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (capturing || camera != source || camera != capturedFor || !target || !CanCapture()) return;
            previousTexture = Shader.GetGlobalTexture(Image);
            previousVP = Shader.GetGlobalMatrix(VP);
            previousStrength = Shader.GetGlobalFloat(Strength);
            bound = camera;
            Shader.SetGlobalTexture(Image, target);
            Shader.SetGlobalMatrix(VP, projection);
            Shader.SetGlobalFloat(Strength, Mathf.Clamp01(strength));
        }

        void EndCamera(ScriptableRenderContext context, Camera camera)
        {
            if (bound == camera) Restore();
        }

        void Restore()
        {
            if (ReferenceEquals(bound, null)) return;
            Shader.SetGlobalFloat(Strength, previousStrength);
            Shader.SetGlobalTexture(Image, previousTexture);
            Shader.SetGlobalMatrix(VP, previousVP);
            previousTexture = null;
            bound = null;
        }
    }
}
