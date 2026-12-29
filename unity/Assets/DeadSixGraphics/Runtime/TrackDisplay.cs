#if UNITY_5_3_OR_NEWER
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeadSixGraphics
{
    // One persistent display handler. Leave Alt+Enter to Windows
    // and Unity, so one key chord never switches twice.
    public sealed class TrackDisplay : MonoBehaviour
    {
        const string Migrated = "Studio.Display.Native.v1";
        Vector2Int windowSize = new Vector2Int(1280, 720);

        public static Vector2Int Desktop()
        {
            var display = Screen.mainWindowDisplayInfo;
            if (display.width > 0 && display.height > 0)
                return new Vector2Int(display.width,display.height);
            var fallback = Screen.currentResolution;
            return new Vector2Int(fallback.width,fallback.height);
        }

        IEnumerator Start()
        {
            // Old previews may have saved the capture resolution (1280x720).
            // Migrate once, then respect the player's own mode on future runs.
            // Only the Redline preview does this: Dead Six itself starts the way the player left it.
            if (!Application.productName.StartsWith("Dead Six Redline")) yield break;
            if (PlayerPrefs.HasKey(Migrated)) yield break;
            if (Application.isBatchMode && !IsTest) yield break;
            if (!IsTest && System.Array.Exists(System.Environment.GetCommandLineArgs(),
                a => a == "-screen-fullscreen" || a == "-screen-width" || a == "-screen-height")) yield break;
            yield return null;
            if (!Screen.fullScreen) RememberWindow();
            var size = Desktop();
            if (size.x <= 0 || size.y <= 0) yield break;
            if (!Screen.fullScreen || Screen.width != size.x || Screen.height != size.y)
                Screen.SetResolution(size.x, size.y, FullScreenMode.FullScreenWindow);
            for (int i=0; i<90; i++)
            {
                yield return null;
                if (!Screen.fullScreen || Screen.width!=size.x || Screen.height!=size.y) continue;
                PlayerPrefs.SetInt(Migrated,1);
                PlayerPrefs.Save();
                break;
            }
        }
        static bool IsTest => Application.productName == "Dead Six Redline Checks";

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f11Key.wasPressedThisFrame) Toggle();
        }

        void RememberWindow()
        {
            if (Screen.width > 0 && Screen.height > 0)
                windowSize = new Vector2Int(Screen.width,Screen.height);
        }

        public void Toggle()
        {
            var size = Desktop();
            if (size.x <= 0 || size.y <= 0) return;
            if (Screen.fullScreen)
            {
                float fit = Mathf.Min(1f, .95f*size.x/windowSize.x, .9f*size.y/windowSize.y);
                Screen.SetResolution(Mathf.RoundToInt(windowSize.x*fit),Mathf.RoundToInt(windowSize.y*fit),FullScreenMode.Windowed);
            }
            else
            {
                RememberWindow();
                Screen.SetResolution(size.x,size.y,FullScreenMode.FullScreenWindow);
            }
        }
    }
}
#endif
