// The few things the game uses from Unity's render pipeline package, so check.py can compile without it.
using System.Collections.Generic;

namespace UnityEngine.Rendering
{
    public class VolumeParameter { }
    public class VolumeComponent : ScriptableObject { public bool active; public System.Collections.ObjectModel.ReadOnlyCollection<VolumeParameter> parameters => null; }
    public class VolumeParameter<T> : VolumeParameter { public T value { get; set; } public bool overrideState { get; set; } public void Override(T x) { } }
    public class FloatParameter : VolumeParameter<float> { }
    public class MinFloatParameter : FloatParameter { }
    public class ClampedFloatParameter : FloatParameter { }
    public class ColorParameter : VolumeParameter<Color> { }
    public class BoolParameter : VolumeParameter<bool> { }

    public class VolumeProfile : ScriptableObject
    {
        public List<VolumeComponent> components = new List<VolumeComponent>();
        public T Add<T>(bool overrides = false) where T : VolumeComponent => null;
        public bool TryGet<T>(out T component) where T : VolumeComponent { component = null; return false; }
    }

    public class Volume : MonoBehaviour
    {
        public bool isGlobal { get; set; }
        public float priority;
        public float weight;
        public VolumeProfile sharedProfile;
        public VolumeProfile profile { get; set; }
    }

    public enum MSAASamples { None = 1, MSAA2x = 2, MSAA4x = 4, MSAA8x = 8 }

    public class ContextItem { }
    public class ContextContainer { public T Get<T>() where T : ContextItem, new() => null; }

    public static class Blitter
    {
        public static void BlitTexture(RasterCommandBuffer cmd, RTHandle source, Vector4 scaleBias, Material material, int pass) { }
    }
    public class RTHandle { }
    public class RasterCommandBuffer
    {
        public void DrawProcedural(Matrix4x4 matrix, Material material, int shaderPass, MeshTopology topology, int vertexCount, int instanceCount = 1, MaterialPropertyBlock properties = null) { }
    }
}

namespace UnityEngine.Rendering.RenderGraphModule
{
    public enum AccessFlags { None = 0, Read = 1, Write = 2, ReadWrite = 3 }
    public struct TextureHandle
    {
        public bool IsValid() => false;
        public static implicit operator RTHandle(TextureHandle texture) => null;
    }
    public struct TextureDesc { public string name; public bool clearBuffer; public MSAASamples msaaSamples; }
    public class RasterGraphContext { public RasterCommandBuffer cmd; }
    public delegate void BaseRenderFunc<PassData, ContextType>(PassData data, ContextType renderGraphContext) where PassData : class, new();
    public interface IRasterRenderGraphBuilder : System.IDisposable
    {
        void UseTexture(in TextureHandle input, AccessFlags flags = AccessFlags.Read);
        void SetRenderAttachment(TextureHandle tex, int index, AccessFlags flags = AccessFlags.Write);
        void SetRenderFunc<PassData>(BaseRenderFunc<PassData, RasterGraphContext> renderFunc) where PassData : class, new();
    }
    public class RenderGraph
    {
        public TextureDesc GetTextureDesc(in TextureHandle texture) => default;
        public TextureHandle CreateTexture(in TextureDesc desc) => default;
        public IRasterRenderGraphBuilder AddRasterRenderPass<PassData>(string passName, out PassData passData) where PassData : class, new() { passData = null; return null; }
    }
}

namespace UnityEngine.Rendering.RenderGraphModule.Util
{
    public static class RenderGraphUtils
    {
        public static void AddBlitPass(this RenderGraph graph, TextureHandle source, TextureHandle destination, Vector2 scale, Vector2 offset, string passName = "Blit Pass Utility") { }
    }
}

namespace UnityEngine.Rendering.Universal
{
    public enum CameraRenderType { Base, Overlay }

    public enum SoftShadowQuality { UsePipelineSettings, Low, Medium, High }
    public class UniversalAdditionalLightData : MonoBehaviour { public SoftShadowQuality softShadowQuality { get; set; } }
    public enum AntialiasingMode { None, FastApproximateAntialiasing, SubpixelMorphologicalAntiAliasing, TemporalAntiAliasing }
    public enum AntialiasingQuality { Low, Medium, High }
    public enum CameraOverrideOption { Off, On, UsePipelineSettings }
    public enum TonemappingMode { None, Neutral, ACES }
    public class Tonemapping : VolumeComponent { public VolumeParameter<TonemappingMode> mode; }
    public class Bloom : VolumeComponent { public MinFloatParameter threshold; public MinFloatParameter intensity; public ClampedFloatParameter scatter; public ColorParameter tint; public BoolParameter highQualityFiltering; }
    public class ColorAdjustments : VolumeComponent { public FloatParameter postExposure; public ClampedFloatParameter contrast; public ColorParameter colorFilter; public ClampedFloatParameter hueShift; public ClampedFloatParameter saturation; }
    public enum ScreenSpaceAmbientOcclusionNoiseMethod { BlueNoise = 0, InterleavedGradient = 1 }
    public sealed class ScreenSpaceAmbientOcclusionNoiseMethodParameter : VolumeParameter<ScreenSpaceAmbientOcclusionNoiseMethod> { }
    public sealed class ScreenSpaceAmbientOcclusionVolumeOverride : VolumeComponent { }
    public enum RenderPassEvent { BeforeRenderingTransparents = 450, BeforeRenderingPostProcessing = 550 }
    public enum ScriptableRenderPassInput { None = 0, Depth = 1, Normal = 2, Color = 4, Motion = 8 }
    public abstract class ScriptableRenderPass
    {
        public RenderPassEvent renderPassEvent { get; set; }
        public bool requiresIntermediateTexture { get; set; }
        public void ConfigureInput(ScriptableRenderPassInput passInput) { }
        public virtual void RecordRenderGraph(RenderGraphModule.RenderGraph renderGraph, ContextContainer frameData) { }
    }
    public class ScriptableRenderer { public void EnqueuePass(ScriptableRenderPass pass) { } }
    public class UniversalCameraData : ContextItem { public Camera camera; public bool resolveFinalTarget; }
    public class UniversalResourceData : ContextItem
    {
        public bool isActiveTargetBackBuffer => false;
        public RenderGraphModule.TextureHandle activeColorTexture => default;
        public RenderGraphModule.TextureHandle cameraColor { get; set; }
        public RenderGraphModule.TextureHandle cameraDepthTexture { get; set; }
        public RenderGraphModule.TextureHandle mainShadowsTexture { get; set; }
    }
    public class UniversalRenderPipeline : RenderPipeline
    {
        public class SingleCameraRequest { public RenderTexture destination; public int mipLevel; public CubemapFace face; public int slice; }
        protected override void Render(ScriptableRenderContext context, Camera[] cameras) { }
    }

    public class UniversalAdditionalCameraData : MonoBehaviour
    {
        public bool renderPostProcessing { get; set; }
        public CameraRenderType renderType { get; set; }
        public List<Camera> cameraStack => null;
        public void SetRenderer(int index) { }
        public ScriptableRenderer scriptableRenderer => null;
        public AntialiasingMode antialiasing { get; set; }
        public AntialiasingQuality antialiasingQuality { get; set; }
        public CameraOverrideOption requiresDepthOption { get; set; }
        public CameraOverrideOption requiresColorOption { get; set; }
        public bool renderShadows { get; set; }
        public bool allowXRRendering { get; set; }
        public LayerMask volumeLayerMask { get; set; }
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
