using UnityEngine;
using Falke = DeadSix.CarDrive;
using static UnityEngine.Mathf;

namespace Redline
{
    public enum PowerSpec { Classic, Stage2, Club }

    public struct DriverInput
    {
        public float gas, brake, steer, clutch;
        public bool hand, nitro, wheel;
    }

    // All lengths in metres, forces in N, torque in Nm. Local +Z is forward.
    // The body runs at 100 Hz. The lighter rotating parts need smaller timesteps.
    public sealed class E30 : MonoBehaviour
    {
        public const float Dt=.01f, Radius=.310f;
        const float Cog=.467f;
        internal const float FrontShare=.523f;
        internal event System.Action TuningApplied;
        public E30Tune Tuning = new E30Tune();
        const float WheelI=1.2f, FlywheelI=.167f, ToRpm=60/(2*PI);
        const int Substeps=12;
        const float Sub=Dt/Substeps;
        readonly float[] ratios={-4.23f,0,3.72f,2.40f,1.77f,1.26f,1.00f};

        public sealed class Tire
        {
            public Vector3 rest, contact, normal, ahead, right;
            public float omega, angle, angleStep, toe, travel, load, grip, forward, side, scrub;
            internal float previousOmega;
            internal float ShaftSpeed => (omega + previousOmega) * .5f;
            public bool down;
        }
        public readonly Tire[] Tires={new Tire(),new Tire(),new Tire(),new Tire()};
        [System.NonSerialized] public DriverInput Input;
        public Rigidbody Body {get;private set;}
        public string Device="Keyboard";
        public bool Manual, Assist=true;
        public int Gear {get;private set;}
        public bool Handbrake {get;private set;}
        public float Speed {get;private set;}
        public float Clutch {get;private set;}
        public float EngineLoad {get;private set;}
        public float Throttle {get;private set;}
        public float Steer {get;private set;}
        public float Brake {get;private set;}
        public float Skid {get;private set;}
        public float Boost {get;private set;}
        public PowerSpec Spec {get;private set;}
        public bool Club => Spec==PowerSpec.Club;
        public bool Stage2 => Spec==PowerSpec.Stage2;
        // Muzz, 2026-12-29: "I want his car to have the same tuning as the ones we did together", and "leave his tune in the game as well. But
        // allow him to revert to old tune and to new tune". Then: "for his E30, his tune is his default. And allow the option to switch it to
        // our tune". So every E30 has two tunes, switched with U:
        //   his (Factory, the start): the factory 2.3 litre in Classic and Club, his own springs, anti-roll bars and brakes, the handbrake turn only in Stage 2
        //   ours: the Falke's engine and gearbox logic, springs, dampers, brakes and handbrake turn, in every package
        public bool Factory {get;private set;}
        const string TuneKey="e30OurTune";
        static bool? chosen;
        /// <summary>The tune a new E30 starts with: what the player picked last, on this computer.</summary>
        public static bool FactoryChosen
        {
            get => chosen ??= PlayerPrefs.GetInt(TuneKey,0)==0;
            set { chosen=value; PlayerPrefs.SetInt(TuneKey,value?0:1); PlayerPrefs.Save(); }
        }
        /// <summary>The Falke's engine: its torque curve, where it shifts and what reaches the wheels.</summary>
        public bool FalkeEngine => Stage2 || !Factory;
        public float Limit => FalkeEngine ? LimitRpm : 7300f;
        public string Power => Club ? (Factory?"320 PS":"430 PS") : FalkeEngine ? "270 PS" : "200 PS";
        public string Litres => FalkeEngine ? "2.5" : "2.3";

        public void SetTune(bool factory)
        {
            if(Factory==factory)return;
            Factory=factory;
            Boost=Nitrous=0;
            cut=false;
            ApplyTuning(Tuning);
        }
        public float Nitrous {get;private set;}
        public float Bottle {get;private set;}
        public float FinalDrive => Club?3.15f:3.25f;
        public float EffectiveMass => Tuning.mass+(Club?30:0);
        public float TireScale => Club?1.09f:1;
        public float SpringScale => Club?1.19f:1;
        public float DamperScale => Club?1.11f:1;

        // The Inspector stores a shared base setup. Compute all package changes
        // from that setup, never from an already upgraded copy.
        public void SetClub(bool club) => SetSpec(club ? PowerSpec.Club : PowerSpec.Classic);

        public void SetSpec(PowerSpec spec)
        {
            if(Spec==spec)return;
            Spec=spec;
            Boost=Nitrous=0;
            ApplyTuning(Tuning);
        }

        // Remote engines drive the dashboard, lights and sound only. Never feed
        // network data into the local input path or integrate engine torque here.
        internal void Observe(DeadSix.CarDrive drive, PowerSpec spec, bool running, bool braking, int gear, float boost, float spray, float bottle)
        {
            SetSpec(spec);
            if (Running != running) SetIgnition(running);
            Gear = running ? gear : 1;
            crank = running ? Lerp(950f, LimitRpm, drive.Revs) / ToRpm : 0f;
            EngineLoad = Throttle = running ? drive.Push : 0f;
            Speed = drive.Velocity.magnitude;
            RackDegrees = drive.Turned;
            Brake = braking ? 1f : 0f;
            Handbrake = drive.handbrake;
            Boost = running && Club ? boost : 0f;
            Nitrous = running && Club ? spray : 0f;
            Bottle = bottle;
        }
        public float Slip {get;private set;}
        public float RackDegrees {get;private set;}
        public float RequestedRack {get;private set;}
        public float AssistYawTorque {get;internal set;}
        public bool Running {get; private set;}
        public float Rpm => crank*ToRpm;
        public float Transfer {get;private set;}
        public float Roll => Asin(Clamp((Body.rotation*Vector3.right).y,-1,1))*Rad2Deg;
        float crank, shiftTime, cooldown, catchTime, directionTimer, tractionCut, clutchCut;
        bool cut;
        public int Weather {get;private set;}
        public float PavementGrip => Weather==1?.84f:Weather==2?.71f:Weather==3?.46f:1;
        public void SetWeather(int mode) => Weather=Clamp(mode,0,3);

        public void Initialize()
        {
            // CarDrive owns the rigidbody, collision shapes, parking, interpolation
            // and Step dispatch. Keep the original spawn and the city's layers.
            if(Body)return;
            Body=GetComponent<Rigidbody>();
            if(!Body)throw new MissingComponentException("Initialize E30 after CarDrive.Build");
            Factory=FactoryChosen;
            ApplyTuning(E30Profile.ReadSetup());
            Body.angularDamping=.022f;
            Body.sleepThreshold=0;
            ResetDrive();
        }

        // Keep the current gear, shaft speeds, wheel spin and chassis motion.
        // Center the mass over the weighted axle centers so the static spring
        // preload still matches the intended front/rear weight split.
        public void ApplyTuning(E30Tune tune)
        {
            Tuning=tune ?? new E30Tune();
            Tuning.Sanitize();
            Tires[0].rest=Tuning.frontLeft;
            Tires[1].rest=Tuning.frontRight;
            Tires[2].rest=Tuning.rearLeft;
            Tires[3].rest=Tuning.rearRight;
            Vector3 front=(Tires[0].rest+Tires[1].rest)*.5f;
            Vector3 rear=(Tires[2].rest+Tires[3].rest)*.5f;
            if(!Body)return;
            Body.mass=EffectiveMass;
            var balance=Vector3.Lerp(rear,front,FrontShare);
            balance.y=Cog-(Club?.018f:0);
            Body.centerOfMass=balance;
            Body.inertiaTensorRotation=Quaternion.identity;
            Body.inertiaTensor=new Vector3(1590,1600,475)*(EffectiveMass/1200f);
            TuningApplied?.Invoke();
        }

        public void ResetAt(Vector3 position, Quaternion rotation)
        {
            Body.position=position; Body.rotation=rotation;
            if(!Body.isKinematic)Body.linearVelocity=Body.angularVelocity=Vector3.zero;
            transform.SetPositionAndRotation(position,rotation);
            ResetDrive();
        }

        // Leaving the seat cuts combustion without resetting wheel motion,
        // the selected package, or the amount left in the nitrous bottle.
        internal void SetIgnition(bool running)
        {
            Running=running;
            Gear=Manual?0:1;
            Input=default;
            crank=running?930/ToRpm:0;
            EngineLoad=Throttle=Boost=Nitrous=Transfer=0;
            shiftTime=cooldown=catchTime=directionTimer=tractionCut=clutchCut=0;
            cut=false;
            Clutch=1;
            Brake=running?0:1;
            Handbrake=!running;
        }

        void ResetDrive()
        {
            SetIgnition(Running);
            Skid=Slip=Steer=RackDegrees=RequestedRack=AssistYawTorque=Speed=0;
            Bottle=1;
            foreach(var t in Tires)
            {
                t.previousOmega=t.omega=t.angle=t.angleStep=t.travel=t.toe=t.scrub=t.load=0;
                t.grip=t.forward=t.side=0;
                t.normal=Vector3.up;
                t.down=false;
            }
        }

        public void SelectMode(bool manual)
        {
            Manual=manual;
            if(!manual && Gear==0) Gear=1;
            if(manual && Speed<.5f)Gear=0;
            shiftTime=0;
        }
        public bool Shift(int step)
        {
            if(!Manual || step==0 || shiftTime>0)return false;
            int next=Clamp(Gear+(step>0?1:-1),-1,5);
            if(next==Gear || (next<0 && Speed>1.5f))return false;
            float road=Vector3.Dot(Body.linearVelocity,Body.rotation*Vector3.forward);
            if(next>0 && (road< -1.5f || road*ratios[next+1]*FinalDrive/Tuning.radius*ToRpm>Limit+200))return false;
            SelectGear(next);
            return true;
        }
        void SelectGear(int value)
        {
            Gear=value;
            shiftTime=Manual?.105f:FalkeEngine?.19f:.125f;
            cooldown=.37f;
            Clutch=1;
        }

        void Controls(Vector3 local)
        {
            float gas=Input.gas, stop=Input.brake;
            bool wasLocked=Handbrake;
            Handbrake=Input.hand;
            catchTime=wasLocked && !Handbrake?.42f:Max(0,catchTime-Dt);
            shiftTime=Max(0,shiftTime-Dt);
            cooldown=Max(0,cooldown-Dt);
            if(!Manual)
            {
                bool backing=Gear<0;
                bool change=backing?gas>.08f && stop<.03f:stop>.08f && gas<.03f;
                directionTimer=change && Speed<.65f && !Handbrake?directionTimer+Dt:0;
                if(directionTimer>(backing?.075f:.32f))
                {
                    SelectGear(backing?1:-1); backing=!backing; directionTimer=0;
                }
                if(backing)(gas,stop)=(stop,gas);
                else if(!Handbrake && cooldown<=0 && catchTime<.3f)
                {
                    // Avoid dropping multiple gears because of sideways motion.
                    float roadSpeed=Assist?Lerp(Max(0,local.z),Speed,InverseLerp(6,20,Abs(Slip))*Tuning.assistStrength):Max(0,local.z);
                    float coupled=roadSpeed/Tuning.radius*ToRpm*FinalDrive;
                    float r=coupled*ratios[Gear+1];
                    if(FalkeEngine)
                    {
                        // The Falke shifts by road speed. Here the rear tires slip a few percent under full power (seen in Unity: 7860 rpm at
                        // a road speed worth 7345), so the engine reached its limiter before the road said 7650 and hung there for half a
                        // second in every gear. So the engine's own revs count too, once the clutch has closed.
                        if(Gear<5 && gas>0 && (r>=Falke.ShiftAt || (r>Falke.ShiftAt-1400 && Rpm>=Falke.ShiftAt && Clutch<.05f)))SelectGear(Gear+1);
                        else if(Gear>1 && coupled*ratios[Gear] < (gas>.5f?6100f:4350f))SelectGear(Gear-1);
                    }
                    else if(Gear<5 && (r>7030 || (r>5750 && Rpm>7060 && Clutch<.05f) || (gas<.55f && r>4800 && gas>.18f)))SelectGear(Gear+1);
                    else if(Gear>1 && (r<1900 || (gas>.75f && r<3800 && coupled*ratios[Gear]<6200)))SelectGear(Gear-1);
                }
            }
            Throttle=MoveTowards(Throttle,gas,Dt*(gas>Throttle?9f:20f));
            Brake=MoveTowards(Brake,stop,Dt*13);
            // The turbo spools under load even when the driver never presses Shift.
            bool underPower=Club && Gear>0 && !Handbrake && Brake<.03f && !cut &&
                            Input.clutch<.18f && shiftTime<=0;
            float want=underPower ? Throttle*Throttle*SmoothStep(0,1,InverseLerp(1550,3970,Rpm)):0;
            Boost=MoveTowards(Boost,want,Dt*(want>Boost?Lerp(1.6f,3.25f,InverseLerp(1800,4500,Rpm)):4.5f));
            // The separate bottle supplies a nominal 37 kW under load. Close
            // instantly on a lift, shift, clutch, braking or limiter event.
            bool spray=Input.nitro && underPower && Input.gas>.9f && Throttle>.9f &&
                       Input.brake<.03f && Clutch<.12f && Rpm>3000 && Rpm<Limit-250;
            Nitrous=spray?Min(Bottle*8/Dt,MoveTowards(Nitrous,1,Dt*12)):0;
            Bottle=Max(0,Bottle-Nitrous*Dt/8);
            // Assisted clutch prevents stalling but still permits an independent clutch pedal.
            float idle=InverseLerp(6,1,Abs(local.z))*(1-InverseLerp(980,2350,Rpm));
            // Feed in the clutch at launch so the four-cylinder can reach
            // its torque band without a forced RPM or velocity change.
            float launch=!Manual && Gear==1 ? Throttle*InverseLerp(7.6f,3f,local.z)*InverseLerp(4070,2860,Rpm):0;
            float pedal=Max(Max(idle,launch),Input.clutch);
            // At closed throttle let the engine brake the car down to idle,
            // then depress the clutch. The anti-stall governor must not pull
            // the chassis along in first or reverse once the pedal is up.
            float shaftRpm=local.z/Tuning.radius*ToRpm*ratios[Gear+1]*FinalDrive;
            if(gas<=.001f)
            {
                pedal=Max(pedal,InverseLerp(1180,960,shaftRpm));
                // Don't let a revved launch clutch finish engaging on lift.
                if(shaftRpm<2200 && Rpm>shaftRpm+160)pedal=1;
            }
            if(shiftTime>0 || Gear==0 || Handbrake)pedal=1;
            Clutch=pedal>=Clutch?pedal:Max(pedal,Clutch-Dt*(Manual?6.6f:8.2f));
        }

        // The Falke's engine, as Muzz asked ("the tuning we did i also want it for the redline m3"): a real tuned E30 M3, an S14 stroked to
        // 2.5 litres with a stage 2 head, Schrick 284/276 cams and 48 mm throttle bodies
        // (fastcar.co.uk/cars/tuned-e30-m3-with-stroker-engine-great-white). 288 Nm at 5500 rpm and 204 kW at 7250 at the engine, see
        // SportEngine in CarDrive.cs. Before, this was the factory 2.3: 240 Nm at 4750 and 147 kW at 6750, cut at 7300.
        // That engine is Falke.Stage2Torque now, the very same curve, so the two cars cannot drift apart.
        public const float PeakTorque=288, ShiftRpm=7650, LimitRpm=7950;
        // His tune: the factory 2.3. Torque samples near the published 240 Nm peak and 147 kW power point.
        public static float Curve(float rpm)
        {
            if(rpm<2500)return Lerp(135,202,InverseLerp(800,2500,rpm));
            if(rpm<4750)return Lerp(202,240,InverseLerp(2500,4750,rpm));
            if(rpm<6100)return Lerp(240,227,InverseLerp(4750,6100,rpm));
            if(rpm<6750)return Lerp(227,208,InverseLerp(6100,6750,rpm));
            return Lerp(208,172,InverseLerp(6750,7450,rpm));
        }

        // A grounded wheel is compared to its own contact velocity. The
        // outer and inner wheels cover different distances around a turn.
        float DriveSlip(Tire t)
        {
            if(!t.down || t.load<=0)return 0;
            float extra=t.ShaftSpeed*Tuning.radius-t.forward;
            return (Gear<0?-extra:extra)/Max(4,Abs(t.forward));
        }

        float Powertrain()
        {
            float rpm=Rpm;
            if(rpm>Limit)cut=true;
            if(rpm<Limit-190)cut=false;
            float foot=cut || shiftTime>0 || Handbrake?0:Throttle;
            float requestedCut=0, requestedClutchCut=0;
            if(Assist && Gear!=0 && !Handbrake)
            {
                float strength=Tuning.assistStrength;
                // At low speed torque cuts alone cannot slow the energy
                // already stored in the flywheel. Ease clutch capacity only
                // on drive, before the peak of the tire's traction curve.
                float slip=Max(DriveSlip(Tires[2]),DriveSlip(Tires[3]));
                float launch=Gear<0?1:1-SmoothStep(0,1,InverseLerp(11,18,Speed));
                float reduction=.98f*InverseLerp(.14f,.29f,slip)*launch;
                requestedClutchCut=strength*InverseLerp(.18f,.30f,slip)*launch;
                if(Speed>5 && Gear>0)
                {
                    float overrun=(Tires[2].ShaftSpeed+Tires[3].ShaftSpeed)*.5f*Tuning.radius-Speed;
                    float demand=InverseLerp(Club?3.65f:4.3f,Club?11.5f:15f,Abs(Slip));
                    float spin=InverseLerp(.13f,.32f,overrun/Max(8,Speed));
                    reduction=Max(reduction,Max((Club?.94f:.88f)*demand,.86f*spin));
                }
                requestedCut=reduction*strength;
            }
            // Limit the rate of torque recovery between PhysX samples.
            // This avoids a repeating cut / full-throttle cycle at peak grip.
            tractionCut=MoveTowards(tractionCut,requestedCut,Sub*(requestedCut>tractionCut?14:7));
            clutchCut=MoveTowards(clutchCut,requestedClutchCut,Sub*(requestedClutchCut>clutchCut?17:9));
            foot*=1-tractionCut;
            EngineLoad=foot;
            // The Stage 2 test engine stays on the Falke's own torque curve. Neither the
            // shared base-torque slider nor Club boost multiplies it. On our tune Classic and Club
            // have that curve too. The slider (288 means unchanged) and the Club's turbo work on top.
            float engineTorque=Stage2 ? Falke.Stage2Torque(rpm) :
                (Factory ? Curve(rpm) : Falke.Stage2Torque(rpm))*(Tuning.peakTorque/PeakTorque)*(1+Tuning.boostGain*Boost);
            float added=37000*ToRpm/Max(3000,rpm)*Nitrous;
            float combustion=(engineTorque+added)*foot;
            float drag=(1-foot)*(16+rpm*.0068f);
            float idle=Clamp((950-rpm)*.86f,0,110);
            float net=combustion-drag+idle;
            crank+=Sub*net/FlywheelI;
            float ratio=ratios[Gear+1]*FinalDrive;
            if(ratio==0 || Clutch>=1) return 0;
            // Finite friction clutch. Limit the impulse to the amount needed to
            // equalise shaft speeds, reflecting both rear wheel inertias.
            float mismatch=crank-(Tires[2].ShaftSpeed+Tires[3].ShaftSpeed)*.5f*ratio;
            float capacity=(Club?555:445)*(1-Clutch);
            if(mismatch>0)
            {
                capacity*=1-clutchCut;
                // A lift while the clutch is still slipping should not
                // dump flywheel energy into the rear tires.
                if((Gear<0 && !Manual ? Input.brake : Input.gas)<=.001f)capacity=0;
            }
            // PhysX returns one axle speed per chassis tick. Bound clutch feedback
            // over that entire interval, even while integrating crank speed at 1200 Hz.
            // Feed forward the torque required to accelerate the connected
            // road load. Correct crank speed error using the two free wheels'
            // inertia, so brief wheelspin cannot amplify itself on the next tick.
            float efficiency=FalkeEngine ? Falke.ToWheels : .928f;
            float reflected=ratio*ratio*efficiency;
            float roadLoad=Tires[2].down && Tires[3].down ? EffectiveMass*Tuning.radius*Tuning.radius : 0f;
            float coupled=net*roadLoad/(roadLoad+FlywheelI*reflected);
            float correction=mismatch/(Dt*(1/FlywheelI+reflected/(2*WheelI)));
            float torque=Clamp(coupled+correction,-capacity,capacity);
            crank-=torque*Sub/FlywheelI;
            return torque*ratio*efficiency;
        }

        // CarDrive supplies actual wheel speeds before the crank advances. Only
        // Unity's WheelColliders apply longitudinal and lateral tire forces.
        internal float StepPowertrain(float rack, float requestedRack)
        {
            var local=Quaternion.Inverse(Body.rotation)*Body.linearVelocity;
            Speed=Body.linearVelocity.magnitude;
            Slip=Atan2(local.x,Max(.75f,Abs(local.z)))*Rad2Deg;
            RackDegrees=rack;
            RequestedRack=requestedRack;
            Steer=rack/36f;
            AssistYawTorque=0;
            Skid=0;
            foreach(var t in Tires)Skid=Max(Skid,t.scrub);
            // An empty car may still roll or be woken by a collision. Keep
            // the parking brakes applied and bypass reverse pedal mapping.
            if(!Running)return 0;
            Controls(local);

            float drive=0;
            for(int n=0;n<Substeps;n++)
            {
                drive+=Powertrain()/Substeps;
                crank=Clamp(crank,650/ToRpm,(Limit+600)/ToRpm);
            }
            // Equal and opposite torque transfer across the rear axle. Never
            // engage the differential against a locked handbrake.
            float bias=Tuning.diffPreload+Abs(drive)*(drive>0?Tuning.diffPower:Tuning.diffCoast);
            if(Club)bias=bias*1.22f+10;
            Transfer=Handbrake ? 0 : Clamp((Tires[2].ShaftSpeed-Tires[3].ShaftSpeed)*32,-bias,bias);

            Body.AddForce(-Body.linearVelocity*((Club?.48f:.443f)*Speed));
            if(Club && local.z>0)
                Body.AddForceAtPosition(-Body.transform.up*(.145f*local.z*local.z),
                    Body.worldCenterOfMass-Body.transform.forward*.29f);
            return drive;
        }
    }
}
