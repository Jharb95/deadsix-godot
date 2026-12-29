using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Redline
{
    // Local, opt-in telemetry. Sample after E30.Step, before the physics solve.
    // Wheel RPM is signed and independent of the engine and driveshaft.
    public sealed class DriveLog
    {
        const string Header="utc,time_s,run,event,x_m,z_m,distance_m,height_m,kmh,steer,rack_deg,gas,brake,hand,clutch,nitro_input,gear,assist,yaw_dps,slip_deg,rl_deg,rr_deg,rl_rpm,rr_rpm,rl_lock,rr_lock,fl_grip,fr_grip,rl_grip,rr_grip,weather,club,boost,nitrous,bottle,night,lights,engine_load,rack_target_deg,assist_yaw_nm"
            +",fl_rpm,fr_rpm,fl_ground_mps,fl_slip_mps,fr_ground_mps,fr_slip_mps"
            +",rl_ground_mps,rl_slip_mps,rr_ground_mps,rr_slip_mps,engine_rpm,clutch_disengagement,radius_m,stage2";
        // Even a signed float.MaxValue in F4 needs at most 46 chars with its comma.
        readonly char[] row=new char[3072];
        StreamWriter output;
        float metres;
        int used,tick,run;
        bool held,night,lights;
        string pending;
        E30 last;
        public bool Active=>output!=null;
        public string LastError {get;private set;}

        public void Toggle()
        {
            if(Active)Stop();else Start();
        }

        public void Start()
        {
            if(Active)return;
            LastError=null;
            try
            {
                metres=0;
                var dir=Directory.CreateDirectory(Path.Combine(Application.dataPath,"..","Telemetry"));
                string stamp=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff",CultureInfo.InvariantCulture);
                var file=new FileStream(Path.Combine(dir.FullName,"drive-"+stamp+".csv"),
                    FileMode.CreateNew,FileAccess.Write,FileShare.ReadWrite);
                try {output=new StreamWriter(file,new UTF8Encoding(false));}
                catch {file.Dispose();throw;}
                output.WriteLine(Header);
                output.Flush();
                tick=0;run=1;held=false;last=null;pending="start";
            }
            catch(Exception e){Fail(e);}
        }

        public void Stop()
        {
            var closing=output;
            output=null;last=null;
            try {closing?.Dispose();}
            catch(Exception e){LastError=e.Message;}
        }

        void Fail(Exception error)
        {
            Stop();
            LastError=error.Message;
        }

        public void Reset()
        {
            if(!Active)return;
            run++;last=null;held=false;metres=0;pending="reset";
        }

        public void Mark()
        {
            if(!Active)return;
            if(!last){pending="mark";return;}
            try {Write(last,"mark");output.Flush();}
            catch(Exception e){Fail(e);}
        }

        public void Sample(E30 car,bool afterDark,bool lampsOn)
        {
            night=afterDark;lights=lampsOn;
            if(!Active)return;
            last=car;tick++;
            // Free roam has no centerline. The odometer ignores respawn jumps.
            metres+=car.Speed*E30.Dt;
            string label=pending;
            if(label==null && held!=car.Handbrake)label=car.Handbrake?"hand_on":"hand_off";
            if(label==null && tick%2!=0)return;
            pending=null;held=car.Handbrake;
            try
            {
                Write(car,label);
                if(label!=null || tick%20==0)output.Flush();
            }
            catch(Exception e){Fail(e);}
        }

        // Reuse one buffer for sampling without per-field string allocations.
        void Field(float value,string format="F2")
        {
            row[used++]=',';
            if(!value.TryFormat(row.AsSpan(used),out int size,format,CultureInfo.InvariantCulture))
                throw new InvalidDataException("Telemetry row too long");
            used+=size;
        }
        void Flag(bool on){row[used++]=',';row[used++]=on?'1':'0';}
        static float Angle(E30.Tire t)=>t.down?Atan2(t.side,Max(.75f,Abs(t.forward)))*Rad2Deg:0;
        static bool Locked(E30.Tire t)=>t.down && Abs(t.forward)>1 && Abs(t.omega)<.5f;
        void Write(E30 c,string label)
        {
            var pos=c.Body.position;
            var l=c.Tires[2];var r=c.Tires[3];
            var input=c.Input;
            DateTime.UtcNow.TryFormat(row.AsSpan(),out used,"yyyy-MM-ddTHH:mm:ss.fffZ",CultureInfo.InvariantCulture);
            Field(tick*E30.Dt);Field(run,"F0");row[used++]=',';
            if(label!=null){label.CopyTo(0,row,used,label.Length);used+=label.Length;}
            Field(pos.x);Field(pos.z);Field(metres);Field(pos.y);Field(c.Speed*3.6f);
            Field(input.steer,"F3");Field(c.RackDegrees);Field(input.gas);Field(input.brake);
            Flag(c.Handbrake);Field(input.clutch);Flag(input.nitro);Field(c.Gear,"F0");Flag(c.Assist);
            Field(c.Body.angularVelocity.y*Rad2Deg);Field(c.Slip);Field(Angle(l));Field(Angle(r));
            Field(l.omega*30/PI,"F1");Field(r.omega*30/PI,"F1");Flag(Locked(l));Flag(Locked(r));
            foreach(var tire in c.Tires)Field(tire.down?tire.grip:0);
            Field(c.Weather,"F0");Flag(c.Club);Field(c.Boost);Field(c.Nitrous);Field(c.Bottle);
            Flag(night);Flag(lights);Field(c.EngineLoad);Field(c.RequestedRack);Field(c.AssistYawTorque);
            Field(c.Tires[0].omega*30/PI,"F1");Field(c.Tires[1].omega*30/PI,"F1");
            float radius=c.Tuning.radius;
            foreach(var tire in c.Tires)
            {
                // Compare tread to contact speed along this wheel's steered
                // heading. If grip is zero, the wheel is airborne and both
                // contact fields are placeholders. RPM still records free spin.
                Field(tire.down?tire.forward:0,"F3");
                Field(tire.down?tire.omega*radius-tire.forward:0,"F3");
            }
            Field(c.Rpm,"F1");Field(c.Clutch,"F3");Field(radius,"F4");Flag(c.Stage2);
            output.WriteLine(row,0,used);
        }
    }
}
