#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;

namespace DeadSix
{
    public sealed partial class LabBench
    {
        static float Facing(Quaternion facing)
        {
            Vector3 f=facing*Vector3.forward;
            return Mathf.Atan2(f.x,f.z)*Mathf.Rad2Deg;
        }

        void TurnTrial(StreamWriter log,CarKind k,int speed,int dir,int count,string type)
        {
            lost=0;
            Launch(k,type=="stock"?HandlingSetup.Stock:HandlingSetup.Tuned(k.id),speed);
            float last=Facing(d.Body.rotation),travel=0,peak=0,release=0,exit=0;
            float pressure=0f,slip=0,spin=0;
            int sign=dir==0?1:dir;
            for(int i=0;i<count+100;i++)
            {
                bool braking=i<count;
                int steering=type=="counter" && i>=40?-dir:dir;
                Step(braking && type=="coast" ? 0 : 1,braking?steering:0,braking);
                float now=Facing(d.Body.rotation);
                travel+=Mathf.DeltaAngle(last,now)*sign;
                last=now;
                peak=Mathf.Max(peak,Mathf.Abs(travel));
                if(braking)
                {
                    if(d.HandPressure<pressure || d.HandPressure>1f || d.HandPressure<=0)
                        throw new Exception("Invalid brake pressure");
                    pressure=d.HandPressure;
                    slip=Mathf.Max(slip,Mathf.Abs(LabRig.Slip(d)));
                }
                else if(d.HandPressure!=0)throw new Exception("Handbrake stuck on release");
                if(i==count-1)
                {
                    release=travel;
                    exit=d.Body.linearVelocity.magnitude*3.6f;
                    spin=(Mathf.Abs(d.wheels[2].spin)+Mathf.Abs(d.wheels[3].spin))*.5f;
                }
            }
            log.WriteLine(FormattableString.Invariant($"{k.id},{type},{speed},{dir},{count*Dt:F2},{pressure:F3},{release:F2},{peak:F2},{travel:F2},{slip:F2},{exit:F2},{spin:F2},{d.Speed*3.6f:F2},{lost}"));
            if(!float.IsFinite(travel+release+peak+exit+spin) || (type!="stock" && lost!=0) ||
                (dir==0 && peak>1f) || (type=="stock" && pressure<1f))
                throw new Exception($"Handbrake regression {k.id} {type} {speed} {dir} {count} {peak} {lost}");
        }

        void TurnTests()
        {
            Directory.CreateDirectory("Measurements");
            using var log=new StreamWriter("Measurements/turns.csv");
            log.WriteLine("car,type,speed,direction,hold,pressure,release,max,final,slip,exit,rearRadSec,driveAway,lost");
            foreach(var k in CarKind.All)
            {
                foreach(int dir in new[]{1,-1})
                {
                    foreach(int speed in new[]{40,70,100,115})
                    foreach(string type in new[]{"gas","coast"})
                    foreach(int hold in new[]{9,20,32,40,50,60,75,90,110,150})
                        TurnTrial(log,k,speed,dir,hold,type);
                    TurnTrial(log,k,70,dir,60,"counter");
                    TurnTrial(log,k,70,dir,50,"stock");
                    TurnTrial(log,k,15,dir,95,"coast");
                }
                foreach(int hold in new[]{10,20,30,40,50,60,70,100})
                    TurnTrial(log,k,70,0,hold,"coast");
                log.Flush();
            }
            Debug.Log("TURN PASS");
        }
    }
}
#endif
