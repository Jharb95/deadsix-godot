using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>
    /// The screen between two places: where you're going, what is being loaded, and how far it is. It's there from before the
    /// old scene goes until the new one says Done. If something goes wrong on the way it shows that, so a picture of this screen
    /// is enough to find out what.
    /// </summary>
    public class Loading : MonoBehaviour
    {
        const float Wide = 760f, Slow = 20f;                // seconds on the same step before it says how long it has been
        static readonly Dictionary<string, string> places = new Dictionary<string, string>
        {
            ["City"] = "THE TRENCHES", ["Home"] = "HOME BASE", ["Hub"] = "LUCKY SIX MOTEL", ["Downtown"] = "DOWNTOWN", ["Range"] = "SHOOTING RANGE", ["Menu"] = "MAIN MENU",
        };

        static Loading me;

        public static bool On => me;

        Text title, step, small;
        RectTransform bar;
        string scene, broken, now = "";
        bool going;
        float share, shown, since;

        /// <summary>Goes to this scene, with the loading screen over it.</summary>
        public static void Go(string scene)
        {
            Begin(scene);
            Step("Leaving", 0f);
            if (!me.going)
                me.StartCoroutine(me.Leave());
        }

        /// <summary>Only the screen, for a scene that's already here.</summary>
        public static void Begin(string scene)
        {
            if (!me)
                me = new GameObject("Loading screen").AddComponent<Loading>();
            me.broken = null;
            me.scene = scene;
            me.title.text = places.TryGetValue(scene, out var name) ? name : scene.ToUpperInvariant();
        }

        /// <summary>What is being done now. to: how much of everything is done, from 0 to 1.</summary>
        public static void Step(string words, float to)
        {
            if (!me)
                return;
            if (words != me.now)
                me.since = Time.realtimeSinceStartup;
            (me.now, me.share) = (words, Mathf.Max(to, me.share));
            me.Write();
        }

        /// <summary>Everything is there: away with it.</summary>
        public static void Done()
        {
            if (!me)
                return;
            Destroy(me.gameObject);
            me = null;
        }

        IEnumerator Leave()
        {
            going = true;
            yield return null;                      // so you see this screen before the game stands still for a moment
            share = shown = 0f;
            Step("Opening the map", 0.02f);
            yield return null;
            going = false;
            SceneManager.LoadScene(scene);
        }

        void Awake()
        {
            DontDestroyOnLoad(gameObject);
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            var all = Box(transform, new Color(0.035f, 0.042f, 0.058f), Vector2.zero, Vector2.zero);
            (all.anchorMin, all.anchorMax) = (Vector2.zero, Vector2.one);
            title = Words(72, true, new Vector2(0, 90), 90, new Color(0.95f, 0.94f, 0.90f));
            var back = Box(transform, Style.plain, new Vector2(0, 10), new Vector2(Wide, 16));
            Style.Round(back.GetComponent<Image>(), 8f);
            bar = Box(back, Style.main, Vector2.zero, new Vector2(16, 0));
            Style.Round(bar.GetComponent<Image>(), 8f);
            (bar.anchorMin, bar.anchorMax, bar.pivot) = (Vector2.zero, new Vector2(0, 1), new Vector2(0, 0.5f));
            bar.anchoredPosition = Vector2.zero;
            step = Words(30, false, new Vector2(0, -42), 40, new Color(0.85f, 0.84f, 0.80f));
            small = Words(22, false, new Vector2(0, -90), 40, new Color(1, 1, 1, 0.45f));
            Application.logMessageReceived += Watch;
            since = Time.realtimeSinceStartup;
        }

        void OnDestroy()
        {
            Application.logMessageReceived -= Watch;
            if (me == this)
                me = null;
        }

        static RectTransform Box(Transform parent, Color color, Vector2 at, Vector2 size)
        {
            var i = new GameObject("Box", typeof(Image)).GetComponent<Image>();
            i.transform.SetParent(parent, false);
            i.color = color;
            i.rectTransform.anchorMin = i.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            i.rectTransform.anchoredPosition = at;
            i.rectTransform.sizeDelta = size;
            return i.rectTransform;
        }

        Text Words(int size, bool bold, Vector2 at, float tall, Color color)
        {
            var t = new GameObject("Words", typeof(Text)).GetComponent<Text>();
            t.transform.SetParent(transform, false);
            Style.Write(t, size, bold);
            t.alignment = TextAnchor.MiddleCenter;
            t.color = color;
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            t.rectTransform.anchoredPosition = at;
            t.rectTransform.sizeDelta = new Vector2(1500, tall);
            return t;
        }

        /// <summary>The first thing that went wrong.</summary>
        void Watch(string words, string trace, LogType kind)
        {
            if (kind != LogType.Exception || broken != null)
                return;
            broken = words + "\n" + trace.Substring(0, Mathf.Min(trace.Length, 700));
            Write();
        }

        void Write()
        {
            step.text = broken == null ? now : $"Loading stopped at \"{now}\" because of a mistake in the game. Please send a picture of this screen.";
            var been = Time.realtimeSinceStartup - since;
            small.text = broken != null ? broken + "\n\nM   go to the main menu" : been > Slow ? $"This step has taken {been:0} seconds" : "";
            small.alignment = broken == null ? TextAnchor.MiddleCenter : TextAnchor.UpperCenter;
        }

        void Update()
        {
            shown = Mathf.MoveTowards(shown, share, Mathf.Max(0.3f, share - shown) * Time.unscaledDeltaTime * 3f);
            bar.sizeDelta = new Vector2(Mathf.Lerp(16f, Wide, shown), 0);
            Write();
            if (broken == null || !Controls.Pressed(Key.M))
                return;
            Net.Leave();
            Go("Menu");
        }
    }
}
