using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DeadSixGraphics
{
    // A temporary URP volume for one driving camera. No asset, existing
    // profile, renderer feature, quality level or project setting is edited.
    [DisallowMultipleComponent]
    public sealed class DrivingLook : MonoBehaviour
    {
        public Camera source;
        [Header("Driving camera")]
        public bool aces = true;
        public bool bloom = true;
        [Range(0,1)] public float glow = .32f;
        public Light sun;
        public bool moonlit;
        public float exposure=.3f;
        public bool warmSun = true;
        [Range(5,60)] public float elevation = 14;

        Volume volume;
        VolumeProfile profile;
        Tonemapping tone;
        Bloom halo;
        Light changedLight;
        LightShadows previousShadows;
        Color previousColor;
        Quaternion previousRotation;
        float previousIntensity;
        Camera view;
        UniversalAdditionalCameraData data;
        bool previousPost, city;
        AntialiasingMode oldAA;
        AntialiasingQuality oldQuality;
        UniversalAdditionalLightData sunData;
        SoftShadowQuality oldShadows;
        static readonly Color Warm = new Color(1,.875f,.735f);

        void OnEnable()
        {
            if (!Application.isPlaying) return;
            if (!source || !source.TryGetComponent(out data) || data.renderType != CameraRenderType.Base ||
                !(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset))
            {
                Debug.LogWarning("Assign a URP Base camera with Additional Camera Data, then enable Driving Look.",this);
                enabled = false;
                return;
            }
            view = source;
            previousPost = data.renderPostProcessing;
            data.renderPostProcessing = true;
            city = view.gameObject.scene.name == "City";
            if (city)
            {
                // Edge smoothing without history or projection jitter on the
                // stacked player and weapon cameras. Preserve custom AA.
                oldAA = data.antialiasing;
                oldQuality = data.antialiasingQuality;
                if (oldAA == AntialiasingMode.None)
                {
                    data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                    data.antialiasingQuality = AntialiasingQuality.High;
                }
            }
            int mask = data.volumeLayerMask.value;
            int layer = 0;
            while (layer < 32 && ((1 << layer) & mask) == 0) layer++;
            if (layer < 32)
            {
                var helper = new GameObject("Driving trial volume") { hideFlags = HideFlags.HideAndDontSave, layer = layer };
                helper.transform.SetParent(transform,false);
                volume = helper.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = 1000;
                volume.weight = 0;
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.hideFlags = HideFlags.HideAndDontSave;
                tone = profile.Add<Tonemapping>();
                tone.mode.Override(TonemappingMode.ACES);
                halo = profile.Add<Bloom>();
                halo.threshold.Override(.95f);
                var contrast = profile.Add<ColorAdjustments>();
                contrast.postExposure.Override(exposure);
                contrast.contrast.Override(-6f);
                halo.scatter.Override(.52f);
                if (city)
                {
                    // Only override the sampling pattern. Retain the project's
                    // occlusion quality and intensity settings.
                    var ao = profile.Add<ScreenSpaceAmbientOcclusionVolumeOverride>(false);
                    foreach (var parameter in ao.parameters)
                        if (parameter is ScreenSpaceAmbientOcclusionNoiseMethodParameter noise)
                            noise.Override(ScreenSpaceAmbientOcclusionNoiseMethod.InterleavedGradient);
                }
                volume.sharedProfile = profile;
                ApplyEffects();
                RenderPipelineManager.beginCameraRendering += BeforeCamera;
                RenderPipelineManager.endCameraRendering += AfterCamera;
            }
            else Debug.LogWarning("Driving camera has an empty volume mask. Skipping the trial volume.",this);

            if (warmSun && sun && sun.type == LightType.Directional)
            {
                changedLight = sun;
                previousShadows = sun.shadows;
                previousColor = sun.color;
                previousRotation = sun.transform.rotation;
                sun.transform.rotation = Quaternion.Euler(elevation,sun.transform.eulerAngles.y,0);
                previousIntensity = sun.intensity;
                sun.intensity = Mathf.Max(.59f, sun.intensity);
                sun.color = moonlit?new Color(.66f,.79f,1f):Warm;
                sun.shadows = LightShadows.Soft;
                if (city && sun.TryGetComponent(out sunData))
                {
                    oldShadows = sunData.softShadowQuality;
                    sunData.softShadowQuality = SoftShadowQuality.High;
                }
            }
        }

        void ApplyEffects()
        {
            tone.active = aces;
            halo.active = bloom;
            halo.intensity.Override(glow);
        }

        void BeforeCamera(ScriptableRenderContext context, Camera camera)
        {
            if (volume) volume.weight = camera == view ? 1 : 0;
        }
        void AfterCamera(ScriptableRenderContext context, Camera camera)
        {
            if (volume) volume.weight = 0;
        }
        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            RenderPipelineManager.endCameraRendering -= AfterCamera;
            if (data) data.renderPostProcessing = previousPost;
            if (city && data)
            {
                data.antialiasing = oldAA;
                data.antialiasingQuality = oldQuality;
            }
            if (sunData) sunData.softShadowQuality = oldShadows;
            sunData = null;
            if (volume) { volume.weight=0; volume.enabled=false; Destroy(volume.gameObject); }
            if (profile)
            {
                foreach (var part in profile.components) if (part) Destroy(part);
                profile.components.Clear();
                Destroy(profile);
            }
            if (changedLight)
            {
                changedLight.transform.rotation = previousRotation;
                changedLight.color = previousColor;
                changedLight.intensity = previousIntensity;
                changedLight.shadows = previousShadows;
            }
            volume = null;
            profile = null;
            data = null;
            changedLight = null;
        }
    }
}
