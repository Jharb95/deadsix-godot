// The few things the game uses from Unity's render pipeline package, so check.py can compile without it.
using System.Collections.Generic;

namespace UnityEngine.Rendering
{
    public class VolumeProfile : ScriptableObject { }

    public class Volume : MonoBehaviour
    {
        public bool isGlobal { get; set; }
        public VolumeProfile sharedProfile;
    }
}

namespace UnityEngine.Rendering.Universal
{
    public enum CameraRenderType { Base, Overlay }

    public class UniversalAdditionalLightData : MonoBehaviour { }

    public class UniversalAdditionalCameraData : MonoBehaviour
    {
        public bool renderPostProcessing { get; set; }
        public CameraRenderType renderType { get; set; }
        public List<Camera> cameraStack => null;
        public void SetRenderer(int index) { }
    }

    public class ScriptableRendererFeature : ScriptableObject { public bool isActive => true; public void SetActive(bool active) { } }
    public class ScreenSpaceAmbientOcclusion : ScriptableRendererFeature { }
    public class ScriptableRendererData : ScriptableObject
    {
        public bool TryGetRendererFeature<T>(out T feature) where T : ScriptableRendererFeature { feature = null; return false; }
    }

    public class UniversalRenderPipelineAsset : RenderPipelineAsset
    {
        public float renderScale { get; set; }
        public float shadowDistance { get; set; }
        public int shadowCascadeCount { get; set; }
        public int msaaSampleCount { get; set; }
        public bool supportsCameraDepthTexture { get; set; }
        public bool supportsCameraOpaqueTexture { get; set; }
        public int mainLightShadowmapResolution { get; set; }
        public System.ReadOnlySpan<ScriptableRendererData> rendererDataList => default;
        protected override RenderPipeline CreatePipeline() => null;
    }

    public static class CameraExtensions
    {
        public static UniversalAdditionalCameraData GetUniversalAdditionalCameraData(this Camera camera) => null;
    }
}
