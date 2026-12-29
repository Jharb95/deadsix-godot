using System;
using UnityEngine;

namespace Redline
{
    // An inline four fires twice per crank revolution. The pulse train drives
    // fixed resonances of the exhaust, while its harmonics rise with engine RPM.
    [RequireComponent(typeof(AudioSource))]
    public sealed class MotorSound : MonoBehaviour
    {
        E30 car;
        DeadSix.CarDrive drive;
        DeadSix.Car rider;
        AudioSource source;
        AudioClip carrier;
        volatile float targetRpm, targetLoad, targetSpeed, targetBoost, targetNitrous;
        volatile float targetLeft, targetRight, targetPedal, targetClutch;
        volatile int sampleRate, targetGear, weather;
        volatile bool cockpit, weatherActive, targetClub;
        volatile float peak;
        public float Peak => peak;
        public bool Cockpit { get => cockpit; set => cockpit=value; }
        public int Weather { get => weather; set => weather=value; }
        public bool WeatherActive { get => weatherActive; set => weatherActive=value; }

        void Awake()
        {
            car = GetComponentInParent<E30>();
            drive = GetComponentInParent<DeadSix.CarDrive>();
            rider = GetComponentInParent<DeadSix.Car>();
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            // Let the game's listener own the master level and pause behavior.
            source.volume = 0f;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            source.minDistance = 4f;
            source.maxDistance = 55f;
            source.loop = true;
            source.ignoreListenerPause = false;
            sampleRate = Math.Max(8000,AudioSettings.outputSampleRate);
            // A short, silent looping buffer keeps this filter in the mixer.
            carrier = AudioClip.Create("Inline four",4096,2,sampleRate,false);
            source.clip = carrier;
        }

        static float Limit(float value,float max) =>
            float.IsNaN(value) ? 0 : Math.Min(max,Math.Max(0,value));

        void Update()
        {
            if (!source || !source.isActiveAndEnabled || !carrier) return;
            bool remote = drive && drive.Remote;
            // No E30 under it: this is the Falke E3, see Falke() below
            bool falke = !car && drive;
            bool running = falke ? (remote ? rider && rider.taken && drive.Silent < .65f : drive.driven)
                : car && drive && (remote ? car.Running && drive.Silent < .65f : drive.driven && !drive.Parked);
            source.spatialBlend = remote ? 1f : 0f;
            float channel = DeadSix.Prefs.loud[(int)DeadSix.Sfx.Kind.Vehicles];
            source.volume = Mathf.MoveTowards(source.volume,running ? (remote ? .57f : .84f) * channel : 0f,Time.unscaledDeltaTime*6f);
            if (!running && source.volume<=0f)
            {
                if (source.isPlaying) source.Stop();
                return;
            }
            if (!car && !falke) return;
            if (!source.isPlaying && !AudioListener.pause) source.Play();
            sampleRate = Math.Max(8000,AudioSettings.outputSampleRate);
            if (falke) { Falke(); return; }
            targetRpm = Limit(car.Rpm,10000);
            // Combustion can be cut by a shift or traction control while
            // the driver's foot stays down. Keep the two signals separate.
            targetLoad = Limit(car.EngineLoad,1);
            targetPedal = Limit(car.Throttle,1);
            targetClutch = Limit(car.Clutch,1);
            targetSpeed = Limit(Math.Abs(car.Speed),90);
            targetClub = car.Club;
            targetBoost = car.Club ? Limit(car.Boost,1) : 0;
            targetNitrous = car.Club ? Limit(car.Nitrous,1) : 0;
            targetGear = car.Gear;
            targetLeft = Limit(Math.Max(car.Tires[0].scrub,car.Tires[2].scrub),1);
            targetRight = Limit(Math.Max(car.Tires[1].scrub,car.Tires[3].scrub),1);
        }

        // Muzz, 2026-12-29: "take the sound effects that my friend has for his E30 and apply it to my E3". The Falke E3 has no E30 solver
        // under it, so the same engine is fed from CarDrive: it is the Classic's voice (open throttle bodies, as the Falke's stroked S14
        // has), and the Club's turbo whistle and blow-off while the Falke's own SHIFT turbo blows.
        float blown;                                    // seconds left of the Club's pipes after the turbo let go, so its blow-off is heard
        void Falke()
        {
            float boost = drive.Remote || drive.HasTurbo ? Limit(drive.Boost,1) : 0;
            blown = boost > 0f ? .7f : Math.Max(0f,blown-Time.deltaTime);
            targetRpm = Limit(drive.EngineRpm,10000);
            targetLoad = Limit(drive.Push,1);
            targetPedal = drive.Remote ? targetLoad : Limit(Math.Abs(drive.gas),1);
            targetClutch = Limit(drive.ClutchOpen,1);
            targetSpeed = Limit(Math.Abs(drive.Speed),90);
            targetClub = blown > 0f;
            targetBoost = boost;
            targetNitrous = 0;
            targetGear = drive.Gear;
            targetLeft = Limit(Math.Max(Scrub(drive.wheels[0]),Scrub(drive.wheels[2])),1);
            targetRight = Limit(Math.Max(Scrub(drive.wheels[1]),Scrub(drive.wheels[3])),1);
        }

        // As CarDrive.ReadRedlineTires hands it to the E30's tires.
        static float Scrub(DeadSix.CarDrive.Wheel w)
        {
            if (w == null || !w.down) return 0f;
            float slip = w.slides / Mathf.Max(4f, Mathf.Abs(w.along));
            return Mathf.InverseLerp(.12f, .42f, slip) * Mathf.InverseLerp(.7f, 5f, w.slides);
        }

        void OnDisable()
        {
            if (!source) return;
            source.volume = 0;
            if (source.isPlaying) source.Stop();
        }

        void OnDestroy()
        {
            if (carrier) Destroy(carrier);
        }

        // Unity's audio thread owns all state below. No scene access, locks
        // or per-buffer allocations. Each resonator has unity peak gain.
        struct Band
        {
            double k, a, b, x1, x2, y1, y2;
            public void Tune(double frequency,double q,int rate)
            {
                double w = Tau * frequency / rate;
                double alpha = Math.Sin(w)/(2*q);
                k = alpha/(1+alpha);
                a = 2*Math.Cos(w)/(1+alpha);
                b = (alpha-1)/(alpha+1);
                x1=x2=y1=y2=0;
            }
            public double Run(double x)
            {
                double y = k*(x-x2) + a*y1 + b*y2;
                x2=x1; x1=x; y2=y1; y1=y;
                return y;
            }
        }

        // Blackman-windowed half-band FIR. The two combustion samples per
        // mixer frame have separate histories. Every other tap except the
        // center is zero, so we only need the last five even samples.
        struct HalfBand
        {
            double a0,a1,a2,a3,a4,a5,a6,a7,a8,a9,b0,b1,b2,b3,b4;
            public double Down(double even,double odd)
            {
                a9=a8; a8=a7; a7=a6; a6=a5; a5=a4; a4=a3; a3=a2; a2=a1; a1=a0; a0=odd;
                b4=b3; b3=b2; b2=b1; b1=b0; b0=even;
                return .001153247*(a0+a9)-.007271461*(a1+a8)+.026382077*(a2+a7)
                    -.078098839*(a3+a6)+.307828509*(a4+a5)+.500012933*b4;
            }
        }

        // A short, damped return path. Delay is in seconds, so the pipe
        // resonance and early reflections survive mixer sample-rate changes.
        sealed class ReturnPath
        {
            readonly double[] delay=new double[4096];
            int at, length;
            double filter, state;
            public void Tune(int hz,double seconds,double cutoff)
            {
                length=Math.Max(1,Math.Min(delay.Length,(int)Math.Round(seconds*hz)));
                at=0;
                state=0;
                filter=1-Math.Exp(-Tau*cutoff/hz);
                Array.Clear(delay,0,delay.Length);
            }
            public double Run(double sample,double feedback)
            {
                state+=(delay[at]-state)*filter;
                delay[at]=sample+feedback*state;
                if(++at==length)at=0;
                return state;
            }
        }

        // Separate tire contact and surface noise on each side. A resonant
        // narrow band is excited by noise so a sustained skid isn't a sine tone.
        struct Road
        {
            Band asphalt, tread, scrub, rubber, spray, roof, glass, pillar, seal;
            double slide, cabin, soft, roofHit, glassHit, decay, snowFilter;
            double gust, gustFilter;

            public void Tune(int hz,double pitch)
            {
                asphalt.Tune(225,.72,hz);
                tread.Tune(1270,.85,hz);
                scrub.Tune(625*pitch,1.4,hz);
                rubber.Tune(1060*pitch,8,hz);
                spray.Tune(2380*pitch,.84,hz);
                roof.Tune(760*pitch,3.4,hz);
                glass.Tune(1680*pitch,2.7,hz);
                pillar.Tune(490*pitch,.74,hz);
                seal.Tune(2390*pitch,1.03,hz);
                gustFilter=1-Math.Exp(-Tau*1.7/hz);
                decay=Math.Exp(-160.0/hz);
                snowFilter=1-Math.Exp(-Tau*530/hz);
            }

            public double Run(double n,double roll,double slip,double ease,double snow,double water,double pressure)
            {
                slide+=(slip-slide)*ease;
                double road=asphalt.Run(n)*(.104+.022*pressure)+tread.Run(n)*(.015+.034*roll+.021*pressure);
                double tire=scrub.Run(n)*.255+rubber.Run(n)*(.17+.29*slide);
                double surface=road*roll+tire*slide*(.58+.42*slide);
                soft+=(surface-soft)*snowFilter;
                return surface+snow*(soft*.73-surface)+spray.Run(n)*water;
            }

            // Turbulence around each mirror and window seal varies independently.
            // The brighter, narrower layer builds later than the low rush.
            public double Air(double n,double pressure)
            {
                gust+=(n-gust)*gustFilter;
                double gain=1+Math.Max(-.17,Math.Min(.17,gust*17));
                return pressure*gain*(pillar.Run(n)*.145+seal.Run(n)*(.035+.023*pressure));
            }

            // Stochastic bursts excite the roof panel and windshield separately.
            // At speed the windshield catches more rain. Hits continue at idle.
            public double Drops(double n,double chance,double roll)
            {
                roofHit*=decay;
                glassHit*=decay;
                if (n<chance-1) roofHit=.045+.11*(1+n)/chance;
                if (n>1-chance*(.65+roll)) glassHit=.036+.076*(1-n)/chance;
                return roof.Run(n*roofHit)+glass.Run(n*glassHit);
            }

            public double Mix(double exterior,double inside,double view,double cutoff)
            {
                cabin+=(inside-cabin)*cutoff;
                double x=exterior+(cabin-exterior)*view;
                // Smooth limiting with headroom, linear near silence.
                return x/Math.Sqrt(1+1.25*x*x);
            }
        }

        const double Tau = Math.PI*2;
        Band tail, manifold, intake, airbox, valves, gearbox, mount, body, iron, raspHigh, dog;
        Band downpipe, outlet, plenum, compressor, wasteAir, nozzle, rasp, port, muffler;
        double puff, pipePressure, pulseTail;
        Road left, right;
        int rate, cylinder, gear;
        uint seed=0x31f2ab15;
        double rpm, speed, load, phase, view, shift, clutch=1, pedal;
        double club, boost, storedPressure, turbine, nitrous, injection;
        double flutter, pulseGain=1, breath, wind, master, click, wet, rain, snow;
        double width=1, engagement, flank, rattle, meshPhase, meshRate, filteredSide;
        HalfBand exhaustFilter, intakeFilter;
        readonly ReturnPath primary=new ReturnPath(), pipe=new ReturnPath(), runner=new ReturnPath();
        readonly ReturnPath near=new ReturnPath(), far=new ReturnPath();

        double Noise()
        {
            seed ^= seed<<13; seed ^= seed>>17; seed ^= seed<<5;
            return seed*(2.0/4294967296.0)-1;
        }

        // Zero slope at the onset. Narrower in crank degrees at idle, so
        // the exhaust still has short, distinct pressure fronts at low RPM.
        static double Pulse(double x) => x*x*Math.Exp(2-2*x);

        // Integrate two pressure samples per output frame. Propagate the
        // same cycle through induction and exhaust, with small cylinder
        // differences in header length and in the pressure-release width.
        void Combustion(double step,double revs,double overrun,out double pressure,out double intakePulse)
        {
            phase+=step;
            if(phase>=1)
            {
                phase-=1;
                cylinder=(cylinder+1)&3;
                // The two exhaust collector branches alternate on firing.
                pulseGain=(cylinder==1?1.09:cylinder==3?.93:cylinder==0?.96:1.03)
                    +Noise()*(.16-.085*load);
                width=(cylinder==0?1.07:cylinder==2?.94:1)+Noise()*.047;
                double unloading=Math.Max(0,pipePressure-load);
                if(unloading>.16 && revs>.36 && Noise()>.09)
                    puff=Math.Max(puff,unloading*(.63+.33*Noise()));
            }
            double throat=phase*(25-8*revs)*width;
            double wave=Pulse(throat)*pulseGain;
            // Fast release followed by a lower pressure trough. The
            // narrow gas front excites the metallic upper harmonics.
            double shock=wave*(2.35-1.15*throat);
            double hot=(wave+shock*(.22+.22*load+.12*club))*
                       (1+.23*breath+Noise()*(.18+.19*load+.33*overrun));
            pressure=hot/Math.Sqrt(1+hot*hot*.46);
            double offset=.285+.175*revs;
            double air=Pulse((phase<offset?phase+1-offset:phase-offset)*(20-5*revs));
            intakePulse=air*(1+.76*breath+.31*Noise());
        }

        void OnAudioFilterRead(float[] data,int channels)
        {
            int hz = sampleRate;
            if (hz<8000 || channels<1) return;
            if (rate!=hz)
            {
                rate=hz;
                master=0;
                tail.Tune(114,1.55,hz);
                manifold.Tune(258,1.28,hz);
                intake.Tune(488,1.7,hz);
                airbox.Tune(958,1.55,hz);
                valves.Tune(1850,1.15,hz);
                downpipe.Tune(183,1.07,hz);
                rasp.Tune(1520,1.05,hz);
                port.Tune(705,1.2,hz);
                muffler.Tune(128,2.1,hz);
                outlet.Tune(82,1.36,hz);
                plenum.Tune(365,1.56,hz);
                compressor.Tune(1360,1.6,hz);
                wasteAir.Tune(2140,.9,hz);
                nozzle.Tune(Math.Min(3780,.36*hz),1.17,hz);
                gearbox.Tune(674,2.4,hz);
                mount.Tune(91,1.35,hz);
                body.Tune(143,1.2,hz);
                dog.Tune(1310,2.6,hz);
                iron.Tune(Math.Min(3200,.32*hz),1.8,hz);
                raspHigh.Tune(Math.Min(4750,.39*hz),.93,hz);
                primary.Tune(hz,.00217,4250);
                pipe.Tune(hz,.00947,1540);
                runner.Tune(hz,.00151,5100);
                near.Tune(hz,.00313,3800);
                far.Tune(hz,.00832,2950);
                left.Tune(hz,.96);
                right.Tune(hz,1.04);
            }
            double rev=targetRpm, gas=targetLoad, velocity=targetSpeed;
            double requested=targetPedal, disengage=targetClutch;
            double pressure=targetBoost, lSlip=targetLeft, rSlip=targetRight, inside=cockpit?1:0;
            double model=targetClub ? 1 : 0, spray=targetNitrous;
            int climate=weatherActive ? weather : 0;
            double damp=climate==1 ? 1 : 0, raining=climate==2 ? 1 : 0, snowy=climate==3 ? 1 : 0;
            int selected=targetGear;
            if (selected!=gear)
            {
                if (gear!=0 && selected!=0 && velocity>1)
                {
                    shift=selected<gear?1:.82;
                }
                gear=selected;
            }
            double dt=1.0/hz, ease=1-Math.Exp(-dt*49), slow=1-Math.Exp(-dt*13);
            double vent=1-Math.Exp(-dt*7), clickDecay=Math.Exp(-dt*43), attack=1-Math.Exp(-dt*640);
            double cutoff=1-Math.Exp(-Tau*1450*dt), turbulence=1-Math.Exp(-Tau*920*dt);
            double rumble=1-Math.Exp(-Tau*221*dt);
            double thudDecay=Math.Exp(-dt*31), revEase=1-Math.Exp(-dt*72);
            double flutterScale=Math.Sqrt(hz/48000.0);
            double noiseGain=Math.Min(1.72,flutterScale);
            double high=peak*Math.Exp(-dt*data.Length/(channels*.22));

            for (int i=0;i<data.Length;i+=channels)
            {
                rpm += (rev-rpm)*revEase;
                speed += (velocity-speed)*ease;
                load += (gas-load)*revEase;
                pedal += (requested-pedal)*ease;
                double takeUp=(clutch-disengage)*ease;
                clutch-=takeUp;
                engagement=Math.Max(engagement*thudDecay,Math.Max(0,takeUp)*hz*.055);
                view += (inside-view)*slow;
                wet += (damp-wet)*vent;
                rain += (raining-rain)*vent;
                snow += (snowy-snow)*vent;
                master += (1-master)*ease;
                club += (model-club)*slow;
                boost += (pressure-boost)*slow;
                storedPressure += (boost-storedPressure)*vent;
                nitrous += (spray-nitrous)*ease;
                injection += (nitrous-injection)*vent;
                double n=Noise()*noiseGain;
                flutter += (n-flutter)*ease;
                double revs=Math.Min(1,rpm/7200);
                double running=Math.Min(1,rpm/700);
                double overrun=(1-load)*revs*Math.Min(1,speed*.15);
                breath+=(n-breath)*turbulence;
                double step=rpm*dt/60*(1+flutter*(.58-.45*revs));
                Combustion(step,revs,overrun,out double p0,out double in0);
                Combustion(step,revs,overrun,out double p1,out double in1);
                double fire=exhaustFilter.Down(p0,p1);
                double charge=intakeFilter.Down(in0,in1);
                double header=primary.Run(fire,-.41);
                double pulse=fire-.31*header;
                double pipeWave=pipe.Run(pulse,.28+.13*club);
                // Keep both exhausts excited. A live swap fades between the
                // same firing events without restarting the engine or filters.
                double stock=tail.Run(pulse)*.58+manifold.Run(pulse)*.60+.18*pipeWave;
                double open=outlet.Run(pulse)*.79+downpipe.Run(pulse)*.71+.42*pipeWave;
                // The less restrictive pipe exposes uneven pressure fronts and
                // a short, muted burble as the throttle comes off under load.
                pipePressure+=(load-pipePressure)*vent;
                puff*=1-66*dt;
                double turbulent=port.Run(n)*(.23+.91*fire);
                double grit=rasp.Run(n)*(.28+.72*charge);
                pulseTail+=(fire-pulseTail)*attack;
                double burble=muffler.Run((fire-pulseTail)*pulseGain+puff*(.94*n+fire*1.1));
                double raspEdge=raspHigh.Run(n*(.09+fire))*(.039+.067*revs);
                open=open*.78+burble*.60+turbulent*(.30+.24*load)+grit*(.071+.14*revs)+raspEdge;
                stock+=turbulent*(.10+.105*revs)+grit*(.08+.08*load)+.42*raspEdge;
                double exhaust=(stock+club*(open-stock))*running*
                    (.30+.19*revs+.49*load+.15*overrun+club*(.085+.12*boost+.082*nitrous));

                // Individual throttle bodies breathe out of phase with exhaust.
                // Their induction bark comes forward under load at high revs.
                double gulp=charge+.29*runner.Run(charge,-.36)+breath*.14;
                double stacks=intake.Run(gulp)*.61+airbox.Run(gulp)*.58;
                double charged=plenum.Run(gulp)*.60+compressor.Run(gulp)*(.23+.21*boost);
                double induction=stacks+club*(charged-stacks);
                induction*=running*(.075+(.82*load+.18*pedal)*(.32+.83*revs));
                double mechanical=valves.Run(n*(.13+fire))*(.058+.13*revs)*running;
                mechanical+=iron.Run(n*(.14+charge))*(.047+.044*revs)*running;

                // Boost follows the turbo, independent of the nitrous button.
                // A closing throttle vents the pressure left in the intake.
                turbine+=dt*(605+1140*boost+265*revs+435*flutter);
                if (turbine>=1) turbine-=1;
                double dump=Math.Max(0,storedPressure-load)*(.15+.85*(1-load));
                double whistle=Math.Sin(Tau*turbine)*(.016+.013*breath+.02*Math.Max(0,boost-storedPressure));
                double spool=boost*whistle+wasteAir.Run(Noise()*noiseGain)*(.087*boost+.56*dump);
                // Brighter hiss with an initial burst as the solenoid opens.
                double jet=nozzle.Run(Noise()*noiseGain)*(.099*nitrous+.12*Math.Max(0,nitrous-injection));
                click+=(shift-click)*attack;
                // The selector and the re-engaging clutch are separate events.
                // A muted gear mesh tracks output shaft speed on overrun.
                flank+=(engagement-flank)*attack;
                double change=click*(gearbox.Run(n)*.34+dog.Run(n)*.18)
                    +mount.Run(n)*(click*.82+flank*.96)*Math.Min(1,speed*.28);
                shift*=clickDecay;
                meshRate+=(Math.Min(hz*.34,speed*26.4)-meshRate)*ease;
                meshPhase+=meshRate*dt;
                meshPhase-=Math.Floor(meshPhase);
                rattle+=(n-rattle)*turbulence;
                double mesh=Math.Sin(Tau*meshPhase)*(.005+.024*rattle)*Math.Min(1,speed*.08)
                    *(gear==0?0:gear<0?2.1:.37+.56*overrun+.21*load)*(1-clutch);

                double roll=Math.Min(1,speed/44);
                // Scale with dynamic pressure, softly compressed at very high
                // speeds. Reference gain is 1 at 150 km/h. Keep building above
                // the old 44 m/s limit, even when coasting or changing gears.
                double ratio=speed*(3.6/150);
                double pressureGain=1.5*ratio*ratio/(1+.5*ratio*ratio);
                wind+=(Noise()*noiseGain-wind)*turbulence;
                double common=mechanical+club*(spool+jet)+wind*.146*pressureGain*(1-.25*snow)+mesh;
                double exterior=exhaust+induction+common+change;
                double cabin=exhaust*.51+body.Run(exhaust)*.18+induction*.91+common*.8+change*1.3;
                // Unequal early returns give the left-side exhaust and the
                // forward induction path different depth. Center the bass,
                // keeping the stereo addition out of the mono fold-down.
                double side=near.Run(.62*exhaust+induction,.14)
                           -far.Run(exhaust+.43*induction,.09);
                filteredSide+=(side-filteredSide)*rumble;
                side=(side-filteredSide)*.172+.034*(exhaust-induction);
                // Damp pavement only hisses while rolling. Rain adds a wash
                // even at rest and close impacts heard best from the cockpit.
                double water=.041*wet*roll+rain*(.012+.071*roll);
                double l=left.Run(Noise()*noiseGain,roll,lSlip,ease,snow,water,pressureGain);
                double r=right.Run(Noise()*noiseGain,roll,rSlip,ease,snow,water,pressureGain);
                double drops=rain*(.72+1.18*view);
                double airL=Noise(),airR=Noise();
                l+=drops*left.Drops(airL,64*dt,roll)+left.Air(airL*noiseGain,pressureGain);
                r+=drops*right.Drops(airR,64*dt,roll)+right.Air(airR*noiseGain,pressureGain);
                float a=(float)(master*left.Mix(exterior+side+l+.32*r,cabin+.62*side+.58*l+.31*r,view,cutoff));
                float b=(float)(master*right.Mix(exterior-side+r+.32*l,cabin-.62*side+.58*r+.31*l,view,cutoff));
                high=Math.Max(high,Math.Max(Math.Abs(a),Math.Abs(b)));
                if (channels==1) data[i]=(a+b)*.5f;
                else
                {
                    data[i]=a;
                    data[i+1]=b;
                    for (int c=2;c<channels;c++) data[i+c]=0;
                }
            }
            peak=(float)high;
        }
    }
}
