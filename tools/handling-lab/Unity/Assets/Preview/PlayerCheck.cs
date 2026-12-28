using System.Collections;
using System.IO;
using UnityEngine;

namespace DeadSix
{
    public sealed partial class HandlingPreview
    {
        // Optional first-frame UI check for an interactive launch, before the driver moves.
        IEnumerator WelcomeFrame()
        {
            for(int i=0;i<10;i++)yield return null;
            if(drive && drive.Velocity.magnitude<.5f)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.GetFullPath("Welcome.png"));
            }
        }

        // Opt-in test for a built Windows player, on the same scene, HUD and physics loop.
        bool fixedView;
        IEnumerator Verify()
        {
            Application.runInBackground=true;
            string folder=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Checks");
            Directory.CreateDirectory(folder);
            IEnumerator Snap(string name)
            {
                yield return new WaitForEndOfFrame();
                // Windows can skip rendering to a hidden player's swap chain.
                // Render the actual scene camera offscreen in that case.
                var old = RenderTexture.active;
                var buffer = RenderTexture.GetTemporary(Screen.width, Screen.height, 24, RenderTextureFormat.Default, RenderTextureReadWrite.Default, 4);
                eye.targetTexture = buffer;
                eye.Render();
                eye.targetTexture = null;
                RenderTexture.active = buffer;
                var frame = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
                frame.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);
                frame.Apply();
                RenderTexture.active = old;
                RenderTexture.ReleaseTemporary(buffer);
                File.WriteAllBytes(Path.Combine(folder,name+".png"),frame.EncodeToPNG());
                Destroy(frame);
                yield return null;
                yield return null;
            }
            for(int i=0;i<12;i++)yield return null;
            yield return Snap("start");
            // Static inspection views are used only for this player's QA captures.
            void Portrait(Vector3 offset,float aim,float fov)
            {
                var t=drive.transform;
                eye.fieldOfView=fov;
                var o=t.TransformPoint(offset);
                eye.transform.SetPositionAndRotation(o,Quaternion.LookRotation(t.position+Vector3.up*aim-o));
            }
            fixedView=true;
            Portrait(new Vector3(4.98f,1.42f,4.05f),.79f,27f);
            yield return Snap("front");
            Portrait(new Vector3(3.6f,.60f,-5.1f),.78f,28f);
            yield return Snap("rear");
            Portrait(new Vector3(6.45f,1.10f,.88f),.81f,27f);
            yield return Snap("side");
            Portrait(new Vector3(.08f,1.20f,5.90f),.71f,28f);
            yield return Snap("grille");
            fixedView=false;
            CameraPose(0);
            Switch(false);
            Debug.Log($"LABRUN stock switch {drive.Body.centerOfMass.y:F4}");
            if(tuned || drive.Body.centerOfMass.y<.6f)
            {Debug.LogError("PLAYER_CHECK stock center failure");Application.Quit(5);yield break;}
            Switch(true);
            if(!tuned || Mathf.Abs(drive.Body.centerOfMass.y-.44f)>.001f)
            {Debug.LogError("PLAYER_CHECK switch failure");Application.Quit(4);yield break;}
            foreach(int i in new[]{1,2,0})
            {
                Pick(i);
                if(i!=1) yield return Snap(Kind.id);
                Compare();
                bool taken=false;
                float until=Time.realtimeSinceStartup+28;
                while(Testing && Time.realtimeSinceStartup<until)
                {
                    if(i==1&&!taken&&tick>=16){taken=true;yield return Snap("turn");}
                    yield return null;
                }
                if(!results || !(peaks[1]>=3 && peaks[1]<=5 && peaks[0]>7 && returns[1]<returns[0]))
                {Debug.LogError("PLAYER_CHECK roll test failure "+Kind.id);Application.Quit(3);yield break;}
                yield return Snap("results-"+Kind.id);
            }
            ResetCar();
            gas=1;
            for(int i=0;i<20;i++)yield return new WaitForFixedUpdate();
            float before=drive.Speed;
            Switch(false);
            if(before<1f || Mathf.Abs(drive.Speed-before)>.01f || drive.Body.centerOfMass.y<.6f)
            {Debug.LogError("PLAYER_CHECK moving switch failure");Application.Quit(6);yield break;}
            Switch(true);
            if(Mathf.Abs(drive.Speed-before)>.01f || Mathf.Abs(drive.Body.centerOfMass.y-.44f)>.001f)
            {Debug.LogError("PLAYER_CHECK moving return failure");Application.Quit(7);yield break;}
            Debug.Log($"LABRUN moving switch passed at {before*3.6f:F1} km/h");
            // Exercise the camera handlers with a moving car. The hidden check
            // never captures the desktop pointer. Interactive runs use the OS cursor.
            for(int i=0;i<3;i++)
            {
                var original=drive;
                var motion=drive.Body.linearVelocity;
                CameraPose(.02f); // Apply the new view before measuring mouse rotation.
                var angle=eye.transform.rotation;
                ToggleMouseLook();
                CameraMotion(false,14,5);
                CameraPose(.02f);
                if(!mouseLook || view!=i || Quaternion.Angle(angle,eye.transform.rotation)<10 ||
                   drive!=original || drive.Body.linearVelocity!=motion || gas!=1 || steer!=0)
                {Debug.LogError("PLAYER_CHECK mouse look failure "+i);Application.Quit(8);yield break;}
                float previousOrbit=orbit;
                CameraPose(.1f);
                if(orbit!=previousOrbit)
                {Debug.LogError("PLAYER_CHECK unwanted recenter");Application.Quit(9);yield break;}
                ToggleMouseLook();
                CameraMotion(false,-30,25);
                if(mouseLook || view!=i || orbit!=previousOrbit || drive.Body.linearVelocity!=motion)
                {Debug.LogError("PLAYER_CHECK free cursor failure");Application.Quit(10);yield break;}
                ChangeCamera();
            }
            ToggleMouseLook();
            Pause(true);
            ToggleMouseLook();
            if(mouseLook || view!=0 || !paused)
            {Debug.LogError("PLAYER_CHECK paused mouse capture");Application.Quit(11);yield break;}
            Pause(false);
            CameraMotion(true,5,0);
            if(!draggingCamera || orbit<10f)
            {Debug.LogError("PLAYER_CHECK right drag failure");Application.Quit(12);yield break;}
            CameraMotion(false,0,0);
            Debug.Log("LABRUN mouse look and free cursor passed in all three views while driving");
            ResetCar();
            ChangeCamera(); ChangeCamera();
            yield return Snap("overhead");
            Pause(true);
            yield return null;
            Pause(false);
            // Script the same sustained turn in the normal player loop, with and
            // without Space. FixedUpdate reads these inputs before the next step.
            foreach(int id in new[]{0,1,2})
            foreach(string test in new[]{"gas","tap"})
            {
                Pick(id);
                inspecting=false;
                gas=1;
                int launch=0;
                while(drive.Speed*3.6f<70f && ++launch<500)yield return new WaitForFixedUpdate();
                var original=drive;
                float maxSlip=0,exitSpeed=0,totalYaw=0;
                int last=0;
                int end=test=="tap"?18:65;
                for(int i=0;i<end+100;i++)
                {
                    steer=i<end?1:0;
                    gas=test=="tap"?(i<end?0:.28f):1;
                    hand=test=="tap" && i>=9 && i<18;
                    yield return new WaitForFixedUpdate();
                    float angle=Mathf.Abs(LabRig.Slip(drive));
                    maxSlip=Mathf.Max(maxSlip,angle);
                    if(i<end)totalYaw+=drive.Body.angularVelocity.y*Mathf.Rad2Deg*Time.fixedDeltaTime;
                    if(i==end-1)exitSpeed=drive.Body.linearVelocity.magnitude*3.6f;
                    if(i>=end && (angle>=1 || Mathf.Abs(LabRig.Roll(drive))>=.25f ||
                       Mathf.Abs(drive.Body.angularVelocity.y)*Mathf.Rad2Deg>=2))last=i-end+1;
                }
                Debug.Log(System.FormattableString.Invariant($"DRIFT {Kind.id} {test} slip {maxSlip:F3} settle {last*.02f:F2} turn {totalYaw:F2} exit {exitSpeed:F2}"));
                if(drive!=original || launch>=500 || !float.IsFinite(maxSlip+exitSpeed+totalYaw) ||
                    maxSlip>(test=="gas"?6.5f:19f) || maxSlip<(test=="gas"?1:2.5f) ||
                    last>80 || exitSpeed<35 || totalYaw<(test=="tap"?7:30))
                {Debug.LogError("PLAYER_CHECK corner failure");Application.Quit(13);yield break;}
            }
            // With identical speed and steering, holding Space longer should
            // give more rotation. The angle remains a result of the tire forces.
            foreach(int id in new[]{0,1,2})
            foreach(int sign in new[]{-1,1})
            {
                float previous=0;
                foreach(int count in new[]{20,50,90})
                {
                    Pick(id);
                    inspecting=false;
                    gas=1;
                    int launch=0;
                    while(drive.Speed*3.6f<70f && ++launch<500)yield return new WaitForFixedUpdate();
                    var original=drive;
                    if(id==0)
                    {
                        steer=sign;
                        for(int j=0;j<15;j++)yield return new WaitForFixedUpdate();
                    }
                    int gear=drive.Gear;
                    float last=drive.Body.rotation.eulerAngles.y,travel=0,pressure=0,delta=0;
                    hand=true;
                    steer=sign;
                    for(int i=0;i<count;i++)
                    {
                        yield return new WaitForFixedUpdate();
                        float now=drive.Body.rotation.eulerAngles.y;
                        travel+=sign*Mathf.DeltaAngle(last,now);
                        last=now;
                        float next=drive.HandPressure;
                        if(id==0 && (!drive.RearLocked || drive.Gear!=gear || drive.wheels[2].spin!=0 || drive.wheels[3].spin!=0))
                        {Debug.LogError("PLAYER_CHECK rear lock or gear failure");Application.Quit(15);yield break;}
                        if(next<pressure || (i>1 && next<1 && next-pressure<delta-.00001f))
                        {Debug.LogError("PLAYER_CHECK pressure curve");Application.Quit(14);yield break;}
                        delta=next-pressure;
                        pressure=next;
                    }
                    float exit=drive.Body.linearVelocity.magnitude*3.6f;
                    Debug.Log(System.FormattableString.Invariant($"BRAKE {Kind.id} {sign} hold {count*.02f:F2} pressure {pressure:F3} heading {travel:F2} exit {exit:F2}"));
                    hand=false;
                    steer=0;
                    yield return new WaitForFixedUpdate();
                    if(original!=drive || launch>=500 || !float.IsFinite(travel) || travel<previous+5f ||
                       pressure<=0 || (count==90 && pressure!=1f) || drive.HandPressure!=0 || drive.RearLocked)
                    {Debug.LogError("PLAYER_CHECK progressive brake");Application.Quit(14);yield break;}
                    if(id==0 && count==20)
                    {
                        // Check real post-release slip half a second after a normal pull.
                        for(int j=1;j<25;j++)yield return new WaitForFixedUpdate();
                        float after=Mathf.Abs(LabRig.Slip(drive));
                        float extra=sign*Mathf.DeltaAngle(last,drive.Body.rotation.eulerAngles.y);
                        Debug.Log(System.FormattableString.Invariant($"RECOVERY falke {sign} slip {after:F2} extra {extra:F2} forward {drive.Speed*3.6f:F2}"));
                        if(!float.IsFinite(after+extra) || after>=12f || extra>=10f || drive.Speed<14f)
                        {Debug.LogError("PLAYER_CHECK excess handbrake slide");Application.Quit(28);yield break;}
                    }
                    previous=travel;
                }
            }
            // Compare the same throttle input with and without Shift, then
            // leave Shift held through the handbrake and verify the cut.
            int plain=0;
            foreach(bool boosted in new[]{false,true})
            {
                Pick(0);
                inspecting=false;
                gas=1;
                turbo=boosted;
                int ticks=0;
                while(drive.Speed*3.6f<100 && ++ticks<450)yield return new WaitForFixedUpdate();
                if(!boosted)plain=ticks;
                Debug.Log(System.FormattableString.Invariant($"TURBO falke shift {(boosted?1:0)} to100 {ticks*.02f:F2} boost {drive.Boost:F2}"));
                if(ticks>=450 || drive.Boost!=(boosted?1:0) || (boosted && ticks>.95f*plain))
                {Debug.LogError("PLAYER_CHECK turbo acceleration");Application.Quit(22);yield break;}
            }
            steer=1;
            for(int i=0;i<15;i++)yield return new WaitForFixedUpdate();
            hand=true;
            float yawStart=drive.Body.rotation.eulerAngles.y;
            for(int i=0;i<30;i++)
            {
                yield return new WaitForFixedUpdate();
                if(drive.Boost!=0)
                {Debug.LogError("PLAYER_CHECK handbrake boost cut");Application.Quit(23);yield break;}
            }
            if(drive.HandPressure!=1 || Mathf.Abs(Mathf.DeltaAngle(yawStart,drive.Body.rotation.eulerAngles.y))<30f)
            {Debug.LogError("PLAYER_CHECK turbo handbrake");Application.Quit(24);yield break;}
            hand=false;
            steer=0;
            for(int i=0;i<90;i++)yield return new WaitForFixedUpdate();
            Debug.Log(System.FormattableString.Invariant($"EXIT speed {drive.Speed*3.6f:F2} slip {Mathf.Abs(LabRig.Slip(drive)):F2} boost {drive.Boost:F2}"));
            if(drive.Boost!=1 || drive.Speed<12f || Mathf.Abs(LabRig.Slip(drive))>5f)
            {Debug.LogError("PLAYER_CHECK turbo recovery");Application.Quit(25);yield break;}
            Switch(false);
            if(drive.HasTurbo || drive.Boost!=0)
            {Debug.LogError("PLAYER_CHECK stock boost");Application.Quit(26);yield break;}
            Switch(true);
            foreach(var id in new[]{1,2})
            {
                Pick(id);
                if(drive.HasTurbo || drive.RearLocked || turbo || drive.Setup.e30)
                {Debug.LogError("PLAYER_CHECK alternate car setup");Application.Quit(27);yield break;}
            }
            Debug.Log("TURBO PASS acceleration, brake cut, recovery, stock and alternate cars");
            Debug.Log("PLAYER_CHECK PASS");
            Application.Quit(0);
        }
    }
}
