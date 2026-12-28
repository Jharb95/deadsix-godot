#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;

namespace DeadSix
{
    public sealed partial class LabBench
    {
        void TurboTests()
        {
            Directory.CreateDirectory("Measurements");
            using var log = new StreamWriter("Measurements/turbo.csv");
            log.WriteLine("car,setup,shift,scenario,direction,kmh,seconds,metres,boost,slip,heading,lost");
            foreach (var k in CarKind.All)
            foreach (bool stock in new[]{false,true})
            {
                float reference = 0;
                foreach (bool shift in new[]{false,true})
                {
                    lost=0;
                    Launch(k,stock ? HandlingSetup.Stock : HandlingSetup.Tuned(k.id),0);
                    bool active=shift && !stock && k.id=="falke";
                    d.turboRequested=shift;
                    int n=0;
                    float start=0;
                    foreach(int speed in new[]{60,100,120,160})
                    {
                        while(d.Speed*3.6f<speed && ++n<900)Step(1);
                        if(n>=900 || lost>0 || d.Boost!=(active?1:0))
                            throw new Exception($"Turbo acceleration failed {k.id} at {speed}");
                        if(speed==60)start=n*Dt;
                        if(speed==120)
                        {
                            float pull=n*Dt-start;
                            if(!shift)reference=pull;
                            else if(active ? pull>reference*.9f : pull!=reference)
                                throw new Exception($"Turbo power mismatch {k.id} {reference} {pull}");
                        }
                        log.WriteLine(FormattableString.Invariant($"{k.id},{(stock?"Stock":"Tuned")},{(shift?1:0)},straight,0,{speed},{n*Dt:F2},{d.Body.position.z:F2},{d.Boost:F2},0,0,{lost}"));
                    }
                    d.turboRequested=false;
                    Step(1);
                    if(d.Boost!=0)throw new Exception("Shift release failed");
                }
            }
            var falke=Array.Find(CarKind.All,k=>k.id=="falke");
            var setup=HandlingSetup.Tuned(falke.id);
            foreach(int speed in new[]{40,70,100,115,145})
            foreach(int sign in new[]{-1,1})
            foreach(bool held in new[]{false,true})
            {
                lost=0;
                Launch(falke,setup,0);
                d.turboRequested=true;
                int launch=0;
                while(d.Speed*3.6f<speed && ++launch<750)Step(1);
                if(launch>=750 || d.Boost!=1)throw new Exception("Turbo launch failed");
                float at=Facing(d.Body.rotation),travel=0,peakSlip=0;
                var start=d.Body.position;
                int count=held?90:65;
                for(int i=0;i<count;i++)
                {
                    Step(1,sign,held);
                    if(held && d.Boost>0)throw new Exception("Brake failed to cut boost");
                    peakSlip=Mathf.Max(peakSlip,Mathf.Abs(LabRig.Slip(d)));
                    float now=Facing(d.Body.rotation);
                    travel+=sign*Mathf.DeltaAngle(at,now);
                    at=now;
                }
                log.WriteLine(FormattableString.Invariant($"falke,Tuned,1,{(held?"held":"bend")},{sign},{speed},{count*Dt:F2},{Vector3.Distance(start,d.Body.position):F2},{d.Boost:F2},{peakSlip:F3},{travel:F2},{lost}"));
                if(lost>0 || (held ? travel<12 || travel>320 : peakSlip>9))
                    throw new Exception($"Boost handling failure at {speed} angle {travel} slip {peakSlip}");
                // Past 90 degrees the car can be rolling backward. Verify that
                // the brakes stop it before the forward clutch and turbo pull.
                for(int i=0;i<250;i++)
                {
                    Step(1);
                    if(d.HandPressure!=0 || d.RearLocked)throw new Exception("Brake stuck");
                    if(i>=124 && d.Speed>1f && d.Boost==1f)break;
                }
                if(d.HandPressure!=0 || lost>0 || d.Speed<=1f || d.Boost!=1)throw new Exception($"Boost recovery failure at {speed}");
            }
            Launch(falke,setup,0);
            d.turboRequested=true;
            for(int i=0;i<60;i++)Step(-1);
            if(d.Boost!=0)throw new Exception("Reverse boost");
            Launch(falke,setup,0);
            d.both=d.turboRequested=true;
            for(int i=0;i<20;i++)Step(1);
            if(d.Boost!=0)throw new Exception("Burnout boost");
            Debug.Log("TURBO PASS");
        }
    }
}
#endif
