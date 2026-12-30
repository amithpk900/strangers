// The paper, seen up close: the clinic letter, her list, the paper she writes and signs, her
// mother's hands (a memory), and in chapter 4 the copy from the handbag lining.
//
// Each ink is nudged by the drift, so it belongs to the same print as the house. While she signs,
// the mouse can draw on it; holding E signs for her instead, so the keyboard alone is enough.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

public class Doc
{
    public string kind, heading, struck, signLabel; public List<string> lines = new(); public int witnesses; public float[] witnessP = { 0, 0 }; public List<Stroke> signature; public int shown = int.MaxValue;
}

public class PaperCard
{
    const float H = 799, W = 591, U = H / 100, Pad = 7 * U;   // one unit is 1% of the card's height
    static readonly Rect Sig = new(Pad, H - 21 * U, (W - Pad * 2) * 0.52f, 11 * U);
    static Rect Wit(int i) => new(Pad + (W - Pad * 2) * 0.58f, H - (i == 0 ? 24 : 13) * U, (W - Pad * 2) * 0.42f, 8 * U);

    readonly VisualElement box, warm, light, dark, ink; readonly List<Label> paras = new();
    Label signHere; int drawnShown = -1;
    public Doc doc { get; private set; }
    public List<Stroke> strokes = new();
    public Stroke live; public bool signing;
    public bool Visible => doc != null;

    public PaperCard(VisualElement root)
    {
        VisualElement Add(VisualElement to, string cls) { var e = new VisualElement { pickingMode = PickingMode.Ignore }; e.AddToClassList(cls); to.Add(e); return e; }
        box = Add(root, "paper"); warm = Add(box, "paper-warm"); light = Add(box, "paper-light"); dark = Add(box, "paper-dark"); ink = Add(dark, "paper-ink");
        ink.generateVisualContent += Draw;
        box.RegisterCallback<PointerDownEvent>(e => { if (!signing) return; live = new Stroke(); live.p.Add(ToSig(e.position)); strokes.Add(live); box.CapturePointer(e.pointerId); ink.MarkDirtyRepaint(); });
        box.RegisterCallback<PointerMoveEvent>(e => { if (!signing || live == null) return; live.p.Add(ToSig(e.position)); ink.MarkDirtyRepaint(); });
        box.RegisterCallback<PointerUpEvent>(e => { live = null; box.ReleasePointer(e.pointerId); });
        box.RegisterCallback<PointerCaptureOutEvent>(_ => live = null);
        Ui.Show(box, false);
    }
    Vector2 ToSig(Vector2 panel) { var p = ink.WorldToLocal(panel); return new(Mathf.Clamp((p.x - Sig.x) / Sig.width, -0.05f, 1.05f), Mathf.Clamp((p.y - Sig.y) / Sig.height, -0.2f, 1.2f)); }
    // Where on the screen a point of the signature line is (for the tests).
    public Vector2 SigPoint(float x, float y) => ink.LocalToWorld(new Vector2(Sig.x + x * Sig.width, Sig.y + y * Sig.height));

    public void Open(Doc d)
    {
        doc = d; strokes = d.signature?.Select(s => new Stroke { p = s.p.ToList() }).ToList() ?? new(); live = null; signing = false; drawnShown = -1;
        foreach (var l in dark.Children().OfType<Label>().ToList()) l.RemoveFromHierarchy();
        paras.Clear();
        Label Text(string text, string cls, float x, float y) { var l = new Label(text) { pickingMode = PickingMode.Ignore, enableRichText = true }; l.AddToClassList(cls); if (y >= 0) { l.style.position = Position.Absolute; l.style.left = x; l.style.top = y; } dark.Add(l); return l; }
        if (d.heading != null) Text(d.heading, "paper-heading", 0, -1);
        foreach (var _ in d.lines) { var l = Text("", "paper-line", 0, -1); if (d.kind != "letter") l.AddToClassList("hand"); if (d.kind == "list") l.AddToClassList("list"); paras.Add(l); }
        if (d.signLabel != null)
        {
            Text(d.signLabel, "paper-small", Sig.x, Sig.yMax + U * 0.6f);
            signHere = Text("Sign here", "paper-small", Sig.x + U, Sig.yMax - U * 4); signHere.style.opacity = 0.45f;
            for (int i = 0; i < d.witnesses; i++) Text("Witness", "paper-small", Wit(i).x, Wit(i).yMax + U * 0.6f);
        }
        Ui.Show(box, true);
        ink.MarkDirtyRepaint();
    }
    public void Hide() { doc = null; EndSigning(); Ui.Show(box, false); }
    public void ShowBox(bool on) => Ui.Show(box, on && doc != null);

    public int TotalChars => doc?.lines.Sum(l => l.Length) ?? 0;
    public void SetShown(int n) { if (doc != null) doc.shown = n; }

    // Each frame: the inks slide with the drift, and the words are written out.
    public void Update(float drift)
    {
        void Slide(VisualElement e, Vector2 o) => e.style.translate = new Translate(o.x * drift * U * 0.9f, o.y * drift * U * 0.9f);
        Slide(warm, Tuning.PaperWarm); Slide(light, Tuning.PaperLight); Slide(dark, Tuning.PaperDark);
        if (doc.signLabel != null) Ui.Show(signHere, signing && strokes.Count == 0);
        if (doc.shown == drawnShown) return;
        drawnShown = doc.shown;
        int left = doc.shown;
        for (int i = 0; i < paras.Count; i++)
        {
            var s = doc.lines[i]; int n = Mathf.Clamp(left, 0, s.Length); left -= n;
            // The words still to come keep their places, so nothing jumps to the next line.
            paras[i].text = n < s.Length ? s[..n] + "<alpha=#00>" + s[n..] : doc.struck == s ? "<s>" + s + "</s>" : s;
        }
    }

    // ---------- Signing ----------

    public void BeginSigning() { signing = true; box.pickingMode = PickingMode.Position; ink.MarkDirtyRepaint(); }
    public void EndSigning() { signing = false; live = null; box.pickingMode = PickingMode.Ignore; ink.MarkDirtyRepaint(); }
    // Enough ink to count as a signature.
    public bool Signed => strokes.Sum(s => s.p.Zip(s.p.Skip(1), Vector2.Distance).Sum()) > 1.2f;
    // The signature, small enough to save.
    public List<Stroke> Signature()
    {
        int budget = 400; var res = new List<Stroke>();
        foreach (var s in strokes)
        {
            if (budget <= 0) break;
            int step = Mathf.Max(1, Mathf.CeilToInt((float)s.p.Count / budget)); var kept = s.p.Where((_, i) => i % step == 0).ToList();
            budget -= kept.Count;
            if (kept.Count > 1) res.Add(new Stroke { p = kept });
        }
        return res;
    }
    // Signing with the keyboard: her name, written out as the key is held (p 0..1).
    public void AutoSign(float p) { var pts = Scribble(3, 70); strokes = new() { new Stroke { p = pts.Take(Mathf.Max(2, (int)(pts.Count * p))).ToList() } }; ink.MarkDirtyRepaint(); }
    public void Witness(int i, float p) { if (doc != null) { doc.witnessP[i] = p; ink.MarkDirtyRepaint(); } }

    // ---------- Drawing ----------

    void Draw(MeshGenerationContext c)
    {
        if (doc == null) return;
        var g = c.painter2D;
        g.lineCap = LineCap.Round; g.lineJoin = LineJoin.Round; g.strokeColor = Tuning.Dark;
        void Line(float width, params Vector2[] p) { g.lineWidth = width; g.BeginPath(); g.MoveTo(p[0]); foreach (var q in p.Skip(1)) g.LineTo(q); g.Stroke(); }
        void Fill(Color color, IEnumerable<Vector2> p) { g.fillColor = color; g.BeginPath(); bool first = true; foreach (var q in p) { if (first) g.MoveTo(q); else g.LineTo(q); first = false; } g.ClosePath(); g.Fill(); }
        IEnumerable<Vector2> Oval(float x, float y, float rx, float ry) => Enumerable.Range(0, 32).Select(i => new Vector2(x + Mathf.Cos(i * Mathf.PI / 16) * rx, y + Mathf.Sin(i * Mathf.PI / 16) * ry));
        IEnumerable<Vector2> Rect(float x, float y, float w, float h) => new Vector2[] { new(x, y), new(x + w, y), new(x + w, y + h), new(x, y + h) };
        if (doc.kind == "memory")
        {
            // Her mother's hands, years ago: soft mitts, tied at the wrists to the bed rail.
            float cx = W / 2, cy = H * 0.5f;
            Line(0.9f * U, new(W * 0.08f, cy + 9 * U), new(W * 0.92f, cy + 9 * U));
            foreach (int s in new[] { -1, 1 })
            {
                float x = cx + s * 13 * U;
                Fill(Tuning.Warm, Rect(x - 3.6f * U, cy - 26 * U, 7.2f * U, 22 * U));
                var mitt = Oval(x, cy + U, 6 * U, 8.5f * U).ToList(); mitt.Add(mitt[0]);
                Line(0.6f * U, mitt.ToArray());
                Line(0.6f * U, new(x - 5 * U, cy - 5 * U), new(x + 5 * U, cy - 5 * U), new(x + s * 2 * U, cy + 9 * U));
            }
            return;
        }
        if (doc.kind == "copy")
        {
            // Folded small for years: two creases.
            g.strokeColor = Color.Lerp(Tuning.Light, Tuning.Dark, 0.25f);
            Line(0.25f * U, new(0, H * 0.34f), new(W - 2 * U, H * 0.33f)); Line(0.25f * U, new(0, H * 0.67f), new(W - 2 * U, H * 0.68f));
            g.strokeColor = Tuning.Dark;
        }
        if (doc.signLabel == null) return;
        void Ink(IEnumerable<Vector2> pts, Rect r) { var p = pts.Select(q => new Vector2(r.x + q.x * r.width, r.y + q.y * r.height)).ToArray(); if (p.Length > 1) Line(0.42f * U, p); }
        Line(0.22f * U, new(Sig.x, Sig.yMax), new(Sig.xMax, Sig.yMax));
        foreach (var s in strokes) Ink(s.p, Sig);
        for (int i = 0; i < doc.witnesses; i++)
        {
            var w = Wit(i); float p = doc.witnessP[i];
            Line(0.22f * U, new(w.x, w.yMax), new(w.xMax, w.yMax));
            if (p <= 0) continue;
            var pts = Scribble(11 + i * 7, 46); int n = Mathf.Max(2, (int)(pts.Count * Mathf.Min(1, p)));
            Ink(pts.Take(n), w);
            if (p >= 1) continue;
            // A stranger's hand coming in from the edge, holding the pen at the point it writes.
            var at = new Vector2(w.x + pts[n - 1].x * w.width, w.y + pts[n - 1].y * w.height); float a = i == 0 ? -0.5f : 0.35f, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            IEnumerable<Vector2> Put(IEnumerable<Vector2> shape) => shape.Select(q => at + new Vector2(q.x * ca - q.y * sa, q.x * sa + q.y * ca));
            Fill(Tuning.Dark, Put(Rect(4 * U, -2.6f * U, 60 * U, 5.4f * U)));
            Fill(Tuning.Light, Put(Rect(3 * U, -2.4f * U, 2.4f * U, 5 * U)));
            Fill(Tuning.Warm, Put(Oval(1.6f * U, 0.4f * U, 3 * U, 2.2f * U)));
            Line(0.7f * U, Put(new Vector2[] { new(0, 0), new(-3.2f * U, 0.6f * U) }).ToArray());
        }
    }

    // A made-up handwriting line in box units (0..1): loops riding along a baseline.
    static List<Vector2> Scribble(int seed, int n)
    {
        long s = seed; float Rnd() => (s = s * 16807 % 2147483647) / 2147483647f;
        int loops = 6 + (int)(Rnd() * 3); float amp = 0.28f + Rnd() * 0.12f, phase = Rnd() * 6;
        return Enumerable.Range(0, n).Select(i =>
        {
            float t = i / (n - 1f), a = t * loops * Mathf.PI * 2 + phase;
            return new Vector2(0.04f + t * 0.86f + Mathf.Cos(a) * 0.035f, 0.62f - Mathf.Sin(a) * amp * (0.6f + 0.4f * Mathf.Sin(t * 9 + seed)) - (t < 0.12f ? (0.12f - t) * 2.2f : 0));
        }).ToList();
    }
}
