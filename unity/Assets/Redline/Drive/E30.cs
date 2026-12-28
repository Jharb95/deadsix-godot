using UnityEngine;
using static UnityEngine.Mathf;

namespace Redline
{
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
        const float Wheelbase=2.565f, Cog=.467f, FrontShare=.523f;
        float axleSpacing=Wheelbase, rayRest, rayReach, halfWeight;
        public E30Tune Tuning = new E30Tune();
        const float WheelI=1.2f, FlywheelI=.167f, ToRpm=60/(2*PI);
        const int Substeps=12;
        const float Sub=Dt/Substeps;
        readonly float[] ratios={-4.23f,0,3.72f,2.40f,1.77f,1.26f,1.00f};

        public sealed class Tire
        {
            public Vector3 rest, contact, normal, ahead, right;
            public float omega, angle, angleStep, toe, travel, load, grip, forward, side, fx, fy, scrub;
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
        public bool Club {get;private set;}
        public float Nitrous {get;private set;}
        public float Bottle {get;private set;}
        public float FinalDrive => Club?3.15f:3.25f;
        public float EffectiveMass => Tuning.mass+(Club?30:0);
        public float TireScale => Club?1.09f:1;
        public float SpringScale => Club?1.19f:1;
        public float DamperScale => Club?1.11f:1;

        // The Inspector stores a shared base setup. Compute all package changes
        // from that setup, never from an already upgraded copy.
        public void SetClub(bool club)
        {
            if(Club==club)return;
            Club=club;
            Boost=Nitrous=0;
            ApplyTuning(Tuning);
        }
        public float Slip {get;private set;}
        public float RackDegrees {get;private set;}
        public float RequestedRack {get;private set;}
        public float AssistYawTorque {get;private set;}
        public float Rpm => crank*ToRpm;
        public float Transfer {get;private set;}
        public float Roll => Asin(Clamp((Body.rotation*Vector3.right).y,-1,1))*Rad2Deg;
        float crank, shiftTime, cooldown, catchTime, lockTime, pullSpeed, directionTimer, rack, yaw;
        float heldLock, cornerLimit;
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
            float delta=(front.z-1.428f)-(rear.z+1.137f);
            axleSpacing=Wheelbase+delta;
            // Preserve the factory solver's constant-folded values at stock settings.
            float radiusChange=Tuning.radius-Radius;
            rayRest=Radius+.22f+radiusChange;
            rayReach=.22f+Radius+.122f+radiusChange;
            halfWeight=1200f*9.81f*.5f*(EffectiveMass/1200f);
            if(!Body)return;
            Body.mass=EffectiveMass;
            Body.centerOfMass=new Vector3(Lerp(rear.x,front.x,FrontShare),Cog-(Club?.018f:0),
                (Wheelbase*FrontShare-1.137f)+(rear.z+1.137f)+delta*FrontShare);
            Body.inertiaTensorRotation=Quaternion.identity;
            Body.inertiaTensor=new Vector3(1590,1600,475)*(EffectiveMass/1200f);
        }

        public void ResetAt(Vector3 position, Quaternion rotation)
        {
            Body.position=position; Body.rotation=rotation;
            if(!Body.isKinematic)Body.linearVelocity=Body.angularVelocity=Vector3.zero;
            transform.SetPositionAndRotation(position,rotation);
            ResetDrive();
        }

        void ResetDrive()
        {
            Gear=Manual?0:1;
            Input=default;
            crank=930/ToRpm;
            EngineLoad=Throttle=Brake=Skid=Boost=Slip=Steer=RackDegrees=RequestedRack=AssistYawTorque=Speed=Transfer=0;
            shiftTime=cooldown=catchTime=lockTime=pullSpeed=directionTimer=rack=yaw=0;
            heldLock=cornerLimit=0;
            cut=Handbrake=false; Clutch=1;
            Nitrous=0;Bottle=1;
            foreach(var t in Tires)
            {
                t.omega=t.angle=t.angleStep=t.travel=t.toe=t.scrub=t.load=0;
                t.fx=t.fy=t.grip=t.forward=t.side=0;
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
            if(next>0 && (road< -1.5f || road*ratios[next+1]*FinalDrive/Tuning.radius*ToRpm>7550))return false;
            SelectGear(next);
            return true;
        }
        void SelectGear(int value)
        {
            Gear=value;
            shiftTime=Manual?.105f:.125f;
            cooldown=.37f;
            Clutch=1;
        }

        // Fade in the extra catch above ~65 km/h. The handbrake itself still
        // locks immediately, and a sustained pull can still rotate the car.
        float FastCatch => SmoothStep(0,1,InverseLerp(17f,34f,Speed));

        public static float SteeringLimit(float speed) => Clamp(2.15f+2350f/(speed*speed+52f),3.4f,32f);

        void Controls(Vector3 local)
        {
            float gas=Input.gas, stop=Input.brake;
            bool wasLocked=Handbrake;
            Handbrake=Input.hand;
            if(!wasLocked && Handbrake)pullSpeed=Speed;
            lockTime=Handbrake?lockTime+Dt:0;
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
                    if(Gear<5 && (r>7030 || (gas<.55f && r>4800 && gas>.18f)))SelectGear(Gear+1);
                    else if(Gear>1 && (r<1900 || (gas>.75f && r<3800 && coupled*ratios[Gear]<6200)))SelectGear(Gear-1);
                }
            }
            Throttle=MoveTowards(Throttle,gas,Dt*9);
            Brake=MoveTowards(Brake,stop,Dt*13);
            // The turbo spools under load even when the driver never presses Shift.
            bool underPower=Club && Gear>0 && !Handbrake && Brake<.03f && !cut &&
                            Input.clutch<.18f && shiftTime<=0;
            float want=underPower ? Throttle*Throttle*SmoothStep(0,1,InverseLerp(1550,3970,Rpm)):0;
            Boost=MoveTowards(Boost,want,Dt*(want>Boost?Lerp(1.6f,3.25f,InverseLerp(1800,4500,Rpm)):4.5f));
            // The separate bottle supplies a nominal 37 kW under load. Close
            // instantly on a lift, shift, clutch, braking or limiter event.
            bool spray=Input.nitro && underPower && Input.gas>.9f && Throttle>.9f &&
                       Input.brake<.03f && Clutch<.12f && Rpm>3000 && Rpm<7050;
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

            float stick=Input.steer;
            // Only the driver's input sets rack position. Speed limits lock
            // for digital controls. Slip can speed up return and reversals,
            // but the stability system never winds the steering on its own.
            float limit=Input.wheel?32f:SteeringLimit(Speed);
            // Keep the sensitivity acquired in this turn. A new direction
            // or centered control samples the current speed again. Analog
            // input can still unwind the rack at any time.
            if(Input.wheel || Abs(stick)<.035f || stick*RequestedRack<=0)
                heldLock=Input.wheel?0:limit;
            else heldLock=Max(heldLock,limit);
            if(!Input.wheel)limit=heldLock;
            RequestedRack=stick*limit;
            // At practice-pad speeds a short tap should get most of the
            // requested angle. Blend back to the motorway rates by 110 km/h.
            float quick=1-SmoothStep(0,1,InverseLerp(18,30.5f,Speed));
            float rate=Max(45,limit*(stick==0?7.5f+3.5f*quick:5.9f+4.2f*quick));
            if(Assist && !Input.wheel && local.z>4)
            {
                float assist=Tuning.assistStrength;
                if(stick*rack<0)rate+=(128+64*quick)*assist;
                if(stick*rack<=0 || Abs(RequestedRack)<Abs(rack))
                    rate+=Max(InverseLerp(2,8,Abs(Slip)),InverseLerp(0,.24f,catchTime))*152*assist;
            }
            // The calibrated steering wheel already supplies a continuous angle.
            rack=Input.wheel?RequestedRack:MoveTowards(rack,RequestedRack,Dt*rate);
            RackDegrees=Clamp(rack,-33,33);
            Steer=RackDegrees/32f;
        }

        readonly RaycastHit[] contacts = new RaycastHit[12];

        // Dead Six roads, the test track, ramps and car shells all use World.
        // Sample the tire arc over curbs and ramp seams, skipping our own body.
        bool Ground(Vector3 hub, Vector3 up, Vector3 steer, out RaycastHit best, out float compression)
        {
            best=default;
            compression=-.122f;
            bool found=false;
            float radius=Tuning.radius;
            for(int k=-2;k<=2;k++)
            {
                float offset=k*.4f*radius;
                float drop=radius-Sqrt(Max(0,radius*radius-offset*offset));
                var origin=hub+up*.22f+steer*offset;
                int count=Physics.RaycastNonAlloc(origin,-up,contacts,rayReach-drop,
                    1<<DeadSix.Layers.World,QueryTriggerInteraction.Ignore);
                for(int j=0;j<count;j++)
                {
                    var hit=contacts[j];
                    if(hit.rigidbody==Body || Vector3.Dot(up,hit.normal)<.35f)continue;
                    float travel=rayRest-drop-hit.distance;
                    if(travel<=compression)continue;
                    best=hit;
                    compression=travel;
                    found=true;
                }
            }
            return found;
        }

        void Contact(int i, Vector3 up)
        {
            Tire t=Tires[i];
            bool front=i<2;
            Vector3 hub=Body.position+Body.rotation*t.rest;
            t.fx=t.fy=t.scrub=0;
            // Partial Ackermann. The inside tire describes a tighter circle.
            float lockAngle=front?(i==0?Tuning.steerFL:Tuning.steerFR):(i==2?Tuning.steerRL:Tuning.steerRR);
            float a=lockAngle==0?0:RackDegrees*(lockAngle/32f)*Deg2Rad;
            t.toe=Atan(Tan(a)/(1-.76f*t.rest.x*Tan(a)/axleSpacing))*Rad2Deg;
            var steer=Body.rotation*Quaternion.Euler(0,t.toe,0)*Vector3.forward;
            t.down=Ground(hub,up,steer,out var hit,out float travel);
            t.travel=Min(.135f,travel);
            if(!t.down){ t.load=t.side=t.forward=t.grip=0; return; }
            t.contact=hit.point;
            t.normal=hit.normal;
            t.grip=PavementGrip;
            t.ahead=Vector3.ProjectOnPlane(steer,hit.normal).normalized;
            t.right=Vector3.Cross(hit.normal,t.ahead);
            var v=Body.GetPointVelocity(hit.point);
            t.forward=Vector3.Dot(t.ahead,v);
            t.side=Vector3.Dot(t.right,v);
            float preload=halfWeight*(front?FrontShare:1-FrontShare);
            float spring=(front?Tuning.frontSpring:Tuning.rearSpring)*SpringScale*t.travel+Max(0,t.travel-.082f)*102000;
            float damper=-Vector3.Dot(v,hit.normal)*(front?Tuning.frontDamper:Tuning.rearDamper)*DamperScale;
            t.load=Max(0,preload+spring+damper);
        }

        // Engine torque samples near the published 240 Nm peak and 147 kW power point.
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
            float extra=t.omega*Tuning.radius-t.forward;
            return (Gear<0?-extra:extra)/Max(4,Abs(t.forward));
        }

        // At full digital steering, ease the throttle as the front tires
        // approach peak lateral force. Leave the rack and yaw alone. Don't
        // intervene on a tap, during a handbrake recovery or on a wheel.
        void CornerPower()
        {
            float request=0;
            if(Assist && !Input.wheel && Gear>0 && !Handbrake && catchTime<=0 &&
               Abs(Input.steer)>.85f && Speed>7 && Tires[0].down && Tires[1].down)
            {
                float sideways=(Tires[0].side+Tires[1].side)*-.5f*Sign(RackDegrees);
                float forward=Max(4,(Tires[0].forward+Tires[1].forward)*.5f);
                float push=SmoothStep(0,1,InverseLerp(.074f,.16f,sideways/forward));
                request=push*InverseLerp(7,13,Speed)*InverseLerp(.85f,1,Abs(Input.steer));
            }
            cornerLimit=MoveTowards(cornerLimit,request,Dt*(request>cornerLimit?2.6f:9));
        }

        float Powertrain()
        {
            float rpm=Rpm;
            if(rpm>7300)cut=true;
            if(rpm<7110)cut=false;
            float foot=cut || shiftTime>0 || Handbrake?0:Throttle;
            float clutchCut=0;
            if(Assist && Gear!=0 && !Handbrake)
            {
                float strength=Tuning.assistStrength;
                // At low speed torque cuts alone cannot slow the energy
                // already stored in the flywheel. Ease clutch capacity only
                // on drive, before the peak of the tire's traction curve.
                float slip=Max(DriveSlip(Tires[2]),DriveSlip(Tires[3]));
                float launch=Gear<0?1:1-SmoothStep(0,1,InverseLerp(11,18,Speed));
                float reduction=.98f*InverseLerp(.08f,.17f,slip)*launch;
                clutchCut=strength*InverseLerp(.11f,.17f,slip)*launch;
                if(Speed>5 && Gear>0)
                {
                    float overrun=(Tires[2].omega+Tires[3].omega)*.5f*Tuning.radius-Speed;
                    float demand=InverseLerp(Club?3.65f:4.3f,Club?11.5f:15f,Abs(Slip));
                    float spin=InverseLerp(1,4,overrun/Max(1,Speed/29));
                    reduction=Max(reduction,Max((Club?.94f:.88f)*demand,.86f*spin));
                }
                foot*=1-reduction*strength;
                foot=Min(foot,1-(Club?.88f:.80f)*cornerLimit*strength);
            }
            EngineLoad=foot;
            float engineTorque=Curve(rpm)*(Tuning.peakTorque/240f)*(1+Tuning.boostGain*Boost);
            float added=37000*ToRpm/Max(3000,rpm)*Nitrous;
            float combustion=(engineTorque+added)*foot;
            float drag=(1-foot)*(16+rpm*.0068f);
            float idle=Clamp((950-rpm)*.86f,0,110);
            crank+=Sub*(combustion-drag+idle)/FlywheelI;
            float ratio=ratios[Gear+1]*FinalDrive;
            if(ratio==0 || Clutch>=1) return 0;
            // Finite friction clutch. Limit the impulse to the amount needed to
            // equalise shaft speeds, reflecting both rear wheel inertias.
            float mismatch=crank-(Tires[2].omega+Tires[3].omega)*.5f*ratio;
            float capacity=(Club?555:445)*(1-Clutch);
            if(mismatch>0)
            {
                capacity*=1-clutchCut;
                // A lift while the clutch is still slipping should not
                // dump flywheel energy into the rear tires.
                if(Throttle==0)capacity=0;
            }
            float torque=Clamp(mismatch/(Sub*(1/FlywheelI+ratio*ratio*.928f/(2*WheelI))),-capacity,capacity);
            crank-=torque*Sub/FlywheelI;
            return torque*ratio*.928f;
        }

        void ContactPatch(int i,float drive)
        {
            Tire t=Tires[i];
            bool front=i<2, locked=!front && Handbrake;
            float longForce=0;
            if(locked)t.omega=0;
            float relative=t.omega*Tuning.radius-t.forward;
            float speed=Max(4,Abs(t.forward));
            float k=relative/speed;
            if(t.load>0)
            {
                // Combined slip: a single load-sensitive friction budget per patch.
                // A locked wheel resists the actual local ground velocity.
                // The wider Club rear tire builds lateral force at less slip.
                float x=k*10.4f, y=-t.side/speed*(front?9.7f:Club?12.5f:11.35f);
                float s=Sqrt(x*x+y*y);
                float mu=(front?Tuning.frontFriction:Tuning.rearFriction)*TireScale*t.grip*Clamp(1.09f-.09f*t.load/2943,.86f,1.13f);
                float force=mu*t.load*Sin(1.49f*Atan(s))/Max(.0001f,s);
                longForce=force*x;
                t.fx+=longForce/Substeps;
                t.fy+=force*y*Tuning.lateralGrip/Substeps;
                t.scrub+=InverseLerp(1.18f,4.2f,s)*InverseLerp(.7f,5,Max(Abs(relative),Abs(t.side)))/Substeps;
            }
            if(locked)return;
            float braking=(front?Tuning.frontBrake:Tuning.rearBrake)*(Club?1.18f:1)*Brake;
            if(Assist && k*Sign(t.forward)<-.14f && Abs(t.forward)>3)braking*=Lerp(.33f,1,1-Tuning.assistStrength);
            float spin=t.omega+Sub*(drive-longForce*Tuning.radius)/WheelI;
            float resistance=t.load*Tuning.radius*(t.grip<PavementGrip*.9f?.066f:Weather==3?.029f:Weather==2?.016f:.0125f);
            // With the clutch open the rolling wheels still drive the
            // differential and gearbox. Let the reflected drag fall to
            // zero as the engine takes over. Never clamp chassis velocity.
            if(!front && Gear!=0 && Throttle==0)
                resistance+=5f*Abs(ratios[Gear+1])*FinalDrive*.5f*Clutch;
            float next=MoveTowards(spin,0,(braking+resistance)*Sub/WheelI);
            // Integrate actual signed angular travel through each substep,
            // including clutch pickup and deceleration, for visual rotation.
            t.angleStep+=(t.omega+next)*(.5f*Rad2Deg*Sub);
            t.omega=next;
        }

        public void Step()
        {
            if(!Body || Body.isKinematic)return;
            var local=Quaternion.Inverse(Body.rotation)*Body.linearVelocity;
            Speed=Body.linearVelocity.magnitude;
            Slip=Atan2(local.x,Max(.75f,Abs(local.z)))*Rad2Deg;
            yaw=Body.angularVelocity.y;
            Controls(local);
            Vector3 up=Body.rotation*Vector3.up;
            for(int i=0;i<4;i++)
            {
                Tires[i].angleStep=0;
                Contact(i,up);
            }
            CornerPower();
            for(int i=0;i<4;i+=2)
            {
                var l=Tires[i];var r=Tires[i+1];
                if(l.down && r.down)
                {
                    float bar=Clamp((l.travel-r.travel)*(i==0?Tuning.frontAntiRoll:Tuning.rearAntiRoll)*(Club?1.16f:1),-l.load,r.load);
                    l.load+=bar;r.load-=bar;
                }
            }
            for(int n=0;n<Substeps;n++)
            {
                float drive=Powertrain();
                // A preloaded clutch-pack differential transfers torque away from
                // the faster rear wheel, with a higher locking limit on power.
                float bias=Tuning.diffPreload+Abs(drive)*(drive>0?Tuning.diffPower:Tuning.diffCoast);
                if(Club)bias=bias*1.22f+10;
                Transfer=Clamp((Tires[2].omega-Tires[3].omega)*32,-bias,bias);
                ContactPatch(0,0); ContactPatch(1,0);
                ContactPatch(2,drive*.5f-Transfer); ContactPatch(3,drive*.5f+Transfer);
                crank=Clamp(crank,650/ToRpm,7900/ToRpm);
            }
            Skid=0;
            foreach(var t in Tires)
            {
                t.angle=Repeat(t.angle+t.angleStep,360);
                Skid=Max(Skid,t.scrub);
                if(t.down)Body.AddForceAtPosition(t.normal*t.load+t.ahead*t.fx+t.right*t.fy,t.contact);
            }
            Body.AddForce(-Body.linearVelocity*((Club?.48f:.443f)*Speed));
            if(Club && local.z>0)
            {
                // Modest rear-biased aero load from the splitter and wing.
                Body.AddForceAtPosition(-up*(.145f*local.z*local.z),Body.worldCenterOfMass-Body.rotation*Vector3.forward*.29f);
            }
            AssistYawTorque=0;
            if(Assist && Speed>2 && Tires[2].down && Tires[3].down)
            {
                float stabilise;
                if(Handbrake)
                {
                    // A locked rear axle can rotate from the first tick.
                    // As the angle builds, progressively damp excessive yaw.
                    // Blend with actual speed so a long pull has no timed cliff.
                    float fast=SmoothStep(0,1,InverseLerp(18f,30f,pullSpeed));
                    float sweep=SmoothStep(0,1,InverseLerp(6.5f,18f,Abs(Slip)));
                    float held=SmoothStep(0,1,InverseLerp(.50f,2.7f,lockTime));
                    float running=SmoothStep(0,1,InverseLerp(12,30,Speed));
                    float highSpeed=InverseLerp(35,48,pullSpeed);
                    float support=5050+fast*(3100+(Club?19900:20400)*sweep)+26200*sweep*highSpeed;
                    // In tight, slower turns the driver can still swing the tail
                    // around. Fade out earlier there while retaining support at speed.
                    float slow=Lerp(5050,230,SmoothStep(0,1,InverseLerp(.25f,.90f,lockTime)));
                    float entry=SmoothStep(0,1,InverseLerp(19f,26f,pullSpeed));
                    stabilise=Lerp(slow,support*Lerp(1,.06f+.90f*running,held),entry);
                    // Free the first part of the rotation, then progressively
                    // restore damping as the tail swings out.
                    float angle=SmoothStep(0,1,InverseLerp(6,13,Abs(Slip)));
                    stabilise*=Lerp(.66f,1,angle);
                    // Keep the initial flick. On sustained high-speed pulls,
                    // add support when the rear starts sliding across the road,
                    // especially on the reduced grip beyond the kerb.
                    float duration=SmoothStep(0,1,InverseLerp(.30f,.72f,lockTime));
                    float hardEntry=SmoothStep(0,1,InverseLerp(21,32,pullSpeed));
                    float broad=SmoothStep(0,1,InverseLerp(6,12,Abs(Slip)));
                    float verge=1-Min(Tires[2].grip,Tires[3].grip);
                    stabilise+=duration*hardEntry*broad*running*(19000+21000*verge);
                }
                else
                {
                    float slip=Abs(Slip);
                    float outward=InverseLerp(-.6f,.6f,-yaw*Slip);
                    float returning=Lerp(3600,14000,1-InverseLerp(1.5f,8f,slip));
                    float damping=Lerp(10200,Lerp(returning,16100,outward),FastCatch);
                    stabilise=1530*InverseLerp(5,19,slip)+catchTime*damping;
                    // Recover with a bounded yaw moment rather than commanding
                    // opposite lock. Leave the driver room to steer through it.
                    if(local.z>4 && slip>3.9f)
                    {
                        float grip=Min(Tires[2].grip,Tires[3].grip);
                        float available=9.6f*grip*TireScale/Max(Speed,8);
                        float corner=Clamp(Input.steer,-1,1)*available;
                        float exit=FastCatch*InverseLerp(0,.36f,catchTime);
                        float rate=Min(1.1f,(slip-3.9f)*((Club?.083f:.074f)+exit*.06f));
                        float error=rate+(corner*(1-.44f*exit)-yaw)*Sign(Slip);
                        float ramp=SmoothStep(0,1,InverseLerp(3.9f,7.8f-exit*2.4f,slip));
                        float moment=Clamp(error*8200,0,Club?7500:6200)*ramp;
                        // On a held turn, wind the catch back before it can
                        // swing the nose away from the driver's chosen line.
                        float turning=Clamp01(-Input.steer*Sign(Slip));
                        float protect=1-SmoothStep(0,1,InverseLerp(18,29,slip));
                        float slowYaw=1-SmoothStep(0,1,InverseLerp(-.05f,.38f,-yaw*Sign(Slip)));
                        float priority=Lerp(Club?.67f:.62f,.20f,InverseLerp(28,38,Speed));
                        moment*=1-priority*turning*protect*slowYaw;
                        AssistYawTorque=Sign(Slip)*moment*Tuning.assistStrength*Sqrt(grip);
                    }
                }
                AssistYawTorque-=yaw*stabilise*Tuning.assistStrength;
                Body.AddTorque(Vector3.up*AssistYawTorque);
            }
        }
    }
}
