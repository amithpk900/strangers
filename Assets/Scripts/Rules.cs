// The rules of the game, with no drawing in them: drift, what she can see, missing letters,
// walking, finding a way, the order of the screens, the story text and the save.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using static M;

public static class Drift
{
    public static float Compute(float start, float end, float dusk, float spike, float humDip) => Clamp01(start + (end - start) * Clamp01(dusk) + spike - humDip);
    // A cough jolt fades back to zero.
    public static float Decay(float spike, float dt) => spike <= 0 ? 0 : Max(0, spike - Tuning.CoughSpike / Tuning.CoughDecay * dt);
    // A white thing on a white cloth: only its outline shows it, and that fades as drift rises.
    public static float SameInk(float drift) => Clamp01(1 - (drift - Tuning.SameInkFadeStart) / (Tuning.SameInkFadeEnd - Tuning.SameInkFadeStart));
    public static float KeyAlpha(float drift) => Clamp01(1 - 0.86f * drift);
}

// Words go missing: as drift rises, letters drop out like missing ink. The same letters always go first.
public static class Letters
{
    public static float DropChance(float drift) => Min(Tuning.DropMax, Clamp01((drift - Tuning.DropStart) * Tuning.DropScale));
    public static float[] Numbers(string text)
    {
        unchecked
        {
            uint a = 2166136261;
            foreach (char c in text) a = (a ^ c) * 16777619;
            return text.Select(_ => { a += 0x6d2b79f5; uint t = a; t = (t ^ (t >> 15)) * (t | 1); t ^= t + (t ^ (t >> 7)) * (t | 61); return (t ^ (t >> 14)) / 4294967296f; }).ToArray();
        }
    }
    public static bool Gone(char c, float number, float chance) => (c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z') && number < chance;
}

[Serializable] public class Solid { public float x0, x1, z0, z1; }

// Her body in the house: bumping into things, and stopping at the rug.
public static class Walker
{
    public const float RugX0 = 7.6f, RugX1 = 9.6f, RugMargin = 0.18f;

    public static bool Free(float x, float z, List<Solid> solids, float r) => !solids.Exists(s => x > s.x0 - r && x < s.x1 + r && z > s.z0 - r && z < s.z1 + r);

    // Move, sliding along solids. Getting up from a chair or a bed she starts inside its edge,
    // so she may move there as long as she is on her way out.
    public static Vector2 Slide(float x, float z, float dx, float dz, List<Solid> solids, float r)
    {
        float Depth(Solid s, float px, float pz) => Max(0, Min(Min(px - s.x0 + r, s.x1 + r - px), Min(pz - s.z0 + r, s.z1 + r - pz)));
        bool Ok(float nx, float nz) { foreach (var s in solids) { float d = Depth(s, nx, nz); if (d > 0 && d >= Depth(s, x, z)) return false; } return true; }
        int n = Mathf.Max(1, Mathf.CeilToInt(Dist(dx, dz) / 0.05f));   // small steps, so a slow frame can't carry her through a wall
        for (int i = 0; i < n; i++) { if (Ok(x + dx / n, z)) x += dx / n; if (Ok(x, z + dz / n)) z += dz / n; }
        return new(x, z);
    }

    // Above the drift where the rug reads as a hole, she stops at its edge.
    public static float StopAtRug(float from, float to, float drift, out bool halted)
    {
        halted = false;
        if (drift <= Tuning.Hole) return to;
        if (to > from && from + RugMargin <= RugX0 + 0.001f && to + RugMargin > RugX0) { halted = true; return RugX0 - RugMargin; }
        if (to < from && from - RugMargin >= RugX1 - 0.001f && to - RugMargin < RugX1) { halted = true; return RugX1 + RugMargin; }
        return to;
    }
}

// Finds a way across the house on foot, around the furniture.
public static class PathFinder
{
    const float S = 0.1f;   // the size of one square of the search grid
    static bool Clear(Vector2 a, Vector2 b, List<Solid> solids, float r)
    {
        int n = Mathf.CeilToInt(Vector2.Distance(a, b) / 0.05f);
        for (int i = 1; i < n; i++) { var p = Vector2.LerpUnclamped(a, b, (float)i / n); if (!Walker.Free(p.x, p.y, solids, r)) return false; }
        return true;
    }

    // The corners to walk through, ending at `to`. The two ends may be close to furniture; everything between keeps clear of it.
    public static List<Vector2> Find(Vector2 from, Vector2 to, List<Solid> solids, float r = 0.18f)
    {
        var straight = new List<Vector2> { to };
        if (Clear(from, to, solids, r)) return straight;
        (int, int) G(Vector2 p) => (Mathf.RoundToInt(p.x / S), Mathf.RoundToInt(p.y / S));
        var start = G(from); var end = G(to);
        bool Ok(int i, int j) => Mathf.Abs(i) < 120 && Mathf.Abs(j) < 40 && (Walker.Free(i * S, j * S, solids, r) || Dist(i - end.Item1, j - end.Item2) * S < 0.45f || Dist(i - start.Item1, j - start.Item2) * S < 0.45f);
        var open = new List<((int, int) at, float g, float f)> { (start, 0, 0) };
        var best = new Dictionary<(int, int), float> { [start] = 0 }; var back = new Dictionary<(int, int), (int, int)>();
        while (open.Count > 0)
        {
            int k = 0;
            for (int n = 1; n < open.Count; n++) if (open[n].f < open[k].f) k = n;
            var c = open[k]; open.RemoveAt(k);
            if (c.at == end)
            {
                var way = new List<Vector2> { to };
                for (var p = end; back.TryGetValue(p, out p);) way.Insert(0, new(p.Item1 * S, p.Item2 * S));
                // Pull the string tight.
                var res = new List<Vector2>(); var at = from;
                for (int n = 0; n < way.Count;) { int m = way.Count - 1; while (m > n && !Clear(at, way[m], solids, r)) m--; res.Add(way[m]); at = way[m]; n = m + 1; }
                return res;
            }
            for (int di = -1; di <= 1; di++) for (int dj = -1; dj <= 1; dj++)
            {
                if (di == 0 && dj == 0) continue;
                var to2 = (c.at.Item1 + di, c.at.Item2 + dj);
                if (!Ok(to2.Item1, to2.Item2)) continue;
                float g = c.g + Dist(di, dj) + (Walker.Free(to2.Item1 * S, to2.Item2 * S, solids, r) ? 0 : 6);
                if (best.TryGetValue(to2, out float old) && g >= old) continue;
                best[to2] = g; back[to2] = c.at;
                open.Add((to2, g, g + Dist(to2.Item1 - end.Item1, to2.Item2 - end.Item2)));
            }
        }
        return straight;
    }
}

// The one place that decides which screen the game is on. Anything not in the table is refused.
public class Flow
{
    static readonly (string from, string ev, string to)[] Table =
    {
        ("boot", "loaded", "title"), ("title", "begin", "note"), ("title", "carryOn", "between"), ("note", "continue", "between"), ("between", "continue", "chapter"),
        ("chapter", "pause", "paused"), ("paused", "resume", "chapter"), ("paused", "quit", "title"), ("chapter", "chapterDone", "between"), ("chapter", "storyDone", "ending"),
        ("ending", "replay", "note"), ("ending", "toTitle", "title"),
    };
    public string State { get; private set; } = "boot";
    public Action<string, string> OnEnter, OnExit;   // (to, from), (from, to)
    public bool Send(string ev)
    {
        foreach (var (from, e, to) in Table)
        {
            if (from != State || e != ev) continue;
            OnExit?.Invoke(from, to);
            State = to;
            OnEnter?.Invoke(to, from);
            return true;
        }
        return false;
    }
}

public class Line { public string who, text; }

// The story text of one chapter: knots of lines, each tagged with who says it.
public class Story
{
    readonly Dictionary<string, List<Line>> knots = new();
    public IEnumerable<string> Names => knots.Keys;
    public Story(string source)
    {
        List<Line> cur = null;
        foreach (var raw in source.Split('\n'))
        {
            var s = raw.Trim();
            if (s == "" || s.StartsWith("//") || s.StartsWith("->")) continue;
            if (s.StartsWith("===")) { knots[s.Trim('=', ' ')] = cur = new(); continue; }
            int at = s.LastIndexOf('#');
            cur.Add(new Line { text = s[..at].Trim(), who = s[(at + 1)..].Trim() });
        }
    }
    public bool Has(string name) => knots.ContainsKey(name);
    public List<Line> Knot(string name) => knots.TryGetValue(name, out var k) ? k : throw new Exception("no knot called " + name);
}

[Serializable] public class Settings { public bool fullWords, reduceMotion, voices = true; public float textScale = 1, volume = 0.8f; }
[Serializable] public class Stroke { public List<Vector2> p = new(); }
[Serializable] public class Facts1 { public List<Stroke> signature = new(); public List<string> notes = new(); }
[Serializable] public class Facts2 { public bool brushed, buttonsHerself, stood, morningHum, ateHerself, hummedAlong, lastSpoon; public float morningHumShare, humShare; }
[Serializable] public class Facts4 { public string promise = ""; public bool hummedAlong; }
[Serializable] public class Facts { public Facts1 ch1 = new(); public Facts2 ch2 = new(); public Facts4 ch4 = new(); }

[Serializable]
public class Save
{
    public int chapter = 1;              // the next chapter to play
    public Facts facts = new();
    public Settings settings = new();

    static string File_ => Path.Combine(Application.persistentDataPath, "save.json");
    public static bool Off;              // tests must not touch the player's save
    public static Save Load()
    {
        try { if (!Off && File.Exists(File_)) return Parse(File.ReadAllText(File_)); } catch (Exception e) { Debug.LogWarning("The save could not be read: " + e.Message); }
        return new Save();
    }
    public static Save Parse(string json)
    {
        var s = JsonUtility.FromJson<Save>(json) ?? new Save();
        s.chapter = Mathf.Clamp(s.chapter, 1, 4);
        s.settings.volume = Clamp01(s.settings.volume);
        if (s.settings.textScale is not (1f or 1.25f or 1.5f)) s.settings.textScale = 1;
        return s;
    }
    public void Write()
    {
        if (Off) return;
        // Written beside the old one first, so a crash can't leave half a save.
        try { File.WriteAllText(File_ + ".new", JsonUtility.ToJson(this)); File.Copy(File_ + ".new", File_, true); File.Delete(File_ + ".new"); }
        catch (Exception e) { Debug.LogWarning("The game could not be saved: " + e.Message); }
    }
    // Starting a chapter again clears only what that chapter remembered.
    public void Clear(int n) { if (n == 1) facts.ch1 = new(); if (n == 2) facts.ch2 = new(); if (n == 4) facts.ch4 = new(); }
    public void Keep(Facts f, int n) { if (n == 1) facts.ch1 = f.ch1; if (n == 2) facts.ch2 = f.ch2; if (n == 4) facts.ch4 = f.ch4; }
}
