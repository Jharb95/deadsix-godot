using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using static UnityEngine.Mathf;

namespace Redline
{
    // Only consume a wheel after explicit opt-in. A matching profile permits a
    // quick reconnect, but plugging in a device never hands it control.
    public static class PhysicalWheel
    {
        const string Pref = "Redline.Joystick.v1";
        static readonly string[] Steps = {
            "Center wheel and release pedals", "Full right", "Full left",
            "Center wheel, full throttle only", "Full brake only",
            "Full clutch only (Space skips)", "Center wheel and release pedals"
        };
        [System.Serializable]
        sealed class Profile
        {
            public string id;
            public float[] rest, travel = new float[4];
            public int[] axis = { -1, -1, -1, -1 };
            public float left;

            public bool Matches(string deviceId, int count)
            {
                if (id!=deviceId || rest?.Length!=count || travel?.Length!=4 || axis?.Length!=4 ||
                    !(left*travel[0]<0 && Abs(left)>.2f)) return false;
                for (int i=0;i<4;i++)
                {
                    if (i==3 && axis[i]==-1) continue;
                    if (axis[i]<0 || axis[i]>=count || !(Abs(travel[i])>.2f)) return false;
                    for (int j=0;j<i;j++) if (axis[j]==axis[i]) return false;
                }
                return true;
            }
        }

        static Joystick device;
        static AxisControl[] axes;
        static Profile profile;
        static int step;
        static string message;
        public static bool Calibrating => profile!=null && step>=0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            profile=null;
            device=null;
            axes=null;
            message=null;
            step=-1;
        }

        static bool Ready => device!=null && device.added && device.enabled;
        static float Delta(int i) => axes[i].ReadUnprocessedValue()-profile.rest[i];
        static float Axis(int part)
        {
            int i=profile.axis[part];
            if (i<0) return 0;
            float v=Delta(i);
            if (part==0 && v*profile.travel[0]<0) return -InverseLerp(.018f,1,v/profile.left);
            return InverseLerp(part==0?.018f:.045f,1,v/profile.travel[part]);
        }

        public static bool Read(ref DriverInput input)
        {
            if (profile==null || step>=0 || !Ready || !DeadSix.Controls.enabled) return false;
            input.steer=Axis(0);
            input.gas=Axis(1);
            input.brake=Axis(2);
            input.clutch=Max(input.clutch,Axis(3));
            input.wheel=true;
            return true;
        }

        static string Setup(bool force)
        {
            Reset();
            device=Joystick.current;
            if (!Ready) return "No supported joystick wheel. Keyboard active.";
            var controls=new List<AxisControl>();
            string id=device.layout+"|"+device.description.manufacturer+"|"+device.description.product;
            foreach (var control in device.allControls)
            {
                if (!(control is AxisControl a) || a is ButtonControl || a.synthetic) continue;
                // Some layouts alias the same physical axis as multiple controls.
                if (controls.Exists(b=>b.stateBlock.byteOffset==a.stateBlock.byteOffset &&
                                       b.stateBlock.bitOffset==a.stateBlock.bitOffset)) continue;
                controls.Add(a);
                id+="|"+a.path;
            }
            if (controls.Count<3) return "Wheel needs separate steering, throttle and brake axes.";
            axes=controls.ToArray();
            if (!force && PlayerPrefs.HasKey(Pref))
            {
                try
                {
                    var saved=JsonUtility.FromJson<Profile>(PlayerPrefs.GetString(Pref));
                    if (saved!=null && saved.Matches(id,axes.Length))
                    {
                        profile=saved;
                        step=6;
                        return Prompt();
                    }
                }
                catch (System.ArgumentException) { /* Replace invalid profiles only after calibration. */ }
            }
            profile=new Profile { id=id, rest=new float[axes.Length] };
            step=0;
            return Prompt();
        }

        // Keep retry notices visible until the next key press. Poll runs every frame.
        static string Prompt() => message=Steps[step]+"   /   Enter   /   F10 cancel";

        public static string Poll(float speed)
        {
            if (profile!=null && !Ready) { Reset(); return "Wheel disconnected. Keyboard active."; }
            var k=Keyboard.current;
            if (k==null) return null;
            if (k.f10Key.wasPressedThisFrame)
            {
                if (profile!=null && !k.shiftKey.isPressed) { Reset(); return "Keyboard active."; }
                if (speed>.3f) return "Stop before wheel setup.";
                return Setup(k.shiftKey.isPressed);
            }
            if (!Calibrating) return null;
            if (speed>.3f) { Reset(); return "Wheel setup canceled while moving."; }
            if (step==5 && k.spaceKey.wasPressedThisFrame) { step++; return Prompt(); }
            if (!k.enterKey.wasPressedThisFrame && !k.numpadEnterKey.wasPressedThisFrame) return message;
            if (step==0)
            {
                for (int i=0;i<axes.Length;i++) profile.rest[i]=axes[i].ReadUnprocessedValue();
            }
            else if (step==6)
            {
                for (int i=0;i<4;i++) if (Abs(Axis(i))>.08f)
                    return message="Center wheel and release pedals. Enter retries, Shift + F10 recalibrates.";
                PlayerPrefs.SetString(Pref,JsonUtility.ToJson(profile));
                PlayerPrefs.Save();
                step=-1;
                return "Wheel active. F10 keyboard, Shift + F10 recalibrate.";
            }
            else
            {
                int a=0;
                for (int i=1;i<axes.Length;i++) if (Abs(Delta(i))>Abs(Delta(a))) a=i;
                float v=Delta(a);
                if (!(Abs(v)>.2f)) return message=Steps[step]+"   /   No movement. Enter retries.";
                if (step==2)
                {
                    if (profile.axis[0]!=a || profile.travel[0]*v>=0)
                        return message="Turn the same wheel axis fully left. Enter retries.";
                    profile.left=v;
                }
                else
                {
                    int part=Max(0,step-2);
                    for (int i=0;i<part;i++) if (profile.axis[i]==a)
                        return message="Release prior control. Separate pedal axes required. Enter retries.";
                    profile.axis[part]=a;
                    profile.travel[part]=v;
                }
            }
            step++;
            return Prompt();
        }
    }
}
