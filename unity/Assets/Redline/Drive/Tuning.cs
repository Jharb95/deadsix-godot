using UnityEngine;

namespace Redline
{
    // Metres in the car's local frame. X is right, Y up, Z forward.
    [System.Serializable]
    public sealed class E30Tune
    {
        [Tooltip("Left front wheel center at rest in local metres.")]
        public Vector3 frontLeft = new Vector3(-.7175f, E30.Radius, 1.428f);
        [Tooltip("Right front wheel center at rest in local metres.")]
        public Vector3 frontRight = new Vector3(.7175f, E30.Radius, 1.428f);
        [Tooltip("Left rear wheel center at rest in local metres.")]
        public Vector3 rearLeft = new Vector3(-.7175f, E30.Radius, -1.137f);
        [Tooltip("Right rear wheel center at rest in local metres.")]
        public Vector3 rearRight = new Vector3(.7175f, E30.Radius, -1.137f);

        [Range(0f, 48f), Tooltip("Left front steering at full rack input, before Ackermann correction (degrees).")]
        public float steerFL = 32f;
        [Range(0f, 48f), Tooltip("Right front steering at full rack input, before Ackermann correction (degrees).")]
        public float steerFR = 32f;
        [Range(-12f, 12f), Tooltip("Left rear steering at full rack input (degrees). Negative turns against the front wheels.")]
        public float steerRL = 0f;
        [Range(-12f, 12f), Tooltip("Right rear steering at full rack input (degrees). Negative turns against the front wheels.")]
        public float steerRR = 0f;
        [Range(0.265f, 0.375f), Tooltip("Loaded tire radius for all four wheels (m). Changing radius changes ride height and effective gearing.")]
        public float radius = 0.31f;
        [Range(100f, 390f), Tooltip("Engine torque at 4750 rpm before turbo boost (Nm). Scales the whole torque curve.")]
        public float peakTorque = 240f;
        [Range(0f, 0.9f), Tooltip("Extra torque at full boost, as a fraction of engine torque.")]
        public float boostGain = 0.6f;
        [Range(0.55f, 1.5f), Tooltip("Front tire friction coefficient at nominal load on dry tarmac.")]
        public float frontFriction = 1.065f;
        [Range(0.55f, 1.5f), Tooltip("Rear tire friction coefficient at nominal load on dry tarmac.")]
        public float rearFriction = 1.115f;
        [Range(0.5f, 1.4f), Tooltip("Maximum lateral grip relative to longitudinal grip. A value of 1 gives a circular friction limit.")]
        public float lateralGrip = 1f;
        [Range(17000f, 65000f), Tooltip("Spring rate at each front wheel (N/m).")]
        public float frontSpring = 32900f;
        [Range(15000f, 65000f), Tooltip("Spring rate at each rear wheel (N/m).")]
        public float rearSpring = 29200f;
        [Range(1200f, 6500f), Tooltip("Damping coefficient per front wheel (N·s/m).")]
        public float frontDamper = 3380f;
        [Range(1200f, 6500f), Tooltip("Damping coefficient per rear wheel (N·s/m).")]
        public float rearDamper = 3120f;
        [Range(0f, 28000f), Tooltip("Front load transfer per metre of left-right suspension travel difference (N/m).")]
        public float frontAntiRoll = 10600f;
        [Range(0f, 28000f), Tooltip("Rear load transfer per metre of left-right suspension travel difference (N/m).")]
        public float rearAntiRoll = 7300f;
        [Range(300f, 2700f), Tooltip("Maximum brake torque per front wheel (Nm).")]
        public float frontBrake = 1520f;
        [Range(100f, 1900f), Tooltip("Maximum service brake torque per rear wheel (Nm). Handbrake locks independently.")]
        public float rearBrake = 870f;
        [Range(0f, 150f), Tooltip("Differential locking torque at zero drive torque (Nm).")]
        public float diffPreload = 32f;
        [Range(0f, 0.45f), Tooltip("Additional locking torque under power as a fraction of rear axle torque.")]
        public float diffPower = 0.145f;
        [Range(0f, 0.45f), Tooltip("Additional locking torque on overrun as a fraction of rear axle torque.")]
        public float diffCoast = 0.06f;
        [Range(0f, 1f), Tooltip("Assist level when enabled. Scales steering recovery, traction, anti-lock braking and yaw stabilization.")]
        public float assistStrength = 1f;
        [Range(850f, 1750f), Tooltip("Total vehicle mass (kg). Also scales rotational inertia and static wheel loads.")]
        public float mass = 1200f;

        static float Limit(float value, float lo, float hi, float fallback)
        {
            return float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp(value,lo,hi);
        }

        static Vector3 Hub(Vector3 p, float side, bool front)
        {
            p.x=side*Limit(side*p.x,.55f,.95f,.7175f);
            p.y=Limit(p.y,.25f,.37f,E30.Radius);
            p.z=front ? Limit(p.z,1.18f,1.65f,1.428f) : Limit(p.z,-1.36f,-.90f,-1.137f);
            return p;
        }

        public void Sanitize()
        {
            frontLeft=Hub(frontLeft,-1,true);
            frontRight=Hub(frontRight,1,true);
            rearLeft=Hub(rearLeft,-1,false);
            rearRight=Hub(rearRight,1,false);
            steerFL=Limit(steerFL,0f,48f,32f);
            steerFR=Limit(steerFR,0f,48f,32f);
            steerRL=Limit(steerRL,-12f,12f,0f);
            steerRR=Limit(steerRR,-12f,12f,0f);
            radius=Limit(radius,0.265f,0.375f,0.31f);
            peakTorque=Limit(peakTorque,100f,390f,240f);
            boostGain=Limit(boostGain,0f,0.9f,0.6f);
            frontFriction=Limit(frontFriction,0.55f,1.5f,1.065f);
            rearFriction=Limit(rearFriction,0.55f,1.5f,1.115f);
            lateralGrip=Limit(lateralGrip,0.5f,1.4f,1f);
            frontSpring=Limit(frontSpring,17000f,65000f,32900f);
            rearSpring=Limit(rearSpring,15000f,65000f,29200f);
            frontDamper=Limit(frontDamper,1200f,6500f,3380f);
            rearDamper=Limit(rearDamper,1200f,6500f,3120f);
            frontAntiRoll=Limit(frontAntiRoll,0f,28000f,10600f);
            rearAntiRoll=Limit(rearAntiRoll,0f,28000f,7300f);
            frontBrake=Limit(frontBrake,300f,2700f,1520f);
            rearBrake=Limit(rearBrake,100f,1900f,870f);
            diffPreload=Limit(diffPreload,0f,150f,32f);
            diffPower=Limit(diffPower,0f,0.45f,0.145f);
            diffCoast=Limit(diffCoast,0f,0.45f,0.06f);
            assistStrength=Limit(assistStrength,0f,1f,1f);
            mass=Limit(mass,850f,1750f,1200f);
        }
    }
}
