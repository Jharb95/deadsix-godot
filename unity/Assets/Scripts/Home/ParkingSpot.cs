using UnityEngine;

namespace DeadSix
{
    /// <summary>
    /// Where one of your cars stands in the garage: its middle, on the floor, with its front to the blue arrow. In Unity you see the
    /// size of the car here; move or turn it and the car goes along.
    /// </summary>
    public class ParkingSpot : MonoBehaviour
    {
        [Tooltip("falke, kaze or hoshi: see Scripts/Cars/CarKind.cs")] public string car;

        void OnDrawGizmos()
        {
            var kind = System.Array.Find(CarKind.All, k => k.id == car);
            if (kind == null)
                return;
            Vector3 size = kind.size, nose = new Vector3(0, 0.05f, size.z / 2f);
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            Gizmos.color = new Color(kind.paint.r, kind.paint.g, kind.paint.b, 0.35f);
            Gizmos.DrawCube(Vector3.up * size.y / 2f, size);
            Gizmos.color = new Color(1f, 0.85f, 0.1f);
            Gizmos.DrawWireCube(Vector3.up * size.y / 2f, size);
            foreach (var x in new[] { -0.4f, 0.4f })            // an arrow at the front
                Gizmos.DrawLine(nose + new Vector3(x, 0, 0.1f), nose + new Vector3(0, 0, 0.5f));
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
