using System;
using System.IO;
using DeadSix.Editing;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DeadSixGraphics
{
    [InitializeOnLoad]
    public static class TrackMenu
    {
        const string Pending = "DSG.PreviewStart";
        const string Label = "Dead Six/Graphics trial/Drive the garage circuit";
        static TrackMenu()
        {
            EditorApplication.playModeStateChanged += change =>
            {
                if (change == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Pending,false))
                {
                    SessionState.EraseBool(Pending);
                    TrackTrial.Begin();
                }
                if (change == PlayModeStateChange.EnteredEditMode) SessionState.EraseBool(Pending);
            };
        }

        static bool Sandbox => PlayerSettings.companyName == TrackTrial.Company && PlayerSettings.productName == TrackTrial.Product;

        [MenuItem(Label,true)]
        static bool Available() => Sandbox && !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem(Label)]
        public static void StartPreview()
        {
            if (!Available()) throw new InvalidOperationException("Use the dedicated track preview copy.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (EditorSceneManager.playModeStartScene)
                throw new InvalidOperationException("Clear the Play Mode start scene in this preview copy first.");
            EditorSceneManager.OpenScene(HomeBuilder.ScenePath);
            SessionState.SetBool(Pending,true);
            EditorApplication.EnterPlaymode();
        }

        // Deliberately separate from the normal game build. Only the local
        // sandbox can generate the Home-only executable and shader variants.
        public static void BuildLocal()
        {
            if (!Sandbox) throw new InvalidOperationException("Requires the isolated preview project.");
            PlayerSettings.resizableWindow = true;
            PlayerSettings.allowFullscreenSwitch = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;
            const string path = "Assets/DeadSixGraphics/Resources/DSG/Coat.mat";
            if (!AssetDatabase.LoadAssetAtPath<Material>(path))
            {
                var coat = new Material(Shader.Find("Universal Render Pipeline/Complex Lit"));
                coat.SetFloat("_ClearCoat",1);
                coat.SetFloat("_ClearCoatMask",.85f);
                coat.SetFloat("_ClearCoatSmoothness",.94f);
                coat.EnableKeyword("_CLEARCOAT");
                AssetDatabase.CreateAsset(coat,path);
                AssetDatabase.SaveAssets();
            }
            bool qa = Array.IndexOf(Environment.GetCommandLineArgs(), "-dsDisplayCheck") >= 0;
            var destination = Path.GetFullPath(qa ? "Build/DisplayCheck/DisplayCheck.exe" : "Build/DeadSixTrack/DeadSixTrack.exe");
            var product = PlayerSettings.productName;
            BuildReport report;
            try
            {
                if (qa) PlayerSettings.productName = "Dead Six Display Check";
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = new[] {HomeBuilder.ScenePath},
                    locationPathName = destination, target = BuildTarget.StandaloneWindows64,
                    targetGroup = BuildTargetGroup.Standalone,
                    extraScriptingDefines = qa ? new[] {"DEAD_SIX_TRACK_PREVIEW","DEAD_SIX_DISPLAY_QA"} : new[] {"DEAD_SIX_TRACK_PREVIEW"}
                });
            }
            finally
            {
                if (qa) PlayerSettings.productName = product;
            }
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (var step in report.steps)
                foreach (var msg in step.messages)
                    if (msg.type == LogType.Warning && seen.Add(msg.content))
                        Debug.Log("TRACK BUILD NOTE " + msg.content);
            var s = report.summary;
            Debug.Log($"DSTRIAL build {s.result}, {s.totalErrors} errors, {s.totalWarnings} warnings, {s.totalSize} bytes");
            if (s.result != BuildResult.Succeeded) throw new InvalidOperationException(s.result.ToString());
        }
    }
}
