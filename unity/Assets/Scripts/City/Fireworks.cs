using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// Fireworks over the bank that write WHALE in the sky, see RaidGame.Whale.cs. Each letter is a pattern shell, the way real ones do it: it
    /// climbs, bursts, and its stars fly out into the shape of the letter and hang there.
    ///
    /// The times come from footage of real shells over Phnom Penh, looked at frame by frame: half as wide as it gets after a sixth of a
    /// second, three quarters after half a second, all of it after one. The stars draw streaks of gold first and only then take on their
    /// color, some change it once more after a second, and they're out after two. The whole sky glows along, and smoke stays behind.
    ///
    /// All of it is two meshes, one of light and one of smoke, that are written again every frame while it lasts.
    /// </summary>
    public class Fireworks : MonoBehaviour
    {
        const string Word = "WHALE";
        const float LetterTall = 20f, LetterWide = 14f, LetterStep = 18f;       // metres
        const float StarEvery = 1.35f;                  // metres between the stars of a letter
        const float Behind = 45f;                       // the word hangs this far behind the front of the bank
        const float Lowest = 60f, Highest = 150f;       // over the street: as low as it can be without a roof in front of it, from where you are
        const float Under = 13f;                        // metres under the middle of the word that you should see too
        const float FullSize = 85f;                     // metres away: from further it's drawn larger
        const float FirstLetter = 3.2f, NextLetter = 0.45f, WordEnds = 12.5f;       // seconds
        const float Opens = 3.2f;                       // how quickly the stars slow down
        const float Climbs = 1.35f;                     // seconds from the ground to the burst
        const float Sound = 343f;                       // metres a second
        const int MostLights = 6000, MostPuffs = 160;
        const float Lamp = 0.42f;                       // how bright the street gets

        static readonly Color gold = new Color(1f, 0.56f, 0.2f), ocean = new Color(0.16f, 0.62f, 1f), amber = new Color(1f, 0.7f, 0.26f), red = new Color(1f, 0.1f, 0.16f), green = new Color(0.2f, 1f, 0.42f),
            violet = new Color(0.66f, 0.24f, 1f), silver = new Color(0.85f, 0.92f, 1f);

        // the strokes of each letter, in a square from 0 to 1
        static readonly Dictionary<char, Vector2[][]> strokes = new Dictionary<char, Vector2[][]>
        {
            ['W'] = new[] { Line(0f, 1f, 0.24f, 0f, 0.5f, 0.68f, 0.76f, 0f, 1f, 1f) },
            ['H'] = new[] { Line(0f, 1f, 0f, 0f), Line(1f, 1f, 1f, 0f), Line(0f, 0.5f, 1f, 0.5f) },
            ['A'] = new[] { Line(0f, 0f, 0.5f, 1f, 1f, 0f), Line(0.2f, 0.36f, 0.8f, 0.36f) },
            ['L'] = new[] { Line(0f, 1f, 0f, 0f, 1f, 0f) },
            ['E'] = new[] { Line(1f, 1f, 0f, 1f, 0f, 0f, 1f, 0f), Line(0f, 0.52f, 0.82f, 0.52f) },
        };

        struct Star
        {
            public Vector3 to;                          // where it ends up, from the middle of the burst
            public float life, change, size, blinks;    // change: when it takes on its second color
        }

        class Shell
        {
            public Vector3 from, over, middle;                  // over: it climbs towards this first, so it clears the roof
            public float bursts, life, wide, sinks, streak;     // streak: seconds of its way that glow behind a star
            public Color first, second;
            public Star[] stars;
            public Puff[] puffs;
            public bool lifted, heard, crackles, crackled, big;
        }

        struct Puff
        {
            public Vector3 at, drifts;
            public float size, turn;
        }

        /// <summary>The ones that are going on, or null.</summary>
        public static Fireworks Now;

        readonly List<Shell> shells = new List<Shell>();
        readonly System.Random dice = new System.Random(5);     // the same show on every computer
        Sheet lights, smoke;
        Light lamp;
        Vector3 right, rise, middle, eye;               // rise: up along the letters. They lean over, so you look straight at them
        float scale, t, ends, open = 1f;                // open: 0 when there's a roof over you, 1 under the sky

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => Now = null;

        public static void Show(BankDoor bank)
        {
            if (Now)
                return;
            var go = new GameObject("Fireworks");
            go.transform.SetParent(bank.transform.parent, false);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Now = go.AddComponent<Fireworks>();
            Now.Plan(bank);
        }

        void OnDestroy()
        {
            lights?.Clear();
            smoke?.Clear();
            if (Now == this)
                Now = null;
        }

        // ================================================================= the plan
        void Plan(BankDoor bank)
        {
            eye = Camera.main ? Camera.main.transform.position : bank.Place;
            var under = bank.Front.MultiplyPoint3x4(new Vector3(0f, 0f, -Behind));
            // everybody can read it, also from behind the bank
            var away = under - eye;
            away.y = 0f;
            away = away.magnitude < 8f ? bank.Front.MultiplyVector(Vector3.back) : away.normalized;
            right = Vector3.Cross(Vector3.up, away);
            for (var high = Lowest; high <= Highest; high += 3f)
            {
                middle = under + Vector3.up * high;
                scale = Mathf.Clamp(Vector3.Distance(eye, middle) / FullSize, 1f, 1.7f);
                rise = Vector3.Cross((middle - eye).normalized, right);
                if (Seen(-1f) && Seen(0f) && Seen(1f))
                    break;
            }

            // one over each window to begin with
            foreach (var side in new[] { -1, 1 })
            {
                var s = Ball(side * 17f, 0f, side < 0 ? 1.45f : 1.75f, 10f, 80, gold, silver);
                s.from = bank.Window(side) + bank.Front.MultiplyVector(Vector3.forward) * 1.2f;
                s.over = s.from + bank.Front.MultiplyVector(Vector3.forward) * 3f + Vector3.up * ((s.middle.y - s.from.y) * 0.8f);
            }
            for (var i = 0; i < Word.Length; i++)
                Letter(Word[i], (i - (Word.Length - 1) * 0.5f) * LetterStep, FirstLetter + i * NextLetter);
            // beside the word while it hangs there, never in front of it
            Ball(-66f, -8f, 6.6f, 13f, 110, red, green);
            Ball(67f, -3f, 7.7f, 13f, 110, violet, silver);
            Ball(-68f, 7f, 8.9f, 14f, 120, green, violet);
            Ball(66f, -10f, 10f, 13f, 110, red, gold);
            // and everything at once when it's gone
            Ball(0f, 2f, 12.9f, 22f, 190, red, ocean);
            Ball(-30f, -6f, 13.4f, 16f, 130, violet, green);
            Ball(31f, -4f, 13.7f, 16f, 130, green, red);
            Ball(-14f, 10f, 14.3f, 17f, 130, silver, ocean, true);
            Ball(16f, 11f, 14.6f, 17f, 130, gold, red, true);
            Ball(0f, 14f, 15.6f, 26f, 210, gold, gold, true, true);
            foreach (var s in shells)
                ends = Mathf.Max(ends, s.bursts + s.life + 5f);

            lights = new Sheet("Fireworks light", MostLights, Looks.Glow(new Color(2.4f, 2.4f, 2.4f)), transform);
            smoke = new Sheet("Fireworks smoke", MostPuffs, Looks.Smoke, transform);
            lamp = new GameObject("Fireworks lamp").AddComponent<Light>();
            lamp.transform.SetParent(transform, false);
            lamp.transform.position = middle;
            lamp.type = LightType.Point;
            lamp.range = Vector3.Distance(eye, middle) * 3f;
            lamp.intensity = 0f;
            lamp.shadows = LightShadows.None;
        }

        /// <summary>Nothing in front of the lower edge of the word. side: -1 to 1, along it.</summary>
        bool Seen(float side)
        {
            var to = middle + right * (side * LetterStep * 2.4f * scale) - rise * (Under * scale) - eye;
            return !Physics.Raycast(eye, to.normalized, out _, to.magnitude, 1 << Layers.World, QueryTriggerInteraction.Ignore);
        }

        static Vector2[] Line(params float[] xy)
        {
            var line = new Vector2[xy.Length / 2];
            for (var i = 0; i < line.Length; i++)
                line[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
            return line;
        }

        float Roll(float from, float to) => Mathf.Lerp(from, to, (float)dice.NextDouble());
        Vector3 Any() => new Vector3(Roll(-1f, 1f), Roll(-1f, 1f), Roll(-1f, 1f));

        Shell Add(float x, float y, float bursts, float wide, float life, Color first, Color second, List<Star> stars)
        {
            var at = middle + (right * x + rise * y) * scale;
            wide *= scale;
            var from = new Vector3(at.x, middle.y - 45f, at.z);
            var s = new Shell
            {
                middle = at, from = from + right * Roll(-3f, 3f), over = Vector3.Lerp(from, at, 0.8f) + right * Roll(-3f, 3f), bursts = bursts, wide = wide, life = life,
                first = first, second = second, stars = stars.ToArray(), puffs = new Puff[6],
            };
            for (var i = 0; i < s.puffs.Length; i++)
                s.puffs[i] = new Puff { at = Any() * (wide * 0.32f), drifts = Any() * 0.5f + Vector3.up * 0.25f, size = wide * Roll(0.5f, 0.9f), turn = Roll(0f, 360f) };
            shells.Add(s);
            return s;
        }

        /// <summary>A round shell: all of its stars fly out equally far.</summary>
        Shell Ball(float x, float y, float bursts, float wide, int count, Color first, Color second, bool crackles = false, bool willow = false)
        {
            var life = willow ? 4.4f : Roll(1.9f, 2.2f);
            var stars = new List<Star>();
            for (var i = 0; i < count; i++)
            {
                // evenly over the ball, but not neatly
                var up = 1f - 2f * (i + 0.5f) / count;
                var a = i * 2.39996f;
                var way = (new Vector3(Mathf.Cos(a) * Mathf.Sqrt(1f - up * up), up, Mathf.Sin(a) * Mathf.Sqrt(1f - up * up)) + Any() * 0.09f).normalized;
                stars.Add(new Star { to = way * (wide * scale * Roll(0.93f, 1.04f)), life = life * Roll(0.82f, 1.08f), change = Roll(0.95f, 1.3f), size = Roll(0.5f, 0.68f) * scale, blinks = Roll(0f, 9f) });
            }
            var s = Add(x, y, bursts, wide, life, first, second, stars);
            (s.crackles, s.big) = (crackles, wide > 20f);
            (s.sinks, s.streak) = willow ? (3.4f, 0.75f) : (2.2f, 0.16f);
            return s;
        }

        void Letter(char letter, float x, float bursts)
        {
            var stars = new List<Star>();
            foreach (var line in strokes[letter])
                for (var i = 0; i + 1 < line.Length; i++)
                {
                    Vector2 Metres(Vector2 p) => new Vector2((p.x - 0.5f) * LetterWide, (p.y - 0.5f) * LetterTall);
                    var (a, b) = (Metres(line[i]), Metres(line[i + 1]));
                    var many = Mathf.Max(Mathf.RoundToInt(Vector2.Distance(a, b) / StarEvery), 1);
                    for (var k = i == 0 ? 0 : 1; k <= many; k++)            // a corner belongs to the stroke before it
                    {
                        var p = Vector2.Lerp(a, b, (float)k / many);
                        stars.Add(new Star
                        {
                            to = (right * p.x + rise * p.y + Any() * 0.26f) * scale, life = WordEnds - bursts + Roll(-0.7f, 0.5f), change = 1e9f, size = Roll(0.56f, 0.76f) * scale, blinks = Roll(0f, 9f),
                        });
                    }
                }
            var s = Add(x, 0f, bursts, LetterTall * 0.5f, WordEnds - bursts, amber, amber, stars);
            (s.sinks, s.streak) = (0.35f, 0.16f);
        }

        // ================================================================= the show
        /// <summary>How far out a star is, from 0 to 1, this long after the burst.</summary>
        static float Out(float s) => 1f - Mathf.Exp(-Opens * Mathf.Max(s, 0f));

        /// <summary>Falling through air: quicker and quicker, up to a point.</summary>
        static float Sunk(float s) => s <= 0f ? 0f : s - 1f + Mathf.Exp(-s);

        void LateUpdate()
        {
            t += Mathf.Min(Time.deltaTime, 0.05f);
            if (t > ends)
            {
                Destroy(gameObject);
                return;
            }
            var cam = Camera.main;
            if (cam)
                eye = cam.transform.position;
            var roof = Physics.Raycast(eye, Vector3.up, out _, 40f, 1 << Layers.World, QueryTriggerInteraction.Ignore);
            open = Mathf.MoveTowards(open, roof ? 0f : 1f, Time.deltaTime * 4f);
            var (glow, bright) = (Color.black, 0f);
            lights.Begin(eye);
            smoke.Begin(eye);
            foreach (var s in shells)
            {
                var since = t - s.bursts;
                Hear(s, since);
                if (since < 0f)
                {
                    Climb(s, 1f + since / Climbs);
                    continue;
                }
                var shines = Shines(s, since, out var color);
                glow += color * shines;
                bright += shines;
                Smoke(s, since, color * shines);
                if (since > s.life * 1.1f)
                    continue;
                lights.Dot(s.middle, s.wide * 3.4f, Fade(color, 0.075f * shines));      // the sky around it
                lights.Dot(s.middle, s.wide * 1.3f, Fade(Color.Lerp(Color.white, color, 0.4f), Mathf.Exp(-since * 14f)));
                Stars(s, since);
            }
            lights.Finish();
            smoke.Finish();
            // no shadows, so it would shine through roofs
            lamp.intensity = Lamp * (lamp.transform.position - eye).sqrMagnitude * Mathf.Min(bright, 1.6f) * open;
            lamp.enabled = lamp.intensity > 1f;
            if (bright > 0.001f)
                lamp.color = glow * (1f / bright);
        }

        static Color Fade(Color c, float a) => new Color(c.r, c.g, c.b, Mathf.Clamp01(a));

        /// <summary>How much light the whole shell gives, and of what color.</summary>
        static float Shines(Shell s, float since, out Color color)
        {
            color = Color.Lerp(Color.Lerp(gold, s.first, (since - 0.25f) / 0.3f), s.second, (since - 0.95f) / 0.35f);
            var burns = Mathf.Clamp01((s.life - since) / 0.5f);
            return (0.75f * Mathf.Exp(-since * 9f) + (s.life > 5f ? 0.12f : 0.5f) * burns) * (s.big ? 1.3f : 1f);
        }

        void Climb(Shell s, float k)
        {
            if (k <= 0f)
                return;
            Vector3 At(float q)
            {
                q = Mathf.Clamp01(q);
                q = 1f - (1f - q) * Mathf.Sqrt(1f - q);         // slower and slower
                return Vector3.Lerp(Vector3.Lerp(s.from, s.over, q), Vector3.Lerp(s.over, s.middle, q), q);
            }
            for (var i = 0; i < 7; i++)                 // sparks that hang behind it
            {
                var q = k - 0.03f * (i + 1);
                if (q > 0f)
                    lights.Streak(At(q), At(q - 0.05f), 0.4f * scale, Fade(gold, 0.5f * (1f - i / 7f)));
            }
            lights.Dot(At(k), 0.6f * scale, new Color(1f, 0.85f, 0.6f, 0.9f));
        }

        void Stars(Shell s, float since)
        {
            var (now, before, tail) = (Out(since), Out(since - 0.035f), Out(since - s.streak));
            var wind = right * 0.35f;
            Vector3 Fallen(float a) => s.middle + Vector3.down * (s.sinks * Sunk(a)) + wind * Mathf.Max(a, 0f);
            var (here, there, back) = (Fallen(since), Fallen(since - 0.035f), Fallen(since - s.streak));
            var lit = Mathf.Clamp01((since - 0.3f) / 0.25f);                // from gold to its color
            foreach (var star in s.stars)
            {
                var left = star.life - since;
                if (left <= 0f)
                    continue;
                var a = Mathf.Clamp01(left / 0.55f);
                a *= 0.86f + 0.14f * Mathf.Sin(t * 31f + star.blinks * 7f);
                if (left < 0.9f && Mathf.Sin(t * 47f + star.blinks * 11f) < 0f)      // it sputters before it goes out
                    a *= 0.45f;
                var color = Color.Lerp(gold, Color.Lerp(s.first, s.second, (since - star.change) * 5f), lit);
                var at = here + star.to * now;
                if ((at - (back + star.to * tail)).sqrMagnitude > 0.09f)
                    lights.Streak(at, back + star.to * tail, star.size * 0.62f, Fade(Color.Lerp(gold, color, 0.35f), 0.42f * a));
                lights.Streak(at, there + star.to * before, star.size * 2.3f, Fade(color, 0.42f * a));
                lights.Streak(at, there + star.to * before, star.size, Fade(Color.Lerp(color, Color.white, 0.4f), a));
                if (s.life > 5f)                        // the letters burn long, and glitter drips off them
                {
                    var drips = Mathf.Repeat(t * 1.7f + star.blinks, 1f);
                    var from = at + Vector3.down * (drips * 2.6f * scale);
                    lights.Streak(from, from + Vector3.up * (0.9f * scale), star.size * 0.4f, Fade(gold, 0.6f * a * lit * (1f - drips)));
                }
            }
        }

        /// <summary>Gray clouds where it burst, in the light of whatever is burning there now.</summary>
        void Smoke(Shell s, float since, Color light)
        {
            var a = 0.16f * Mathf.Clamp01(since / 0.5f) * Mathf.Clamp01((s.life + 4.5f - since) / 4f);
            var c = new Color(0.10f, 0.14f, 0.24f) + light * 0.3f;
            foreach (var p in s.puffs)
                smoke.Dot(s.middle + p.at * (0.5f + 0.5f * Out(since)) + p.drifts * since + right * (0.8f * since), p.size * (0.5f + 0.5f * Out(since) + 0.05f * since), Fade(c, a), p.turn);
        }

        /// <summary>The thump of the mortar, and the bang as late as it would be from there.</summary>
        void Hear(Shell s, float since)
        {
            void From(Vector3 at, string sound, float loud, float pitch)
            {
                var way = at - eye;                     // close to your ear: sounds of the game end after 60 metres
                Sfx.PlayAt(sound, eye + way.normalized * 5f, loud - 14f * Mathf.Log10(Mathf.Max(way.magnitude / 70f, 0.7f)) - 9f * (1f - open), pitch);
            }
            if (!s.lifted && since > -Climbs)
            {
                s.lifted = true;
                From(s.from, "firework_lift", -7f, Random.Range(0.92f, 1.08f));
            }
            var late = since - Vector3.Distance(eye, s.middle) / Sound;
            if (!s.heard && late > 0f)
            {
                s.heard = true;
                From(s.middle, "firework_burst" + Random.Range(1, 4), s.life > 5f ? -4f : s.big ? 0f : -2f, Random.Range(0.94f, 1.06f) * (s.big ? 0.8f : 1f));
            }
            if (s.crackles && !s.crackled && late > 0.9f)
            {
                s.crackled = true;
                From(s.middle, "firework_crackle", -6f, Random.Range(0.95f, 1.05f));
            }
        }

        // ================================================================= drawing
        /// <summary>One mesh of squares that all face you.</summary>
        class Sheet
        {
            readonly Mesh mesh;
            readonly Vector3[] points;
            readonly Color[] colors;
            readonly int most;
            Vector3 eye;
            int count, before;

            public Sheet(string name, int most, Material look, Transform parent)
            {
                this.most = most;
                points = new Vector3[most * 4];
                colors = new Color[most * 4];
                var uv = new Vector2[most * 4];
                var faces = new int[most * 6];
                var f = new[] { 0, 2, 1, 1, 2, 3 };
                for (var i = 0; i < most; i++)
                {
                    for (var k = 0; k < 4; k++)
                        uv[i * 4 + k] = new Vector2(k % 2, k / 2);
                    for (var k = 0; k < 6; k++)
                        faces[i * 6 + k] = i * 4 + f[k];
                }
                mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.MarkDynamic();
                mesh.vertices = points;
                mesh.uv = uv;
                mesh.colors = colors;
                mesh.triangles = faces;
                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(parent, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = look;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            public void Clear() => Destroy(mesh);

            public void Begin(Vector3 from) => (eye, count) = (from, 0);

            public void Dot(Vector3 at, float size, Color color, float turn = 0f)
            {
                var ahead = (at - eye).normalized;
                var side = Vector3.Cross(Vector3.up, ahead);
                side = side.sqrMagnitude < 1e-6f ? Vector3.right : side.normalized;
                var up = Vector3.Cross(ahead, side);
                var (c, s) = (Mathf.Cos(turn * Mathf.Deg2Rad) * size * 0.5f, Mathf.Sin(turn * Mathf.Deg2Rad) * size * 0.5f);
                Square(at, side * c + up * s, up * c - side * s, color);
            }

            /// <summary>A dot that's been pulled out from one place to the other.</summary>
            public void Streak(Vector3 a, Vector3 b, float wide, Color color)
            {
                var ahead = ((a + b) * 0.5f - eye).normalized;
                var along = a - b;
                along -= ahead * Vector3.Dot(along, ahead);             // as you see it
                var far = along.magnitude;
                if (far < 0.02f)
                {
                    Dot(a, wide, color);
                    return;
                }
                along /= far;
                Square((a + b) * 0.5f, Vector3.Cross(along, ahead) * (wide * 0.5f), along * ((far + wide) * 0.5f), color);
            }

            void Square(Vector3 at, Vector3 side, Vector3 up, Color color)
            {
                if (count >= most || color.a <= 0.002f)
                    return;
                var i = count++ * 4;
                points[i] = at - side - up;
                points[i + 1] = at + side - up;
                points[i + 2] = at - side + up;
                points[i + 3] = at + side + up;
                for (var k = 0; k < 4; k++)
                    colors[i + k] = color;
            }

            public void Finish()
            {
                for (var i = count * 4; i < before * 4; i++)            // the ones it no longer needs become nothing
                    points[i] = Vector3.zero;
                before = count;
                mesh.vertices = points;
                mesh.colors = colors;
                mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 4000f);
            }
        }
    }
}
