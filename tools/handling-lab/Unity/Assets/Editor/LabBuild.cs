using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DeadSix
{
    public static class LabBuild
    {
        // Preserve the shader variants used by the code-created track and vehicles.
        static void Include(string name,string shader,bool glass=false)
        {
            string path="Assets/Resources/"+name+".mat";
            if(AssetDatabase.LoadAssetAtPath<Material>(path))return;
            var s=Shader.Find(shader);
            if(!s)throw new InvalidOperationException(shader+" missing");
            var mat=new Material(s);
            if(glass)
            {
                mat.SetFloat("_Mode",3f);
                mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.renderQueue=3000;
            }
            if (name=="LabHills" || name=="LabRoad")
            {
                mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                mat.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
                mat.SetFloat("_SpecularHighlights",0f);
                mat.SetFloat("_GlossyReflections",0f);
                if (name=="LabHills")
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor",Color.white);
                    mat.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;
                }
            }
            AssetDatabase.CreateAsset(mat,path);
        }

        [MenuItem("Dead Six/Build Windows Car Lab")]
        public static void BuildWindows()
        {
            if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            Include("LabSurface","Standard");
            Include("LabGlass","Standard",true);
            Include("LabSky","Skybox/Cubemap");
            Include("LabRoad","Standard");
            Include("LabHills","Standard");
            const string scene="Assets/Driving.unity";
            if(!File.Exists(scene))
            {
                var empty=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                if(!EditorSceneManager.SaveScene(empty,scene))throw new Exception("Could not save lab scene");
            }
            AssetDatabase.SaveAssets();
            var options=new BuildPlayerOptions {
                scenes=new[]{scene},
                target=BuildTarget.StandaloneWindows64,
                locationPathName="Build/DeadSixLab.exe",
                options=BuildOptions.CompressWithLz4HC
            };
            var report=BuildPipeline.BuildPlayer(options);
            var summary=report.summary;
            Debug.Log($"LABBUILD {summary.result} {summary.totalSize} bytes, {summary.totalErrors} errors, {summary.totalWarnings} warnings.");
            if(summary.result!=BuildResult.Succeeded)throw new Exception("Windows build failed");
        }
    }
}
