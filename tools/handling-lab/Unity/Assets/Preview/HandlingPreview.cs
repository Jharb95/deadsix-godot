using System;
using System.Collections;
using UnityEngine;

namespace DeadSix
{
    [DefaultExecutionOrder(-200)]
    public sealed partial class HandlingPreview : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartSession()
        {
#if UNITY_EDITOR
            if (LabBench.Requested) return;
#endif
            new GameObject("Dead Six | Handling Lab").AddComponent<HandlingPreview>();
        }

        Camera eye;
        CarDrive drive;
        CarKind Kind => CarKind.All[car];
        HandlingSetup Current => tuned ? HandlingSetup.Tuned(Kind.id) : HandlingSetup.Stock;
        readonly Transform[] hubs = new Transform[4], brakes = new Transform[4];
        readonly float[] spins = new float[4];
        readonly string[] cameras = { "Chase", "Low rear", "Overhead" };
        int car=0, view;
        bool tuned=true, paused, hide, inspecting=true, verifying;
        float heading, orbit, incline, intro, gas, steer, roll, slip;
        bool hand, both, turbo;
        bool mouseLook, draggingCamera;
        string toast;
        float messageEnd;

        // Each pass measures actual Rigidbody rotations after 25 ticks of steering
        // followed by 100 ticks with the wheel released.
        readonly float[,] waves = new float[2,125];
        readonly float[] peaks = new float[2], returns = new float[2];
        int pass, tick;
        bool Testing => pass != 0;
        bool results, preferred;
        int RunIndex => tuned ? 1 : 0;

        void Start()
        {
            verifying = Array.IndexOf(Environment.GetCommandLineArgs(), "-labVerify") >= 0;
            Application.targetFrameRate = 120;
            QualitySettings.vSyncCount = 0;
            Time.fixedDeltaTime = .02f;
            eye = Camera.main;
            if (!eye) eye = new GameObject("Lab camera").AddComponent<Camera>();
            LabRig.Ground();
            LabTrack.Create(eye);
            Spawn(true);
            if(verifying) StartCoroutine(Verify());
            else if(Array.IndexOf(Environment.GetCommandLineArgs(), "-labPreview") >= 0)
                StartCoroutine(WelcomeFrame());
        }

        void Info(string text)
        {
            toast=text;
            messageEnd=Time.unscaledTime+1.6f;
        }

        void Spawn(bool showcase)
        {
            if(drive)
            {
                drive.gameObject.SetActive(false);
                Destroy(drive.gameObject);
            }
            drive=LabRig.Spawn(Kind,Current);
            for(int i=0;i<4;i++)
            {
                spins[i]=0;
                Transform Pivot(string label)
                {
                    var t=new GameObject(label+" "+i).transform;
                    t.SetParent(drive.transform,false);
                    t.localPosition=drive.wheels[i].rest;
                    return t;
                }
                hubs[i]=Pivot("Wheel");
                brakes[i]=Pivot("Caliper");
            }
            LabCarArt.Create(Kind,drive.transform,hubs,brakes);
            roll=slip=heading=incline=0;
            inspecting=showcase && view==0 && !mouseLook;
            intro=inspecting?1:0;
            orbit=intro*36;
            tick=-1;
            gas=steer=0;
            both=hand=turbo=false;
            CameraPose(0);
        }

        void Pause(bool value)
        {
            if(value) { ReleaseMouse(); turbo=false; }
            paused=value;
            Time.timeScale=paused?0f:verifying?4f:1f;
        }

        void ResetCar(bool showcase=false)
        {
            if(Testing) tuned=preferred;
            pass=0;
            results=false;
            messageEnd=0;
            Pause(false);
            Spawn(showcase);
        }

        void Pick(int which)
        {
            car=which;
            view=0;
            ResetCar(true);
        }
        void Switch(bool toTuned)
        {
            if(Testing) ResetCar();
            tuned=toTuned;
            drive.ApplySetup(Current);
            Info(tuned ? "Tuned handling" : "Stock handling");
        }
        void ChangeCamera()
        {
            view=(view+1)%3;
            orbit=incline=intro=0;
            inspecting=false;
            Info(cameras[view]+" camera");
        }
        void ReleaseMouse()
        {
            draggingCamera=false;
            if(!mouseLook)return;
            mouseLook=false;
            if(!verifying)
            {
                Cursor.lockState=CursorLockMode.None;
                Cursor.visible=true;
            }
            messageEnd=0;
        }

        void ToggleMouseLook()
        {
            if(paused)return;
            if(mouseLook)
            {
                ReleaseMouse();
                Info("Cursor free   ·   PgUp for mouse look");
                return;
            }
            if(inspecting)
            {
                // Start from behind the car instead of holding the showroom angle.
                inspecting=false;
                orbit=incline=intro=0;
            }
            draggingCamera=false;
            mouseLook=true;
            if(!verifying)
            {
                Cursor.lockState=CursorLockMode.Locked;
                Cursor.visible=false;
            }
            Info("Mouse look   ·   PgUp for cursor");
        }

        void CameraMotion(bool rightButton,float dx,float dy)
        {
            draggingCamera=!paused && !mouseLook && rightButton && view!=2;
            if(paused || (!mouseLook && !draggingCamera))return;

            // Direct look turns toward the pointer. Right-drag still orbits the car.
            orbit=Mathf.DeltaAngle(0,orbit+dx*(mouseLook?-2.4f:3f));
            if(view==2)incline=Mathf.Clamp(incline-dy*.4f,-12f,12f);
            else incline=Mathf.Clamp(incline-dy*.24f,-.75f,6f);
        }

        void Compare()
        {
            if(Testing){ResetCar();return;}
            results=false;
            messageEnd=0;
            Array.Clear(peaks,0,2);
            Array.Clear(returns,0,2);
            Array.Clear(waves,0,waves.Length);
            preferred=tuned;
            tuned=!preferred; // finish in the user's chosen mode
            pass=1;
            hide=false;
            Pause(false);
            Spawn(false);
        }

        void Update()
        {
            if(verifying)return;
            if(mouseLook && (!Application.isFocused || Cursor.lockState!=CursorLockMode.Locked))
                ReleaseMouse();
            if(Input.GetKeyDown(KeyCode.Escape))
            {
                ReleaseMouse();
                if(Testing) ResetCar();
                else if(results) results=false;
                else Pause(!paused);
                hide=false;
            }
            if(Input.GetKeyDown(KeyCode.P)) {Pause(!paused);hide=false;}
            if(Input.GetKeyDown(KeyCode.H) && !paused && !Testing) hide=!hide;
            if(Input.GetKeyDown(KeyCode.R))ResetCar();
            if(Input.GetKeyDown(KeyCode.C))ChangeCamera();
            if(Input.GetKeyDown(KeyCode.B))Switch(!tuned);
            if(Input.GetKeyDown(KeyCode.V))Compare();
            if(Input.GetKeyDown(KeyCode.F11))Screen.fullScreenMode=Screen.fullScreen?FullScreenMode.Windowed:FullScreenMode.FullScreenWindow;
            if(Input.GetKeyDown(KeyCode.Alpha1)||Input.GetKeyDown(KeyCode.Keypad1))Pick(0);
            if(Input.GetKeyDown(KeyCode.Alpha2))Pick(1);
            if(Input.GetKeyDown(KeyCode.Alpha3))Pick(2);
            if(paused)return;

            float v=Input.GetAxisRaw("Vertical"), h=Input.GetAxisRaw("Horizontal");
            bool pull=Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.JoystickButton5);
            bool burn=(Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.UpArrow)) &&
                      (Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.DownArrow));
            if(v!=0 || h!=0 || pull || burn)
            {
                if(Testing)ResetCar();
                results=false;
                inspecting=false;
            }
            if(!Testing)
            {
                gas=v; steer=h; hand=pull; both=burn;
                turbo=Application.isFocused && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
            }
            if(Input.GetKeyDown(KeyCode.PageUp) && Application.isFocused)
                ToggleMouseLook(); // Ignore mouse displacement on the lock transition.
            else
                CameraMotion(Input.GetMouseButton(1),Input.GetAxis("Mouse X"),Input.GetAxis("Mouse Y"));
        }

        void TestInput()
        {
            if(tick<0 && drive.Speed*3.6f>=70f) tick=0;
            if(tick>0)
            {
                int j=RunIndex;
                waves[j,tick-1]=roll;
                peaks[j]=Mathf.Max(peaks[j],Mathf.Abs(roll));
                if(tick>25) returns[j]=Mathf.Max(returns[j],-roll);
            }
            if(tick==125)
            {
                Debug.Log($"LABRUN {Kind.id} {(tuned?"Tuned":"Stock")} peak {peaks[RunIndex]:F4} rebound {returns[RunIndex]:F4}");
                if(pass==1)
                {
                    pass=2; tuned=preferred;
                    Spawn(false);
                }
                else
                {
                    pass=0;results=true;
                    gas=steer=0;
                    return;
                }
            }
            gas=tick<0?1:0;
            steer=tick>=0&&tick<25?1:0;
            if(tick>=0)tick++;
        }

        void FixedUpdate()
        {
            if(!drive)return;
            roll=LabRig.Roll(drive);
            slip=LabRig.Slip(drive);
            if(Testing)TestInput();
            if(results)gas=drive.Speed>1.1f?-1:0;
            drive.steer=steer;
            drive.gas=gas;
            drive.handbrake=hand;
            drive.both=both;
            drive.turboRequested=turbo && !Testing && !results && !paused;
            drive.lean=new Vector2(steer,gas);
            var p=drive.Body.position;
            if(p.y < -3 || p.x< -47 || p.x>205 || p.z< -266 || p.z>466 || !float.IsFinite(p.x))
            {
                ResetCar();
                Info("Back at the start");
            }
        }

        void LateUpdate()
        {
            if(!drive)return;
            for(int i=0;i<4;i++)
            {
                var w=drive.wheels[i];
                spins[i]=Mathf.Repeat(spins[i]+Time.deltaTime*w.spin*Mathf.Rad2Deg,360);
                var pos=w.rest+Vector3.up*Mathf.Clamp(w.up,-Kind.droop,.055f);
                var turn=Quaternion.AngleAxis(w.front?drive.Turned:0,Vector3.up);
                brakes[i].SetLocalPositionAndRotation(pos,turn);
                hubs[i].SetLocalPositionAndRotation(pos,turn*Quaternion.AngleAxis(spins[i],Vector3.right));
            }
            if(!fixedView)CameraPose(Time.deltaTime);
        }

        void CameraPose(float dt)
        {
            var carT=drive.transform;
            float speed=drive.Velocity.magnitude;
            float follow=1-Mathf.Exp(-dt*(6+2*Current.response));
            heading=Mathf.LerpAngle(heading,carT.eulerAngles.y,follow);
            if(!inspecting)
            {
                intro*=Mathf.Exp(-dt*6);
                if(!mouseLook && !draggingCamera && (speed>.5f || Testing))
                {
                    orbit=Mathf.LerpAngle(orbit,0,follow);
                    incline*=1-follow;
                }
            }
            var q=Quaternion.Euler(0,heading-orbit,0);
            Vector3 forward=q*Vector3.forward;
            float back=6.45f+Mathf.Clamp01(speed/40f)-.7f*intro;
            float height=2.35f-.7f*intro, aim=1.04f, ahead=1.7f-1.52f*intro;
            eye.fieldOfView=48;
            if(view==1){height=1.16f;back=6.1f;aim=.85f;ahead=.2f;}
            if(view==2){height=23;back=5;aim=0;ahead=0;}
            var t=carT.position;
            var at=t+forward*ahead+Vector3.up*aim;
            var pos=t-forward*back+Vector3.up*Mathf.Max(.4f,height+incline);
            eye.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(at-pos,Vector3.up));
        }

        void OnDisable() => ReleaseMouse();

        void OnApplicationFocus(bool active)
        {
            if(active || verifying)return;
            turbo=false;
            ReleaseMouse();
            if(drive && drive.Velocity.magnitude>1) {hide=false;Pause(true);}
        }
    }
}
