#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;
namespace DeadSix
{
    public sealed partial class LabBench
    {
        void E30Test()
        {
            Directory.CreateDirectory("Measurements");
            var k=Array.Find(CarKind.All,c=>c.id=="falke");
            var setup=HandlingSetup.Tuned(k.id);
            using var file=new StreamWriter("Measurements/e30.csv");
            file.WriteLine("speed,direction,hold,exitMode,gear,entrySpeed,at100ms,angle,slip,rate,exitSpeed,halfAngle,halfSlip,halfForward,finalAngle,finalSlip,forward,settle,lost,peakAfter,lateralMetres,peakAfterAngle");
            foreach(var speed in new[]{55,70,90,100,115})
            foreach(var dir in new[]{1,-1})
            foreach(var mode in new[]{"gas","turbo","coast","counter","steer"})
            foreach(var hold in new[]{5,10,20,30,40,50,65,80,100,130})
            {
                lost=0;
                Launch(k,setup,speed);
                // Steering precedes the pull by 0.3 s so the outside tires are loaded.
                for(int i=0;i<15;i++)Step(1,dir);
                float entry=d.Speed*3.6f;
                int gear=d.Gear;
                float prev=Facing(d.Body.rotation),angle=0,first=0;
                void Measure()
                {
                    float now=Facing(d.Body.rotation);
                    angle+=dir*Mathf.DeltaAngle(prev,now);
                    prev=now;
                }
                d.turboRequested=mode=="turbo";
                for(int i=0;i<hold;i++)
                {
                    Step(mode=="coast"?0:1,dir,true);
                    if(!d.RearLocked || d.wheels[2].spin!=0 || d.wheels[3].spin!=0 ||
                       d.Boost!=0 || d.Gear!=gear || d.HandPressure!=1)
                        throw new Exception("Rear lock or gear fault at tick "+i);
                    Measure();
                    if(i==4)first=angle;
                }
                float exit=d.Body.linearVelocity.magnitude*3.6f,release=angle;
                float rate=dir*d.Body.angularVelocity.y*Mathf.Rad2Deg,slip=Mathf.Abs(LabRig.Slip(d));
                float halfAngle=0,halfSlip=0,halfForward=0,settle=0;
                float peakAfter=0,metres=0,peakAfterAngle=release;
                for(int i=0;i<125;i++)
                {
                    Step(mode=="coast"?0:1,mode=="counter" && i<12?-dir:mode=="steer" && i<20?dir:0);
                    Measure();
                    if(d.RearLocked || d.HandPressure!=0)throw new Exception("Rear lock on release");
                    peakAfter=Mathf.Max(peakAfter,Mathf.Abs(LabRig.Slip(d)));
                    peakAfterAngle=Mathf.Max(peakAfterAngle,angle);
                    metres+=Mathf.Abs(Vector3.Dot(d.Body.linearVelocity,d.Body.rotation*Vector3.right))*Dt;
                    if(i==24){halfAngle=angle;halfSlip=Mathf.Abs(LabRig.Slip(d));halfForward=d.Speed*3.6f;}
                    if(Mathf.Abs(LabRig.Slip(d))>3 || Mathf.Abs(d.Body.angularVelocity.y)>.15f || d.Speed<=0)
                        settle=(i+1)*Dt;
                }
                float finalSlip=Mathf.Abs(LabRig.Slip(d));
                file.WriteLine(FormattableString.Invariant($"{speed},{dir},{hold*Dt:F2},{mode},{gear},{entry:F2},{first:F2},{release:F2},{slip:F2},{rate:F2},{exit:F2},{halfAngle:F2},{halfSlip:F2},{halfForward:F2},{angle:F2},{finalSlip:F2},{d.Speed*3.6f:F2},{settle:F2},{lost},{peakAfter:F2},{metres:F3},{peakAfterAngle:F2}"));
                if(hold==20 && (halfSlip>20f || settle>1.4f || metres>10f))
                    throw new Exception($"Excess post-release slide at {speed} km/h {mode}");
                // Low-speed coasting runs can run out of momentum short of a half turn.
                if(hold==130 && (release<130f || (speed>=90 && release<180f)))
                    throw new Exception($"Sustained turn lost at {speed} km/h {mode}");
                if(!float.IsFinite(angle+d.Speed) || lost!=0 || (hold<=30 && mode!="coast" && (d.Speed<5 || finalSlip>3f)) || (hold==100 && release<125f && speed>=70))
                    throw new Exception($"Chassis unstable at {speed} {dir} {mode} {hold}");
            }
            Debug.Log("E30 PASS");
        }
    }
}
#endif
