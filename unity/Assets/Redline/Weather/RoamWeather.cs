using System.Collections.Generic;
using DeadSixGraphics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DeadSix
{
    // Attached only to FreeRoamGame. CityMap and DrivingLook still own
    // the normal twilight scene and the F6/F7/F8 graphics presets.
    [DefaultExecutionOrder(7000)]
    public sealed class RoamWeather : MonoBehaviour
    {
        public int Condition { get; private set; }
        public bool Night { get; private set; } = true;

        static readonly int Sky = Shader.PropertyToID("_DSRoamSky");
        readonly List<(Light lamp, float power)> streets = new List<(Light, float)>();
        Camera view;
        CityMap city;
        Light sun;
        Quaternion moon;
        Color moonlight, twilightFog;
        float power, shadows, haze;
        Material baseSky, alternateSky, drops;
        Mesh seeds;
        MeshRenderer rain;
        string preset;
        bool bound, custom;
        float nextAmbient;

        public void Bind(Camera view)
        {
            if (bound || !view || !CityMap.Now) return;
            this.view = view;
            city = CityMap.Now;
            sun = RenderSettings.sun;
            if (sun)
            {
                moon = sun.transform.rotation;
                moonlight = sun.color;
                power = sun.intensity;
                shadows = sun.shadowStrength;
            }
            baseSky = RenderSettings.skybox;
            twilightFog = RenderSettings.fogColor;
            haze = RenderSettings.fogDensity;
            foreach (var lamp in city.GetComponentsInChildren<Light>(true))
                if (lamp.name == "Lamp" && lamp.type == LightType.Spot)
                    streets.Add((lamp, lamp.intensity));
            bound = true;
            Shader.SetGlobalVector(Sky, Vector4.zero);
        }

        public void SetCondition(int value)
        {
            if (!bound) return;
            Condition = Mathf.Clamp(value, 0, 3);
            WorldLook.Select(Condition == 1 || Condition == 2 ? 2 : 1);
            Apply();
        }

        public void SetNight(bool night)
        {
            if (!bound) return;
            Night = night;
            Apply();
        }

        void Apply()
        {
            preset = WorldLook.Label;
            bool storm = Condition >= 2, snowy = Condition == 3;
            bool enhanced = preset != "Original";
            custom = !Night || storm;
            Shader.SetGlobalVector(Sky, new Vector4(Night ? 0 : 1, snowy ? 1 : 0, storm ? 1 : 0, 0));
            if (storm && !rain) BuildCloud();
            if (rain) rain.enabled = storm;
            if (custom && !alternateSky)
            {
                var shader = Resources.Load<Shader>("Roam/DaySky");
                if (shader && shader.isSupported) alternateSky = new Material(shader);
            }
            RenderSettings.skybox = custom && alternateSky ? alternateSky : baseSky;
            if (sun)
            {
                sun.transform.rotation = Night
                    ? (enhanced ? Quaternion.Euler(28, moon.eulerAngles.y, 0) : moon)
                    : Quaternion.Euler(37f, 132f, 0);
                sun.color = Night ? (enhanced ? new Color(.66f,.79f,1) : moonlight)
                    : (storm ? new Color(.86f,.93f,1) : new Color(1,.94f,.83f));
                sun.intensity = Night ? (enhanced ? Mathf.Max(.59f, power) : power) * (storm ? .68f : 1f)
                    : (storm ? .79f : 2.65f);
                sun.shadowStrength = storm ? .29f : shadows;
                if (alternateSky) alternateSky.SetVector("_Sunward", -sun.transform.forward);
            }
            foreach (var (lamp, intensity) in streets)
                if (lamp) lamp.intensity = Night ? intensity : 0;
            RenderSettings.fogColor = Night
                ? (storm ? (snowy ? new Color(.32f,.39f,.5f) : new Color(.18f,.23f,.31f)) : twilightFog)
                : (storm ? new Color(.63f,.7f,.76f) : new Color(.69f,.8f,.94f));
            RenderSettings.fogDensity = storm ? (snowy ? .009f : .0052f) : (Night ? haze : .0021f);
            nextAmbient = 0;
            if (city && view) city.See(view.transform.position);
        }

        void LateUpdate()
        {
            if (!bound || !view || !city) return;
            // A rebuilt post stack reinstates its own light. Reapply only if
            // there is an actual time or storm override in this scene.
            if (preset != null && preset != WorldLook.Label) Apply();
            if (!custom) return;
            var at = view.transform.position;
            bool inside = city.file != null && city.file.RoomAt(at, out _) > 0;
            if (rain && Condition >= 2)
            {
                rain.enabled = !inside;
                var car = Car.Mine;
                drops.SetMatrix("_LocalCar", car ? car.transform.worldToLocalMatrix : Matrix4x4.identity);
                drops.SetVector("_CarVelocity", car && car.Drive ? car.Drive.Velocity : Vector3.zero);
                drops.SetFloat("_Driving", car ? 1 : 0);
            }
            // CityMap writes its ambient sample every tenth of a second.
            // Keep its location-dependent occlusion on the dynamic car.
            if (!Night && !inside && Time.time >= nextAmbient)
            {
                nextAmbient = Time.time + .045f;
                var light = city.LightAt(at);
                var fill = Mathf.Clamp01(light.b / .56f);
                Color daylight = Color.Lerp(light, new Color(.55f,.63f,.76f), fill);
                RenderSettings.ambientSkyColor = daylight * 1.15f;
                RenderSettings.ambientEquatorColor = daylight;
                RenderSettings.ambientGroundColor = daylight * .54f;
            }
        }

        // The same wrapping seeded cloud as R6. One static mesh, no particle
        // allocations during driving. The shader simulates travel and drift.
        void BuildCloud()
        {
            var shader = Resources.Load<Shader>("Roam/Precipitation");
            if (!shader || !shader.isSupported) return;
            const int count = 16000;
            var random = new System.Random(2412);
            float Seed() => (float)random.NextDouble();
            var points = new Vector3[count*4];
            var uv = new Vector2[count*4];
            var ids = new int[count*6];
            for (int i = 0; i < count; i++)
            {
                int v = i*4, k = i*6;
                points[v] = points[v+1] = points[v+2] = points[v+3] = new Vector3(Seed(),Seed(),Seed());
                uv[v] = new Vector2(-1,-1); uv[v+1] = new Vector2(-1,1);
                uv[v+2] = new Vector2(1,1); uv[v+3] = new Vector2(1,-1);
                ids[k] = v; ids[k+1] = v+1; ids[k+2] = v+2;
                ids[k+3] = v; ids[k+4] = v+2; ids[k+5] = v+3;
            }
            seeds = new Mesh {name="Roam rain and snow", vertices=points, uv=uv, triangles=ids};
            seeds.bounds = new Bounds(Vector3.zero, Vector3.one*1400);
            seeds.UploadMeshData(true);
            drops = new Material(shader);
            var holder = new GameObject("Free Roam precipitation");
            holder.transform.SetParent(transform,false);
            holder.AddComponent<MeshFilter>().sharedMesh = seeds;
            rain = holder.AddComponent<MeshRenderer>();
            rain.sharedMaterial = drops;
            rain.shadowCastingMode = ShadowCastingMode.Off;
            rain.receiveShadows = false;
            rain.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        void OnDisable()
        {
            if (!bound) return;
            bound = false;
            Shader.SetGlobalVector(Sky, Vector4.zero);
            foreach (var (lamp, intensity) in streets)
                if (lamp) lamp.intensity = intensity;
            streets.Clear();
            if (SceneManager.GetActiveScene() == gameObject.scene && custom)
            {
                RenderSettings.skybox = baseSky;
                RenderSettings.fogDensity = haze;
                RenderSettings.fogColor = twilightFog;
                if (sun)
                {
                    sun.transform.rotation = moon;
                    sun.color = moonlight;
                    sun.intensity = power;
                    sun.shadowStrength = shadows;
                }
            }
            if (rain) { rain.enabled = false; Destroy(rain.gameObject); }
            if (drops) Destroy(drops);
            if (seeds) Destroy(seeds);
            if (alternateSky) Destroy(alternateSky);
        }
    }
}
