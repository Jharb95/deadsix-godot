using UnityEngine;
using UnityEngine.InputSystem;

namespace DeadSix
{
    /// <summary>
    /// From the debug menu: the camera leaves you and flies on its own, through walls, to look at anything up close. You stand
    /// where you are and are seen whole, like in third person (it's that view's soldier and camera, see ThirdPerson). The game
    /// goes on. W A S D fly where you look, Space goes up and C down, Shift is fast, the mouse wheel changes how fast.
    /// Turned off, you look out of your eyes again, or over your shoulder if that's what you had.
    /// </summary>
    public class FreeCam : MonoBehaviour
    {
        const float Slowest = 0.25f, Fastest = 40f, Fast = 4f;     // metres a second, and how much Shift makes of it
        const float Steepest = 89f;

        static FreeCam now;

        /// <summary>The camera flies on its own.</summary>
        public static bool On => now;

        /// <summary>Third person once this is off: what you had before, or what you chose meanwhile.</summary>
        public static bool After;

        GameBase game;
        Vector3 at;
        float yaw, pitch, speed = 3f;

        public static void Turn(bool on, GameBase game, Player player)
        {
            if (on == On)
                return;
            if (!on)
            {
                var was = now;
                now = null;
                Destroy(was.gameObject);
                Controls.away = false;
                game.Watched = After;
                return;
            }
            var seen = Camera.main ? Camera.main.transform : player.view.transform;         // starts where you look from now
            var wanted = ThirdPerson.wanted;
            After = game.Watched;
            game.Watched = true;
            ThirdPerson.wanted = wanted;
            now = new GameObject("Free camera").AddComponent<FreeCam>();
            now.game = game;
            now.at = seen.position;
            var way = seen.forward;
            now.yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
            now.pitch = Mathf.Asin(Mathf.Clamp(way.y, -1f, 1f)) * Mathf.Rad2Deg;
            Controls.away = true;
        }

        void OnDestroy()
        {
            if (now != this)
                return;
            now = null;                 // the map is gone
            Controls.away = false;
        }

        void Update()
        {
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if (keys == null || mouse == null || Cursor.lockState != CursorLockMode.Locked)       // a menu is open, or it's paused
                return;
            var look = mouse.delta.ReadValue() * Prefs.mouseSpeed;
            yaw += look.x;
            pitch = Mathf.Clamp(pitch + look.y, -Steepest, Steepest);
            var wheel = mouse.scroll.ReadValue().y;
            if (wheel != 0f)
                speed = Mathf.Clamp(speed * (wheel > 0f ? 1.25f : 0.8f), Slowest, Fastest);
            var way = new Vector3(Held(keys.dKey.isPressed) - Held(keys.aKey.isPressed), 0f, Held(keys.wKey.isPressed) - Held(keys.sKey.isPressed));
            var up = Held(keys.spaceKey.isPressed) - Held(keys.cKey.isPressed || keys.leftCtrlKey.isPressed);
            var dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);              // its own pace, in slow motion too
            at += (Quaternion.Euler(-pitch, yaw, 0f) * Vector3.ClampMagnitude(way, 1f) + Vector3.up * up) * (speed * (keys.leftShiftKey.isPressed ? Fast : 1f) * dt);
        }

        static float Held(bool key) => key ? 1f : 0f;

        /// <summary>Puts the camera that shows the game where this one has flown to.</summary>
        public static void Place(Camera cam)
        {
            if (!now)
                return;
            cam.transform.SetPositionAndRotation(now.at, Quaternion.Euler(-now.pitch, now.yaw, 0f));
            cam.fieldOfView = Prefs.fieldOfView;
        }
    }
}
