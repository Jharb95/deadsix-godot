#if DS_STUDIO_CHECK
using System;
using System.Linq;
using System.Collections;
using System.IO;
using DeadSix;
using DeadSixGraphics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;

[DefaultExecutionOrder(14550)]
public sealed partial class StudioCheck : MonoBehaviour
{
    static string[] args=Environment.GetCommandLineArgs();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin()
    {
        if(!Application.isBatchMode || Application.productName!="Dead Six Redline Checks" || !args.Contains("-studioTest"))return;
        var obj=new GameObject("Automated offline check");
        DontDestroyOnLoad(obj);
        obj.AddComponent<StudioCheck>();
    }

    bool failed;
    WorldLook world;
    Camera cam;
    RenderTexture target;
    Keyboard keys;
    string label;
    float deadline;
    void Check(bool result,string fact)
    {
        Debug.Log("DSTEST "+(result?"OK ":"FAIL ")+fact);
        if(!result)failed=true;
    }
    void Update()
    {
        if(deadline>0 && Time.realtimeSinceStartup>deadline){Debug.LogError("DSTEST timeout "+label);Application.Quit(3);}
    }
    void LateUpdate()
    {
        if(cam && target && cam.targetTexture==target && cam.isActiveAndEnabled)cam.Render();
        if(Loading.On){
            foreach(var eye in Camera.allCameras)if(eye.name=="Map camera" && eye.targetTexture)eye.Render();
        }
    }
    static IEnumerator Frames(int count){while(count-->0)yield return null;}
    IEnumerator KeyDown(Key key,int frames=4)
    {
        InputSystem.QueueStateEvent(keys,new KeyboardState(key));yield return Frames(2);
        InputSystem.QueueStateEvent(keys,new KeyboardState());yield return Frames(frames);
    }
    IEnumerator Ready(string scene,string id,bool online=false)
    {
        label=id;
        deadline=Time.realtimeSinceStartup+60;
        Debug.Log("DSTEST loading "+id);
        yield return Frames(3);
        float log=Time.realtimeSinceStartup;
        while(SceneManager.GetActiveScene().name!=scene || Loading.On || !(world=FindAnyObjectByType<WorldLook>()) || !world.Ready){
            if (Time.realtimeSinceStartup>=log){Debug.Log($"DSTEST waiting scene={SceneManager.GetActiveScene().name} want={scene} loading={Loading.On} view={Camera.main} world={FindAnyObjectByType<WorldLook>()}");log+=8;}
            yield return null;
        }
        Debug.Log("DSTEST found world camera "+world.View);
        AudioListener.volume=0;
        cam=world.View;
        cam.targetTexture=target;
        yield return Frames(8);
        Check(Net.Online==online && cam && cam.isActiveAndEnabled,id+(online?" connected":" offline")+" camera loaded");
    }
    void Snap(string filename)
    {
        var old=RenderTexture.active;
        RenderTexture.active=target;
        var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();
        RenderTexture.active=old;
        int hits=0,pink=0;
        for(int y=24;y<target.height;y+=45)for(int x=24;x<target.width;x+=45){
            var c=image.GetPixel(x,y);if(c.maxColorComponent>.04f)hits++;
            if(c.r>.95f && c.g<.03f && c.b>.95f)pink++;
        }
        if(hits<15 || pink>12)Check(false,filename+" pixels lit="+hits+" pink="+pink);
        File.WriteAllBytes(Path.Combine(Application.dataPath,"..",filename+".png"),image.EncodeToPNG());
        Destroy(image);
    }
    IEnumerator WithUI(string name)
    {
        var overlays=FindObjectsByType<Canvas>(FindObjectsInactive.Exclude)
            .Where(c=>c.isRootCanvas && c.renderMode==RenderMode.ScreenSpaceOverlay).ToArray();
        foreach(var c in overlays){c.renderMode=RenderMode.ScreenSpaceCamera;c.worldCamera=cam;c.planeDistance=cam.nearClipPlane+.09f;}
        Canvas.ForceUpdateCanvases();
        yield return Frames(4);
        Snap(name);
        foreach(var c in overlays)if(c){c.worldCamera=null;c.renderMode=RenderMode.ScreenSpaceOverlay;}
        yield return Frames(2);
    }
    bool Click(string name)
    {
        // An option of the debug menu is only there while its category is chosen.
        if(Pressed(name))return true;
        return FindObjectsByType<DebugMenu>(FindObjectsInactive.Exclude).Any(d=>d.Open && d.Find(name)) && Pressed(name);
    }

    bool Pressed(string name)
    {
        foreach(var b in FindObjectsByType<Button>(FindObjectsInactive.Exclude)){
            var t=b.GetComponentInChildren<Text>();
            if(!b.isActiveAndEnabled || !b.interactable || !(b.name==name || (t && t.text==name)))continue;
            b.onClick.Invoke();return true;
        }
        return false;
    }

    IEnumerator Looks()
    {
        yield return KeyDown(Key.F6);
        Check(!world.Layer && WorldLook.Label=="Original",label+" stock state");
        Snap(label+"-Original");
        yield return KeyDown(Key.F7);
        Check(world.Surfaces && world.Surfaces.Count>0 && world.Layer.GetComponent<DrivingLook>().isActiveAndEnabled,
            label+" enhanced surfaces="+(world.Surfaces?world.Surfaces.Count:-1));
        Snap(label+"-Enhanced");
        yield return KeyDown(Key.F8,8);
        Check(world.Surfaces && world.Surfaces.wet && WorldLook.Label=="Wet",label+" wet");
        Snap(label+"-Wet");
        yield return KeyDown(Key.F6);
        Check(!world.Layer && Shader.GetGlobalFloat("_DSGReflectionStrength")==0,label+" reset");
        yield return KeyDown(Key.F7);
    }
    IEnumerator Tools(bool snap=false)
    {
        yield return KeyDown(Key.F1,5);
        bool open=FindObjectsByType<DebugMenu>(FindObjectsInactive.Exclude).Any(d=>d.Open);
        Check(open,label+" F1");
        if(open){
            if(snap){int before=FindObjectsByType<JumpRamp>(FindObjectsInactive.Exclude).Length;Check(Click("Add ramp ahead"),"ramp button");yield return Frames(3);Check(FindObjectsByType<JumpRamp>(FindObjectsInactive.Exclude).Length>before,"ramp placed");yield return WithUI("Ramp"); if (!FindObjectsByType<DebugMenu>(FindObjectsInactive.Exclude).Any(d=>d.Open)) yield return KeyDown(Key.F1,4); Check(Click("Clear ramps"),"clear button");yield return Frames(5);Check(FindObjectsByType<JumpRamp>(FindObjectsInactive.Exclude).Length==before,"ramps cleared");}
            if(snap)yield return WithUI(label+"-Tools");
            yield return KeyDown(Key.F1,5);
            Check(!FindObjectsByType<DebugMenu>(FindObjectsInactive.Exclude).Any(d=>d.Open),label+" close tools");
        }
    }
    void Beauty(Car vehicle, string caption)
    {
        Transform t=cam.transform;
        var pos=t.position; var turn=t.rotation;
        float fov=cam.fieldOfView;
        cam.fieldOfView=37;
        t.position=vehicle.transform.TransformPoint(-4.15f,1.12f,5.3f);
        t.LookAt(vehicle.transform.TransformPoint(0,.64f,.12f));
        cam.Render();Snap(caption);
        t.SetPositionAndRotation(pos,turn);cam.fieldOfView=fov;
    }
    // Look at the actual physics components, including inactive duplicates.
    // Group them by axle rather than depending on hierarchy or object names.
    WheelCollider[] E30Wheels(Car car,string phase)
    {
        var drive=car.Drive;
        Vector3 Center(WheelCollider w)=>car.transform.InverseTransformPoint(w.transform.TransformPoint(w.center));
        var wheels=car.GetComponentsInChildren<WheelCollider>(true)
            .OrderByDescending(w=>Center(w).z>0).ThenBy(w=>Center(w).x).ToArray();
        int grounded=wheels.Count(w=>w.enabled && w.isGrounded && w.attachedRigidbody==drive.Sim.Body);
        Check(drive.OnColliders && wheels.Length==4 && grounded==4 && wheels.Count(w=>Center(w).z>0)==2 &&
            wheels.All(w=>Mathf.Abs(w.radius-drive.Sim.Tuning.radius)<.001f),
            $"{phase} WheelColliders={wheels.Length} grounded on E30 body={grounded}");
        return wheels;
    }

    // A temporary flat surface clear of Harbor Road's parked vehicles.
    // No rendered mesh or scene asset. This class only exists in the QA player.
    GameObject pad;
    IEnumerator OnPad(Car car)
    {
        InputSystem.QueueStateEvent(keys,new KeyboardState());
        yield return Frames(3);
        if (!pad) {
            pad = new GameObject("QA handling surface") { layer = DeadSix.Layers.World };
            pad.transform.position = new Vector3(0,79.5f,0);
            pad.AddComponent<BoxCollider>().size = new Vector3(500f,1f,220f);
        }
        car.Drive.Place(new Vector3(180f,80.04f,0),Quaternion.Euler(0,-90f,0));
        car.Drive.Wake();
        Physics.SyncTransforms();
        yield return new WaitForSeconds(.75f);
        Check(car.Drive.Down==4 && car.Drive.Velocity.magnitude<.4f && car.transform.position.y>79,
            car.Drive.Model+" clear lane ready");
    }

    // Repeat the identical left-right-left input on the flat QA lane. Sample
    // actual body rotation every physics tick, independent of camera interpolation.
    IEnumerator Slalom(Car car, float kmh)
    {
        var sim = car.Drive.Sim;
        yield return OnPad(car);
        var tick = new WaitForFixedUpdate();
        InputSystem.QueueStateEvent(keys, new KeyboardState(Key.W));
        float limit = Time.fixedTime + 19f;
        float pitch = 0;
        while (sim.Speed*3.6f < kmh && Time.fixedTime < limit) {
            yield return tick;
            pitch = Mathf.Max(pitch, Mathf.Abs(Mathf.Asin((sim.Body.rotation*Vector3.forward).y)*Mathf.Rad2Deg));
        }
        float entry = sim.Speed*3.6f;
        var heading = sim.Body.rotation*Vector3.forward;
        float lo=0, hi=0, rate=0, settle=0, headingMin=0, headingMax=0;
        int lifted=0;
        var driver = car.gameObject.AddComponent<SlalomDriver>();
        driver.drive = car.Drive;
        while(driver.step < 230) {
            yield return tick;
            float roll = sim.Roll;
            lo = Mathf.Min(lo,roll);
            hi = Mathf.Max(hi,roll);
            rate = Mathf.Max(rate,Mathf.Abs(Vector3.Dot(sim.Body.angularVelocity,sim.Body.rotation*Vector3.forward))*Mathf.Rad2Deg);
            float yaw = Vector3.SignedAngle(heading,sim.Body.rotation*Vector3.forward,Vector3.up);
            headingMin = Mathf.Min(headingMin,yaw);
            headingMax = Mathf.Max(headingMax,yaw);
            if(driver.step >= 190) settle = Mathf.Max(settle,Mathf.Abs(roll));
            if(car.Drive.Down<4)lifted++;
        }
        driver.enabled=false;
        Destroy(driver);
        InputSystem.QueueStateEvent(keys,new KeyboardState());
        Check(entry>=kmh-.1f && lo<-.1f && hi>.1f && sim.Body.position.y>79 && headingMax-headingMin>3 && lifted==0 && hi-lo<10f && settle<1f,
            $"{car.Drive.Model} slalom {entry:F1} km/h roll={lo:F2}/{hi:F2} span={hi-lo:F2} rate={rate:F2} settle={settle:F2} pitch={pitch:F2} yaw={headingMax-headingMin:F2} exit={sim.Speed*3.6f:F1} lifted={lifted}");
        yield return Frames(3);
    }

    // Measure consecutive world renders in fixed building and road regions.
    // The car and UI are outside the sample. Freeze the camera for the first
    // pass. Pan by a fraction of a pixel per frame for the second.
    IEnumerator Shimmer(FreeRoamGame free)
    {
        deadline=Time.realtimeSinceStartup+110;
        yield return new WaitForSeconds(1.4f);
        if (free.Climate.Night) yield return KeyDown(Key.T,10);
        var pos=cam.transform.position;
        var rotation=cam.transform.rotation;
        var frame=new Texture2D(target.width,target.height,TextureFormat.RGBA32,false);
        var previous=new int[2,16000];
        var older=new int[2,16000];
        var data=cam.GetUniversalAdditionalCameraData();
        for (int mode=0;mode<4;mode++) {
            if(mode>0) yield return KeyDown(Key.F5,10);
            var ambient=RenderSettings.ambientEquatorColor;
            float ambientRange=0;
            for(int pass=0;pass<2;pass++) {
                double road=0,facade=0;
                int count=0;
                for(int step=0;step<14;step++) {
                    yield return null;
                    cam.transform.SetPositionAndRotation(pos,rotation*Quaternion.Euler(0,pass*step*.0125f,0));
                    cam.Render();
                    var delta=RenderSettings.ambientEquatorColor-ambient;
                    ambientRange=Mathf.Max(ambientRange,Mathf.Abs(delta.r),Mathf.Abs(delta.g),Mathf.Abs(delta.b));
                    var rt=RenderTexture.active;
                    RenderTexture.active=target;
                    frame.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);
                    RenderTexture.active=rt;
                    var pixels=frame.GetRawTextureData<Color32>();
                    for(int region=0;region<2;region++) {
                        int index=0;
                        int ox=region==0?35:85, oy=region==0?25:530;
                        for(int y=0;y<150;y+=3)for(int x=0;x<440;x+=3) {
                            var pixel=pixels[(y+oy)*target.width+ox+x];
                            int luma=(pixel.r*54+pixel.g*183+pixel.b*19)>>8;
                            int diff=luma-previous[region,index];
                            if(pass==1)diff-=previous[region,index]-older[region,index];
                            if(step>1) {
                                if(region==0){road+=Mathf.Abs(diff);count++;}
                                else facade+=Mathf.Abs(diff);
                            }
                            older[region,index]=previous[region,index];
                            previous[region,index++]=luma;
                        }
                    }
                }
                Debug.Log($"DSFRAME {mode} {(pass==0?"parked":"pan")} road={road/count:F4} buildings={facade/count:F4} ambient={ambientRange:F4} AA={data.antialiasing}");
            }
            cam.transform.SetPositionAndRotation(pos,rotation);
            Check(!free.Climate.Night && free.Climate.Condition==mode && ambientRange<.02f,"frame checks in daylight weather "+mode);
        }
        Destroy(frame);
        yield return KeyDown(Key.F5,10);
        yield return KeyDown(Key.T,10);
    }

    float classicTurn;
    IEnumerator CheckTurn(Car car)
    {
        yield return OnPad(car);
        var drive=car.Drive;
        var tick=new WaitForFixedUpdate();
        InputSystem.QueueStateEvent(keys,new KeyboardState(Key.W));
        float end=Time.time+5f;
        while (drive.Speed<12 && Time.time<end) yield return tick;
        float entry=drive.Speed;
        var heading=drive.Body.rotation*Vector3.forward;
        InputSystem.QueueStateEvent(keys,new KeyboardState(Key.W,Key.D));
        yield return null;
        end=Time.time+1;
        while (drive.Turned<1 && Time.time<end) yield return tick;
        int samples=Mathf.RoundToInt(.3f/Time.fixedDeltaTime);
        for(int i=0;i<samples;i++) yield return tick;
        float angle=Vector3.SignedAngle(heading,drive.Body.rotation*Vector3.forward,Vector3.up);
        float rack=drive.Turned;
        float speed=drive.Speed;
        var name=drive.Model;
        Check(entry>=11.9f && rack>5 && angle>3 && speed>entry*.65f,
            $"{name} powered turn from {entry:F1} m/s heading={angle:F1} rack={rack:F1} exit={speed:F1} m/s");
        if (drive.Sim && !drive.Sim.Club) classicTurn=angle;
        if (!drive.Sim) Check(Mathf.Abs(angle-classicTurn)<Mathf.Max(3f,angle*.3f),
            $"Classic vs Falke heading change {classicTurn:F1} vs {angle:F1} degrees");
        InputSystem.QueueStateEvent(keys,new KeyboardState());
        yield return new WaitForSeconds(.5f);
        Check(Mathf.Abs(drive.Turned)<3 && Mathf.Abs(drive.Body.angularVelocity.y)<.5f,
            $"{name} steering centered after corner");
        yield return KeyDown(Key.F9);
        yield return new WaitForSeconds(.8f);
    }

    IEnumerator CheckMovingSwitch(Car car)
    {
        var sim=car.Drive.Sim;
        yield return OnPad(car);
        InputSystem.QueueStateEvent(keys,new KeyboardState(Key.W));
        yield return new WaitForSeconds(1.7f);
        float before=sim.Speed;
        foreach(bool club in new[]{false,true}){
            if(club){
                InputSystem.QueueStateEvent(keys,new KeyboardState(Key.W,Key.B));
                yield return Frames(2);
                InputSystem.QueueStateEvent(keys,new KeyboardState(Key.W));
                yield return new WaitForSeconds(.08f);
            }
            string model=club?"Club":"Classic";
            var wheels=E30Wheels(car,model+" rolling");
            if(wheels.Length!=4)yield break;
            // Sample a short window so a gear change or traction cut can't hide drive torque.
            float rear=0,front=0,end=Time.time+.32f;
            while(Time.time<end){
                front=Mathf.Max(front,Mathf.Abs(wheels[0].motorTorque)+Mathf.Abs(wheels[1].motorTorque));
                rear=Mathf.Max(rear,wheels[2].motorTorque+wheels[3].motorTorque);
                yield return null;
            }
            float forward=Vector3.Dot(sim.Body.linearVelocity,car.transform.forward);
            Check(sim.Club==club && forward>2 && forward>before*.85f && front<.1f && rear>1 && wheels.All(w=>w.rpm>1),
                $"{model} forward={forward:F1} m/s peak motor torque front={front:F1} rear={rear:F1} Nm");
            before=sim.Speed;
        }
        // Leave the normal screenshot and on-foot sequence in Classic.
        yield return KeyDown(Key.B);
        Check(!sim.Club,"moving switch back to Classic");
    }

    IEnumerator CompareLaunches(Car car)
    {
        // Same start position, dry road, fixed number of physics ticks, no Shift.
        // Start timing on the first throttle tick, independent of render cadence.
        var sim=car.Drive.Sim;
        float classicSpeed=0,classicTorque=0;
        var tick=new WaitForFixedUpdate();
        foreach(bool club in new[]{false,true}){
            if(sim.Club!=club)yield return KeyDown(Key.B);
            yield return OnPad(car);
            string model=club?"Club":"Classic";
            var wheels=E30Wheels(car,model+" launch");
            if(wheels.Length!=4)yield break;
            Check(sim.Club==club && sim.Weather==0 && sim.Speed<.4f && sim.Assist && !sim.Manual && sim.Gear==1,
                $"{model} dry launch at {sim.Speed:F2} m/s");
            var heading=car.transform.forward;
            InputSystem.QueueStateEvent(keys,new KeyboardState(Key.W));
            float timeout=Time.fixedTime+1f;
            while(sim.Throttle<.01f && Time.fixedTime<timeout)yield return tick;
            float sum=0,peak=0,boost=0;
            int samples=Mathf.RoundToInt(2.2f/Time.fixedDeltaTime);
            for(int i=0;i<samples;i++){
                float torque=wheels[2].motorTorque+wheels[3].motorTorque;
                sum+=torque;
                peak=Mathf.Max(peak,torque);
                boost=Mathf.Max(boost,sim.Boost);
                if(i+1<samples)yield return tick;
            }
            float speed=Vector3.Dot(sim.Body.linearVelocity,heading),mean=sum/samples;
            Check(speed>2 && mean>0 && sim.Bottle>.999f && (club?boost>.1f:boost<.01f),
                $"{model} 2.2 s launch {speed*3.6f:F1} km/h, rear torque mean={mean:F0} peak={peak:F0} Nm, boost={boost:F2} gear={sim.Gear}");
            if(!club){classicSpeed=speed;classicTorque=mean;}
            else Check(speed>classicSpeed && mean>classicTorque,
                $"Club turbo advantage {(speed-classicSpeed)*3.6f:F1} km/h and {mean-classicTorque:F0} Nm without nitrous");
            // Continue on the long flat lane through the first automatic
            // gear change. Time from throttle application, without nitrous.
            int elapsed=samples;
            int maxTicks=Mathf.RoundToInt(12f/Time.fixedDeltaTime);
            while(sim.Speed<100f/3.6f && elapsed<maxTicks) {yield return tick; elapsed++;}
            Check(sim.Speed>=100f/3.6f && sim.Gear>=2 && sim.Bottle>.999f && car.Drive.Down==4,
                $"{model} 100 km/h in {elapsed*Time.fixedDeltaTime:F2} s gear={sim.Gear} speed={sim.Speed*3.6f:F1} km/h");
            InputSystem.QueueStateEvent(keys,new KeyboardState(Key.S));
            yield return new WaitForSeconds(.55f);
            Check(sim.Speed<25f && wheels.Take(2).All(w=>w.brakeTorque>100f),
                $"{model} foot brake to {sim.Speed*3.6f:F1} km/h");
            InputSystem.QueueStateEvent(keys,new KeyboardState());
            yield return Frames(3);
        }
        yield return KeyDown(Key.B);
        yield return KeyDown(Key.F9);
        yield return new WaitForSeconds(.8f);
    }

    IEnumerator CheckR6(FreeRoamGame session)
    {
        deadline=Time.realtimeSinceStartup+220;
        var car=session.Vehicle;
        var drive=car.Drive; var sim=drive.Sim;
        Check(sim && drive.Coachwork && drive.Motor && car.GetComponents<Rigidbody>().Length==1,"R6 single shared chassis, engine and body");
        if(!sim)yield break;
        Check(drive.Down==4 && Mathf.Abs(sim.Body.mass-1200)<1 && Mathf.Abs(Time.fixedDeltaTime-.01f)<.0001f &&
            !sim.Club && drive.Coachwork.Lights,"classic suspension "+drive.Down+" mass "+sim.Body.mass+" dt "+Time.fixedDeltaTime);
        E30Wheels(car,"Classic spawn");
        Beauty(car,"Classic");
        yield return KeyDown(Key.L);
        Check(!drive.Coachwork.Lights,"lights switched off");
        yield return KeyDown(Key.L);
        yield return KeyDown(Key.T,10);
        Check(!drive.Dark && !drive.Coachwork.Lights,"daylight");
        Beauty(car,"DayClassic");
        yield return KeyDown(Key.B,8);
        Check(sim.Club && Mathf.Abs(sim.Body.mass-1230)<1 && sim.Boost<.02f && !drive.Coachwork.Lights,"Club tune");
        Beauty(car,"DayClub");
        yield return WithUI("ClubDrive");
        var wheels=E30Wheels(car,"Club");
        if(wheels.Length!=4)yield break;
        var dry=wheels.Select(w=>new Vector2(w.forwardFriction.stiffness,w.sidewaysFriction.stiffness)).ToArray();
        foreach (var weather in new[]{"Wet","Rain","Snow","Dry"}) {
            yield return KeyDown(Key.F5,12);
            yield return new WaitForFixedUpdate();
            int expected=Array.IndexOf(new[]{"Dry","Wet","Rain","Snow"},weather);
            Check(session.Climate.Condition==expected && sim.Weather==expected && (expected==0 || sim.PavementGrip<1),"R6 "+weather+" grip="+sim.PavementGrip);
            bool matched=true;
            for(int i=0;i<4;i++){
                float longitudinal=wheels[i].forwardFriction.stiffness/dry[i].x;
                float lateral=wheels[i].sidewaysFriction.stiffness/dry[i].y;
                matched &= Mathf.Abs(longitudinal-sim.PavementGrip)<.02f && Mathf.Abs(lateral-sim.PavementGrip)<.02f;
            }
            Check(matched,$"{weather} WheelCollider grip forward={wheels[0].forwardFriction.stiffness:F2} side={wheels[0].sidewaysFriction.stiffness:F2}");
            Snap("Day"+weather);
        }
        yield return KeyDown(Key.T,9);
        Check(drive.Dark && drive.Coachwork.Lights,"night headlights");
        Beauty(car,"Club");
        yield return KeyDown(Key.G);
        Check(!sim.Assist,"disable assists");
        yield return KeyDown(Key.G);
        yield return KeyDown(Key.J);
        yield return KeyDown(Key.RightBracket);
        Check(sim.Assist && sim.Manual && sim.Gear==1,"manual shift");
        yield return KeyDown(Key.J);
        yield return OnPad(car);
        yield return KeyDown(Key.F2);
        Check(drive.Recorder.Active,"log start");
        InputSystem.QueueStateEvent(keys,new KeyboardState(Key.W));
        var start=Time.time;float peak=0;
        while(Time.time-start<1.5f){peak=Mathf.Max(peak,sim.Boost);yield return null;}
        Check(peak>.1f && sim.Bottle>.999f,"turbo without nitrous boost="+peak);
        InputSystem.QueueStateEvent(keys,new KeyboardState(Key.W,Key.LeftShift));
        start=Time.time;
        while(Time.time-start<1.4f)yield return null;
        Check(sim.Bottle<.999f && sim.Speed>5,"nitrous used with Shift, bottle="+sim.Bottle+" speed="+sim.Speed);
        yield return KeyDown(Key.F4,4);
        float speed=sim.Speed;
        yield return new WaitForSeconds(.45f);
        Check(sim.Speed<speed,"lift-off "+speed+" to "+sim.Speed);
        float grip=wheels[2].sidewaysFriction.stiffness;
        InputSystem.QueueStateEvent(keys,new KeyboardState(Key.A,Key.Space));
        yield return new WaitForSeconds(.22f);
        float lockBrake=Mathf.Min(wheels[2].brakeTorque,wheels[3].brakeTorque);
        float lockRpm=Mathf.Max(Mathf.Abs(wheels[2].rpm),Mathf.Abs(wheels[3].rpm));
        Check(sim.Handbrake && sim.Speed>2 && lockBrake>100 && lockRpm<30 && wheels[2].sidewaysFriction.stiffness<grip,
            $"Club handbrake rear brake={lockBrake:F0} Nm peak rear rpm={lockRpm:F1} grip={wheels[2].sidewaysFriction.stiffness:F2}/{grip:F2}");
        Check(sim.RackDegrees<0 && wheels[0].steerAngle<-.1f && wheels[1].steerAngle<-.1f,
            $"Club left steer angles={wheels[0].steerAngle:F1}/{wheels[1].steerAngle:F1} slip={sim.Slip:F1}");
        InputSystem.QueueStateEvent(keys,new KeyboardState(Key.W));
        yield return new WaitForSeconds(.55f);
        Check(!sim.Handbrake && wheels.Skip(2).All(w=>w.brakeTorque<lockBrake*.5f && w.rpm>1 && w.sidewaysFriction.stiffness>=grip*.95f),
            $"Club release rear rpm={wheels[2].rpm:F1}/{wheels[3].rpm:F1} grip={wheels[2].sidewaysFriction.stiffness:F2} slip={sim.Slip:F1}");
        yield return KeyDown(Key.F2);
        Check(!drive.Recorder.Active && string.IsNullOrEmpty(drive.Recorder.LastError),"log saved");
        yield return KeyDown(Key.F9);
        yield return new WaitForSeconds(.8f);
        Check(sim.Club && sim.Bottle>.999f && sim.Speed<.4f && drive.Down==4,"Club reset and refill");
        E30Wheels(car,"Club reset");
        yield return KeyDown(Key.F1);
        Check(Click("E30 Classic") && !sim.Club,"F1 Classic");
        yield return KeyDown(Key.F1);
        Check(Click("E30 Club") && sim.Club,"F1 Club");
        yield return KeyDown(Key.B,8);
        Check(!sim.Club && Mathf.Abs(sim.Body.mass-1200)<1,"switch back");
        yield return KeyDown(Key.C);
        yield return new WaitForSeconds(.4f);
        Snap("Far");
        for (int i=0;i<3;i++) yield return KeyDown(Key.C);
        yield return CompareLaunches(car);
        yield return CheckTurn(car);
        yield return Slalom(car,120);
        yield return KeyDown(Key.B);
        yield return CheckTurn(car);
        yield return Slalom(car,120);
        yield return KeyDown(Key.F9);
        yield return new WaitForSeconds(.8f);
        yield return KeyDown(Key.B);
    }

    IEnumerator FactoryDrive(Car vehicle)
    {
        var drive=vehicle.Drive;
        string id=vehicle.kind.id;
        bool falke=id=="falke";
        var wheels=vehicle.GetComponentsInChildren<WheelCollider>(true);
        Check(!drive.Sim && drive.OnColliders==falke && wheels.Length==(falke?4:0),id+" native wheel count "+wheels.Length);
        yield return new WaitForSeconds(.8f);
        Check(drive.Down==4 && wheels.All(w=>w.enabled && w.isGrounded), id+" wheels grounded "+drive.Down);
        var at=vehicle.transform.position;
        InputSystem.QueueStateEvent(keys,new KeyboardState(Key.W));
        yield return new WaitForSeconds(1.7f);
        float metres=Vector3.Distance(at,vehicle.transform.position);
        Check(metres>1 && drive.Speed>1 && !float.IsNaN(drive.Speed),id+" native drive "+metres.ToString("F1")+" m");
        if(falke){
            Check(wheels.Any(w=>Mathf.Abs(w.rpm)>1f),"Falke WheelCollider rotation");
            Snap("FalkeDrive");
            InputSystem.QueueStateEvent(keys,new KeyboardState(Key.A,Key.Space));
            yield return new WaitForSeconds(.17f);
            Check(drive.handbrake && wheels.Any(w=>w.brakeTorque>0) && wheels.Any(w=>Mathf.Abs(w.steerAngle)>.1f),"Falke steering and brake torque");
        }
        InputSystem.QueueStateEvent(keys,new KeyboardState());
        yield return Frames(3);
        yield return KeyDown(Key.F9);
        yield return new WaitForSeconds(.75f);
        Check(vehicle==Car.Mine && drive.Down==4 && drive.Velocity.magnitude<1.0f &&
            wheels.All(w=>w.enabled && w.isGrounded),id+" reset on its wheels");
    }

    IEnumerator AudioPanel(CarDrive drive)
    {
        var pause=FindAnyObjectByType<PauseMenu>();
        if(!pause)yield break;
        var names=new[]{"Master","Guns","Sound effects","Zombies","Vehicles","Ambience","Menu"};
        var sliders=pause.GetComponentsInChildren<Slider>();
        Check(names.All(n=>sliders.Any(s=>s.name==n)),"master and six audio channels");
        var labels=pause.GetComponentsInChildren<Text>();
        Check(labels.Any(t=>t.text=="Graphics") && labels.Any(t=>t.text.Contains("F11")),"Studio display options retained");
        var channel=sliders.FirstOrDefault(s=>s.name=="Vehicles");
        if(!channel || !drive.Motor)yield break;
        var mixer=drive.Motor.GetComponent<AudioSource>();
        var original=channel.value;
        var other=Prefs.loud[(int)Sfx.Kind.Guns];
        channel.value=0;
        yield return new WaitForSecondsRealtime(.25f);
        Check(Prefs.loud[(int)Sfx.Kind.Vehicles]==0 && Prefs.loud[(int)Sfx.Kind.Guns]==other &&
            mixer.volume<.001f,"Vehicles slider mutes E30 without changing guns");
        channel.value=.5f;
        yield return new WaitForSecondsRealtime(.25f);
        Check(Mathf.Abs(mixer.volume-.42f)<.01f,"E30 channel at 50% volume "+mixer.volume);
        channel.value=original;
        yield return new WaitForSecondsRealtime(.25f);
    }

    // Capture the real injection pulse on the street. The normal handling tests
    // use an invisible pad and cannot show the light reflected onto the road.
    IEnumerator Plume(FreeRoamGame free)
    {
        yield return new WaitForSeconds(1.25f);
        var drive = free.Vehicle.Drive;
        var sim = drive.Sim;
        Check(!sim.Club && !drive.Coachwork.Spraying,"no effect on Classic");
        yield return KeyDown(Key.B,8);
        InputSystem.QueueStateEvent(keys,new KeyboardState(Key.W));
        yield return new WaitForSeconds(1.45f);
        Check(sim.Boost>.05f && !drive.Coachwork.Spraying,"no flames on turbo alone");
        InputSystem.QueueStateEvent(keys,new KeyboardState(Key.W,Key.LeftShift));
        float until=Time.time+2.5f;
        int seen=0;
        while(Time.time<until && seen<6){
            yield return null;
            if(sim.Nitrous<.9f || !drive.Coachwork.Spraying)continue;
            seen++;
            if(seen!=1 && seen!=6)continue;
            var eye=cam.transform;
            var pos=eye.position;var rot=eye.rotation;float fov=cam.fieldOfView;
            if(seen==1){cam.Render();Snap("NitrousDrive");}
            eye.position=sim.transform.TransformPoint(-2.34f,.68f,-4.65f);
            eye.LookAt(sim.transform.TransformPoint(-.18f,.56f,-1.91f));
            cam.fieldOfView=35;
            cam.Render();Snap(seen==1?"Nitrous":"NitrousNext");
            eye.SetPositionAndRotation(pos,rot);cam.fieldOfView=fov;
        }
        Check(seen>=6,"two active exhaust frames");
        InputSystem.QueueStateEvent(keys,new KeyboardState());
        yield return new WaitForSeconds(.15f);
        Check(!drive.Coachwork.Spraying && sim.Nitrous==0,"flames out on lift");
    }

    // Separate dry runs on the same flat lane. Time from the first throttle
    // tick. Shift is released for all four packages, including the Falke.
    IEnumerator TuneComparison(FreeRoamGame free)
    {
        deadline=Time.realtimeSinceStartup+135;
        yield return new WaitForSeconds(1.25f);
        var tick=new WaitForFixedUpdate();
        float baseline=0;
        foreach(string name in new[]{"E30 Classic","E30 Stage 2","E30 Club","Falke E3"}){
            yield return KeyDown(Key.F1,6);
            if(name=="E30 Classic")yield return WithUI("StageMenu");
            Check(Click(name),"test menu "+name);
            yield return new WaitForSeconds(.6f);
            var car=free.Vehicle;
            var d=car.Drive;
            var sim=d.Sim;
            bool stage=name=="E30 Stage 2";
            Check(d.Model==name && d.OnColliders && (!sim || sim.Stage2==stage && sim.Weather==0 && sim.Assist && !sim.Manual),
                "installed "+d.Model);
            if(stage){
                yield return KeyDown(Key.F9);
                yield return new WaitForSeconds(1.1f);
                Check(sim && sim.Stage2 && !sim.Club && Redline.E30.LimitRpm==7950 && sim.FinalDrive==3.25f &&
                    Mathf.Abs(CarDrive.Stage2Torque(5500)*CarDrive.ToWheels-237)<.01f &&
                    Mathf.Abs(CarDrive.Stage2Torque(7250)*CarDrive.ToWheels*7250*Mathf.PI/30/745.7f-225)<.1f,
                    "Stage 2 curve and reset");
                yield return WithUI("StageDash");
            }
            yield return OnPad(car);
            InputSystem.QueueStateEvent(keys,new KeyboardState(Key.W));
            float end=Time.fixedTime+1;
            while((sim ? sim.Throttle<.01f : d.gas<.01f) && Time.fixedTime<end)yield return tick;
            int n=1;
            float early=0,maxRpm=0,maxBoost=0;
            int count=Mathf.RoundToInt(2.2f/Time.fixedDeltaTime);
            while(n*Time.fixedDeltaTime<12){
                if(n==count)early=d.Velocity.magnitude*3.6f;
                if(sim)maxRpm=Mathf.Max(maxRpm,sim.Rpm);
                maxBoost=Mathf.Max(maxBoost,d.Boost);
                if((sim?sim.Speed:d.Speed)>=100f/3.6f)break;
                n++;yield return tick;
            }
            Check(d.Speed>=27.5f && d.Down==4 && !d.turboRequested && (!sim || sim.Bottle>.999f) &&
                (!stage || maxRpm>7100 && maxBoost<.001f && sim.Gear>1),
                $"TUNE {name} 0-100={n*Time.fixedDeltaTime:F2}s at2.2={early:F1} peakRpm={maxRpm:F0} boost={maxBoost:F2}");
            var heading=d.Body.rotation*Vector3.forward;
            var driver=car.gameObject.AddComponent<SlalomDriver>();
            driver.drive=d;driver.handTest=true;
            int ticks=Mathf.RoundToInt(.5f/Time.fixedDeltaTime);
            while(driver.step<ticks)yield return tick;
            float angle=Vector3.SignedAngle(heading,d.Body.rotation*Vector3.forward,Vector3.up);
            driver.enabled=false;
            Destroy(driver);
            InputSystem.QueueStateEvent(keys,new KeyboardState());
            if(name=="E30 Classic")baseline=angle;
            Check(angle>1 && (!stage || angle>baseline) && d.handbrake,
                $"TUNE {name} yaw at 0.50 s={angle:F2} exit={d.Velocity.magnitude*3.6f:F1} km/h");
            yield return new WaitForSeconds(.65f);
            Check(!d.handbrake && (!sim || !sim.Handbrake),"release "+name);
            yield return KeyDown(Key.F9);
            yield return new WaitForSeconds(.75f);
        }
    }

    IEnumerator Roam()
    {
        Check(Click("FREE ROAM"),"Free Roam button");
        yield return Ready("City","FreeRoam");
        var free=FindAnyObjectByType<FreeRoamGame>();
        Check(free && free.Ready && free.Vehicle && free.Vehicle.kind==CarKind.Redline && free.Vehicle==Car.Mine && !FindAnyObjectByType<RaidGame>(),"started in E30 without a raid");
        if(!free || !free.Vehicle)yield break;
        if(args.Contains("-driverTune")) {yield return TuneComparison(free);yield break;}
        if(args.Contains("-plume")) {yield return Plume(free);yield break;}
        if(args.Contains("-shimmer")) {yield return Shimmer(free);yield break;}
        yield return new WaitForSeconds(1.25f);
        yield return Looks();
        var hud=FindAnyObjectByType<Hud>();
        Check(hud && !hud.transform.Find("Ammo").GetComponent<Text>().enabled, "exploration HUD");
        yield return CheckR6(free);
        yield return Tools(true);
        yield return KeyDown(Key.M);
        Check(GameObject.Find("Free roam map"),"map open");
        yield return WithUI("Travel");
        yield return KeyDown(Key.M);
        Check(!GameObject.Find("Free roam map") && Controls.enabled,"map closed");
        int seat=PlayerPrefs.GetInt("carFromSeat",0);
        yield return KeyDown(Key.V);
        yield return new WaitForSeconds(.7f);
        Check(PlayerPrefs.GetInt("carFromSeat",0)!=seat,"switched camera");
        Snap("Cockpit");
        Check(free.Vehicle.GetComponentInChildren<Redline.E30Mirrors>()!=null,"rear mirror component");
        yield return KeyDown(Key.F8,6);
        Snap("CabinWet");
        yield return KeyDown(Key.F7,4);
        yield return KeyDown(Key.V);
        yield return new WaitForSeconds(.65f);
        Check(PlayerPrefs.GetInt("carFromSeat",0)==seat,"camera restored");
        yield return KeyDown(Key.F8,7);
        var at=free.Vehicle.transform.position;var start=Time.time;
        InputSystem.QueueStateEvent(keys,new KeyboardState(Key.W));
        while (Time.time-start<4 && Vector3.Distance(at,free.Vehicle.transform.position)<18) yield return null;
        var distance=Vector3.Distance(at,free.Vehicle.transform.position);
        Check(distance>5,"actual drive "+distance.ToString("F1")+" metres");
        Snap("CityDrive");
        yield return CheckMovingSwitch(free.Vehicle);
        yield return KeyDown(Key.F9,10);
        yield return new WaitForSeconds(.5f);
        yield return KeyDown(Key.E);
        yield return new WaitForSeconds(1.6f);
        Check(!Car.Mine,"on foot");
        yield return KeyDown(Key.F9,7);
        Check(Car.Mine==free.Vehicle,"car reset");
        foreach (var kind in CarKind.All) {
            yield return KeyDown(Key.F1);
            Check(Click(kind.name) && free.Vehicle.kind.id==kind.id && Car.Mine==free.Vehicle,"F1 select "+kind.name);
            yield return Frames(9);
            yield return FactoryDrive(free.Vehicle);
            if(kind.id=="falke")yield return CheckTurn(free.Vehicle);
        }
        if(pad) Destroy(pad);
        Check(Mathf.Abs(Time.fixedDeltaTime-.02f)<.0001f && !free.Vehicle.Drive.Sim,"factory physics restored");
        yield return KeyDown(Key.F1);
        Check(Click("E30 Club") && free.Vehicle.Drive.Sim && free.Vehicle.Drive.Sim.Club,"F1 swap back to Club");
        yield return Frames(8);
        yield return KeyDown(Key.M);
        Check(Click("West") && !GameObject.Find("Free roam map") && Controls.enabled,"map button travel");
        yield return Frames(10);
        int travel=0;
        for(int i=0;i<10;i++){
            if(free.Travel(i))travel++;
            yield return Frames(6);
            if(i==5 || i==8)Snap("Road"+i);
        }
        Check(travel==10,"travel endpoints="+travel);
        // Teleport restarts the seat-to-chase transition. Let the camera
        // clear the roll cage before freezing the view for the panel capture.
        yield return new WaitForSeconds(1.05f);
        yield return KeyDown(Key.Escape);
        Check(FindAnyObjectByType<PauseMenu>(),"pause");
        Check(free.Vehicle.Drive.OnColliders && free.Vehicle.Drive.Sim && free.Vehicle.Drive.Sim.Club,"Club returns with Redline and WheelColliders");
        if(free.Vehicle.Drive.Sim)E30Wheels(free.Vehicle,"Club after travel");
        yield return AudioPanel(free.Vehicle.Drive);
        yield return WithUI("Pause");
        if(!Click("Main menu")){Check(false,"return button");Loading.Go("Menu");}
        yield return Ready("Menu","Return");
        Check(Shader.GetGlobalVector("_DSRoamSky")==Vector4.zero && Mathf.Abs(Time.fixedDeltaTime-.02f)<.0001f,"restored sky and time step");
        Check(WorldLook.Label=="Wet","preset retained on scene switch");
        WorldLook.Select(1);
    }

    IEnumerator RaidCars()
    {
        yield return KeyDown(Key.F1,5);
        for(int retry=0;retry<4;retry++){
            Check(Click("Redline E30"),"raid E30 button");
            yield return Frames(12);
            if(FindAnyObjectByType<Redline.E30>())break;
            Player.Here.move.yaw+=90;
            yield return Frames(2);
        }
        var sim=FindAnyObjectByType<Redline.E30>();
        Check(sim && !sim.Club && sim.GetComponent<Car>().open,"solo raid E30 Classic placed");
        if(!sim)yield break;
        var car=sim.GetComponent<Car>();
        var drive=car.Drive;
        var source=drive.Motor.GetComponent<AudioSource>();
        bool Dark() => !drive.Coachwork.GetComponentsInChildren<Light>(true).Any(l=>l.enabled) &&
            Shader.GetGlobalFloat("_R6Headlights")==0 && Shader.GetGlobalFloat("_R6StopLamps")==0 && Shader.GetGlobalFloat("_R6ReverseLamps")==0;
        Check(!sim.Running && sim.Rpm==0 && Dark(),"parked raid E30 ignition off");
        Beauty(car,"RaidE30");
        yield return KeyDown(Key.F1);
        car.StartIn(Player.Here);
        yield return Frames(6);
        yield return KeyDown(Key.B);
        Check(sim.Club && Mathf.Abs(sim.Body.mass-1230)<1 && Shader.GetGlobalFloat("_R6Club")==1,
            "B switches the raid E30 to Club");
        yield return OnPad(car);
        Check(sim.Running && sim.Rpm>600 && !Dark(),"Club starts with lights on");
        InputSystem.QueueStateEvent(keys,new KeyboardState(Key.W));
        float start=Time.time, peak=0;
        while(Time.time-start<1.5f){peak=Mathf.Max(peak,sim.Boost);yield return null;}
        Check(peak>.1f && sim.Bottle>.999f && !drive.Coachwork.Spraying,"raid Club turbo without flames");
        InputSystem.QueueStateEvent(keys,new KeyboardState(Key.W,Key.LeftShift));
        start=Time.time;
        bool flame=false;
        while(Time.time-start<1.4f){
            flame |= sim.Nitrous>.2f && drive.Coachwork.Spraying;
            yield return null;
        }
        Check(sim.Bottle<.999f && sim.Speed>5 && flame,"raid Club nitrous with exhaust flames");
        InputSystem.QueueStateEvent(keys,new KeyboardState(Key.S));
        start=Time.time;
        while(sim.Gear>=0 && Time.time-start<6)yield return null;
        Check(sim.Gear<0 && !drive.Coachwork.Spraying,"raid Club reverse with flames off before shutdown");
        InputSystem.QueueStateEvent(keys,new KeyboardState(Key.Space));
        yield return new WaitForSeconds(.6f);
        var remaining=sim.Bottle;
        foreach(bool club in new[]{true,false}){
            yield return KeyDown(Key.E);
            yield return new WaitForSeconds(1.65f);
            Check(!Car.Mine && !drive.driven && !sim.Running && sim.Rpm==0 && sim.Boost==0 && sim.Nitrous==0 && sim.Throttle==0 &&
                sim.Brake>0 && drive.Parked && Dark() && source.volume==0 && !source.isPlaying,
                $"raid {drive.Model} exited engine={sim.Rpm} throttle={sim.Throttle} parked={drive.Parked} dark={Dark()} audio={source.isPlaying}");
            if(Car.Mine)yield break;
            car.Use(Player.Here);
            yield return new WaitForSeconds(1.6f);
            Check(Car.Mine==car && drive.driven && sim.Running && sim.Rpm>600 && sim.Club==club &&
                !Dark() && sim.Bottle==remaining && sim.Gear==1,"raid "+drive.Model+" restarts without nitrous refill");
            if(club)yield return KeyDown(Key.B);
        }
    }

    IEnumerator Start()
    {
        Application.runInBackground=true; Prefs.fewerPixels=false; AudioListener.volume=0;
        deadline=Time.realtimeSinceStartup+125;
        target=new RenderTexture(1440,810,24,RenderTextureFormat.ARGB32);
        InputSystem.settings=Instantiate(InputSystem.settings);
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        keys=InputSystem.AddDevice<Keyboard>();
        if(args.Contains("-raidPair")) Net.LocalRaidTest=true;
        yield return Ready("Menu","Menu");
        if(Net.LocalRaidTest) {
            yield return PrivateRaidCheck();
            Net.Leave();
            Check(!Net.Online && !Net.PrivateRaid && Net.Code=="","room cleaned up");
            Debug.Log("DSTEST "+(failed?"FAILED":"PASS"));
            deadline=0;
            Application.Quit(failed?2:0);
            yield break;
        }
        Check(FindObjectsByType<Button>(FindObjectsInactive.Exclude).Any(b=>b.GetComponentInChildren<Text>()?.text.Contains("ALPINE CIRCUIT")==true),"circuit link");
        Check(DebugMenu.Available,"developer default");
        if(!DebugMenu.Available)DebugMenu.ToggleAvailability();
        yield return Looks();
        yield return WithUI("MainMenu");
        Check(Click("Developer tools") && !DebugMenu.Available && Click("Developer tools") && DebugMenu.Available,"toggle developer access");
        Check(Click("Wet") && WorldLook.Label=="Wet" && Click("Enhanced") && WorldLook.Label=="Enhanced","native graphics buttons");
        if(!args.Contains("-skipRoam"))yield return Roam();
        if(!args.Contains("-roamOnly"))
        {
            foreach(var mode in new[]{"Range","Home","Hub","zombies","pvp","raid"})
            {
                if(args.Contains("-one") && !args.Contains(mode))continue;
                WorldLook.Select(1);
                string scene=mode=="raid"?"City":mode=="pvp" || mode=="zombies"?"Downtown":mode;
                if(mode=="Home")DeadSix.Profile.Me.news="";
                if(mode==scene)Loading.Go(scene);
                else Check(MenuScreen.Load(scene,mode),"choose "+mode);
                yield return Ready(scene,mode);
                yield return Looks();
                yield return Tools();
                if(mode=="Home"){
                    var home=FindAnyObjectByType<HomeGame>();
                    Check(home && home.linedDoorway && home.tubeLights,"updated garage geometry and lights");
                    var track=FindAnyObjectByType<TestTrack>(FindObjectsInactive.Include);
                    Check(track && !track.GetComponentsInChildren<Light>(true).Any(l=>l.name=="Moon" && l.gameObject.activeSelf),"legacy track moon removed");
                    var profile=DeadSix.Profile.Me;
                    string held=profile.car;
                    bool owned=profile.Owns("falke");
                    yield return KeyDown(Key.F1,5);
                    Check(Click("Test E30 in garage"),"garage E30 button");
                    yield return new WaitForSeconds(1.3f);
                    Check(Car.Mine && Car.Mine.Drive.Sim && Car.Mine.Drive.Down==4,"home garage E30");
                    Check(owned==profile.Owns("falke") && (owned || held==profile.car),"loaner leaves ownership intact");
                    yield return WithUI("GarageE30");
                    if(Car.Mine){yield return KeyDown(Key.E);yield return new WaitForSeconds(1.6f);}
                }
                if(mode=="Hub"){
                    var wheel=FindAnyObjectByType<RouletteTable>();
                    Check(wheel && wheel.wheel && FindAnyObjectByType<PokerTable>() && FindAnyObjectByType<BlackjackTable>(), "motel tables and roulette wheel");
                    Check(Smooth.allPixels,"motel full resolution");
                    if(wheel && wheel.wheel){
                        var eye=cam.transform;var pos=eye.position;var rot=eye.rotation;
                        var targetPoint=wheel.wheel.position;
                        eye.position=targetPoint+new Vector3(.2f,1.1f,.42f);
                        eye.LookAt(targetPoint);cam.Render();Snap("MotelWheel");
                        eye.SetPositionAndRotation(pos,rot);
                    }
                }
                if(mode=="raid")yield return RaidCars();
                Loading.Go("Menu");yield return Ready("Menu","Return"+mode);
            }
        }
        Check(!Net.Online,"no online session");
        if(cam)cam.targetTexture=null;
        cam=null;
        if(target){target.Release();Destroy(target);}
        Debug.Log("DSTEST "+(failed?"FAILED":"PASS"));
        Application.Quit(failed?2:0);
    }
}

// Apply only the test steering axis immediately before the normal CarDrive
// physics tick. W, the drivetrain, the tire forces and all assists stay live.
[DefaultExecutionOrder(-15000)]
public sealed class SlalomDriver : MonoBehaviour
{
    public CarDrive drive;
    public int step;
    public bool handTest;
    void FixedUpdate()
    {
        if(handTest){
            drive.gas=0;drive.handbrake=true;drive.steer=1f;step++;
            return;
        }
        drive.steer = step<38 ? -1 : step<110 ? 1 : step<148 ? -1 : 0;
        step++;
    }
}
#endif
