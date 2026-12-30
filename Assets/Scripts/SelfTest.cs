// Plays the whole game by itself, faster than real time:
//   Strangers.exe -batchmode -selftest            checks the rules, then plays every chapter and both endings
//   ... -part <1 to 4>                          only that chapter (several can run at the same time)
//   ... -real                                   half a minute at normal speed, with sound (silent) and a pretend keyboard and mouse
//   ... -shots <folder>                           also saves pictures (needs a graphics card, so no -nographics)
// Leaves with 0 if all went well, 1 if not. The player's save is never touched.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

public class SelfTest : MonoBehaviour
{
    static readonly string[] Wander = { "note", "hooks", "photo", "mirror", "door", "bed", "door" }, First = { "spot_bed", "bench", "chair", "bed", "spot_window", "spot_door" };
    Game g; int turn, pick; string shots; bool failed;

    IEnumerator Start()
    {
        g = GetComponent<Game>(); g.enabled = false;
        Application.logMessageReceived += (text, stack, type) => { if (type is LogType.Exception or LogType.Error or LogType.Assert) { failed = true; Console.WriteLine("ERROR " + text + "\n" + stack); } };
        var args = Environment.GetCommandLineArgs(); int at = Array.IndexOf(args, "-shots");
        if (at >= 0) { shots = args[at + 1]; Directory.CreateDirectory(shots); }
        yield return null;
        if (args.Contains("-real")) { yield return Real(); Console.WriteLine(failed ? "SELFTEST FAILED" : "SELFTEST OK"); Application.Quit(failed ? 1 : 0); yield break; }
        at = Array.IndexOf(args, "-part"); int part = at >= 0 ? int.Parse(args[at + 1]) : 0;
        if (part <= 1) { Rules(); yield return Menus(); }
        for (int n = Mathf.Max(1, part); n <= (part > 0 ? part : Game.Last); n++) yield return Play(n, 0);
        var f = g.save.facts;
        if (part <= 1) { Check(f.ch1.notes.Count == 3, "three notes"); Check(f.ch1.signature.Count > 0, "the signature is kept"); }
        if (part is 0 or 2) { Check(f.ch2.hummedAlong && f.ch2.lastSpoon && f.ch2.morningHum && f.ch2.brushed, "chapter 2 is remembered"); Speed(); }
        if (part is 0 or 4)
        {
            Check(g.flow.State == "ending", "the story ends"); Check(f.ch4.promise == "keep", "ending A");
            if (shots != null) yield return Shoot("4-end");
            yield return Play(4, 1, "choice");
            Check(g.save.facts.ch4.promise == "take_back" && g.save.facts.ch4.hummedAlong, "ending B");
        }
        // Every section can also be started by itself.
        for (int n = Mathf.Max(1, part); n <= (part > 0 ? part : Game.Last); n++)
        {
            g.Jump(n);
            foreach (var s in g.chapter.sections) { g.Jump(n, s); for (int i = 0; i < 120; i++) { Bot(); g.chapter.Update(1 / 60f); g.input.EndStep(); } g.Draw(); yield return null; }
        }
        Console.WriteLine(failed ? "SELFTEST FAILED" : "SELFTEST OK");
        Application.Quit(failed ? 1 : 0);
    }

    void Check(bool ok, string what) { Console.WriteLine((ok ? "ok   " : "FAIL ") + what); failed |= !ok; }

    // One chapter to its end, as the player would. pick: which of her two lines she says.
    IEnumerator Play(int n, int choice, string from = null)
    {
        pick = choice; turn = 0;
        g.Jump(n, from);
        var ch = g.chapter; string section = null; float t = 0, seen = 0, quiet = 0; Line said = null; int shot = 0;
        Check(ch.number == n && g.flow.State == "chapter", $"chapter {n} starts");
        var ink = new Story(Resources.Load<TextAsset>("Ink/chapter-" + n).text);
        foreach (var k in ink.Names.Where(k => k.StartsWith("quiet_"))) if (!ch.sections.Contains(k[6..])) Check(false, k + " belongs to no scene");
        for (; t < 1500 && g.flow.State == "chapter"; t += 1 / 60f)
        {
            Bot();
            ch.Update(1 / 60f); g.input.EndStep();
            Sane(ch);
            if (g.ui.Line != said && (said = g.ui.Line) != null) Console.WriteLine($"{t,8:0.0} {(ch.speaking == null ? "thinks" : said.who)}: {said.text}");
            if (ch.IsQuiet && ch.section == section) quiet += 1 / 60f; else { if (quiet > 6) Console.WriteLine($"     quiet {quiet:0.0} s in {n} {section}, until {t:0} s"); quiet = 0; }
            if (ch.section != section) { section = ch.section; seen = 0; shot = 0; Console.WriteLine($"     {n} {section} at {t:0} s"); }
            seen += 1 / 60f;
            if (shots != null && shot < 5 && seen > new[] { 3f, 8, 16, 30, 50 }[shot]) { shot++; yield return Shoot($"{n}{(choice > 0 ? "b" : "")}-{Array.IndexOf(ch.sections, section)}-{section}-{shot}"); }
            if ((int)(t * 60) % 600 == 0) yield return null;
        }
        Check(g.flow.State != "chapter", $"chapter {n} ends ({t:0} s)");
    }
    void Sane(Stage ch)
    {
        var e = ch.Eye();
        if (failed || !(float.IsNaN(e.x + e.y + e.z + ch.yaw + ch.pitch + ch.drift) || e.y < 0.2f || e.y > 1.9f || Mathf.Abs(e.x) > 11 || Mathf.Abs(e.z) > 2.6f)) return;
        Check(false, $"her eyes are somewhere impossible: {e} in {ch.section}");
    }

    // The same steps as the browser game's test player.
    void Bot()
    {
        var ch = g.chapter; var i = g.input; var hint = ch.hintText ?? ""; var c = ch.control;
        i.forced.Clear();
        if (ch.choices != null) { g.ui.Pick(pick); return; }
        if (ch.speaking != null) return;
        if (hint.ToLower().Contains("hold <kbd>e") || hint.Contains("hand free")) i.forced.Add("use");
        if (c.hum) i.forced.Add("hum");
        if (c.walk)
        {
            if (ch.goal != null || ch.events.Count > 0) return;
            string id = First.Concat(c.targets).First(x => c.targets.Contains(x));
            if (ch.section == "wander") { id = Wander[turn++ % Wander.Length]; if (!c.targets.Contains(id)) return; }
            var t = ch.targets.First(x => x.id == id);
            if (ch.Near(t)) ch.Fire(t); else ch.GoTo(t.walk, id);
        }
        else if (c.use && c.targets.Count > 0) ch.events.Add(c.targets.First());
    }

    // The picture with everything on it: the panel is drawn over the print.
    RenderTexture seen;
    IEnumerator Shoot(string name)
    {
        seen ??= new RenderTexture(1920, 1080, 24); g.panel.targetTexture = seen; g.panel.clearColor = false;
        for (int i = 0; i < 3; i++) { g.Draw(); yield return null; }       // the panel lays itself out
        var screen = GetComponent<Camera>(); screen.targetTexture = seen; screen.Render(); screen.targetTexture = null;
        g.ui.root.MarkDirtyRepaint();
        yield return new WaitForEndOfFrame();
        yield return null;
        var tex = Read(seen);
        File.WriteAllBytes(Path.Combine(shots, name + ".png"), tex.EncodeToPNG());
        Destroy(tex);
    }
    static Texture2D Read(RenderTexture rt, int size = 0)
    {
        var was = RenderTexture.active; RenderTexture.active = rt;
        var tex = new Texture2D(size > 0 ? size : rt.width, size > 0 ? size : rt.height, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0); tex.Apply();
        RenderTexture.active = was;
        return tex;
    }
    IEnumerator Menus()
    {
        void Shown(string text) => Check(g.ui.root.Query<TextElement>().ToList().Any(l => l.text.Contains(text)), "a screen says: " + text);
        Shown("Begin"); if (shots != null) yield return Shoot("0-title");
        g.flow.Send("begin"); Shown("Before you begin"); if (shots != null) yield return Shoot("0-note");
        g.flow.Send("continue"); Shown("The paper"); if (shots != null) yield return Shoot("0-between");
        g.flow.Send("continue"); g.flow.Send("pause"); Shown("Resume"); if (shots != null) yield return Shoot("0-pause");
        g.flow.Send("quit"); Check(g.flow.State == "title", "back to the title");
    }
    IEnumerator Real()
    {
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; Application.runInBackground = true;
        var kb = InputSystem.AddDevice<Keyboard>(); var mouse = InputSystem.AddDevice<Mouse>(); g.enabled = true;
        void Keys(params Key[] k) => InputSystem.QueueStateEvent(kb, new KeyboardState(k));
        IEnumerator For(float secs, Func<bool> done = null) { for (float t = 0; t < secs && !(done?.Invoke() ?? false); t += Time.unscaledDeltaTime) yield return null; }
        // Walking and looking.
        g.Jump(1, "notes");
        yield return For(12, () => g.chapter.control.walk || (Tap(Keys) && false));
        Keys(); yield return For(0.2f);
        Check(g.chapter.control.walk, "E moves her words on");
        var ch = g.chapter; var p = ch.her.Pos; float yaw = ch.yaw;
        Keys(Key.W); yield return For(1); Keys(); yield return For(0.2f);
        Check(Vector2.Distance(p, ch.her.Pos) > 0.3f, "W walks");
        for (int i = 0; i < 20; i++) { InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(20, 0) }); yield return null; }
        yield return For(0.2f); Check(Mathf.Abs(ch.yaw - yaw) > 0.3f, "the mouse looks around");
        Keys(Key.Escape); yield return For(0.3f); Keys(); yield return For(0.2f); Check(g.flow.State == "paused", "Esc pauses");
        yield return For(0.3f); Keys(Key.Escape); yield return For(0.2f); Keys(); yield return For(0.2f); Check(g.flow.State == "chapter", "Esc goes on");
        // Voices, the room, and humming together.
        yield return For(8, () => g.sound.Heard("music")); Check(g.sound.Heard("music"), "the music");
        g.Jump(2, "hair");
        yield return For(2, () => g.sound.Heard("voice")); Check(g.sound.Heard("voice"), "his voice"); Check(g.sound.Heard("room"), "the room");
        yield return For(12, () => g.sound.Heard("son hums")); Check(g.sound.Heard("son hums"), "he hums"); yield return For(4, () => !g.sound.Heard("music")); Check(!g.sound.Heard("music"), "the music stops for his song");
        Check(!g.sound.Heard("her hums"), "she is quiet until H is held"); Keys(Key.H); yield return For(0.6f); Check(g.sound.Heard("her hums"), "she hums along"); Keys(); yield return For(0.8f); Check(!g.sound.Heard("her hums"), "she stops");
        g.Jump(3); yield return For(6); Check(g.sound.Heard("music"), "the music comes back");
    }
    float tapped; bool Tap(Action<Key[]> keys) { if (Time.unscaledTime - tapped > 0.4f) { tapped = Time.unscaledTime; keys(new[] { Key.E }); } else if (Time.unscaledTime - tapped > 0.2f) keys(new Key[0]); return true; }

    // How long one picture takes, waiting for the graphics card each time.
    void Speed()
    {
        g.Jump(2, "table"); var rt = new RenderTexture(1920, 1080, 0); var screen = GetComponent<Camera>(); var ms = new List<double>();
        for (int i = 0; i < 200; i++)
        {
            var w = System.Diagnostics.Stopwatch.StartNew();
            g.chapter.Update(1 / 60f); g.input.EndStep(); g.Draw();
            screen.targetTexture = rt; screen.Render(); screen.targetTexture = null;
            Destroy(Read(rt, 1));
            if (i > 20) ms.Add(w.Elapsed.TotalMilliseconds);
        }
        ms.Sort();
        Console.WriteLine($"     one picture: {ms[ms.Count / 2]:0.0} ms, slowest in twenty {ms[ms.Count * 95 / 100]:0.0} ms, at {Screen.width}x{Screen.height} on {SystemInfo.graphicsDeviceName}");
    }

    void Rules()
    {
        Check(Drift.Compute(0.45f, 0.85f, 0.5f, 0, 0) is > 0.649f and < 0.651f && Drift.Compute(0.9f, 0.9f, 0, 0.5f, 0) == 1, "drift");
        Check(Letters.DropChance(0.4f) == 0 && Letters.DropChance(2) == Tuning.DropMax && Letters.Numbers("Mother").SequenceEqual(Letters.Numbers("Mother")), "missing letters");
        Check(Walker.StopAtRug(7.3f, 7.6f, 0.6f, out bool halted) < 7.43f && halted && Walker.StopAtRug(7.3f, 7.6f, 0.1f, out _) == 7.6f, "the rug is a hole only when the print has drifted");
        foreach (var era in new[] { "early", "late", "front" })
        {
            var solids = Spots.Solids(era);
            Check(solids.Count > 5, $"{era}: furniture to walk around");
            if (era == "front") continue;
            foreach (var to in Spots.Notes.Values.Select(n => n.walk).Append(Spots.AtBag))
            {
                Vector2 p = Spots.ByChair; var way = PathFinder.Find(p, to, solids, Tuning.Radius + 0.02f);
                for (int i = 0; i < 4000 && way.Count > 0; i++) { var d = way[0] - p; if (d.magnitude < 0.04f) { way.RemoveAt(0); continue; } var s = d.normalized * Mathf.Min(0.016f, d.magnitude); p = Walker.Slide(p.x, p.y, s.x, s.y, solids, Tuning.Radius); }
                Check(way.Count == 0, $"{era}: she can walk to {to}");
            }
        }
        foreach (var lost in new[] { 0, 0.35f, 0.6f })
        {
            var d = Sound.Tune(lost); int w = 24000 * 3; float least = Enumerable.Range(0, d.Length / w).Min(i => Mathf.Sqrt(d.Skip(i * w).Take(w).Sum(x => x * x) / w)), peak = d.Max(x => Mathf.Abs(x));
            Check(least > 0.008f && peak < 0.6f, $"music with {lost:0%} lost never goes quiet (quietest 3 s {least:0.000}, loudest {peak:0.00})");
        }
        var f = new Flow(); Check(!f.Send("pause") && f.Send("loaded") && f.Send("begin") && f.State == "note", "the order of the screens");
        var save = Save.Parse("{\"chapter\":9,\"settings\":{\"volume\":5,\"textScale\":7}}"); Check(save.chapter == 4 && save.settings.volume == 1 && save.settings.textScale == 1, "a broken save is mended");
        for (int n = 1; n <= Game.Last; n++) { var s = new Story(Resources.Load<TextAsset>("Ink/chapter-" + n).text); foreach (var k in s.Names) foreach (var (line, i) in s.Knot(k).Select((x, i) => (x, i))) if (Resources.Load<AudioClip>($"Voice/{k}-{i}") == null && !k.StartsWith("doc_")) Console.WriteLine($"     no voice for {k}-{i}: {line.text}"); }
    }
}
