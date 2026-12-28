using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>A wooden ramp on steel legs that gets steeper, to jump off with a car. You drive onto it from its back (-z), and it's as wide as two cars.</summary>
    public class JumpRamp : MonoBehaviour
    {
        const float Board = 3f, Thick = 0.12f;          // metres: the length of each part, and how thick the wood is
        static readonly float[] steep = { 8f, 15f, 22f };       // degrees
        public static readonly Vector3 size = new Vector3(4.2f, 2.3f, 8.7f);

        readonly List<Mesh> meshes = new List<Mesh>();

        public static JumpRamp Make(Vector3 at, float yaw)
        {
            var ramp = new GameObject("Jump ramp").AddComponent<JumpRamp>();
            ramp.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            return ramp;
        }

        void Awake() => Build();

        void OnDrawGizmos()
        {
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);           // in the editor it's only an outline
            Gizmos.color = new Color(0.85f, 0.62f, 0.08f);
            Gizmos.DrawWireCube(new Vector3(0, size.y / 2f, 0), size);
        }

        void Build()
        {
            Material wood = Looks.Solid(new Color(0.42f, 0.30f, 0.19f), 0f, 0.25f), steel = Looks.Solid(new Color(0.24f, 0.25f, 0.27f), 0.7f, 0.45f), stripe = Looks.Solid(new Color(0.85f, 0.62f, 0.08f), 0f, 0.4f);
            float z = -size.z / 2f, y = 0f;
            for (var i = 0; i < steep.Length; i++)
            {
                var turn = Quaternion.Euler(-steep[i], 0, 0);
                var along = turn * Vector3.forward * Board;
                var middle = new Vector3(0, y, z) + along / 2f;
                Box(wood, middle - turn * Vector3.up * (Thick / 2f), turn, new Vector3(size.x, Thick, Board + 0.05f), true);
                foreach (var side in new[] { -1f, 1f })         // a painted edge, so you see where it ends
                    Box(stripe, middle + turn * new Vector3(side * (size.x / 2f - 0.06f), 0.004f, 0), turn, new Vector3(0.12f, 0.012f, Board), false);
                (y, z) = (y + along.y, z + along.z);
                var high = y - Thick - 0.02f;
                foreach (var side in new[] { -1f, 0f, 1f })
                    Box(steel, new Vector3(side * (size.x / 2f - 0.15f), high / 2f, z - 0.12f), Quaternion.identity, new Vector3(0.09f, high, 0.09f), true);
                Box(steel, new Vector3(0, high * 0.45f, z - 0.12f), Quaternion.identity, new Vector3(size.x - 0.3f, 0.06f, 0.06f), false);
            }
        }

        void Box(Material look, Vector3 at, Quaternion turn, Vector3 size, bool solid)
        {
            var go = new GameObject("Part", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.transform.localPosition = at;
            go.transform.localRotation = turn;
            var mesh = Shapes.Box(size, 1f);
            meshes.Add(mesh);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = look;
            if (solid)
                go.AddComponent<BoxCollider>().size = size;
        }

        void OnDestroy()
        {
            foreach (var m in meshes)
                Destroy(m);
        }
    }
}
