using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DeadSix
{
    /// <summary>You: two cameras (one for the world, one for the gun in your hands), your body, your guns and your health.</summary>
    public class Player : MonoBehaviour
    {
        public const float MaxHealth = 100f;
        const float RegenDelay = 2.6f;          // seconds after the last hit
        const float RegenRate = 45f;            // health a second
        const float GunFov = 58f;

        public PlayerMove move;
        public PlayerGuns guns;
        public Transform head;
        public Camera view;                     // sees the world
        public Camera gunView;                  // sees only the gun and arms, drawn on top
        public Transform gunSpace;              // the gun layer's space, see Axes

        public float health = MaxHealth;
        public bool alive = true;
        public float hurt;                      // 1 right after a hit, fading to 0: the red flash
        float sinceHurt = 99f;

        public event Action Died;

        public static Player Create(Vector3 at, float turn)
        {
            var go = new GameObject("Player") { layer = Layers.Body, tag = "Player" };
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0, turn, 0));
            var p = go.AddComponent<Player>();
            p.Build();
            return p;
        }

        void Build()
        {
            head = new GameObject("Head").transform;
            head.SetParent(transform, false);

            var eye = new GameObject("World camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            eye.transform.SetParent(head, false);
            view = eye.GetComponent<Camera>();
            view.nearClipPlane = 0.05f;
            view.farClipPlane = 600f;
            view.cullingMask = ~(1 << Layers.Gun);
            var world = view.GetUniversalAdditionalCameraData();
            world.renderPostProcessing = true;

            gunView = new GameObject("Gun camera", typeof(Camera)).GetComponent<Camera>();
            gunView.transform.SetParent(eye.transform, false);
            gunView.nearClipPlane = 0.01f;
            gunView.farClipPlane = 20f;
            gunView.fieldOfView = GunFov;
            gunView.cullingMask = 1 << Layers.Gun;
            var over = gunView.GetUniversalAdditionalCameraData();
            over.renderType = CameraRenderType.Overlay;
            over.renderPostProcessing = true;
            over.SetRenderer(1);                        // PC_RPAsset's second renderer: no ambient occlusion, which would smear around the gun
            world.cameraStack.Add(gunView);

            gunSpace = new GameObject("Gun space").transform;
            gunSpace.SetParent(gunView.transform, false);
            gunSpace.localRotation = Quaternion.Euler(0, 180, 0);

            move = new PlayerMove(this);
            guns = new PlayerGuns(this);
        }

        void Update()
        {
            var dt = Time.deltaTime;
            sinceHurt += dt;
            hurt = Mathf.MoveTowards(hurt, 0f, dt * 1.5f);
            if (alive && sinceHurt > RegenDelay)
                health = Mathf.Min(MaxHealth, health + RegenRate * dt);
            if (dt <= 0f)
                return;                     // paused
            move.Look(guns.LookSlowdown);
            move.Walk(dt);
            guns.Update(dt);
            move.PlaceHead(dt, guns);
            guns.PlaceGun(dt);
        }

        public void TakeDamage(float amount)
        {
            if (!alive)
                return;
            health -= amount;
            sinceHurt = 0f;
            hurt = 1f;
            Sfx.Play("player_hurt", -3f, UnityEngine.Random.Range(0.95f, 1.05f));
            if (health > 0f)
                return;
            health = 0f;
            alive = false;
            Died?.Invoke();
        }

        public void StandUp(Vector3 at, float turn)
        {
            alive = true;
            health = MaxHealth;
            hurt = 0f;
            move.Teleport(at, turn);
        }
    }
}
