using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// A traffic cone, or something else that a car sends flying. It's on the layer Loose, so tires don't climb it. Once it's hit it
    /// goes its own way and can't get stuck under the car. TestTrack puts it back.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class KnockOver : MonoBehaviour
    {
        [Tooltip("What it sounds like")] public string sound = "cone_hit";

        Rigidbody body;
        Collider[] own;
        CarDrive by;                                    // the car that hit it
        Vector3 at;
        Quaternion turn;
        float hit;

        /// <summary>Not where it belongs any more.</summary>
        public bool Moved { get; private set; }
        public float Since => Time.time - hit;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            own = GetComponentsInChildren<Collider>();
            (at, turn) = (transform.position, transform.rotation);
        }

        void OnCollisionEnter(Collision c)
        {
            if (c.rigidbody && c.rigidbody.TryGetComponent<CarDrive>(out var car))
                Hit(car);
        }

        internal void Hit(CarDrive car)
        {
            (Moved, hit) = (true, Time.time);
            var v = car.Velocity;
            var speed = v.magnitude;
            if (speed < 1.2f)
                return;                                 // only pushed
            By(car);
            var side = Vector3.Cross(Vector3.up, v / speed) * (Vector3.Dot(transform.position - car.transform.position, car.transform.right) > 0f ? 1f : -1f);
            speed = Mathf.Min(speed, 26f);
            body.linearVelocity = v.normalized * (speed * Random.Range(0.75f, 1.1f)) + side * (speed * Random.Range(0.05f, 0.35f)) + Vector3.up * (0.6f + speed * Random.Range(0.06f, 0.16f));
            body.angularVelocity = Vector3.Cross(Vector3.up, v).normalized * Mathf.Min(speed * 1.1f, 16f) + Random.insideUnitSphere * 4f;
            Sfx.PlayAt(sound, transform.position, Mathf.Lerp(-12f, -1f, speed / 16f), Random.Range(0.92f, 1.1f));
        }

        /// <summary>From now on it doesn't touch this car, and the one before again.</summary>
        void By(CarDrive car)
        {
            foreach (var mine in own)
            {
                if (by)
                    foreach (var c in by.GetComponents<Collider>())
                        Physics.IgnoreCollision(mine, c, false);
                if (car)
                    foreach (var c in car.GetComponents<Collider>())
                        Physics.IgnoreCollision(mine, c);
            }
            by = car;
        }

        /// <summary>Back in its place, as if nothing had happened.</summary>
        public void StandUp()
        {
            if (!Moved)
                return;
            Moved = false;
            By(null);
            body.linearVelocity = body.angularVelocity = Vector3.zero;
            transform.SetPositionAndRotation(at, turn);
            body.position = at;
            body.rotation = turn;
        }
    }
}
