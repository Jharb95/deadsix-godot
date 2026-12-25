using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeadSix
{
    /// <summary>
    /// The body cam of somebody your squad killed: their last half minute played back from their chest, with their squad
    /// walking around them. It isn't a recording. The host remembers everybody's route (RaidGame.RememberRoutes), and a small
    /// camera walks it again through the city.
    /// </summary>
    public class BodyCam : MonoBehaviour
    {
        const int Wide = 512, Tall = 288;
        const float Seconds = 30f;                      // of footage
        const float Fast = 2f;                          // played this much faster
        const float Eye = 1.42f;
        const float RaidStarts = 70500f;                // the time on it: seconds since midnight when a raid begins, 19:35
        static readonly Vector2 corner = new Vector2(1, 0);

        RaidGame game;
        GameObject frame;
        RawImage screen;
        Text stamp, who;
        Image dot;
        RenderTexture picture;
        Material look;
        Camera cam;
        List<RaidGame.Route> list;
        readonly List<Soldier> ghosts = new List<Soldier>();
        float t, from, until, turn;

        public bool Playing => cam;

        public static BodyCam Make(Hud hud, RaidGame game)
        {
            var b = hud.gameObject.AddComponent<BodyCam>();
            b.game = game;
            b.look = new Material(Looks.Shader("BodyCam"));
            var back = hud.Box("Body cam", new Color(0.02f, 0.025f, 0.03f, 0.95f), corner, corner, new Vector2(-40 - (Wide + 12) / 2f, 200 + (Tall + 12) / 2f), new Vector2(Wide + 12, Tall + 12));
            b.frame = back.gameObject;
            b.screen = hud.Icon(null, new Vector2(0.5f, 0.5f), Vector2.zero, Wide);
            b.screen.transform.SetParent(back.transform, false);
            b.screen.rectTransform.sizeDelta = new Vector2(Wide, Tall);
            b.screen.material = b.look;
            Text On(TextAnchor side, Vector2 where, Vector2 at)
            {
                var words = hud.Words("Body cam words", 17, side, where, at, new Vector2(470, 26));
                words.transform.SetParent(back.transform, false);
                words.fontStyle = FontStyle.Bold;
                return words;
            }
            b.stamp = On(TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(20, -14));
            b.who = On(TextAnchor.LowerLeft, Vector2.zero, new Vector2(20, 14));
            b.dot = hud.Box("Recording", new Color(1f, 0.15f, 0.1f), Vector2.one, Vector2.one, new Vector2(-26, -26), new Vector2(12, 12));
            b.dot.transform.SetParent(back.transform, false);
            b.frame.SetActive(false);
            return b;
        }

        public void Play(RaidGame.Footage footage)
        {
            Stop();
            list = footage.list;
            until = (list[0].at.Length - 1) * RaidGame.Step;
            t = from = Mathf.Max(0f, until - Seconds);
            if (!picture)
            {
                picture = new RenderTexture(Wide, Tall, 24) { name = "Body cam" };
                screen.texture = picture;
            }
            cam = new GameObject("Body cam camera").AddComponent<Camera>();
            cam.fieldOfView = 92f;
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 160f;
            cam.cullingMask = 1 << Layers.World | 1 << Layers.Ghosts;
            cam.targetTexture = picture;
            turn = Where(list[0], t).yaw;
            for (var i = 1; i < list.Count; i++)
            {
                var now = Where(list[i], t);
                var s = Soldier.Make<Soldier>(0, list[i].name, "", false, now.at, now.yaw);
                s.silent = true;
                s.DrawOn(Layers.Ghosts);
                s.Arm(list[i].gun);
                RaidGame.Dress(s, footage.team);
                ghosts.Add(s);
            }
            frame.SetActive(true);
        }

        public void Stop()
        {
            if (cam)
                Destroy(cam.gameObject);
            cam = null;
            foreach (var g in ghosts)
                if (g)
                    Destroy(g.gameObject);
            ghosts.Clear();
            if (CityMap.Now)
                CityMap.Now.alsoFrom = null;
            if (frame)
                frame.SetActive(false);
        }

        void OnDestroy()
        {
            Stop();
            if (picture)
                picture.Release();
            Destroy(picture);
            Destroy(look);
        }

        /// <summary>One person at a moment. Everybody's route ends at the kill, but not all start together.</summary>
        (Vector3 at, float yaw, float speed) Where(RaidGame.Route one, float when)
        {
            var most = one.at.Length - 1;
            var x = Mathf.Clamp(most - (until - when) / RaidGame.Step, 0f, most - 0.001f);
            var i = (int)x;
            var k = x - i;
            Vector3 before = one.at[Mathf.Max(i - 1, 0)], a = one.at[i], b = one.at[i + 1], after = one.at[Mathf.Min(i + 2, most)];
            // a smooth line through all the points
            var at = 0.5f * (2f * a + (b - before) * k + (2f * before - 5f * a + 4f * b - after) * (k * k) + (3f * a - before - 3f * b + after) * (k * k * k));
            return (at, Mathf.LerpAngle(one.yaw[i], one.yaw[i + 1], Mathf.SmoothStep(0f, 1f, k)), Mathf.Min(Vector3.Distance(a, b) / RaidGame.Step, 7f));
        }

        void Update()
        {
            if (!cam)
                return;
            var dt = Time.deltaTime;
            t += dt * Fast;
            if (t >= until + 1.2f)                      // hold the last picture for a moment, then again
                t = from;
            var when = Mathf.Min(t, until);
            var now = Where(list[0], when);
            var bob = Mathf.Sin(t * 9f) * 0.012f * now.speed / 4f;
            turn = Mathf.LerpAngle(turn, now.yaw, Mathf.Clamp01(dt * 14f));
            cam.transform.rotation = Quaternion.Euler((0.05f - bob) * Mathf.Rad2Deg, turn, Mathf.Sin(t * 4.5f) * 0.008f * now.speed * Mathf.Rad2Deg);
            cam.transform.position = now.at + Vector3.up * (Eye + bob) + Quaternion.Euler(0, turn, 0) * Vector3.forward * 0.16f;
            if (CityMap.Now)
                CityMap.Now.alsoFrom = cam.transform.position;
            for (var i = 0; i < ghosts.Count; i++)
            {
                var g = Where(list[i + 1], when);
                ghosts[i].Hear(new SoldierState { at = g.at, yaw = g.yaw, speed = g.speed, gun = list[i + 1].gun, progress = -1f, doing = g.speed > 6f ? Doing.Sprint : 0 });
            }
            stamp.text = "BODY CAM   " + TimeSpan.FromSeconds(RaidStarts + RaidGame.RaidTime - game.timeLeft - (until - t)).ToString(@"hh\:mm\:ss");
            who.text = $"{list[0].name.ToUpperInvariant()}     {Mathf.Max(Mathf.CeilToInt(until - t), 0)} s before";
            dot.enabled = Time.unscaledTime % 1f < 0.6f;
        }
    }
}
