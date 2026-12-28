using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DeadSix
{
    /// <summary>
    /// Keeps the game smooth. When the graphics card can't keep up with Goal, the world is drawn with fewer pixels and
    /// sharpened, and with all of them again as soon as there's time. Words and menus always stay sharp. It also knows
    /// what is slow (F3): the graphics card, or the game's own work.
    /// </summary>
    public class Smooth : MonoBehaviour
    {
        public const float Goal = 90f;                  // frames a second
        const float Least = 0.6f, Step = 0.05f;         // share of the pixels' width and height, and in what steps it changes
        const float Every = 1.5f;                       // seconds between two decisions
        const float Spare = 0.7f;                       // the card has to be this quick, as a share of what's allowed, before it gets more pixels

        public enum Looks { Low, Medium, High }

        /// <summary>
        /// What a frame may cost. None of it needs shaders a finished game doesn't have. Rule from Muzz: no look may make somebody
        /// who hides much easier or harder to see than another does. So the sun's and moon's shadows reach equally far in all of them.
        /// </summary>
        struct Budget
        {
            public int edges, shadowMap, parts;         // how often edges are smoothed; dots across the sun's or moon's shadow, and in how many parts
            public float detail, most;                  // how long near versions of things are kept; the largest share of the pixels
            public bool corners, lampShadows;           // the soft dark in corners; lamps throw shadows too (only at home: none in the city do)
            public int pictures;                        // how often pictures on things are halved, which also saves memory
        }

        static readonly Budget[] budgets =
        {
            new Budget { edges = 1, shadowMap = 1024, parts = 2, detail = 0.7f, most = 0.8f, pictures = 1 },
            new Budget { edges = 2, shadowMap = 2048, parts = 3, detail = 1f, most = 1f, corners = true, lampShadows = true },
            new Budget { edges = 4, shadowMap = 2048, parts = 4, detail = 1.5f, most = 1f, corners = true, lampShadows = true }
        };
        public const float Shadows = 60f;           // metres
        static readonly List<Light> lamps = new List<Light>();      // the ones that throw shadows, unless the look is Low

        static Budget Now => budgets[(int)Prefs.look];

        readonly FrameTiming[] times = new FrameTiming[1];
        float left = Every, card, game, frames;
        int measured;

        /// <summary>Milliseconds for each frame, on average: the graphics card, and the game's own work. 0: not known.</summary>
        public static float Card { get; private set; }
        public static float Game { get; private set; }
        public static float Scale { get; private set; } = 1f;
        /// <summary>This place is always drawn with every pixel: at the casino's tables you read cards and numbers, and it's small enough.</summary>
        public static bool allPixels;

        static UniversalRenderPipelineAsset Pipeline => GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;

        /// <summary>
        /// Doesn't wait for the screen, unless you want that: waiting means never more frames than the screen has (often 60),
        /// and far fewer as soon as one is late. Without it there's still an end, so the card doesn't run hot for nothing.
        /// </summary>
        public static void Begin()
        {
            QualitySettings.vSyncCount = Prefs.waitForScreen ? 1 : 0;
            Application.targetFrameRate = Prefs.waitForScreen ? -1 : Mathf.Max(144, Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value));
            var b = Now;
            QualitySettings.lodBias = b.detail;
            QualitySettings.globalTextureMipmapLimit = b.pictures;
            foreach (var l in lamps)
                if (l)
                    l.shadows = b.lampShadows ? LightShadows.Soft : LightShadows.None;
            Set(b);
            Draw(b.most);
        }

        static void Set(Budget b)
        {
            if (!(Pipeline is UniversalRenderPipelineAsset p))
                return;
            p.msaaSampleCount = allPixels ? 4 : b.edges;         // and with its edges as smooth as they get
            p.mainLightShadowmapResolution = b.shadowMap;
            p.shadowCascadeCount = b.parts;
            p.shadowDistance = Shadows;
            foreach (var r in p.rendererDataList)
                if (r && r.TryGetRendererFeature<ScreenSpaceAmbientOcclusion>(out var dark) && dark.isActive != b.corners)
                    dark.SetActive(b.corners);
        }

        static void Draw(float scale)
        {
            Scale = scale;
            if (Pipeline is UniversalRenderPipelineAsset p && !Mathf.Approximately(p.renderScale, scale))
                p.renderScale = scale;
        }

        void Start()
        {
            var scale = Scale;
            lamps.Clear();
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Include))
                if (l.type != LightType.Directional && l.shadows != LightShadows.None)
                    lamps.Add(l);
            Begin();
            if (allPixels)
                Draw(1f);
            else if (Prefs.fewerPixels)
                Draw(Mathf.Min(scale, Now.most));       // what was right for the last place is a better guess than all of them
        }

        // in the editor all of this would stay in the project's own files
        void OnApplicationQuit()
        {
            Set(budgets[(int)Looks.Medium]);
            Draw(1f);
            QualitySettings.globalTextureMipmapLimit = 0;
        }

        void Update()
        {
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, times) > 0)
            {
                card += (float)times[0].gpuFrameTime;
                game += (float)Math.Max(times[0].cpuMainThreadFrameTime - times[0].cpuMainThreadPresentWaitTime, times[0].cpuRenderThreadFrameTime);
                measured++;
            }
            frames++;
            left -= Time.unscaledDeltaTime;
            if (left > 0f)
                return;
            var fps = frames / (Every - left);
            (Card, Game) = measured > 0 ? (card / measured, game / measured) : (0f, 0f);
            (left, card, game, frames, measured) = (Every, 0f, 0f, 0f, 0);
            if (allPixels)
                Draw(1f);
            else if (Prefs.fewerPixels && !Loading.On)
                Draw(Mathf.Min(Better(Scale, Card, fps), Now.most));
        }

        /// <summary>How many pixels to draw from now on. card: milliseconds, 0 if it doesn't say.</summary>
        public static float Better(float scale, float card, float fps)
        {
            var allowed = 1000f / Goal;
            if (card <= 0f)
                return scale;                           // then fewer pixels may not help at all
            if (card > allowed && fps < Goal)
                scale = Mathf.Min(scale * Mathf.Sqrt(allowed / card), scale - Step);        // half as wide and high is a quarter of the work
            else if (card < allowed * Spare)
                scale += Step;
            return Mathf.Clamp(Mathf.Round(scale / Step) * Step, Least, 1f);
        }

        /// <summary>For under the frame rate, when you ask for it with F3.</summary>
        public static string Words()
        {
            var slow = Card <= 0f ? "" : Card > Game ? "   (the slower one)" : "";
            var slowGame = Card > 0f && Game >= Card ? "   (the slower one)" : "";
            return $"{SystemInfo.graphicsDeviceName}\n" + (Card > 0f ? $"Graphics card {Card:0.0} ms{slow}\n" : "") + (Game > 0f ? $"Game {Game:0.0} ms{slowGame}\n" : "") +
                $"{Screen.width} x {Screen.height}, drawn at {Scale * 100f:0}%\n" +
                $"Memory {(Profiler.GetTotalReservedMemoryLong() >> 20) / 1024f:0.0} GB, pictures {(Texture.currentTextureMemory >> 20) / 1024f:0.0} GB";
        }
    }
}
