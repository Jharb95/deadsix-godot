using System.Collections.Generic;
using UnityEngine;

namespace DeadSix
{
    /// <summary>Simple meshes made in code.</summary>
    public static class Shapes
    {
        static Mesh quad;

        /// <summary>A flat square, 1 metre wide, facing its own z axis both ways.</summary>
        public static Mesh Quad()
        {
            if (quad)
                return quad;
            quad = new Mesh { name = "Square" };
            quad.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) };
            quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            quad.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            return quad;
        }

        /// <summary>A tube along z with closed ends.</summary>
        public static Mesh Tube(float z0, float z1, float radius0, float radius1, int sides)
        {
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var faces = new List<int>();
            for (var i = 0; i <= sides; i++)
            {
                var a = i * Calc.Tau / sides;
                var out_ = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                points.Add(out_ * radius0 + Vector3.forward * z0);
                points.Add(out_ * radius1 + Vector3.forward * z1);
                normals.Add(out_);
                normals.Add(out_);
                if (i == sides)
                    break;
                var n = i * 2;
                faces.AddRange(new[] { n, n + 2, n + 1, n + 1, n + 2, n + 3 });
            }
            foreach (var front in new[] { true, false })
            {
                var middle = points.Count;
                points.Add(Vector3.forward * (front ? z0 : z1));
                normals.Add(front ? Vector3.back : Vector3.forward);
                for (var i = 0; i <= sides; i++)
                {
                    var a = i * Calc.Tau / sides;
                    points.Add(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * (front ? radius0 : radius1) + Vector3.forward * (front ? z0 : z1));
                    normals.Add(front ? Vector3.back : Vector3.forward);
                    if (i < sides)
                        faces.AddRange(front ? new[] { middle, middle + i + 2, middle + i + 1 } : new[] { middle, middle + i + 1, middle + i + 2 });
                }
            }
            var mesh = new Mesh { name = "Tube" };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A box whose picture repeats every `tile` metres, so the same material fits any size.</summary>
        public static Mesh Box(Vector3 size, float tile)
        {
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var faces = new List<int>();
            var sides = new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
            foreach (var n in sides)
            {
                var up = Mathf.Abs(n.y) > 0.5f ? Vector3.forward : Vector3.up;
                var right = Vector3.Cross(n, up);
                var at = points.Count;
                foreach (var (x, y) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                {
                    var p = Vector3.Scale(n + right * x + up * y, size) * 0.5f;
                    points.Add(p);
                    normals.Add(n);
                    uvs.Add(new Vector2(Vector3.Dot(p, right), Vector3.Dot(p, up)) / tile);
                }
                faces.AddRange(new[] { at, at + 2, at + 1, at, at + 3, at + 2 });
            }
            var mesh = new Mesh { name = "Box" };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(faces, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
