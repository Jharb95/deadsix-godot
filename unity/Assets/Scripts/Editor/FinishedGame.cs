using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DeadSix.Editing
{
    /// <summary>Makes a copy of the game that runs without Unity, for yourself and for friends: the menu Dead Six, Make the game.</summary>
    static class FinishedGame
    {
        const string Folder = "Build/Dead Six";         // next to Assets; Git leaves it alone

        [MenuItem("Dead Six/Make the game (an .exe you can double-click)")]
        static void Make()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            FurnitureEditor.Save();
            AssetDatabase.Refresh();
            Pieces.AllScenes();
            SmoothSettings.Apply();
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.FirstOrDefault() != MenuBuilder.ScenePath)
            {
                Debug.LogError("There is no main menu yet: menu Dead Six, Build the main menu again.");
                return;
            }
            Directory.CreateDirectory(Folder);
            var game = Folder + "/Dead Six.exe";
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes, locationPathName = game, target = BuildTarget.StandaloneWindows64, targetGroup = BuildTargetGroup.Standalone,
            });
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError("The game could not be made. The first red line above this one says why.");
                return;
            }
            Debug.Log("The game is ready: " + Path.GetFullPath(game) + ". To give it to a friend, zip the whole folder it's in.");
            EditorUtility.RevealInFinder(game);
        }
    }
}
