#if UNITY_EDITOR
using System;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DeadSix
{
    // In Play Mode, run each complete car from rest on the same road as the Windows player.
    // Nothing in this file is included in the released player.
    public sealed partial class LabBench : MonoBehaviour
    {
        const float Dt = .02f;
        const string Key = "DeadSix.LabBench";
        public static bool Requested => SessionState.GetBool(Key, false);
        public static void Run()
        {
            SessionState.SetBool(Key,true);
            EditorApplication.delayCall += () => EditorApplication.delayCall += () => EditorApplication.EnterPlaymode();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            if(Requested) new GameObject("Lab measurements").AddComponent<LabBench>();
        }

        CarDrive d;
        int lost;
        void Step(float gas = 0, float steer = 0, bool hand = false)
        {
            d.steer = steer;
            d.gas = gas;
            d.handbrake = hand;
            d.lean = new Vector2(steer,gas);
            d.Step(Dt);
            Physics.Simulate(Dt);
            if(d.Down != 4) lost++;
            if(!float.IsFinite(d.Speed) || d.Body.position.y < -1) throw new Exception("Chassis left test surface");
        }

        int Launch(CarKind car, HandlingSetup t, float speed)
        {
            if(d) DestroyImmediate(d.gameObject);
            d = LabRig.Spawn(car,t);
            d.Body.interpolation = RigidbodyInterpolation.None;
            Physics.SyncTransforms();
            int n=0;
            while(d.Speed*3.6f < speed && n < 650) { Step(1); n++; }
            if(n==650) throw new Exception("Acceleration timeout");
            return n;
        }

        bool Quiet() => Mathf.Abs(LabRig.Roll(d)) < .25f && Mathf.Abs(LabRig.Slip(d)) < 1 && Mathf.Abs(d.Body.angularVelocity.y)*Mathf.Rad2Deg < 2;

        void Trial(StreamWriter log, CarKind k, string preset, HandlingSetup t, string scenario, float speed, int dir)
        {
            lost=0;
            float start = Launch(k,t,speed)*Dt;
            if(scenario=="pulse" && speed==70 && dir==1 && (preset=="Stock"||preset=="Tuned"))
                Debug.Log($"LABBENCH {k.id} centre {d.Body.centerOfMass:F4} inertia {d.Body.inertiaTensor:F2} rot {d.Body.inertiaTensorRotation}");
            float peak=0, rebound=0, turn=0, slip=0, early=0, settle=0, distance=0, finalHeading=0;
            int ticks = scenario=="slalom"?300:scenario=="lane"?240:scenario=="tap"?220:scenario=="brake"?250:125;
            int release = scenario=="tap"?18:scenario=="lane"?80:scenario=="slalom"?200:25;
            var z = d.Body.position.z;
            for(int i=0;i<ticks;i++)
            {
                if(scenario=="brake")
                {
                    if(d.Speed<.5f) break;
                    Step(-1);
                }
                else if(scenario=="power") Step(i<25 ? .85f : .33f, i<25 ? dir : 0);
                else if(scenario=="tap") Step(i<18 ? 0 : .28f, i<18 ? dir : 0, i>=9 && i<18);
                else if(scenario=="slalom")
                    Step(d.Speed*3.6f<speed?1:0,i<200 ? dir * (i/25%2==0 ? 1 : -1):0);
                else if(scenario=="lane")
                    Step(i<80?.37f:.25f,i<80?dir*(speed<75?.4f:speed<100?.31f:.23f)*Mathf.Sin(2*Mathf.PI*(i+.5f)/80f):0);
                else Step(0, i<25 ? dir : 0);
                var roll = LabRig.Roll(d)*dir;
                var yaw = d.Body.angularVelocity.y*Mathf.Rad2Deg*dir;
                if(i==6) early=yaw;
                if(i<25) turn+=yaw*Dt;
                peak=Mathf.Max(peak,Mathf.Abs(roll));
                slip=Mathf.Max(slip,Mathf.Abs(LabRig.Slip(d)));
                if(i>=release)
                {
                    rebound=Mathf.Max(rebound,-roll);
                    if(!Quiet()) settle=(i-release+1)*Dt;
                }
            }
            var f = d.Body.rotation*Vector3.forward;
            finalHeading=dir*Mathf.Atan2(f.x,f.z)*Mathf.Rad2Deg;
            distance=d.Body.position.z-z;
            if (preset=="Tuned" && (lost!=0 || !float.IsFinite(peak+slip+turn+distance) ||
                (scenario=="pulse" && speed==70 && (peak<3 || peak>5 || rebound>.25f))))
                throw new Exception($"Unexpected motion for {k.id} in {scenario} at {speed} km/h");
            log.WriteLine(FormattableString.Invariant($"{k.id},{preset},{t.bar},{t.damping},{t.grip},{t.highSpeedSteer},{t.response},{scenario},{speed},{dir},{start:F3},{peak:F4},{rebound:F4},{early:F3},{turn:F3},{slip:F4},{settle:F3},{distance:F3},{d.Body.position.x*dir:F3},{finalHeading:F3},{lost},{t.frontPeak},{t.rearPeak},{t.rearBonus}"));
        }
        void Test(StreamWriter log, CarKind k, string name, HandlingSetup t, int dir=1)
        {
            Trial(log,k,name,t,"pulse",70,dir);
            Trial(log,k,name,t,"brake",100,dir);
            Trial(log,k,name,t,"slalom",50,dir);
            Trial(log,k,name,t,"slalom",110,dir);
            Trial(log,k,name,t,"tap",70,dir);
            Trial(log,k,name,t,"lane",90,dir);
            log.Flush();
        }
        void Start()
        {
            SessionState.EraseBool(Key);
            int exit=1;
            try
            {
                Physics.simulationMode=SimulationMode.Script;
                Time.fixedDeltaTime=Dt;
                LabRig.Ground();
                var args=Environment.GetCommandLineArgs();
                var at=Array.IndexOf(args,"-labMode");
                var mode=at<0?"check":args[at+1];
                if(mode=="turbo"){TurboTests();exit=0;return;}
                if(mode=="e30"){E30Test();exit=0;return;}
                if(mode=="turns"){TurnTests();exit=0;return;}
                if(mode=="corners" || mode=="sweep")
                {
                    CornerTests(mode);
                    exit=0;
                    return;
                }
                if(mode!="check" && mode!="pilot" && mode!="grid" && mode!="grip" && mode!="validate")throw new ArgumentException("Invalid lab mode");
                var timer=System.Diagnostics.Stopwatch.StartNew();
                Directory.CreateDirectory("Measurements");
                using(var log = new StreamWriter("Measurements/"+mode+".csv"))
                {
                    log.WriteLine("car,preset,bar,damping,grip,steer,response,scenario,speed,direction,launch,peak,rebound,yaw,turn,slip,recovery,metres,offset,heading,lost,frontPeak,rearPeak,rearBonus");
                    foreach(var k in CarKind.All)
                    {
                        Test(log,k,"Stock",HandlingSetup.Stock);
                        Test(log,k,"CenterOnly",new HandlingSetup(1,1,1,1,0));
                        var bare=HandlingSetup.Browser(k.id);
                        Test(log,k,"MultipliersOnly",new HandlingSetup(bare.bar,bare.damping,bare.grip,bare.highSpeedSteer,bare.response,false));
                        Test(log,k,"Browser",HandlingSetup.Browser(k.id));
                        Test(log,k,"Tuned",HandlingSetup.Tuned(k.id));
                        var b=HandlingSetup.Browser(k.id);
                        if(mode=="grip")
                        {
                            var prev=HandlingSetup.Previous(k.id);
                            void RunGrip(string label,HandlingSetup profile)
                            {
                                Test(log,k,label,profile);
                                Trial(log,k,label,profile,"power",70,1);
                            }
                            RunGrip("Previous",prev);
                            foreach(float front in new[]{7f,7.5f,8f,8.5f,9f})
                            foreach(float rear in new[]{6.75f,7.25f,7.75f,8.25f,8.75f,9f})
                            foreach(float bonus in new[]{.09f,.12f,.15f,.18f})
                                RunGrip("Grip",prev.Cornering(front,rear,bonus));
                        }
                        if(mode=="grid")
                        {
                            // 4 x 4 x 4 x 5 x 4 = 1,280 independent setups per car.
                            foreach(float bar in new[]{2.6f,3f,3.4f,3.8f})
                            foreach(float damp in new[]{1.8f,2f,2.15f,2.3f})
                            foreach(float grip in new[]{1.06f,1.08f,1.09f,1.11f})
                            foreach(float steer in new[]{.68f,.72f,.73f,.76f,.80f})
                            foreach(float response in new[]{1.05f,1.15f,1.2f,1.25f})
                                Test(log,k,"Grid",new HandlingSetup(bar,damp,grip,steer,response));
                        }
                        if(mode=="validate")
                        {
                            Test(log,k,"Previous",HandlingSetup.Previous(k.id));
                            foreach(var name in new[]{"Stock","Browser","Previous","Tuned"})
                            {
                                var t=name=="Stock"?HandlingSetup.Stock:name=="Browser"?b:name=="Previous"?HandlingSetup.Previous(k.id):HandlingSetup.Tuned(k.id);
                                Test(log,k,name,t,-1);
                                foreach(var dir in new[]{1,-1})
                                {
                                    foreach(var speed in new[]{45,70,100}) Trial(log,k,name,t,"power",speed,dir);
                                    foreach(var speed in new[]{40,65,85,105}) Trial(log,k,name,t,"pulse",speed,dir);
                                    foreach(var speed in new[]{62,84,118}) Trial(log,k,name,t,"lane",speed,dir);
                                    foreach(var speed in new[]{46,78,96}) Trial(log,k,name,t,"tap",speed,dir);
                                    foreach(var speed in new[]{56,102}) Trial(log,k,name,t,"slalom",speed,dir);
                                }
                            }
                        }
                        if(mode=="pilot")
                        {
                            foreach(float bar in new[]{2f,3f,4f,5f,6f,7f,8f,9f,10f})
                            foreach(float damp in new[]{1.25f,1.5f,1.75f,2f,2.25f,2.5f})
                                Trial(log,k,"Pilot",new HandlingSetup(bar,damp,b.grip,b.highSpeedSteer,b.response),"pulse",70,1);
                        }
                        log.Flush();
                        Debug.Log($"LABBENCH {k.id} complete {timer.Elapsed.TotalSeconds:F1}s");
                    }
                }
                exit=0;
                Debug.Log("LABBENCH PASS");
            }
            catch(Exception e){Debug.LogException(e);}
            finally
            {
                Physics.simulationMode=SimulationMode.FixedUpdate;
                EditorApplication.delayCall += () => EditorApplication.Exit(exit);
            }
        }
    }
}
#endif
