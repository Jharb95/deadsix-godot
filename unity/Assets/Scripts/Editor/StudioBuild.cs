using UnityEngine;
using UnityEditor;
using UnityEditor.Build.Reporting;
using System;
using System.Linq;
using System.IO;

namespace DeadSix.Editing
{
    public static class StudioBuild
    {
        public static void Scenes()
        {
            if (PlayerSettings.productName!="Dead Six Redline") throw new InvalidOperationException("Use full local copy.");
            void Add(string path, Action build)
            {
                if (!File.Exists(path)) { Debug.Log("DSTRIAL preparing "+path); build(); }
                if (!File.Exists(path)) throw new InvalidOperationException("Missing scene "+path);
            }
            Add(RangeBuilder.ScenePath,RangeBuilder.Build);
            Add(DowntownBuilder.ScenePath,DowntownBuilder.Build);
            Add(CityBuilder.ScenePath,CityBuilder.Build);
            Add(HomeBuilder.ScenePath,HomeBuilder.Build);
            Add(HubBuilder.ScenePath,HubBuilder.Build);
            Add(MenuBuilder.ScenePath,MenuBuilder.Build);
            Pieces.AllScenes();
            SmoothSettings.Apply();
            const string coat="Assets/DeadSixGraphics/Resources/DSG/Coat.mat";
            if (!AssetDatabase.LoadAssetAtPath<Material>(coat))
            {
                var m=new Material(Shader.Find("Universal Render Pipeline/Complex Lit"));
                m.SetFloat("_ClearCoat",1);
                m.SetFloat("_ClearCoatMask",.85f);
                m.SetFloat("_ClearCoatSmoothness",.94f);
                m.EnableKeyword("_CLEARCOAT");
                AssetDatabase.CreateAsset(m,coat);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("DSTRIAL six scenes ready");
        }

        public static void Make()
        {
            Scenes();
            bool qa = Environment.GetCommandLineArgs().Contains("-studioCheck");
            PlayerSettings.resizableWindow=true;
            PlayerSettings.allowFullscreenSwitch=true;
            PlayerSettings.defaultIsNativeResolution=true;
            PlayerSettings.fullScreenMode=FullScreenMode.FullScreenWindow;
            var scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray();
            if(scenes.Length!=6 || scenes[0]!=MenuBuilder.ScenePath) throw new InvalidOperationException("Check build list");
            string product=PlayerSettings.productName;
            try
            {
                if (qa) PlayerSettings.productName="Dead Six Redline Checks";
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                    scenes=scenes,target=BuildTarget.StandaloneWindows64,targetGroup=BuildTargetGroup.Standalone,
                    locationPathName=Path.GetFullPath(qa?"Build/VerifyRed/StudioCheck.exe":"Build/Redline/DeadSixRedline.exe"),
                    extraScriptingDefines=qa?new[]{"DS_STUDIO_CHECK"}:Array.Empty<string>()
                });
                foreach(var msg in report.steps.SelectMany(s=>s.messages).Where(m=>m.type==LogType.Warning).Select(m=>m.content).Distinct()) Debug.Log("STUDIO NOTE "+msg);
                var s=report.summary;
                Debug.Log($"DSTRIAL build {s.result} {s.totalErrors} errors, {s.totalWarnings} warnings, {s.totalSize} bytes");
                if(s.result!=BuildResult.Succeeded) throw new InvalidOperationException(s.result.ToString());
            }
            finally {PlayerSettings.productName=product;}
        }
    }
}
