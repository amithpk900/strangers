// Soft things that move: the blanket on a bed and the bedroom curtains.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static M;

public static class Shapes
{
    // A thing to draw, standing in the mirrored root, printed in one ink (or with the inks its mesh has).
    public static MeshRenderer Show(string name, Mesh mesh, Material material, Transform parent)
    {
        var o = new GameObject(name); o.transform.SetParent(parent, false);
        o.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = material; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return r;
    }
    // A flat sheet of nx by nz squares; the caller moves its corners.
    public static Mesh Sheet(int nx, int nz, System.Func<int, float> ink)
    {
        var tri = new List<int>();
        for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++) { int a = j * (nx + 1) + i, b = a + nx + 1; tri.AddRange(new[] { a, b, a + 1, b, b + 1, a + 1 }); }
        var m = new Mesh { vertices = new Vector3[(nx + 1) * (nz + 1)] };
        m.SetUVs(1, Enumerable.Range(0, m.vertexCount).Select(i => new Vector2(ink(i % (nx + 1)), 0)).ToArray());
        m.triangles = tri.ToArray();
        return m;
    }
    public static Mesh Ball(float ink)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Sphere); var m = Object.Instantiate(g.GetComponent<MeshFilter>().sharedMesh); Object.Destroy(g);
        m.SetUVs(1, Enumerable.Repeat(new Vector2(ink, 0), m.vertexCount).ToArray());
        return m;
    }
}

public class Blanket
{
    const int NX = 46, NZ = 34; const float Half = 0.47f, Top = 0.585f;   // squares along and across; half the bed's width; mattress height
    readonly Bed bed; readonly Mesh mesh; readonly Vector3[] p = new Vector3[(NX + 1) * (NZ + 1)];
    string from = "made", to = "made"; float t = 1; bool dirty = true;

    public Blanket(Material material, Bed bed, Transform parent)
    {
        this.bed = bed;
        mesh = Shapes.Sheet(NX, NZ, c => c > NX - 13 && c < NX - 3 ? 1 : 2);
        mesh.MarkDynamic(); mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 60);
        Shapes.Show("blanket", mesh, material, parent);
    }
    // Where its top edge lies, measured from the middle of the bed toward her feet.
    float Edge(string state) { float h = (bed.hip - bed.x) * bed.f; return state switch { "made" => -0.52f, "over" => h - 0.36f, "lap" => h + 0.06f, _ => 0.55f }; }
    public void Set(string state) { from = to = state; t = 1; dirty = true; }
    public void Move(string state) { if (t >= 1) from = to; to = state; t = 0; }

    // person: whoever lies under it. It rests on whatever is highest.
    public void Update(float dt, Body person = null)
    {
        if (t >= 1 && person == null && !dirty) return;
        dirty = false;
        t = Min(1, t + dt / 0.8f);
        float a = Edge(from), start = a + (Edge(to) - a) * Smooth(t);
        var limbs = new List<(Vector3 a, Vector3 b, float r)>();
        if (person != null)
        {
            limbs.Add((person.On("Spine2"), person.On("Hips"), 0.12f));
            foreach (var s in new[] { "Left", "Right" })
            {
                Vector3 k = person.On(s + "Leg"), ft = person.On(s + "Foot");
                limbs.Add((person.On(s + "UpLeg"), k, 0.085f)); limbs.Add((k, ft, 0.065f)); limbs.Add((ft, person.On(s + "ToeBase").Plus(0, 0.05f, 0), 0.075f));
            }
        }
        float Height(float px, float pz)
        {
            float h = 0;
            foreach (var (a0, b0, r) in limbs)
            {
                float dx = b0.x - a0.x, dz = b0.z - a0.z, u = Clamp01(((px - a0.x) * dx + (pz - a0.z) * dz) / (dx * dx + dz * dz + 1e-6f));
                float d = Dist(px - a0.x - dx * u, pz - a0.z - dz * u), top = a0.y + (b0.y - a0.y) * u + r + 0.02f - Top, e = Max(0, d - r * 0.7f) / 0.085f;
                h = Max(h, top * Mathf.Exp(-e * e));
            }
            return h;
        }
        for (int j = 0; j <= NZ; j++) for (int i = 0; i <= NX; i++)
        {
            float s = (float)j / NZ * 2 - 1, o = Max(0, Abs(s) - 0.78f) / 0.22f, wz = bed.z + (s < 0 ? -1 : s > 0 ? 1 : 0) * (Min(1, Abs(s) / 0.78f) * Half + o * 0.025f);
            float wx = bed.x + bed.f * (start + (1.06f - start) * i / NX), fold = Sin(i * 0.9f + j * 0.1f) * 0.006f * o;
            p[j * (NX + 1) + i] = V(wx, Top + 0.04f + (limbs.Count > 0 ? Height(wx, wz) * (1 - o) : 0) - o * o * 0.02f - o * 0.24f, wz + fold);
        }
        mesh.vertices = p;
        mesh.RecalculateNormals();
    }
}

// Two curtains on a rail. open: 0 (shut) to 1.
public class Curtains
{
    readonly Transform[] sides = new Transform[2];
    public Curtains(Material material, Vector2 at, Transform parent)
    {
        const int n = 60;
        for (int k = 0; k < 2; k++)
        {
            int s = k == 0 ? -1 : 1; var m = Shapes.Sheet(n, 1, _ => 2);
            m.vertices = Enumerable.Range(0, m.vertexCount).Select(i => { float u = (float)(i % (n + 1)) / n; return V(-s * u, i > n ? 0.805f : 2.455f, Sin(u * PI * 14) * 0.035f); }).ToArray();
            m.RecalculateNormals(); m.RecalculateBounds();
            sides[k] = Shapes.Show("curtain", m, material, parent).transform;
            sides[k].localPosition = V(at.x + s * 0.92f, 0, at.y + 0.1f);
        }
        Set(1);
    }
    public void Set(float open) { foreach (var t in sides) t.localScale = V(0.95f - 0.67f * open, 1, 1); }
}
