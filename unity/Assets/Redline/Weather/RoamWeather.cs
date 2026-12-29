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
        public bool Night => Day < .5f;

        // Seasons and the clock, chosen in the pause menu. Summer at night is the city as it always was.
        public static readonly string[] Seasons = { "Spring", "Summer", "Autumn", "Winter" };
        public static readonly string[] Times = { "Night", "Dawn", "Day", "Dusk", "Cycle" };
        public const float DayMinutes = 24f;            // how long a whole day takes when the clock runs
        /// <summary>0 spring, 1 summer, 2 autumn, 3 winter.</summary>
        public int Season { get; private set; } = 1;
        /// <summary>Which of Times: a fixed hour, or 4 for a clock that runs by itself.</summary>
        public int TimeChoice { get; private set; }
        /// <summary>The hour of the day, 0 to 24.</summary>
        public float Hour { get; private set; }
        /// <summary>0 in the night, 1 by day, in between while the sun rises or sets.</summary>
        public float Day { get; private set; }
        public bool Cycle => TimeChoice == 4;
        /// <summary>The weather a season usually has, as a Condition.</summary>
        public int Usual => look[Season].weather;
        public string TimeLabel => Cycle ? $"Cycle   {(int)Hour:00}:{(int)(Hour * 60f) % 60:00}" : Times[TimeChoice];

        // hours of daylight, how high the sun gets, its color and strength, the color of the sky and the haze, how thick the haze is
        static readonly (float hours, float noon, Color sun, float strength, Color sky, Color haze, float thick, int weather)[] look =
        {
            (13f, 48f, new Color(1, .97f, .90f), .92f, new Color(.95f, 1.03f, 1f), new Color(.96f, 1.02f, 1f), 1.2f, 0),
            (15.5f, 62f, new Color(1, .94f, .83f), 1f, Color.white, Color.white, 1f, 0),
            (11f, 36f, new Color(1, .84f, .64f), .82f, new Color(1.06f, .95f, .84f), new Color(1.08f, .95f, .82f), 2f, 1),
            (8.5f, 22f, new Color(.90f, .95f, 1), .66f, new Color(.86f, .93f, 1.05f), new Color(.92f, .97f, 1.06f), 1.6f, 3),
        };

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
        float again;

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

        public void SetNight(bool night) => SetTime(night ? 0 : 2);

        /// <summary>One of Times. Dawn and dusk follow the season, and the clock goes on from the hour it is.</summary>
        public void SetTime(int choice)
        {
            if (!bound) return;
            TimeChoice = Mathf.Clamp(choice, 0, 4);
            float half = look[Season].hours / 2f;
            if (!Cycle)
                Hour = TimeChoice == 0 ? 0f : TimeChoice == 1 ? 12f - half + .45f : TimeChoice == 2 ? 12f : 12f + half - .45f;
            Apply();
        }

        public void SetSeason(int season)
        {
            if (!bound) return;
            Season = Mathf.Clamp(season, 0, 3);
            SetTime(TimeChoice);
        }

        static float Step(float from, float to, float x)
        {
            x = Mathf.Clamp01((x - from) / (to - from));
            return x * x * (3f - 2f * x);
        }

        /// <summary>How many degrees the sun is above the horizon (below it at night), and where on the compass.</summary>
        float Sun(out float yaw)
        {
            var (hours, noon, _, _, _, _, _, _) = look[Season];
            float rise = 12f - hours / 2f, since = Mathf.Repeat(Hour - rise, 24f);
            yaw = 42f + 180f * since / hours;
            return since <= hours ? Mathf.Sin(Mathf.PI * since / hours) * noon
                : -Mathf.Sin(Mathf.PI * (since - hours) / (24f - hours)) * 35f;
        }

        void Apply(bool see = true)
        {
            preset = WorldLook.Label;
            bool storm = Condition >= 2, snowy = Condition == 3;
            bool enhanced = preset != "Original";
            var season = look[Season];
            float high = Sun(out float yaw);
            Day = Step(-5f, 9f, high);
            float glow = storm ? 0f : Step(-7f, 1f, high) * (1f - Step(5f, 24f, high));         // red skies around sunrise and sunset
            custom = Day > 0f || storm || Cycle || Season != 1;
            Shader.SetGlobalVector(Sky, new Vector4(Day, snowy ? 1 : 0, storm ? 1 : 0, glow));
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
                if (high > 0f)
                {
                    // the sun: low and red at the ends of the day
                    sun.transform.rotation = Quaternion.Euler(Mathf.Max(high, 1.5f), yaw, 0);
                    sun.color = Color.Lerp(new Color(1, .56f, .30f), storm ? new Color(.86f,.93f,1) : season.sun, Step(3f, 24f, high));
                    sun.intensity = (storm ? .79f : 2.65f * season.strength) * Step(0f, 14f, high);
                }
                else
                {
                    // the moon, as the city has it
                    sun.transform.rotation = enhanced ? Quaternion.Euler(28, moon.eulerAngles.y, 0) : moon;
                    sun.color = enhanced ? new Color(.66f,.79f,1) : moonlight;
                    sun.intensity = (enhanced ? Mathf.Max(.59f, power) : power) * (storm ? .68f : 1f) * Step(0f, -7f, high);
                }
                sun.shadowStrength = storm ? .29f : shadows;
                if (alternateSky)
                {
                    alternateSky.SetVector("_Sunward", -(Quaternion.Euler(high, yaw, 0) * Vector3.forward));
                    alternateSky.SetColor("_Season", season.sky);
                }
            }
            foreach (var (lamp, intensity) in streets)
                if (lamp) lamp.intensity = intensity * (1f - Day);
            var dark = storm ? (snowy ? new Color(.32f,.39f,.5f) : new Color(.18f,.23f,.31f)) : twilightFog * season.haze;
            var bright = storm ? new Color(.63f,.7f,.76f) : new Color(.69f,.8f,.94f) * season.haze;
            RenderSettings.fogColor = Color.Lerp(Color.Lerp(dark, bright, Day), new Color(.80f, .55f, .42f), glow * .5f);
            RenderSettings.fogDensity = storm ? (snowy ? .009f : .0052f) : Mathf.Lerp(haze, .0021f, Day) * season.thick;
            if (city) city.Day = Day;
            if (see && city && view) city.See(view.transform.position);
        }

        void LateUpdate()
        {
            if (!bound || !view || !city) return;
            // A rebuilt post stack reinstates its own light. Reapply only if
            // there is an actual time or storm override in this scene.
            if (preset != null && preset != WorldLook.Label) Apply();
            if (Cycle)
            {
                // The clock runs with the game, so it stands still while paused. The city looks around by itself.
                Hour = Mathf.Repeat(Hour + Time.deltaTime * 24f / (DayMinutes * 60f), 24f);
                if ((again -= Time.deltaTime) <= 0f)
                {
                    again = .1f;
                    Apply(false);
                }
            }
            if (!custom) return;
            if (rain && Condition >= 2)
            {
                bool inside = city.file != null && city.file.RoomAt(view.transform.position, out _) > 0;
                rain.enabled = !inside;
                var car = Car.Mine;
                drops.SetMatrix("_LocalCar", car ? car.transform.worldToLocalMatrix : Matrix4x4.identity);
                drops.SetVector("_CarVelocity", car && car.Drive ? car.Drive.Velocity : Vector3.zero);
                drops.SetFloat("_Driving", car ? 1 : 0);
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
            if (city) city.Day = 0f;
            Shader.SetGlobalVector(Sky, Vector4.zero);
            foreach (var (lamp, intensity) in streets)
                if (lamp) lamp.intensity = intensity;
            streets.Clear();
            if (SceneManager.GetActiveScene() == gameObject.scene && custom)
            {
                if (city && view) city.SetAmbient(view.transform.position);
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
