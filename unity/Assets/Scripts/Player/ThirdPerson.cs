using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DeadSix
{
    /// <summary>
    /// For testing: watch your own soldier over the shoulder, the same one others see. Shots still come from your eyes; the
    /// camera turns to look at whatever your eyes look at, so the crosshair stays true. Y moves the camera to the other shoulder
    /// and back, to look around a corner on your left. Only the camera moves: your soldier doesn't lean.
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

        /// <summary>Where the camera is on its way across: 1 over the right shoulder, -1 over the left.</summary>
        public float Side { get; private set; }

        Player player;
        Soldier me;
        Camera cam;

        public static ThirdPerson Create(Player player, string look)
        {
            var t = new GameObject("Third person").AddComponent<ThirdPerson>();
            t.player = player;
            t.me = Soldier.Make<Soldier>(0, "You", look, false, player.transform.position, player.move.yaw);
            t.me.silent = true;
            t.cam = new GameObject("Third person camera", typeof(Camera)) { tag = "MainCamera" }.GetComponent<Camera>();
            t.cam.transform.SetParent(t.transform, false);
            t.cam.nearClipPlane = player.view.nearClipPlane;
            t.cam.farClipPlane = player.view.farClipPlane;
            t.cam.cullingMask = player.view.cullingMask;
            t.cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            player.view.enabled = player.gunView.enabled = false;
            player.guns.Fired += t.Shot;
            t.Side = left ? -1f : 1f;
            t.LateUpdate();
            return t;
        }

        void OnDestroy()
        {
            if (me)
                Destroy(me.gameObject);
            if (!player)
                return;
            player.guns.Fired -= Shot;
            player.view.enabled = player.gunView.enabled = true;
        }

        void Shot(Weapon w) => me.ShowShot(w.id);

        void LateUpdate()
        {
            me.now = SoldierState.Of(player);
            me.transform.SetPositionAndRotation(me.now.at, Quaternion.Euler(0, me.now.yaw, 0));        // it's your own computer: nothing to smooth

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
