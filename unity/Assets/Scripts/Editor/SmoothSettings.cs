using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DeadSix.Editing
{
    /// <summary>
    /// Project settings that make every place quicker to draw. Unity changes these files itself when it makes the game, so
    /// they're set from here: that way getting a new version from GitHub never runs into your own copy of them.
    /// </summary>
    [InitializeOnLoad]
    static class SmoothSettings
    {
        static SmoothSettings() => EditorApplication.delayCall += Apply;

        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            PlayerSettings.enableFrameTimingStats = true;       // so the game knows what the graphics card needs, see Smooth.cs
            if (!(GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset p))
                return;
            p.supportsCameraOpaqueTexture = false;              // two copies of the screen that nothing in the game looks at
            p.supportsCameraDepthTexture = false;
            p.msaaSampleCount = 2;                              // smooth edges: 4 costs far more than you see
            p.shadowDistance = Smooth.Shadows;
            p.shadowCascadeCount = 3;
            // the rest has no setting that scripts may use
            var own = new SerializedObject(p);
            if (own.FindProperty("m_SoftShadowQuality") is SerializedProperty soft)
                soft.intValue = 2;                              // medium: 9 looks at the shadow for each pixel and light instead of 16
            if (own.FindProperty("m_UpscalerPriority") is SerializedProperty ways && own.FindProperty("m_ScalingMode") is SerializedProperty mode)
            {
                ways.arraySize = 1;                             // sharpens when fewer pixels are drawn
                ways.GetArrayElementAtIndex(0).FindPropertyRelative("upscalerId").stringValue = "amd.fsr1";
                ways.GetArrayElementAtIndex(0).FindPropertyRelative("upscalerName").stringValue = "FidelityFX Super Resolution 1.0";
                mode.intValue = 1;
            }
            if (own.FindProperty("m_CascadeBorder") is SerializedProperty fade)
                fade.floatValue = 0.25f;                        // far shadows fade out instead of ending at a line
            own.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(p);
            // the soft dark in corners, at half the size: it's blurred anyway
            foreach (var part in AssetDatabase.FindAssets("t:UniversalRendererData").Select(AssetDatabase.GUIDToAssetPath).SelectMany(AssetDatabase.LoadAllAssetsAtPath))
            {
                if (!part)
                    continue;
                var all = new SerializedObject(part);
                if (!(all.FindProperty("m_Settings.Downsample") is SerializedProperty half) || half.boolValue)
                    continue;
                half.boolValue = true;
                all.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(part);
            }
            AssetDatabase.SaveAssetIfDirty(p);
        }
    }
}
