using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds a low-poly, flat-shaded mesh out of boxes, cylinders, cones and spheres, one submesh per material name.
/// Used by <see cref="LobbyProps"/> to make the Library's props in code (so they can be re-made and tweaked).
/// </summary>
public class MeshKit
{
    private readonly List<Vector3> _v = new List<Vector3>();
    private readonly List<Vector3> _n = new List<Vector3>();
    private readonly Dictionary<string, List<int>> _tris = new Dictionary<string, List<int>>();
    private readonly List<string> _order = new List<string>();
    private readonly Stack<Matrix4x4> _stack = new Stack<Matrix4x4>();
    private Matrix4x4 _m = Matrix4x4.identity;

    public System.Random Rng = new System.Random(7);
    public float R(float a, float b) => a + (float)Rng.NextDouble() * (b - a);
    public int RI(int a, int b) => Rng.Next(a, b);

    /// <summary>Everything added until <see cref="Pop"/> is moved by this transform (nested).</summary>
    public void Push(Vector3 pos, Vector3 euler, Vector3? scale = null)
    {
        _stack.Push(_m);
        _m = _m * Matrix4x4.TRS(pos, Quaternion.Euler(euler), scale ?? Vector3.one);
    }

    public void Pop() => _m = _stack.Pop();

    private List<int> T(string mat)
    {
        if (!_tris.TryGetValue(mat, out List<int> t)) { _tris[mat] = t = new List<int>(); _order.Add(mat); }
        return t;
    }

    public void Tri(Vector3 a, Vector3 b, Vector3 c, string mat)
    {
        a = _m.MultiplyPoint3x4(a); b = _m.MultiplyPoint3x4(b); c = _m.MultiplyPoint3x4(c);
        Vector3 n = Vector3.Cross(b - a, c - a).normalized;
        int i = _v.Count;
        _v.Add(a); _v.Add(b); _v.Add(c);
        _n.Add(n); _n.Add(n); _n.Add(n);
        List<int> t = T(mat);
        t.Add(i); t.Add(i + 1); t.Add(i + 2);
    }

    /// <summary>A quad, corners clockwise seen from the side it faces.</summary>
    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, string mat)
    {
        Tri(a, b, c, mat);
        Tri(a, c, d, mat);
    }

    public void Box(Vector3 center, Vector3 size, string mat, Vector3 euler = default, float topScale = 1f)
    {
        Push(center, euler);
        Vector3 h = size * 0.5f;
        Vector3 t = new Vector3(h.x * topScale, h.y, h.z * topScale);
        Vector3[] p =
        {
            new Vector3(-h.x, -h.y, -h.z), new Vector3(h.x, -h.y, -h.z), new Vector3(h.x, -h.y, h.z), new Vector3(-h.x, -h.y, h.z),
            new Vector3(-t.x, t.y, -t.z), new Vector3(t.x, t.y, -t.z), new Vector3(t.x, t.y, t.z), new Vector3(-t.x, t.y, t.z),
        };
        Quad(p[4], p[5], p[1], p[0], mat); // front (-z)
        Quad(p[6], p[7], p[3], p[2], mat); // back
        Quad(p[7], p[4], p[0], p[3], mat); // left
        Quad(p[5], p[6], p[2], p[1], mat); // right
        Quad(p[7], p[6], p[5], p[4], mat); // top
        Quad(p[0], p[1], p[2], p[3], mat); // bottom
        Pop();
    }

    /// <summary>A cylinder (or cone, or frustum) standing on <paramref name="baseCenter"/>, up its local Y.</summary>
    public void Cyl(Vector3 baseCenter, float r1, float r2, float height, string mat, int seg = 8, Vector3 euler = default, bool caps = true, float phase = 0f)
    {
        Push(baseCenter, euler);
        for (int i = 0; i < seg; i++)
        {
            float a0 = (i + phase) / seg * Mathf.PI * 2f, a1 = (i + 1 + phase) / seg * Mathf.PI * 2f;
            Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
            Vector3 b0 = d0 * r1, b1 = d1 * r1, t0 = d0 * r2 + Vector3.up * height, t1 = d1 * r2 + Vector3.up * height;
            // Clockwise seen from outside: angle increases to the viewer's right.
            if (r2 > 0.0001f) Quad(t0, t1, b1, b0, mat);
            else Tri(t0, b1, b0, mat);
            if (caps)
            {
                Tri(Vector3.zero, b0, b1, mat);
                if (r2 > 0.0001f) Tri(Vector3.up * height, t1, t0, mat);
            }
        }
        Pop();
    }

    public void Sphere(Vector3 center, float radius, string mat, int seg = 8, int rings = 6, Vector3? scale = null, Vector3 euler = default)
    {
        Push(center, euler, scale);
        for (int r = 0; r < rings; r++)
        {
            float p0 = Mathf.PI * r / rings, p1 = Mathf.PI * (r + 1) / rings;
            for (int s = 0; s < seg; s++)
            {
                float a0 = 2f * Mathf.PI * s / seg, a1 = 2f * Mathf.PI * (s + 1) / seg;
                Vector3 P(float p, float a) => new Vector3(Mathf.Sin(p) * Mathf.Cos(a), Mathf.Cos(p), Mathf.Sin(p) * Mathf.Sin(a)) * radius;
                if (r == 0) Tri(P(p0, a0), P(p1, a1), P(p1, a0), mat);
                else if (r == rings - 1) Tri(P(p0, a0), P(p0, a1), P(p1, a0), mat);
                else Quad(P(p0, a0), P(p0, a1), P(p1, a1), P(p1, a0), mat);
            }
        }
        Pop();
    }

    /// <summary>A horn: a cone bent along an arc, from <paramref name="root"/>, thick to sharp.</summary>
    public void Horn(Vector3 root, Vector3 euler, float length, float radius, float bend, string mat, int steps = 5)
    {
        Push(root, euler);
        Vector3 pos = Vector3.zero;
        Quaternion dir = Quaternion.identity;
        float step = length / steps;
        for (int i = 0; i < steps; i++)
        {
            float r0 = radius * (1f - (float)i / steps), r1 = radius * (1f - (float)(i + 1) / steps);
            Push(pos, dir.eulerAngles);
            Cyl(Vector3.zero, r0, r1, step * 1.05f, mat, 6, default, i == 0);
            Pop();
            pos += dir * Vector3.up * step;
            dir = dir * Quaternion.Euler(bend / steps, 0, 0);
        }
        Pop();
    }

    public Mesh Build(string name, out string[] materials)
    {
        var mesh = new Mesh { name = name };
        if (_v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(_v);
        mesh.SetNormals(_n);
        mesh.subMeshCount = _order.Count;
        for (int i = 0; i < _order.Count; i++) mesh.SetTriangles(_tris[_order[i]], i);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        materials = _order.ToArray();
        return mesh;
    }
}
