using UnityEditor;
using UnityEngine;

namespace DeadSix.Editing
{
    /// <summary>How the game's own pictures and sounds are imported. Told by their names, so new ones come out right by themselves.</summary>
    class ImportRules : AssetPostprocessor
    {
        // raise this after changing a rule, and Unity imports everything again
        public override uint GetVersion() => 5;

        bool Ours => assetPath.StartsWith("Assets/Resources/") || assetPath.StartsWith("Assets/Range/") || assetPath.StartsWith("Assets/Downtown/");

        void OnPreprocessTexture()
        {
            if (!Ours)
                return;
            var t = (TextureImporter)assetImporter;
            var name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            // Unity stores a "normal map" with its numbers in other places. Its own material (Range/Surfaces) knows about that, but
            // glTFast's, which every model has, reads them as they are in the file: everything would be lit from the side
            var bumps = name.EndsWith("_normal") || name.EndsWith("_nor_gl");
            t.textureType = bumps && assetPath.StartsWith("Assets/Range/") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            // roughness, metal and bumps are numbers, not colors
            t.sRGBTexture = !(bumps || name.EndsWith("_orm") || name.EndsWith("_rough") || name.EndsWith("_detail") || name.EndsWith("_edge") || name == "patches");
            // the usual settings, said out loud: a .meta file without them would make all of these zero
            t.textureShape = TextureImporterShape.Texture2D;
            t.filterMode = FilterMode.Trilinear;
            t.wrapMode = name.StartsWith("everest_") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;     // pictures side by side
            // the usual kind of compression makes steps in a soft haze over the whole screen
            t.textureCompression = bumps || name == "blood_edges" || name.StartsWith("everest_") ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Compressed;
            t.alphaSource = TextureImporterAlphaSource.FromInput;
            t.npotScale = TextureImporterNPOTScale.ToNearest;
            t.mipmapEnabled = true;
            t.anisoLevel = 4;
            t.maxTextureSize = 4096;
            // what's printed in the casino is read from close by: cards, chips, the cloths and the wheel's numbers. The usual compression
            // frays the edges of letters, and squeezing a cloth into a power of two blurs it
            if (name is "hub_cards" or "hub_chips" or "hub_roulette" or "hub_blackjack" or "hub_poker" or "hub_wheel")
            {
                t.textureCompression = TextureImporterCompression.CompressedHQ;
                t.npotScale = TextureImporterNPOTScale.ToLarger;
                t.anisoLevel = 16;
                t.ignoreMipmapLimit = true;                 // never halved, whatever the look in the settings
            }
        }

        void OnPreprocessAudio()
        {
            if (!Ours)
                return;
            var a = (AudioImporter)assetImporter;
            var s = a.defaultSampleSettings;
            s.loadType = AudioClipLoadType.DecompressOnLoad;        // ready to play the moment it's needed
            s.preloadAudioData = true;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 1f;
            a.defaultSampleSettings = s;
        }
    }
}
