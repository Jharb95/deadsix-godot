using UnityEditor;
using UnityEngine;

namespace DeadSix.Editing
{
    /// <summary>How the game's own pictures and sounds are imported. Told by their names, so new ones come out right by themselves.</summary>
    class ImportRules : AssetPostprocessor
    {
        // raise this after changing a rule, and Unity imports everything again
        public override uint GetVersion() => 2;

        bool Ours => assetPath.StartsWith("Assets/Resources/") || assetPath.StartsWith("Assets/Range/") || assetPath.StartsWith("Assets/Downtown/");

        void OnPreprocessTexture()
        {
            if (!Ours)
                return;
            var t = (TextureImporter)assetImporter;
            var name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            if (name.EndsWith("_normal") || name.EndsWith("_nor_gl"))
                t.textureType = TextureImporterType.NormalMap;
            else if (name.EndsWith("_orm") || name.EndsWith("_rough"))
                t.sRGBTexture = false;          // roughness and metal are numbers, not colors
            t.mipmapEnabled = true;
            t.anisoLevel = 4;
            t.maxTextureSize = 2048;
        }

        void OnPreprocessAudio()
        {
            if (!Ours)
                return;
            var a = (AudioImporter)assetImporter;
            var s = a.defaultSampleSettings;
            s.loadType = AudioClipLoadType.DecompressOnLoad;        // ready to play the moment it's needed
            s.preloadAudioData = true;
            a.defaultSampleSettings = s;
        }
    }
}
