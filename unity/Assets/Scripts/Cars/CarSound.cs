using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// The engine, the tires, and bumps. The engine is three sounds that never stop, at low, middle and high revs. Whichever two are closest
    /// are mixed, each a bit faster or slower so they meet at the same note. The sounds come from tools/make_car_sounds.py.
    /// </summary>
    public class CarSound : MonoBehaviour
    {
        static readonly string[] names = { "car_engine_low", "car_engine_mid", "car_engine_high" };
        static readonly float[] turns = { 1100f, 3000f, 5800f };        // how fast the engine turned in each of them, a minute
        const float Idle = 950f, Most = 7000f;
        const float Near = 5f, Far = 85f;               // metres

        Car car;
        CarDrive drive;
        float tone;                                     // every car sounds a bit different
        Sfx.Looped[] engine;
        Sfx.Looped tires, turbo;
        float on, squeal, spools;

        public void Build(Car car)
        {
            this.car = car;
            drive = car.Drive;
            // Muzz, 2026-12-29: "take the sound effects that my friend has for his E30 and apply it to my E3". So the Falke's engine, turbo,
            // tires, road and wind are his Redline.MotorSound, made as it runs, and none of the recorded loops below
            if (car.kind.id == "falke" && !drive.Sim)
                drive.InstallMotor();
            tone = car.kind.id == "falke" ? 0.94f : car.kind.id == "kaze" ? 1.05f : 0.88f;
            drive.Landed += hard => Sfx.PlayAt("car_land", transform.position, Mathf.Lerp(-16f, 0f, hard / 9f), Random.Range(0.94f, 1.06f));
            drive.Crashed += Crash;
        }

        void Crash(float hard, Vector3 at, Vector3 normal)
        {
            Sfx.PlayAt("car_crash" + Random.Range(1, 3), at, Mathf.Lerp(-18f, 2f, hard / 14f), Random.Range(0.92f, 1.08f));
            if (hard > 4f)
                Fx.Sparks(at, normal);
        }

        /// <summary>It whistles higher and louder the more it blows, and sighs when you let go.</summary>
        void Turbo()
        {
            if (!turbo && drive.Boost > 0f)
                turbo = Sfx.Loop(gameObject, "car_turbo", -90f, Near, Far);
            if (!turbo)
                return;
            if (drive.Boost <= 0f && spools > 0.55f)
            {
                Sfx.PlayAt("car_turbo_off", transform.position, -9f, Random.Range(0.95f, 1.05f));
                spools = 0.5f;                          // once
            }
            spools = Mathf.MoveTowards(spools, drive.Boost, Time.deltaTime * (drive.Boost > 0f ? 3f : 2f));
            turbo.volume = on * spools * spools * 0.28f;
            turbo.pitch = Mathf.Lerp(0.55f, 1f, spools) * Mathf.Lerp(0.9f, 1.12f, drive.Revs);
        }

        void Update()
        {
            if (drive.Sim) return; // only collision and landing cues use the original mixer
            if (drive.Motor)
            {
                drive.Motor.Cockpit = Car.Mine == car && !car.SeenFromBehind;
                return;
            }
            var runs = drive.driven || drive.Remote;
            on = Mathf.MoveTowards(on, runs ? 1f : 0f, Time.deltaTime * 2.5f);
            if (engine == null)
            {
                if (!runs)
                    return;                             // most cars never make a sound
                engine = System.Array.ConvertAll(names, n => Sfx.Loop(gameObject, n, -90f, Near, Far));
                tires = Sfx.Loop(gameObject, "car_skid", -90f, Near, Far);
                if (runs)
                    Sfx.PlayAt("car_start", transform.position, -6f, tone);
            }
            if (!tires)
                return;
            Turbo();
            var now = Mathf.Lerp(Idle, Most, drive.Revs);
            var loud = on * Mathf.Lerp(0.30f, 0.75f, drive.Push * 0.7f + drive.Revs * 0.3f);
            for (var i = 0; i < 3; i++)
            {
                // full at its own speed, gone at the next one's
                var share = now <= turns[i] ? i == 0 ? 1f : Mathf.InverseLerp(turns[i - 1], turns[i], now) : i == 2 ? 1f : Mathf.InverseLerp(turns[i + 1], turns[i], now);
                engine[i].volume = Mathf.Sin(share * Mathf.PI / 2f) * loud;
                engine[i].pitch = Mathf.Clamp(now / turns[i], 0.4f, 2.2f) * tone;
            }
            var slides = 0f;
            foreach (var w in drive.wheels)
                if (w.down)
                    slides = Mathf.Max(slides, w.slides);
            squeal = Mathf.MoveTowards(squeal, Mathf.InverseLerp(2.5f, 9f, slides), Time.deltaTime * 6f);
            tires.volume = squeal * 0.5f;
            tires.pitch = Mathf.Lerp(0.86f, 1.08f, squeal);
        }
    }
}
