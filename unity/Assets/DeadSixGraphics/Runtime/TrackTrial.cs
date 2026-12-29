#if UNITY_EDITOR || DEAD_SIX_TRACK_PREVIEW
using System.Collections;
using DeadSix;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace DeadSixGraphics
{
    // The preview is a local Home-only build with an independent profile.
    // No component is saved into Home or added in normal gameplay.
    public sealed class TrackTrial : MonoBehaviour
    {
#if DEAD_SIX_DISPLAY_QA
        public const string Product = "Dead Six Display Check";
#else
        public const string Product = "Dead Six Track Preview";
#endif
        public const string Company = "Local Graphics Tests";
        public enum Look { Original, Dry, Wet }
        public Look Current { get; private set; }
        public Car Vehicle { get; private set; }
        public Camera View => garage.Player.view;
        public TrialSurfaces Surfaces { get; private set; }
        public bool Ready => Vehicle && garage && garage.Player && Vehicle == Car.Mine && garage.Outside(Vehicle.transform.position);

        Garage garage;
        GameObject effects;
        TrialReflection mirror;
        TrialMist haze;
        UniversalAdditionalCameraData data;
        CameraOverrideOption previousDepth;
        float until;

#if DEAD_SIX_TRACK_PREVIEW && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
#endif
        public static void Begin()
        {
            if (Application.companyName != Company || Application.productName != Product ||
                !FindAnyObjectByType<Garage>() || FindAnyObjectByType<TrackTrial>()) return;
            var preview = new GameObject("Garage graphics comparison");
            preview.AddComponent<TrackTrial>();
#if DEAD_SIX_TRACK_PREVIEW
            preview.AddComponent<TrackDisplay>();
#endif
        }

        IEnumerator Start()
        {
            garage = FindAnyObjectByType<Garage>();
            if (!garage || !garage.track) yield break;
            // Skip the first-run help dialog in this copy. Do not grant ownership.
            DeadSix.Profile.Me.news = "";
            DeadSix.Profile.Me.car = "falke";
            while (garage && !garage.Player) yield return null;
            if (!garage || Car.Mine) yield break;

            var course = garage.track.transform;
            garage.room.gameObject.SetActive(true);
            course.gameObject.SetActive(true);
            garage.track.StandUp();
            Physics.SyncTransforms();
            Vehicle = Car.Make(CarKind.Get("falke"), course.TransformPoint(45f,.035f,11f),
                course.eulerAngles.y, null, true);
            Vehicle.StartIn(garage.Player);
            data = View.GetUniversalAdditionalCameraData();
            effects = new GameObject("Track-only effects");
            effects.SetActive(false);
            effects.transform.SetParent(transform,false);
            var look = effects.AddComponent<DrivingLook>();
            look.source = View;
            look.sun = course.Find("Lamps/Moon")?.GetComponent<Light>();
            // TRACK_BLUR
            look.glow = .35f;
            Surfaces = effects.AddComponent<TrialSurfaces>();
            var binder = effects.AddComponent<TrackSurfaceBinder>();
            binder.trackRoot = course;
            binder.Bind(Surfaces, Vehicle.transform);
            mirror = effects.AddComponent<TrialReflection>();
            mirror.source = View;
            mirror.planeHeight = course.position.y;
            mirror.strength = .54f;
            haze = effects.AddComponent<TrialMist>();
            haze.source = View;
            haze.center = course.TransformPoint(0,2,65);
            haze.size = new Vector3(130,4,130);
            haze.tint = new Color(.40f,.51f,.65f);
            effects.AddComponent<TrackDetails>().trackRoot = course;
            effects.AddComponent<FalkeLamps>().car = Vehicle;
            until = Time.unscaledTime + 12;
        }

        public void ResetGrid()
        {
            if (!garage || !Vehicle || (Car.Mine && Car.Mine != Vehicle)) return;
            var course = garage.track.transform;
            garage.room.gameObject.SetActive(true);
            course.gameObject.SetActive(true);
            garage.track.StandUp();
            Vehicle.Drive.Place(course.TransformPoint(45f,.035f,11f), Quaternion.Euler(0,course.eulerAngles.y,0));
            if (!Car.Mine) Vehicle.StartIn(garage.Player);
            Physics.SyncTransforms();
            until = Time.unscaledTime + 4;
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f9Key.wasPressedThisFrame && Controls.enabled) ResetGrid();
            if (!Ready)
            {
                if (Current != Look.Original) Show(Look.Original);
                return;
            }
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f6Key.wasPressedThisFrame) Show(Look.Original);
            else if (kb.f7Key.wasPressedThisFrame) Show(Look.Dry);
            else if (kb.f8Key.wasPressedThisFrame) Show(Look.Wet);
            else if (kb.f5Key.wasPressedThisFrame) until = Time.unscaledTime + 6;
        }

        public void Show(Look mode)
        {
            if (!effects || (!Ready && mode != Look.Original)) return;
            until = Time.unscaledTime + 3;
            if (Current == mode) return;
            if (mode == Look.Original)
            {
                effects.SetActive(false);
                if (data) data.requiresDepthOption = previousDepth;
            }
            else
            {
                bool wet = mode == Look.Wet;
                if (Current == Look.Original)
                {
                    previousDepth = data.requiresDepthOption;
                    data.requiresDepthOption = CameraOverrideOption.On;
                }
                Surfaces.wetness = wet ? .515f : 0;
                haze.density = wet ? .013f : .0045f;
                mirror.enabled = wet;
                effects.SetActive(true);
            }
            Current = mode;
        }

        void OnDisable()
        {
            if (Current != Look.Original) Show(Look.Original);
        }

        static readonly string[] Labels = { "F6   ORIGINAL", "F7   DRY", "F8   WET" };
        GUIStyle label;
        void OnGUI()
        {
            if (!Ready || Time.unscaledTime > until) return;
            label ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            label.fontSize = Mathf.Clamp(Screen.width / 105, 12, 18);
            float w = Mathf.Min(154,Screen.width*.285f), y = Screen.height * .105f;
            var original = GUI.color;
            for (int i=0; i<3; i++)
            {
                var rect = new Rect(Screen.width/2f + (i-1.5f)*w, y, w-2, 34);
                bool active = i == (int)Current;
                GUI.color = active ? new Color(.98f,.66f,.23f,.96f) : new Color(.035f,.047f,.06f,.90f);
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
                GUI.color = active ? Color.black : Color.white;
                GUI.Label(rect, Labels[i],label);
            }
            GUI.color = Color.white;
            GUI.Label(new Rect(Screen.width*.5f-180,y+36,360,26),"F11   Fullscreen    /    Esc   Menu",label);
            GUI.color = original;
        }
    }
}
#endif
