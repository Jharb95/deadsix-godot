using UnityEngine;
using UnityEngine.InputSystem;

namespace DeadSix
{
    /// <summary>The keys, all in one place.</summary>
    public static class Controls
    {
        /// <summary>False while the game is paused or you're down: then nothing below does anything.</summary>
        public static bool enabled
        {
            get => on && !away;
            set => on = value;
        }

        static bool on = true;

        /// <summary>The free camera of the debug menu has the keys and the mouse (FreeCam): you stand where you are meanwhile.</summary>
        public static bool away;

        /// <summary>Your hands and eyes are busy, but your legs still listen: with the map open in a raid.</summary>
        public static bool legsOnly;

        static Keyboard Legs => enabled || legsOnly ? Keyboard.current : null;
        static Keyboard Keys => enabled ? Keyboard.current : null;
        static Mouse Mouse => enabled ? Mouse.current : null;

        /// <summary>x: right, y: forward. Never longer than 1.</summary>
        public static Vector2 Walk
        {
            get
            {
                if (Legs == null)
                    return Vector2.zero;
                var v = new Vector2(Legs.dKey.ReadValue() - Legs.aKey.ReadValue(), Legs.wKey.ReadValue() - Legs.sKey.ReadValue());
                return Vector2.ClampMagnitude(v, 1f);
            }
        }

        /// <summary>How far the mouse moved this frame, in pixels; y up.</summary>
        public static Vector2 Look => Mouse?.delta.ReadValue() ?? Vector2.zero;

        public static bool Jump => Legs != null && Legs.spaceKey.wasPressedThisFrame;
        public static bool JumpHeld => Legs != null && Legs.spaceKey.isPressed;
        public static bool Sprint => Legs != null && Legs.leftShiftKey.isPressed;
        public static bool Crouch => Legs != null && (Legs.cKey.isPressed || Legs.leftCtrlKey.isPressed);
        public static bool CrouchPressed => Legs != null && (Legs.cKey.wasPressedThisFrame || Legs.leftCtrlKey.wasPressedThisFrame);
        public static bool SprintPressed => Legs != null && Legs.leftShiftKey.wasPressedThisFrame;
        public static bool Reload => Keys != null && Keys.rKey.wasPressedThisFrame;
        public static bool Aim => Mouse != null && Mouse.rightButton.isPressed;

        /// <summary>The click that ends the pause doesn't also fire: the button has to come up first.</summary>
        public static bool Fire
        {
            get
            {
                var held = Mouse != null && Mouse.leftButton.isPressed;
                if (!held && Mouse != null)
                    clickUsed = false;
                return held && !clickUsed;
            }
        }

        public static void UseClick() => clickUsed = true;

        static bool clickUsed;

        public static bool SendZombies => Keys != null && Keys.zKey.wasPressedThisFrame;
        public static bool ClearZombies => Keys != null && Keys.xKey.wasPressedThisFrame;
        public static bool Runners => Keys != null && Keys.tKey.wasPressedThisFrame;

        public static bool Use => Keys != null && Keys.eKey.wasPressedThisFrame || Pad != null && Pad.buttonNorth.wasPressedThisFrame;
        public static bool UseHeld => Keys != null && Keys.eKey.isPressed;
        public static bool Knife => Keys != null && (Keys.vKey.wasPressedThisFrame || Keys.fKey.wasPressedThisFrame);
        public static bool Plate => Keys != null && Keys.gKey.isPressed;

        /// <summary>Out of your eyes, or over your shoulder.</summary>
        public static bool ChangeView => Keys != null && Keys.pKey.wasPressedThisFrame;

        /// <summary>In third person: the camera goes to your other shoulder.</summary>
        public static bool SwapShoulder => Keys != null && Keys.yKey.wasPressedThisFrame;

        // ================================================================= in a car, with the keys or a controller
        static Gamepad Pad => enabled || legsOnly ? Gamepad.current : null;

        /// <summary>1: full speed ahead, -1: brake, and then backwards. W and S, or the triggers.</summary>
        public static float Gas => Mathf.Clamp((Legs == null ? 0f : Legs.wKey.ReadValue() - Legs.sKey.ReadValue()) + (Pad == null ? 0f : Pad.rightTrigger.ReadValue() - Pad.leftTrigger.ReadValue()), -1f, 1f);

        /// <summary>Gas and brake at once: W and S, or both triggers.</summary>
        public static bool Burnout => Legs != null && Legs.wKey.isPressed && Legs.sKey.isPressed || Pad != null && Pad.rightTrigger.ReadValue() > 0.5f && Pad.leftTrigger.ReadValue() > 0.5f;

        /// <summary>x: to the right, y: forward. A D and W S, or the left stick. Steers, and turns the car while it's in the air.</summary>
        public static Vector2 Lean
        {
            get
            {
                var v = Pad == null ? Vector2.zero : Pad.leftStick.ReadValue();
                if (Legs != null)
                    v += new Vector2(Legs.dKey.ReadValue() - Legs.aKey.ReadValue(), Legs.wKey.ReadValue() - Legs.sKey.ReadValue());
                return new Vector2(Mathf.Clamp(v.x, -1f, 1f), Mathf.Clamp(v.y, -1f, 1f));
            }
        }

        public static bool Handbrake => JumpHeld || Pad != null && Pad.rightShoulder.isPressed;
        public static bool Turbo => Sprint || Legs != null && Legs.rightShiftKey.isPressed || Pad != null && Pad.buttonSouth.isPressed;
        public static bool CarView => Keys != null && Keys.vKey.wasPressedThisFrame || Pad != null && Pad.selectButton.wasPressedThisFrame;

        /// <summary>The right stick, for looking around while you drive.</summary>
        public static Vector2 LookStick => enabled && Gamepad.current != null ? Gamepad.current.rightStick.ReadValue() : Vector2.zero;

        /// <summary>1, 2 or 3 for the gun in that place, otherwise 0.</summary>
        public static int GunPlace => Keys == null ? 0 : Keys.digit1Key.wasPressedThisFrame ? 1 : Keys.digit2Key.wasPressedThisFrame ? 2 : Keys.digit3Key.wasPressedThisFrame ? 3 : 0;

        /// <summary>1 for the next gun, -1 for the one before, 0 for neither.</summary>
        public static int NextGun
        {
            get
            {
                var turn = Mouse?.scroll.ReadValue().y ?? 0f;
                if (turn < 0f || Keys != null && Keys.qKey.wasPressedThisFrame)
                    return 1;
                return turn > 0f ? -1 : 0;
            }
        }

        // these work while paused too
        public static bool Pause => Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        public static bool Speed => Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame;
        public static bool Scores => Keyboard.current != null && Keyboard.current.tabKey.isPressed;
        public static bool Click => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

        public static bool Pressed(Key key) => Keyboard.current != null && Keyboard.current[key].wasPressedThisFrame;
    }

    /// <summary>Your own settings. They're remembered on this computer.</summary>
    public static class Prefs
    {
        public static float mouseSpeed = PlayerPrefs.GetFloat("mouseSpeed", 0.25f);     // degrees for each pixel
        public static float fieldOfView = PlayerPrefs.GetFloat("fieldOfView", 80f);
        public static float volume = PlayerPrefs.GetFloat("volume", 0.7f);                 // of everything
        public static readonly float[] loud = Loud();                                       // and of each Sfx.Kind, 0..1
        public static bool fewerPixels = PlayerPrefs.GetInt("fewerPixels", 1) == 1;         // when that's needed to keep it smooth, see Smooth
        public static Smooth.Looks look = (Smooth.Looks)Mathf.Clamp(PlayerPrefs.GetInt("look", 1), 0, 2);
        public static bool waitForScreen = PlayerPrefs.GetInt("waitForScreen", 0) == 1;     // v-sync
        public static string body = PlayerPrefs.GetString("body", "man") == "woman" ? "woman" : "man";      // which of the base bodies is you, see SoldierLooks
        public static string outfit = PlayerPrefs.GetString("outfit", "Block");             // what you wear on it: an outfit's name or pieces, see Wardrobe. "": nothing
        public static bool holdCrouch = PlayerPrefs.GetInt("holdCrouch", 0) == 1;           // or you stay down until you press it again
        public const float AimMouseSpeed = 0.7f;        // share of that while aiming

        static string LoudKey(int kind) => "volume_" + ((Sfx.Kind)kind).ToString().ToLowerInvariant();

        static float[] Loud()
        {
            var all = new float[Sfx.Kinds];
            for (var i = 0; i < all.Length; i++)
                all[i] = Mathf.Clamp01(PlayerPrefs.GetFloat(LoudKey(i), 1f));
            return all;
        }

        public static void Save()
        {
            PlayerPrefs.SetFloat("mouseSpeed", mouseSpeed);
            PlayerPrefs.SetFloat("fieldOfView", fieldOfView);
            PlayerPrefs.SetFloat("volume", volume);
            for (var i = 0; i < loud.Length; i++)
                PlayerPrefs.SetFloat(LoudKey(i), loud[i]);
            PlayerPrefs.SetInt("fewerPixels", fewerPixels ? 1 : 0);
            PlayerPrefs.SetInt("look", (int)look);
            PlayerPrefs.SetInt("waitForScreen", waitForScreen ? 1 : 0);
            PlayerPrefs.SetInt("holdCrouch", holdCrouch ? 1 : 0);
            PlayerPrefs.SetString("body", body);
            PlayerPrefs.SetString("outfit", outfit);
            PlayerPrefs.Save();
            AudioListener.volume = volume;
            Sfx.Refresh();
        }
    }
}
