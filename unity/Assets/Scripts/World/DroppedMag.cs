using UnityEngine;

namespace DeadSix
{
    /// <summary>The empty magazine after a reload: falls, bounces, lies there a moment and sinks into the ground.</summary>
    public class DroppedMag : MonoBehaviour
    {
        const float Lies = 3f;              // seconds before it starts to sink
        const float Sinks = 1.2f;

        float age;
        Rigidbody body;

        /// <param name="mag">the gun's own magazine (it's copied)</param>
        /// <param name="at">where it is right now, in the world</param>
        public static void Spawn(Transform mag, Vector3 at, Quaternion turn, Vector3 push)
        {
            var mesh = mag.GetComponent<MeshFilter>().sharedMesh;
            var middle = mesh.bounds.center;
            var go = new GameObject("Dropped magazine") { layer = Layers.Loose };
            go.transform.SetPositionAndRotation(at + turn * middle, turn);
            var copy = Instantiate(mag.gameObject, go.transform, false);
            copy.transform.localPosition = -middle;             // turns about its own middle
            copy.transform.localRotation = Quaternion.identity;
            copy.SetActive(true);
            Layers.Set(copy, Layers.Loose);
            go.AddComponent<BoxCollider>().size = mesh.bounds.size * 0.92f;
            var d = go.AddComponent<DroppedMag>();
            d.body = go.AddComponent<Rigidbody>();
            d.body.mass = 0.4f;
            d.body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            d.body.linearVelocity = push;
            d.body.angularVelocity = turn * new Vector3(Random.Range(-3f, 3f), Random.Range(-2f, 2f), Random.Range(-3f, 3f));
        }

        void Update()
        {
            age += Time.deltaTime;
            if (age < Lies)
                return;
            body.isKinematic = true;
            transform.position += Vector3.down * (0.12f * Time.deltaTime);
            if (age > Lies + Sinks)
                Destroy(gameObject);
        }
    }
}
