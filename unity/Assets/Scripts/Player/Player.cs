using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DeadSix
{
    /// <summary>You: two cameras (one for the world, one for the gun in your hands), your body, your guns and your health.</summary>
    public class Player : MonoBehaviour, IPrey
    {
        public const float GunFov = 58f;

        public PlayerMove move;
        public PlayerGuns guns;
        public Transform head;
        public Camera view;                     // sees the world
        public Camera gunView;                  // sees only the gun and arms, drawn on top
        public Transform gunSpace;              // the gun layer's space, see Axes

        public readonly Vitals vitals = new Vitals();
        public bool alive => vitals.alive;
        public float hurt;                      // 1 right after a hit, fading to 0: the red flash

        public event Action Died;
        /// <summary>You were hit: how much it took off, where it came from and who did it (either can be null).</summary>
        public event Action<float, Vector3?, object> Damaged;
        public event Action<string> GotPerk;
        public event Action<int, int> Paid;     // points came in (or went out, below 0), and what you already got for the same hit

        bool IPrey.Up => alive;
        Vector3 IPrey.Feet => transform.position;
        Vector3 IPrey.Going => move.velocity;
        bool IPrey.InAir => !move.grounded;
        void IPrey.Bite(float damage, Vector3 from, Zombie by) => TakeDamage(damage, from, by);
        void IPrey.Push(Vector3 by) => move.Push(by);

        /// <summary>You, wherever you are. Null in the menu.</summary>
        public static Player Here { get; private set; }

        public static Player Create(Vector3 at, float turn)
        {
            var go = new GameObject("Player") { layer = Layers.Body, tag = "Player" };
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0, turn, 0));
            var p = Here = go.AddComponent<Player>();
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
            hurt = Mathf.MoveTowards(hurt, 0f, dt * 1.5f);
            vitals.Tick(dt);
            if (dt <= 0f)
                return;                     // paused
            move.Look(guns.LookSlowdown);
            move.Walk(dt);
            guns.Update(dt);
            move.PlaceHead(dt, guns);
            guns.PlaceGun(dt);
        }

        /// <summary>from: where it came from, if that's known. by: who did it, whatever your game mode uses for that.</summary>
        public void TakeDamage(float amount, Vector3? from = null, object by = null)
        {
            var before = vitals.health + vitals.armor;
            var what = vitals.Damage(amount);
            if (what == Vitals.Hurt.Nothing)
                return;
            var lost = before - vitals.health - vitals.armor;
            Damaged?.Invoke(lost > 0f ? lost : amount, from, by);         // below 0: that was your last chance, see Vitals
            Feel(what);
        }

        /// <summary>
        /// For online games, where the host decides: this is your health and armor now. If it's less than it was you see and
        /// hear that you were hit, and at 0 you go down.
        /// </summary>
        public void SetHealth(float health, float armor)
        {
            var lost = vitals.health - health;
            var broke = vitals.armor > 0f && armor <= 0f;
            var scratched = armor < vitals.armor;
            vitals.health = Mathf.Max(0f, health);
            vitals.armor = armor;
            if (!vitals.alive)
                return;
            if (health <= 0f)
            {
                vitals.alive = false;
                Feel(Vitals.Hurt.Down);
            }
            else if (lost > 0f)
                Feel(broke ? Vitals.Hurt.ArmorBroke : Vitals.Hurt.Health);
            else if (scratched)
                Feel(broke ? Vitals.Hurt.ArmorBroke : Vitals.Hurt.Armor);
        }

        void Feel(Vitals.Hurt what)
        {
            if (what == Vitals.Hurt.Armor || what == Vitals.Hurt.ArmorBroke)
                Sfx.Play(what == Vitals.Hurt.Armor ? "armor_hit" : "armor_break", -4f, UnityEngine.Random.Range(0.94f, 1.06f));
            hurt = what == Vitals.Hurt.Armor ? 0.3f : 1f;
            if (what != Vitals.Hurt.Armor)
                Sfx.Play("player_hurt", -3f, UnityEngine.Random.Range(0.95f, 1.05f));
            guns.Shake(0.5f, UnityEngine.Random.Range(-0.6f, 0.6f));
            if (what != Vitals.Hurt.Down)
                return;
            guns.StopReload();
            guns.left.Stop();
            Died?.Invoke();
        }

        /// <param name="already">what you got a moment ago for the same hit: the screen shows both as one</param>
        public void Earn(int points, int already = 0)
        {
            vitals.points += points;
            Paid?.Invoke(points, already);
        }

        /// <summary>Pays for something, or says no.</summary>
        public bool Spend(int points)
        {
            if (!vitals.Spend(points))
            {
                Sfx.Play("deny", -4f);
                return false;
            }
            Paid?.Invoke(-points, 0);
            return true;
        }

        public void GivePerk(string id)
        {
            vitals.Give(id);
            GotPerk?.Invoke(id);
        }

        /// <summary>Back on your feet where you are.</summary>
        public void StandUp(float health)
        {
            vitals.StandUp(health);
            hurt = 0f;
            move.velocity = Vector3.zero;
            move.StandUp();
        }

        public void StandUp(Vector3 at, float turn)
        {
            StandUp(vitals.Most);
            move.Teleport(at, turn);
        }
    }
}
