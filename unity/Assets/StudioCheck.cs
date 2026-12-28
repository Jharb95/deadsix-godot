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
public sealed class StudioCheck : MonoBehaviour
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
    IEnumerator Ready(string scene,string id)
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
        Check(!Net.Online && cam && cam.isActiveAndEnabled,id+" offline camera loaded");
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
    IEnumerator CheckR6(FreeRoamGame session)
    {
        deadline=Time.realtimeSinceStartup+105;
        var car=session.Vehicle;
        var drive=car.Drive; var sim=drive.Sim;
        Check(sim && drive.Coachwork && drive.Motor && car.GetComponents<Rigidbody>().Length==1,"R6 single shared chassis, engine and body");
        if(!sim)yield break;
        Check(drive.Down==4 && Mathf.Abs(sim.Body.mass-1200)<1 && Mathf.Abs(Time.fixedDeltaTime-.01f)<.0001f &&
            !sim.Club && drive.Coachwork.Lights,"classic suspension "+drive.Down+" mass "+sim.Body.mass+" dt "+Time.fixedDeltaTime);
        Check(!drive.OnColliders && car.GetComponentsInChildren<WheelCollider>(true).Length==0, "E30 has no duplicate WheelColliders");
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
        foreach (var weather in new[]{"Wet","Rain","Snow","Dry"}) {
            yield return KeyDown(Key.F5,12);
            int expected=Array.IndexOf(new[]{"Dry","Wet","Rain","Snow"},weather);
            Check(session.Climate.Condition==expected && sim.Weather==expected && (expected==0 || sim.PavementGrip<1),"R6 "+weather+" grip="+sim.PavementGrip);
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
        InputSystem.QueueStateEvent(keys,new KeyboardState(Key.A,Key.Space));
        yield return new WaitForSeconds(.15f);
        Check(sim.Handbrake && Mathf.Abs(sim.Tires[2].omega)<1f && sim.RackDegrees<0,"handbrake lock and steer "+sim.RackDegrees+" left rear="+sim.Tires[2].omega);
        InputSystem.QueueStateEvent(keys,new KeyboardState());
        yield return new WaitForSeconds(.15f);
        Check(!sim.Handbrake,"handbrake release");
        yield return KeyDown(Key.F2);
        Check(!drive.Recorder.Active && string.IsNullOrEmpty(drive.Recorder.LastError),"log saved");
        yield return KeyDown(Key.F9);
        yield return new WaitForSeconds(.8f);
        Check(sim.Club && sim.Bottle>.999f && sim.Speed<.4f && drive.Down==4,"Club reset and refill");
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

    IEnumerator Roam()
    {
        Check(Click("FREE ROAM"),"Free Roam button");
        yield return Ready("City","FreeRoam");
        var free=FindAnyObjectByType<FreeRoamGame>();
        Check(free && free.Ready && free.Vehicle && free.Vehicle.kind==CarKind.Redline && free.Vehicle==Car.Mine && !FindAnyObjectByType<RaidGame>(),"started in E30 without a raid");
        if(!free || !free.Vehicle)yield break;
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
        }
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
        Check(!free.Vehicle.Drive.OnColliders && free.Vehicle.Drive.Sim && free.Vehicle.Drive.Sim.Club,"Club returns to Redline solver");
        yield return AudioPanel(free.Vehicle.Drive);
        yield return WithUI("Pause");
        if(!Click("Main menu")){Check(false,"return button");Loading.Go("Menu");}
        yield return Ready("Menu","Return");
        Check(Shader.GetGlobalVector("_DSRoamSky")==Vector4.zero && Mathf.Abs(Time.fixedDeltaTime-.02f)<.0001f,"restored sky and time step");
        Check(WorldLook.Label=="Wet","preset retained on scene switch");
        WorldLook.Select(1);
    }

    IEnumerator Start()
    {
        Application.runInBackground=true; Prefs.fewerPixels=false; AudioListener.volume=0;
        deadline=Time.realtimeSinceStartup+125;
        target=new RenderTexture(1440,810,24,RenderTextureFormat.ARGB32);
        InputSystem.settings=Instantiate(InputSystem.settings);
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        keys=InputSystem.AddDevice<Keyboard>();
        yield return Ready("Menu","Menu");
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
                if(mode=="raid"){
                    yield return KeyDown(Key.F1,5);
                    Check(Click("Redline E30"),"raid E30 button");
                    yield return Frames(12);
                    if(!FindAnyObjectByType<Redline.E30>()) {
                        for(int retry=0;retry<3 && !FindAnyObjectByType<Redline.E30>();retry++){
                            Player.Here.move.yaw += 90;
                            yield return Frames(2);
                            Click("Redline E30");yield return Frames(8);
                        }
                    }
                    var spawned=FindAnyObjectByType<Redline.E30>();
                    Check(spawned && spawned.gameObject.GetComponent<Car>().open,"solo raid E30 placed");
                    if (spawned) Beauty(spawned.GetComponent<Car>(),"RaidE30");
                    yield return KeyDown(Key.F1);
                }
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
#endif
