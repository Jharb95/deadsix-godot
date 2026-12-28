#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;
namespace DeadSix
{
    public sealed partial class LabBench
    {
        void CornerRun(StreamWriter log, CarKind k, HandlingSetup setup, string name, string test, int speed, int dir)
        {
            lost=0;
            Launch(k,setup,speed);
            int end=test=="tap"?18:(test=="long" || test=="longBrake")?100:65;
            int brakeStart=test=="tap"?9:15;
            int brakeEnd=test=="tap"?18:test=="pulseBrake"?24:test=="hold"?47:test=="heldGas"?65:test=="longBrake"?100:0;
            float peak=0, after=0, turn=0, final=0, settle=0, roll=0, exit=0, early=0, area=0;
            bool reverse=false;
            for(int i=0;i<end+150;i++)
            {
                bool entry=i<end;
                bool space=i>=brakeStart && i<brakeEnd;
                float pedal=test=="tap" ? (entry?0:.28f) :
                    (test=="coast" || (test=="lift" && i>=25) || (test=="hold" && space))?0:1;
                Step(pedal,entry?dir:0,space);
                float slip=Mathf.Abs(LabRig.Slip(d));
                float yaw=d.Body.angularVelocity.y*Mathf.Rad2Deg*dir;
                final+=yaw*Dt;
                if(i==24)early=final;
                if(i==end-1){exit=d.Body.linearVelocity.magnitude*3.6f;turn=final;}
                peak=Mathf.Max(peak,slip);
                roll=Mathf.Max(roll,Mathf.Abs(LabRig.Roll(d)));
                area+=slip*Dt;
                if(d.Speed < -1)reverse=true;
                if(!entry)
                {
                    after=Mathf.Max(after,slip);
                    if(!Quiet())settle=(i-end+1)*Dt;
                }
            }
            // A sustained pull can lock the rear wheels and carry the tail around.
            bool sustained=test=="heldGas" || test=="longBrake" || (setup.e30 && test=="hold");
            if(name=="Tuned" && (lost>0 || !float.IsFinite(peak+exit+turn+settle)
                || (test=="gas" && peak>6.5f)
                || (!sustained && (reverse || (brakeEnd>0 && peak>25f)))
                || (test=="longBrake" && (turn<12 || turn>350))
                || (setup.e30 && test=="hold" && (peak>60 || peak<10))
                || (speed==70 && test=="tap" && (peak>12f || settle>1f))))
                throw new Exception($"Corner check failed for {k.id} {test} {speed} km/h direction {dir}");
            log.WriteLine(FormattableString.Invariant($"{k.id},{name},{test},{speed},{dir},{peak:F3},{after:F3},{settle:F2},{early:F2},{turn:F2},{final:F2},{final-turn:F2},{exit:F2},{area:F3},{roll:F3},{lost},{(reverse?1:0)}"));
        }

        void CornerTests(string mode)
        {
            Directory.CreateDirectory("Measurements");
            using(var log=new StreamWriter("Measurements/"+mode+".csv"))
            {
                log.WriteLine("car,setup,scenario,speed,direction,slip,after,settle,early,turn,final,overshoot,exit,area,roll,lost,reverse");
                foreach(var car in CarKind.All)
                {
                    void Suite(HandlingSetup t,string name)
                    {
                        if(mode=="corners")
                        {
                            foreach(string test in new[]{"gas","long","coast","lift","tap","pulseBrake","hold","heldGas","longBrake"})
                            foreach(int speed in new[]{40,55,70,85,100,115})
                            foreach(int dir in new[]{1,-1})CornerRun(log,car,t,name,test,speed,dir);
                        }
                        else
                        {
                            foreach(string test in new[]{"gas","lift","tap","pulseBrake","hold","heldGas","longBrake"})
                            foreach(int speed in new[]{55,85})CornerRun(log,car,t,name,test,speed,1);
                        }
                        log.Flush();
                    }
                    var basis=HandlingSetup.Grip(car.id);
                    Suite(basis,"Prior");
                    if(mode=="sweep")
                    {
                        foreach(float gain in new[]{1.5f,2.5f,3.5f,4.5f})
                        foreach(float pressure in new[]{1f,1.24f,1.5f})
                            Suite(basis.WithStability(gain,pressure),FormattableString.Invariant($"G{gain}H{pressure}"));
                    }
                    else Suite(HandlingSetup.Tuned(car.id),"Tuned");
                    Debug.Log("CORNERS "+car.id+" complete");
                }
            }
            Debug.Log("CORNERS PASS");
        }
    }
}
#endif
