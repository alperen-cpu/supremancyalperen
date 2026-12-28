using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game
{
    /// <summary>Collects line strips whose width is applied in the shader, so borders stay crisp at every zoom.</summary>
    public class StripBuilder
    {
        readonly List<Vector3> verts = new();
        readonly List<Vector4> sides = new();
        readonly List<int> tris = new();

        public bool IsEmpty => tris.Count == 0;

        /// <param name="from">Offset factor of the first edge along the left normal.</param>
        /// <param name="to">Offset factor of the second edge along the left normal.</param>
        public void Add(float[] p, float from, float to, bool closed, int smooth = 0)
        {
            int n = p.Length / 2;
            if (n < 2) return;
            int start = verts.Count;
            var normals = new Vector2[n];
            float distance = 0;
            for (int i = 0; i < n; i++)
            {
                Vector2 c = At(p, i);
                bool hasPrev = i > 0 || closed, hasNext = i < n - 1 || closed;
                Vector2 prev = hasPrev ? (c - At(p, (i - 1 + n) % n)).normalized : Vector2.zero;
                Vector2 next = hasNext ? (At(p, (i + 1) % n) - c).normalized : Vector2.zero;
                if (!hasPrev) prev = next;
                if (!hasNext) next = prev;
                Vector2 tangent = prev + next;
                tangent = tangent.sqrMagnitude < 1e-4f ? next : tangent.normalized;
                var normal = new Vector2(-tangent.y, tangent.x);
                if (smooth == 0) normal *= 1f / Mathf.Max(.6f, Vector2.Dot(normal, new Vector2(-next.y, next.x)));
                normals[i] = normal;
            }
            for (int pass = 0; pass < smooth; pass++)
            {
                var source = (Vector2[])normals.Clone();
                for (int i = 0; i < n; i++)
                {
                    Vector2 before = closed ? source[(i - 1 + n) % n] : source[Mathf.Max(i - 1, 0)];
                    Vector2 after = closed ? source[(i + 1) % n] : source[Mathf.Min(i + 1, n - 1)];
                    normals[i] = Vector2.ClampMagnitude(before + source[i] * 2 + after, 1);
                }
            }
            for (int i = 0; i < n; i++)
            {
                Vector2 c = At(p, i), normal = normals[i];
                if (i > 0) distance += Vector2.Distance(c, At(p, i - 1));
                verts.Add(c);
                verts.Add(c);
                sides.Add(new Vector4(normal.x * from, normal.y * from, from, distance));
                sides.Add(new Vector4(normal.x * to, normal.y * to, to, distance));
            }
            int segments = closed ? n : n - 1;
            for (int i = 0; i < segments; i++)
            {
                int a = start + i * 2, b = start + (i + 1) % n * 2;
                tris.Add(a); tris.Add(a + 1); tris.Add(b);
                tris.Add(b); tris.Add(a + 1); tris.Add(b + 1);
            }
        }

        public static float[] Subdivide(float[] p, float step)
        {
            var result = new List<float>();
            int n = p.Length / 2;
            for (int i = 0; i < n - 1; i++)
            {
                Vector2 a = At(p, i), b = At(p, i + 1);
                int parts = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / step));
                for (int k = 0; k < parts; k++)
                {
                    Vector2 q = Vector2.Lerp(a, b, (float)k / parts);
                    result.Add(q.x);
                    result.Add(q.y);
                }
            }
            result.Add(p[^2]);
            result.Add(p[^1]);
            return result.ToArray();
        }

        /// <summary>Rounds the corners of an open path; its two ends stay in place.</summary>
        public static float[] Smooth(float[] p, int passes)
        {
            for (int pass = 0; pass < passes; pass++)
            {
                var q = (float[])p.Clone();
                for (int i = 2; i < p.Length - 2; i++) q[i] = (p[i - 2] + p[i] * 2 + p[i + 2]) / 4;
                p = q;
            }
            return p;
        }

        static Vector2 At(float[] p, int i) => new(p[i * 2], p[i * 2 + 1]);

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, sides);
            mesh.SetTriangles(tris, 0);
            var bounds = mesh.bounds;
            bounds.Expand(2f);
            mesh.bounds = bounds;
            return mesh;
        }
    }

    public static class MapMeshes
    {
        public static Mesh Fill(string name, float[] flat, int[] tris)
        {
            var verts = new Vector3[flat.Length / 2];
            for (int i = 0; i < verts.Length; i++) verts[i] = new Vector3(flat[i * 2], flat[i * 2 + 1]);
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32, vertices = verts };
            mesh.SetTriangles(tris, 0);
            return mesh;
        }

        /// <summary>A house made of upright boxes, each given as left, bottom, width and height.</summary>
        public static Mesh Boxes(string name, params float[] b)
        {
            var flat = new List<float>();
            var tris = new List<int>();
            for (int i = 0; i < b.Length; i += 4)
            {
                int n = flat.Count / 2;
                float x = b[i], y = b[i + 1], u = x + b[i + 2], v = y + b[i + 3];
                flat.AddRange(new[] { x, y, x, v, u, v, u, y });
                tris.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
            }
            return Fill(name, flat.ToArray(), tris.ToArray());
        }

        /// <summary>Disc, or a star when inner is below 1.</summary>
        public static Mesh Marker(string name, int points, float radius, float inner)
        {
            int n = points * 2;
            var verts = new Vector3[n + 1];
            var tris = new int[n * 3];
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.PI / 2 - i * Mathf.PI / points, r = i % 2 == 0 ? radius : radius * inner;
                verts[i + 1] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
                tris[i * 3 + 1] = i + 1;
                tris[i * 3 + 2] = (i + 1) % n + 1;
            }
            return new Mesh { name = name, vertices = verts, triangles = tris };
        }
    }
}
