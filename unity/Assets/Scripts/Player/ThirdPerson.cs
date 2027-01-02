using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DeadSix
{
    /// <summary>
    /// P, in every mode: watch your own soldier over the shoulder, the same one others see. Shots still come from your eyes; the
    /// camera turns to look at whatever your eyes look at, so the crosshair stays true. Y moves the camera to the other shoulder
    /// and back, to look around a corner on your left. Only the camera moves: your soldier doesn't lean.
    /// While you're down, in a car or on a rope you look out of your own eyes again: those have views of their own.
    /// </summary>
    public class ThirdPerson : MonoBehaviour
    {
        static readonly Vector3 shoulder = new Vector3(0.65f, 0.2f, -2.7f), aiming = new Vector3(0.55f, 0.12f, -1.5f);     // from your eyes
        const float Round = 0.2f;               // keeps the picture out of walls
        const float LeastFov = 45f;             // a sniper's zoom is meant for the scope, not for this
        const float HideBody = 0.8f;            // squeezed against a wall: don't look through your own head
        const float SwapTime = 0.18f;           // seconds from one shoulder to the other

        /// <summary>The shoulder you chose, kept for the next time you turn this view on.</summary>
        public static bool left;

        /// <summary>You chose this view: the next mode you play starts in it too.</summary>
        public static bool wanted;

        /// <summary>You see yourself from behind right now, so no other body of yours should be drawn.</summary>
        public static bool Showing { get; private set; }

        class Self : Soldier
        {
            protected override bool Person => false;            // others don't make room for it: they already do for you
        }

        /// <summary>Where the camera is on its way across: 1 over the right shoulder, -1 over the left.</summary>
        public float Side { get; private set; }

        /// <summary>The soldier you watch.</summary>
        public Soldier Me => me;

        Player player;
        Soldier me;
        Camera cam;
        string worn;

        public static ThirdPerson Create(Player player)
        {
            var t = new GameObject("Third person").AddComponent<ThirdPerson>();
            t.player = player;
            t.Dress();
            t.cam = new GameObject("Third person camera", typeof(Camera)) { tag = "MainCamera" }.GetComponent<Camera>();
            t.cam.transform.SetParent(t.transform, false);
            t.cam.nearClipPlane = player.view.nearClipPlane;
            t.cam.farClipPlane = player.view.farClipPlane;
            t.cam.cullingMask = player.view.cullingMask;
            t.cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            t.cam.enabled = false;
            player.guns.Fired += t.Shot;
            t.Side = left ? -1f : 1f;
            t.LateUpdate();
            return t;
        }

        /// <summary>The soldier that shows you, in what you wear now: a team or a job can change that.</summary>
        void Dress()
        {
            if (me)
                Destroy(me.gameObject);
            worn = player.guns.Wears;
            me = Soldier.Make<Self>(0, "You", worn, false, player.transform.position, player.move.yaw);
            me.silent = true;
            me.Hide(!Showing);
        }

        void OnDestroy()
        {
            if (me)
                Destroy(me.gameObject);
            if (player)
            {
                player.guns.Fired -= Shot;
                Show(false);
            }
            Showing = false;
        }

        /// <summary>From behind, or out of your own eyes for a while. The gun in your hands is drawn on top of what your eyes see, so it goes with them.</summary>
        void Show(bool behind)
        {
            Showing = behind;
            if (player.view.enabled == !behind)
                return;
            if (cam)
                cam.enabled = behind;
            player.view.enabled = !behind;
            if (me)
                me.Hide(!behind);
            DeadSixGraphics.WorldLook.Move(behind ? cam : player.view);
        }

        void Shot(Weapon w) => me.ShowShot(w.id);

        void LateUpdate()
        {
            if (!player)
            {
                Destroy(gameObject);
                return;
            }
            if (player.guns.Wears != worn)
                Dress();
            Show(FreeCam.On || player.alive && !player.move.seat && !Car.Mine);
            if (!Showing)
                return;
            me.now = SoldierState.Of(player);
            me.transform.SetPositionAndRotation(me.now.at, Quaternion.Euler(0, me.now.yaw, 0));        // it's your own computer: nothing to smooth
            if (FreeCam.On)
            {
                // the camera flies on its own, and you see all of yourself from wherever it is
                me.Model.gameObject.SetActive(!me.Sits);
                FreeCam.Place(cam);
                return;
            }

            if (Controls.SwapShoulder)
                left = !left;
            Side = Mathf.MoveTowards(Side, left ? -1f : 1f, 2f * Time.deltaTime / SwapTime);

            var eye = player.view.transform;
            var beside = Vector3.Lerp(shoulder, aiming, player.guns.aim);
            beside.x *= Mathf.SmoothStep(-1f, 1f, (Side + 1f) / 2f);          // eases out of one shoulder and into the other
            var to = eye.rotation * beside;
            if (!player.move.flying && Physics.SphereCast(eye.position, Round, to.normalized, out var wall, to.magnitude, 1 << Layers.World))
                to = to.normalized * wall.distance;
            me.Model.gameObject.SetActive(to.magnitude > HideBody);
            var seen = Physics.Raycast(eye.position, eye.forward, out var hit, 250f, Layers.Shootable) ? Mathf.Max(hit.distance, 1f) : 250f;
            var at = eye.position + to;
            cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(eye.position + eye.forward * seen - at, eye.up));
            cam.fieldOfView = Mathf.Max(player.view.fieldOfView, LeastFov);
        }
    }
}
