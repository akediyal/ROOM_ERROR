using System.Collections.Generic;
using UnityEngine;

namespace RoomError
{
    /// <summary>Procedural low-poly meshes: chamfered boxes give the catalogue-product look at a few dozen triangles each.</summary>
    public static class MeshKit
    {
        static readonly Dictionary<Vector4, Mesh> boxes = new Dictionary<Vector4, Mesh>();
        static readonly Dictionary<Vector3, Mesh> frustums = new Dictionary<Vector3, Mesh>();
        static Mesh quad, sphere, cylinder, disc, ring;

        // Generated rather than taken from CreatePrimitive: engine-code stripping removes SphereCollider,
        // which CreatePrimitive needs, so on device it logged an error.
        public static Mesh Sphere => sphere ??= UvSphere(16, 12);

        static Mesh UvSphere(int lon, int lat)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int y = 0; y <= lat; y++)
            {
                float a = Mathf.PI * y / lat;
                for (int x = 0; x <= lon; x++)
                {
                    float b = 2 * Mathf.PI * x / lon;
                    var d = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));
                    v.Add(d * 0.5f); n.Add(d); uv.Add(new Vector2(x / (float)lon, 1 - y / (float)lat));
                }
            }
            for (int y = 0; y < lat; y++)
                for (int x = 0; x < lon; x++)
                {
                    int i = y * (lon + 1) + x;
                    t.AddRange(new[] { i, i + 1, i + lon + 1, i + 1, i + lon + 2, i + lon + 1 });
                }
            var m = new Mesh { name = "RE_Sphere" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds();
            return m;
        }
        public static Mesh Cylinder => cylinder ??= Frustum(0.5f, 0.5f, 18); // height 1, radius 0.5, centred

        public static Mesh Quad
        {
            get
            {
                if (quad != null) return quad;
                quad = new Mesh { name = "RE_Quad" };
                quad.vertices = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(0.5f, 0, -0.5f) };
                quad.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
                quad.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
                quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                quad.RecalculateBounds();
                return quad;
            }
        }

        /// <summary>Flat ring in XZ, inner radius 0.8, outer 1.</summary>
        public static Mesh Ring
        {
            get
            {
                if (ring != null) return ring;
                const int seg = 48;
                var v = new List<Vector3>(); var t = new List<int>(); var uv = new List<Vector2>();
                for (int i = 0; i <= seg; i++)
                {
                    float a = i / (float)seg * Mathf.PI * 2;
                    var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    v.Add(d * 0.8f); v.Add(d);
                    uv.Add(new Vector2(i / (float)seg, 0)); uv.Add(new Vector2(i / (float)seg, 1));
                    if (i < seg) { int b = i * 2; t.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 }); }
                }
                ring = new Mesh { name = "RE_Ring" };
                ring.SetVertices(v); ring.SetUVs(0, uv); ring.SetTriangles(t, 0); ring.RecalculateNormals(); ring.RecalculateBounds();
                return ring;
            }
        }

        public static Mesh Disc
        {
            get
            {
                if (disc != null) return disc;
                const int seg = 32;
                var v = new List<Vector3> { Vector3.zero }; var t = new List<int>(); var uv = new List<Vector2> { new Vector2(0.5f, 0.5f) };
                for (int i = 0; i <= seg; i++)
                {
                    float a = -i / (float)seg * Mathf.PI * 2;
                    v.Add(new Vector3(Mathf.Cos(a) * 0.5f, 0, Mathf.Sin(a) * 0.5f));
                    uv.Add(new Vector2(Mathf.Cos(a) * 0.5f + 0.5f, Mathf.Sin(a) * 0.5f + 0.5f));
                    if (i < seg) t.AddRange(new[] { 0, i + 1, i + 2 });
                }
                disc = new Mesh { name = "RE_Disc" };
                disc.SetVertices(v); disc.SetUVs(0, uv); disc.SetTriangles(t, 0); disc.RecalculateNormals(); disc.RecalculateBounds();
                return disc;
            }
        }

        /// <summary>Capped frustum of height 1 centred on the origin (radius bottom/top). Smooth sides, flat caps.</summary>
        public static Mesh Frustum(float rBottom, float rTop, int seg = 16)
        {
            var key = new Vector3(rBottom, rTop, seg);
            if (frustums.TryGetValue(key, out var cached)) return cached;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            float slope = (rBottom - rTop);
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2;
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var normal = new Vector3(d.x, slope, d.z).normalized;
                v.Add(d * rBottom + Vector3.down * 0.5f); n.Add(normal);
                v.Add(d * rTop + Vector3.up * 0.5f); n.Add(normal);
                if (i < seg) { int b = i * 2; t.AddRange(new[] { b, b + 1, b + 2, b + 2, b + 1, b + 3 }); }
            }
            void Cap(float y, float r, bool up)
            {
                int c = v.Count;
                v.Add(new Vector3(0, y, 0)); n.Add(up ? Vector3.up : Vector3.down);
                for (int i = 0; i <= seg; i++)
                {
                    float a = i / (float)seg * Mathf.PI * 2;
                    v.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r)); n.Add(up ? Vector3.up : Vector3.down);
                    if (i < seg)
                    {
                        if (up) t.AddRange(new[] { c, c + i + 2, c + i + 1 });
                        else t.AddRange(new[] { c, c + i + 1, c + i + 2 });
                    }
                }
            }
            if (rTop > 0.001f) Cap(0.5f, rTop, true);
            if (rBottom > 0.001f) Cap(-0.5f, rBottom, false);
            var m = new Mesh { name = $"RE_Frustum_{rBottom:0.00}_{rTop:0.00}" };
            m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds();
            frustums[key] = m;
            return m;
        }

        /// <summary>Box of the given size with chamfered edges, centred on the origin. Cached per size.</summary>
        public static Mesh ChamferBox(Vector3 size, float chamfer = -1)
        {
            if (chamfer < 0) chamfer = Mathf.Min(0.06f, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.18f);
            var key = new Vector4(Round(size.x), Round(size.y), Round(size.z), Round(chamfer));
            if (boxes.TryGetValue(key, out var cached)) return cached;

            var h = size * 0.5f;
            float c = chamfer;
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var tris = new List<int>();

            Vector3 P(int axis, float sx, float sy, float sz)
            {
                // A corner point lying on the main face perpendicular to 'axis'.
                return new Vector3(
                    sx * (axis == 0 ? h.x : h.x - c),
                    sy * (axis == 1 ? h.y : h.y - c),
                    sz * (axis == 2 ? h.z : h.z - c));
            }

            void Poly(Vector3 normal, params Vector3[] pts)
            {
                normal.Normalize();
                int b = verts.Count;
                foreach (var p in pts) { verts.Add(p); norms.Add(normal); }
                for (int i = 1; i < pts.Length - 1; i++)
                {
                    var cross = Vector3.Cross(pts[i] - pts[0], pts[i + 1] - pts[0]);
                    if (Vector3.Dot(cross, normal) >= 0) tris.AddRange(new[] { b, b + i, b + i + 1 });
                    else tris.AddRange(new[] { b, b + i + 1, b + i });
                }
            }

            // Main faces
            for (int s = -1; s <= 1; s += 2)
            {
                Poly(new Vector3(s, 0, 0), P(0, s, -1, -1), P(0, s, 1, -1), P(0, s, 1, 1), P(0, s, -1, 1));
                Poly(new Vector3(0, s, 0), P(1, -1, s, -1), P(1, 1, s, -1), P(1, 1, s, 1), P(1, -1, s, 1));
                Poly(new Vector3(0, 0, s), P(2, -1, -1, s), P(2, 1, -1, s), P(2, 1, 1, s), P(2, -1, 1, s));
            }
            if (c > 0.0005f)
            {
                // Edge bevels
                for (int a = -1; a <= 1; a += 2)
                    for (int b = -1; b <= 1; b += 2)
                    {
                        // X-Y edges (run along Z)
                        Poly(new Vector3(a, b, 0), P(0, a, b, -1), P(0, a, b, 1), P(1, a, b, 1), P(1, a, b, -1));
                        // X-Z edges (run along Y)
                        Poly(new Vector3(a, 0, b), P(0, a, -1, b), P(0, a, 1, b), P(2, a, 1, b), P(2, a, -1, b));
                        // Y-Z edges (run along X)
                        Poly(new Vector3(0, a, b), P(1, -1, a, b), P(1, 1, a, b), P(2, 1, a, b), P(2, -1, a, b));
                    }
                // Corner triangles
                for (int x = -1; x <= 1; x += 2)
                    for (int y = -1; y <= 1; y += 2)
                        for (int z = -1; z <= 1; z += 2)
                            Poly(new Vector3(x, y, z), P(0, x, y, z), P(1, x, y, z), P(2, x, y, z));
            }

            var m = new Mesh { name = $"RE_Box_{size.x:0.00}x{size.y:0.00}x{size.z:0.00}" };
            m.SetVertices(verts); m.SetNormals(norms); m.SetTriangles(tris, 0); m.RecalculateBounds();
            boxes[key] = m;
            return m;
        }

        static float Round(float v) => Mathf.Round(v * 1000f) / 1000f;
    }
}
