using System.Collections;
using DeadSix;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace DeadSixGraphics
{
    // One controller per scene. Only the display handler lives across level loads.
    // Attach after the game's loading photos so the minimap and probes stay clean.
    public sealed class WorldLook : MonoBehaviour
    {
        const string KeyName = "Studio.Graphics";
        static readonly string[] Names = { "Original", "Enhanced", "Wet" };
        static WorldLook active;
        static TrackDisplay display;
        static int preset;
        public static string Label => Names[preset];
        public static void Cycle(int step) => Select((preset + step + Names.Length) % Names.Length);
        public static void ToggleDisplay() { if (display) display.Toggle(); }
        public static void Select(int value)
        {
            if (value < 0 || value >= Names.Length) return;
            if (preset != value)
            {
                preset = value;
                PlayerPrefs.SetInt(KeyName,preset);
                PlayerPrefs.Save();
                if (active && active.View) active.Apply();
            }
            if (active) active.noteUntil = Time.unscaledTime + 1.7f;
        }

        public static void Attach(Camera camera)
        {
            if (!camera) {Debug.LogError("No studio camera in "+SceneManager.GetActiveScene().name); return;}
            if (active && active.View==camera) return;
            preset=Mathf.Clamp(PlayerPrefs.GetInt(KeyName,0),0,2);
#if !UNITY_EDITOR
            if (!display)
            {
                display = new GameObject("Studio display").AddComponent<TrackDisplay>();
                DontDestroyOnLoad(display.gameObject);
            }
#endif
            var root=new GameObject("Studio graphics");
            active=root.AddComponent<WorldLook>();
            active.level=camera.gameObject.scene.name;
            active.View=camera;
            active.Configure();
        }

        /// <summary>You look through another camera now: the look and its effects go with you.</summary>
        public static void Move(Camera camera)
        {
            if (!active || !camera || active.View == camera) return;
            active.Clear();
            active.View = camera;
            active.Configure();
        }

        string level;
        float noteUntil;
        GameObject effects, driver;
        TrackBlur motion;
        TrialMist fog;
        TrialReflection mirror;
        Car current;
        Garage garage;
        Transform course;
        UniversalAdditionalCameraData data;
        CameraOverrideOption oldDepth;
        public Camera View { get; private set; }
        public bool Ready => View && !Loading.On;
        public WorldSurfaces Surfaces { get; private set; }
        public GameObject Layer => effects;

        void Configure()
        {
            data = View.GetUniversalAdditionalCameraData();
            if(level=="Home")
            {
                garage = FindAnyObjectByType<Garage>();
                if (garage && garage.track) course=garage.track.transform;
            }
            Apply();
        }

        static GameObject Child(Transform root,string name)
        {
            var obj=new GameObject(name);
            obj.SetActive(false);
            obj.transform.SetParent(root,false);
            return obj;
        }

        void Apply()
        {
            Clear();
            if (preset==0) return;
            bool wet=preset==2;
            bool night=level=="Home" || level=="Hub" || level=="City";
            effects=Child(transform,"Lighting and surfaces");
            oldDepth=data.requiresDepthOption;
            if (level!="Menu") data.requiresDepthOption=CameraOverrideOption.On;
            var look=effects.AddComponent<DrivingLook>();
            look.source=View;
            look.sun=course ? course.Find("Lamps/Moon")?.GetComponent<Light>() : RenderSettings.sun;
            if(!look.sun && level!="Menu")
                foreach(var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                    if(l.type==LightType.Directional){look.sun=l;break;}
            look.warmSun=look.sun!=null;
            look.elevation=level=="City" ? 28 : level=="Hub" ? 36 : level=="Range" ? 24 : 14;
            look.moonlit=level=="City" || level=="Hub";
            look.exposure=night ? .45f : level=="Menu" ? .23f : -.05f;
            look.glow=night ? .29f : .19f;
            Surfaces=effects.AddComponent<WorldSurfaces>();
            Surfaces.sceneName=level;
            Surfaces.wet=wet;
            if (course) effects.AddComponent<TrackDetails>().trackRoot=course;
            if (level!="Menu")
            {
                motion=effects.AddComponent<TrackBlur>();
                motion.source=View;
                fog=effects.AddComponent<TrialMist>();
                fog.source=View;
                fog.tint=night ? new Color(.39f,.48f,.62f) : new Color(.76f,.71f,.66f);
                fog.density=(wet ? .010f : .0035f)*(level=="Downtown" ? .72f:1f);
                fog.steps=wet?8:6;
                fog.size=course?new Vector3(130,4,130):new Vector3(250,4.2f,250);
                if(wet)
                {
                    mirror=effects.AddComponent<TrialReflection>();
                    mirror.source=View;
                    mirror.strength=.53f;
                    mirror.maxWidth=640;
                    mirror.maxUpdatesPerSecond=level=="City"?24:30;
                }
            }
            effects.SetActive(true);
            if (mirror) mirror.planeHeight=course ? course.position.y : Surfaces.GroundY;
            foreach(var car in FindObjectsByType<Car>(FindObjectsInactive.Include)) FinishCar(car);
            Refresh();
        }

        // Each car owns a distinct paint material. Never remap the shared
        // trim, lights, glass or upholstery atlas of a parked vehicle.
        public static void FinishCar(Car car)
        {
            if (!car || car.kind == CarKind.Redline || !active || !active.effects || !active.effects.activeSelf) return;
            var host=Child(active.effects.transform,"Paint • "+car.name);
            var surfaces=host.AddComponent<TrialSurfaces>();
            var binder=host.AddComponent<TrackSurfaceBinder>();
            binder.BindPaintOnly(surfaces,car.transform);
            host.SetActive(true);
        }

        void Update()
        {
            var k=Keyboard.current;
            if (k!=null)
            {
                if (k.f6Key.wasPressedThisFrame) Select(0);
                else if (k.f7Key.wasPressedThisFrame) Select(1);
                else if (k.f8Key.wasPressedThisFrame) Select(2);
            }
            if (effects && View) Refresh();
        }

        void Refresh()
        {
            if (fog)
            {
                bool outdoors=!course || course.gameObject.activeInHierarchy;
                fog.enabled=outdoors;
                var eye=View.transform.position;
                fog.center=course ? course.TransformPoint(0,2,65) : new Vector3(eye.x,Surfaces.GroundY+2.1f,eye.z);
                if (mirror) mirror.enabled=outdoors;
            }
            var car=Car.Mine;
            if (car==current && (car || !driver)) return;
            if (driver) {driver.SetActive(false); Destroy(driver);}
            current=car;
            if(motion) motion.vehicle=car?car.transform:null;
            if(!car || car.kind==CarKind.Redline) return;
            driver=Child(effects.transform,"Driver lights");
            if (car.kind.id=="falke") driver.AddComponent<FalkeLamps>().car=car;
            else driver.AddComponent<RoadLights>().car=car;
            driver.SetActive(true);
        }

        void Clear()
        {
            if(effects)
            {
                effects.SetActive(false);
                Destroy(effects);
                if (data) data.requiresDepthOption=oldDepth;
            }
            current=null; driver=effects=null; Surfaces=null; motion=null; mirror=null; fog=null;
        }
        void OnDisable() { Clear(); if (active==this) active=null; }
        GUIStyle label;
        void OnGUI()
        {
            if(level=="Menu" || !View || Time.unscaledTime>noteUntil || !Controls.enabled) return;
            label ??= new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold};
            label.fontSize=Mathf.Clamp(Screen.height/53,14,28);
            var r=new Rect((Screen.width-280)*.5f,Screen.height*.104f,280,label.fontSize*2.2f);
            var old=GUI.color;
            GUI.color=new Color(.035f,.045f,.06f,.89f); GUI.DrawTexture(r,Texture2D.whiteTexture);
            GUI.color=new Color(1,.84f,.53f);GUI.Label(r,"F"+(6+preset)+"   /   "+Label.ToUpperInvariant(),label);
            GUI.color=old;
        }
    }
}
