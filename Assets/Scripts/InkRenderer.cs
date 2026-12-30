// The three-ink look. The first pass draws the house once, larger than the screen, writing for each pixel which
// ink it is, which way it faces and how far away it is (Ink.shader). The second turns that into a print (Print.shader).
using System;
using System.Collections.Generic;
using UnityEngine;
using static M;

public class InkRenderer : MonoBehaviour
{
    const int SS = 2;              // the first pass is drawn this much larger, for smooth edges
    public Material solid, people, glass;
    Material print; Camera eye; RenderTexture seen, mirror;
    readonly Dictionary<string, Material> pictures = new();
    readonly List<MeshRenderer> glasses = new();
    float drift, calm; Color paper;

    public void Make()
    {
        Material Mat(string shader) => new(Resources.Load<Shader>("Shaders/" + shader));
        solid = Mat("Ink"); people = Mat("Ink"); people.EnableKeyword("SKINNED"); glass = Mat("Glass"); print = Mat("Print");
        print.SetColor("_Warm", Tuning.Warm); print.SetColor("_Light", Tuning.Light); print.SetColor("_Dark", Tuning.Dark);
        // This camera only shows the finished print. The eye draws when it is told to.
        var screen = gameObject.AddComponent<Camera>();
        screen.cullingMask = 0; screen.clearFlags = CameraClearFlags.SolidColor; screen.backgroundColor = Tuning.Dark; screen.allowHDR = screen.allowMSAA = false;
        var o = new GameObject("Her eyes"); eye = o.AddComponent<Camera>();
        eye.enabled = false; eye.fieldOfView = Tuning.Fov; eye.nearClipPlane = 0.05f; eye.farClipPlane = 40; eye.clearFlags = CameraClearFlags.SolidColor; eye.backgroundColor = new Color(0, 0, 0, 1);
        eye.allowMSAA = false; eye.allowHDR = true; eye.renderingPath = RenderingPath.Forward; eye.useOcclusionCulling = false;
    }

    // A framed picture: its three inks are stored as red, green and blue.
    public Material Picture(string name)
    {
        if (!pictures.TryGetValue(name, out var m)) { pictures[name] = m = new Material(solid) { mainTexture = Resources.Load<Texture2D>("Pictures/" + name) }; m.EnableKeyword("PICTURE"); }
        return m;
    }

    // The glass of a mirror: an oval facing its own +z.
    public Transform AddGlass(Vector3 at, float ry, Transform parent, float k = 1)
    {
        const int n = 56; var v = new Vector3[n + 1]; var tri = new int[n * 3];
        for (int i = 0; i < n; i++) { float a = i * 2 * PI / n; v[i + 1] = V(Cos(a) * 0.27f * k, Sin(a) * 0.385f * k); tri[i * 3 + 1] = i + 1; tri[i * 3 + 2] = (i + 1) % n + 1; }
        var r = Shapes.Show("glass", new Mesh { vertices = v, triangles = tri }, glass, parent);
        r.transform.localPosition = at; r.transform.localRotation = RY(ry);
        glasses.Add(r);
        return r.transform;
    }
    public void ForgetGlasses() => glasses.Clear();

    public static (int w, int h) Size() { float k = Min(1, 1080f / Screen.height); return (Mathf.Max(16, Mathf.RoundToInt(Screen.width * k)), Mathf.Max(16, Mathf.RoundToInt(Screen.height * k))); }

    void Resize(int w, int h)
    {
        if (seen != null && seen.width == w * SS && seen.height == h * SS) return;
        foreach (var t in new[] { seen, mirror }) if (t != null) { t.Release(); Destroy(t); }
        RenderTexture Make() => new(w * SS, h * SS, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        seen = Make(); mirror = Make();
        eye.aspect = (float)w / h;
    }

    // at, ahead: her eye and where it looks, in the house's own numbers. mirrorGlass: the mirror to draw, if one is near;
    // whole(true) shows her whole body for it, whole(false) hides her head again. calm: with "Reduce motion".
    public void Draw(Vector3 at, Vector3 ahead, float drift, Color paper, Transform mirrorGlass, float split, float calm, Action<bool> whole)
    {
        var (w, h) = Size();
        Resize(w, h);
        this.drift = drift; this.paper = paper; this.calm = calm;
        Shader.SetGlobalFloat("_Missing", 0.03f + 0.16f * drift);
        var world = Body.World;
        eye.transform.SetPositionAndRotation(world.TransformPoint(at), Quaternion.LookRotation(world.TransformVector(ahead), Vector3.up));
        eye.ResetWorldToCameraMatrix(); eye.ResetProjectionMatrix();
        if (mirrorGlass != null)
        {
            Vector3 p = mirrorGlass.position, n = world.TransformVector(RY(mirrorGlass.localEulerAngles.y * Mathf.Deg2Rad) * Vector3.forward).normalized, e = eye.transform.position;
            if (Vector3.Dot(e - p, n) > 0.01f && Vector3.Dot((p - e).normalized, eye.transform.forward) > 0.2f)
            {
                whole(true);
                Reflect(p, n);
                whole(false);
                glass.SetTexture("_Seen", mirror); glass.SetFloat("_Split", split);
            }
        }
        eye.targetTexture = seen;
        eye.Render();
    }

    // Draw the house as the mirror sees it, leaving out what is behind the glass.
    void Reflect(Vector3 p, Vector3 n)
    {
        float d = -Vector3.Dot(n, p);
        var m = Matrix4x4.identity;
        for (int i = 0; i < 3; i++) { for (int j = 0; j < 3; j++) m[i, j] -= 2 * n[i] * n[j]; m[i, 3] = -2 * d * n[i]; }
        eye.worldToCameraMatrix = eye.worldToCameraMatrix * m;
        var c = eye.worldToCameraMatrix; Vector3 cn = c.MultiplyVector(n).normalized, cp = c.MultiplyPoint(p + n * 0.02f);
        eye.projectionMatrix = eye.CalculateObliqueMatrix(new Vector4(cn.x, cn.y, cn.z, -Vector3.Dot(cp, cn)));
        foreach (var g in glasses) g.forceRenderingOff = true;    // no mirror can be drawn while its picture is being made
        eye.targetTexture = mirror;
        eye.Render();
        foreach (var g in glasses) g.forceRenderingOff = false;
        eye.ResetWorldToCameraMatrix(); eye.ResetProjectionMatrix();
    }

    public void Print(RenderTexture to)
    {
        if (seen == null) return;
        float h = seen.height / SS, w = seen.width / SS;
        void Offset(string name, Vector3 o) => print.SetVector(name, new Vector3(o.x * h / 900, o.y * h / 900, o.z * Mathf.Deg2Rad) * drift * calm);
        Offset("_OWarm", Tuning.OWarm); Offset("_OLight", Tuning.OLight); Offset("_ODark", Tuning.ODark); Offset("_OKey", Tuning.OKey);
        print.SetFloat("_Key", Drift.KeyAlpha(drift)); print.SetColor("_Paper", paper); print.SetVector("_Px", new Vector2(1 / w, 1 / h));
        Graphics.Blit(seen, to, print);
    }
    void OnRenderImage(RenderTexture from, RenderTexture to) { if (seen == null) Graphics.Blit(from, to); else Print(to); }
}
