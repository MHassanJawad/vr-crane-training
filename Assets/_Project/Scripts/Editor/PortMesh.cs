using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace PortCrane.EditorTools
{
    /// <summary>Palette cell. All painted geometry shares one material and one texture, so a whole scene chunk is one draw call.</summary>
    public enum Pal
    {
        Yellow, DarkYellow, Steel, DarkSteel, Black, White, OffWhite, Concrete,
        Red, DarkRed, Blue, DarkBlue, Green, DarkGreen, Orange, Teal,
        Brick, Roof, Glass, Wood, Rust, HullNavy, HullRed, Deck,
        Asphalt, PaintWhite, PaintYellow, PaintRed, Rubber, Grey, LightGrey, Skyline
    }

    /// <summary>Flat-shaded mesh accumulator for the primitives the port is built from.</summary>
    public class PortMesh
    {
        readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> tri = new List<int>();
        public Matrix4x4 M = Matrix4x4.identity;

        public static Vector2 Uv(Pal p) => new Vector2(((int)p % 8 + 0.5f) / 8f, ((int)p / 8 + 0.5f) / 8f);

        public PortMesh At(float x, float y, float z, float yaw = 0f)
        {
            M = Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(0f, yaw, 0f), Vector3.one);
            return this;
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Pal p)
        {
            int i = v.Count;
            Vector3 normal = M.MultiplyVector(Vector3.Cross(b - a, c - a)).normalized;
            foreach (var q in new[] { a, b, c, d })
            {
                v.Add(M.MultiplyPoint3x4(q));
                n.Add(normal);
                uv.Add(Uv(p));
            }
            tri.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Pal p)
        {
            int i = v.Count;
            Vector3 normal = M.MultiplyVector(Vector3.Cross(b - a, c - a)).normalized;
            foreach (var q in new[] { a, b, c })
            {
                v.Add(M.MultiplyPoint3x4(q));
                n.Add(normal);
                uv.Add(Uv(p));
            }
            tri.AddRange(new[] { i, i + 1, i + 2 });
        }

        public PortMesh Box(float cx, float cy, float cz, float sx, float sy, float sz, Pal p)
        {
            Vector3 c = new Vector3(cx, cy, cz), h = new Vector3(sx, sy, sz) * 0.5f;
            Vector3 P(int x, int y, int z) => c + Vector3.Scale(h, new Vector3(x, y, z));
            Quad(P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1), p);
            Quad(P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, -1, 1), p);
            Quad(P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1), p);
            Quad(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), p);
            Quad(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), p);
            Quad(P(-1, -1, 1), P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), p);
            return this;
        }

        /// <summary>Square bar between two points.</summary>
        public PortMesh Bar(Vector3 a, Vector3 b, float w, Pal p)
        {
            var keep = M;
            M = keep * Matrix4x4.TRS((a + b) * 0.5f, Quaternion.LookRotation(b - a, Mathf.Abs(Vector3.Dot((b - a).normalized, Vector3.up)) > 0.99f ? Vector3.forward : Vector3.up), Vector3.one);
            Box(0, 0, 0, w, w, (b - a).magnitude, p);
            M = keep;
            return this;
        }

        public PortMesh Cylinder(Vector3 a, Vector3 b, float r, int sides, Pal p, float topRadius = -1f)
        {
            if (topRadius < 0f) topRadius = r;
            Quaternion q = Quaternion.FromToRotation(Vector3.up, b - a);
            for (int i = 0; i < sides; i++)
            {
                Vector3 R(int k, float rad) => q * new Vector3(Mathf.Cos(k * Mathf.PI * 2f / sides) * rad, 0, Mathf.Sin(k * Mathf.PI * 2f / sides) * rad);
                Quad(a + R(i + 1, r), a + R(i, r), b + R(i, topRadius), b + R(i + 1, topRadius), p);
                Tri(b, b + R(i + 1, topRadius), b + R(i, topRadius), p);
                Tri(a, a + R(i, r), a + R(i + 1, r), p);
            }
            return this;
        }

        /// <summary>A painted rectangle just above the ground.</summary>
        public PortMesh Paint(float cx, float cz, float sx, float sz, Pal p, float y = 0.02f)
        {
            float x0 = cx - sx / 2, x1 = cx + sx / 2, z0 = cz - sz / 2, z1 = cz + sz / 2;
            Quad(new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), p);
            return this;
        }

        public PortMesh PaintFrame(float cx, float cz, float sx, float sz, float w, Pal p)
        {
            Paint(cx - sx / 2 + w / 2, cz, w, sz, p);
            Paint(cx + sx / 2 - w / 2, cz, w, sz, p);
            Paint(cx, cz - sz / 2 + w / 2, sx - 2 * w, w, p);
            Paint(cx, cz + sz / 2 - w / 2, sx - 2 * w, w, p);
            return this;
        }

        public int VertexCount => v.Count;

        /// <summary>Writes into the mesh asset at path, keeping its GUID when it already exists.</summary>
        public Mesh Save(string path)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool fresh = mesh == null;
            if (fresh) mesh = new Mesh();
            mesh.Clear();
            mesh.indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            mesh.name = System.IO.Path.GetFileNameWithoutExtension(path);
            if (fresh) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
