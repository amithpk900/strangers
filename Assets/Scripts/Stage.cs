// The stage every chapter is played on, seen through her eyes.
//
// A chapter is a script of small steps. Each step waits for something (time, a line, the player)
// and moves on. The stage runs the script, moves her and her son, follows hands and eyes, keeps
// the drift, and draws. Each chapter fills in its house, its scenes, where everyone starts
// (PlaceFor), its clock and drift, and which things are about.
//
// No fail states: every path reaches the end, and waiting is always allowed.
// For comfort the camera never tilts, bobs or shakes, and scripts turn her head at most once.
//
// Places are in the house's own numbers: x along the rooms, y up, z toward the front wall,
// right-handed. The World root mirrors them into Unity's.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static M;

public class Target { public string id, label; public Func<Vector3> at; public Vector2 walk; public float range = 1.5f, size = 0.3f; public Vector3 At { set => at = () => value; } }
public class Control { public bool walk, use, hum; public HashSet<string> targets = new(); }
public class Parts { public InkRenderer ink; public Body her, son, doctor; public Sound sound; public Story story; public Ui ui; public GameInput input; public Save save; public Action<Facts> onDone; }

// Something she waits for the player to choose.
public class Picked { public string id; public Tick tick; }

public abstract class Stage
{
    protected const string WalkKeys = "<kbd>W</kbd><kbd>A</kbd><kbd>S</kbd><kbd>D</kbd>", LookHint = "Look around: move the mouse, or use the arrow keys";
    protected static string HoldTo(string what) => $"Hold <kbd>E</kbd> or the mouse button {what}";

    public int number;
    public string[] sections;
    protected Dictionary<string, Func<IEnumerator>> scenes;

    public readonly Body her, son, doctor;
    protected readonly InkRenderer ink; protected readonly Sound sound; protected readonly Story story; protected readonly Ui ui; protected readonly GameInput input; protected readonly Save save;
    protected PaperCard Card => ui.paper;
    protected Settings Settings => save.settings;
    readonly Action<Facts> onDone;
    readonly Transform set;                    // everything this chapter put in the house
    readonly List<Solid> solids;
    readonly Mesh chestDay, chestNight; readonly MeshRenderer chest;
    static readonly Dictionary<string, Mesh> models = new();
    readonly Dictionary<string, MeshRenderer> things = new();
    List<MeshRenderer> seen = new();

    public string section; public float elapsed, spike, humDip, drift, looked;
    public List<string> events = new(); string pendingUse; public List<Vector2> goal;
    public Control control = new(); public List<Target> targets = new();
    public Line speaking; public bool advance, needRelease, humming, finished, frozenLook;
    public string hintText; protected float hintTimer; float barkUntil, halted, quiet; readonly Dictionary<string, int> thought = new();
    public float fade, fadeTarget, fadeRate, night, nightTarget, dip;
    public Facts facts; public (string id, string text)[] choices; protected string picked;
    protected readonly HashSet<string> once = new();
    protected readonly Dictionary<string, Func<Reach>> reach = new();
    public readonly Dictionary<string, string> held = new();
    Func<Vector3> sonLooks;
    class Attention { public Func<Vector3> target; public float t; }
    Attention attending; float still = 1, nudge;
    public float yaw, pitch;
    protected string spoonOn = "none"; public string bag = "none"; protected bool herSpoonFull, bowlEmpty;
    protected Vector3? noteAnchor;
    protected Transform glass;                 // the mirror near her, if any
    protected class Wearing { public string clothes = "day", hair = "bun"; public int buttons = 5; public string mitts = ""; public bool tube; }
    protected Wearing wears = new();
    class Song { public float start, end, total, hummed; }
    Song song;
    readonly Stack<IEnumerator> runner = new(); Tick cur;
    Target aimed;

    protected Stage(Parts p, string era, List<string> notes)
    {
        ink = p.ink; her = p.her; son = p.son; doctor = p.doctor; sound = p.sound; story = p.story; ui = p.ui; input = p.input; save = p.save; onDone = p.onDone;
        solids = Spots.Solids(era);
        set = new GameObject("Chapter").transform; set.SetParent(Body.World, false);
        if (models.Count == 0) foreach (var f in Resources.Load<GameObject>("Models/house").GetComponentsInChildren<MeshFilter>()) models[f.name] = f.sharedMesh;
        Shapes.Show("house", models["house_" + era], ink.solid, set);
        foreach (var (name, mesh) in models.Select(m => (m.Key, m.Value)).Where(m => m.Key.StartsWith($"picture_{era}_"))) Shapes.Show(name, mesh, ink.Picture(name.Split('_')[^1]), set);
        foreach (var id in notes) { var r = Shapes.Show("note " + id, models["note"], ink.solid, set); r.transform.localPosition = Spots.Notes[id].at; r.transform.localRotation = RY(Spots.Notes[id].ry); }
        // Her head is not drawn when she looks down at herself: this closes her collar.
        chestDay = Shapes.Ball(3); chestNight = Shapes.Ball(2);
        chest = Shapes.Show("collar", chestDay, ink.solid, set); chest.transform.localScale = V(0.156f, 0.06f, 0.17f);
        doctor.Visible = false;
        her.onStep = () => sound.Step(true); son.onStep = () => sound.Step(false);
    }
    protected Transform AddGlass(Vector3 at, float ry, float k = 1) => ink.AddGlass(at, ry, set, k);
    protected Blanket MakeBlanket(Bed bed) => new(ink.solid, bed, set);
    protected Curtains MakeCurtains() => new(ink.solid, Spots.Window, set);

    public void Release() { Quiet(); ink.ForgetGlasses(); set.gameObject.SetActive(false); UnityEngine.Object.Destroy(set.gameObject); }
    void Quiet() { sound.StopAll(); ui.HushCard(); Hint(null); Card.Hide(); ui.HideChoices(); }

    public void Start(string from = null)
    {
        Quiet();
        section = from ?? sections[0]; elapsed = spike = humDip = halted = barkUntil = hintTimer = night = nightTarget = dip = 0; events.Clear(); pendingUse = null; goal = null; control = new(); advance = needRelease = humming = finished = frozenLook = false;
        speaking = null; song = null; once.Clear(); thought.Clear(); quiet = 0; fade = 1; fadeTarget = 0; fadeRate = 0.45f; facts = new(); choices = null; reach.Clear(); held.Clear(); sonLooks = null; attending = null; yaw = 0; pitch = -0.1f; spoonOn = bag = "none"; noteAnchor = null; aimed = null;
        her.Reset(); son.Reset();
        her.speed = Tuning.Walk; son.speed = Tuning.SonWalk;
        ResetChapter(); PlaceFor();
        her.Update(0); son.Update(0); ChapterUpdate(0);
        yaw = her.yaw;
        drift = DriftNow();
        runner.Clear(); runner.Push(Run(section));
        Next();
    }

    // What each chapter fills in.
    protected virtual void ResetChapter() { }
    protected abstract void PlaceFor();
    protected virtual void UpdateClock(float dt) { }
    protected virtual void ChapterUpdate(float dt) { }
    protected virtual float DriftNow() => 0;
    protected virtual Color PaperColor() => Tuning.Day;
    protected virtual void ShowThings() { }
    protected virtual void OnHalt() { }
    protected virtual float MirrorSplit() => 0;
    protected virtual Vector3? SpeakerPoint(string who) => null;
    // Is this section at or after `name`?
    protected bool From(string name) => Array.IndexOf(sections, section) >= Array.IndexOf(sections, name);

    // ---------- The script ----------

    IEnumerator Run(string from)
    {
        for (int i = Mathf.Max(0, Array.IndexOf(sections, from)); i < sections.Length; i++) { section = sections[i]; yield return scenes[section](); }
        finished = true;
        onDone(facts);
    }
    void Next()
    {
        cur = null;
        while (runner.Count > 0)
        {
            var top = runner.Peek();
            if (!top.MoveNext()) { if (runner.Count > 0 && runner.Peek() == top) runner.Pop(); continue; }
            if (top.Current is IEnumerator inner) { runner.Push(inner); continue; }
            cur = (Tick)top.Current;
            return;
        }
    }

    protected IEnumerator Say(string knot)
    {
        var lines = story.Knot(knot);
        // A thought she is in the middle of is finished first, unless the player asked for this by walking up to something.
        if (!control.walk && !Card.Visible) yield return Until(() => elapsed >= barkUntil);
        for (int i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            speaking = line; ui.Say(line);
            her.talking = line.who == "her"; son.talking = line.who == "son";
            float voice = Speak($"{knot}-{i}", line.who), secs = Max(voice > 0 ? voice + 0.3f : 0, Ui.LineSeconds(line.text) * (line.who == "note" ? 1.4f : 1)), t = 0;
            advance = false;
            yield return Each(dt => { t += dt; if (voice > 0 && t > voice) her.talking = son.talking = false; return t >= secs || (advance && t > 0.3f); });
            sound.Hush();
            advance = false; her.talking = son.talking = false;
        }
        speaking = null; ui.HushCard();
        yield return Wait(0.2f);
    }
    // The voice for a line. Where letters are missing from the words, it is muffled too.
    protected float Speak(string id, string who) => !Settings.voices ? 0 : sound.Speak(id, Ui.Drops(who) && !Settings.fullWords ? Letters.DropChance(drift) / Tuning.DropMax : 0);

    // A paper from the story: the first line is its heading, the rest are its lines.
    protected Doc MakeDoc(string knot, string kind) { var l = story.Knot(knot).Select(x => x.text).ToList(); return new Doc { kind = kind, heading = l[0], lines = l.Skip(1).ToList() }; }

    // A line that shows without stopping the script.
    protected void Bark(string knot, int i = 0) { var l = story.Knot(knot)[i]; ui.Say(l); barkUntil = elapsed + Max(Speak($"{knot}-{i}", l.who) + 0.3f, Ui.LineSeconds(l.text)); }

    // When nothing has been said for a while she thinks the next line of "quiet_<section>", each only once.
    void Think(float dt)
    {
        quiet = !IsQuiet ? Min(quiet, 0) : fade < 0.5f && night < 0.5f ? quiet + dt : quiet;
        string knot = "quiet_" + section; int i = thought.GetValueOrDefault(knot);
        if (quiet < Tuning.QuietSeconds || !story.Has(knot) || i >= story.Knot(knot).Count) return;
        Bark(knot, i); thought[knot] = i + 1; quiet = Tuning.QuietSeconds - Tuning.BetweenThoughts;
    }

    protected void Hint(string text) => hintText = text;

    protected Picked NextEvent(params string[] ids)
    {
        var p = new Picked();
        p.tick = _ => { int i = events.FindIndex(e => ids.Contains(e)); if (i < 0) return false; p.id = events[i]; events.RemoveAt(i); return true; };
        return p;
    }
    protected void SetControl(bool walking, bool use, IEnumerable<string> ids = null, bool hum = false)
    {
        control = new Control { walk = walking, use = use, hum = hum, targets = new(ids ?? new string[0]) };
        events.RemoveAll(e => !control.targets.Contains(e) && e != "halt");
        if (!walking) { goal = null; pendingUse = null; her.driven = null; } else her.driven = Vector2.zero;
    }

    // Hold E (or the mouse button) to do something. step(progress, held, dt) runs each frame.
    // Letting go only pauses it. With giveUp, that many seconds of not holding ends it (holdDone is false).
    protected bool holdDone;
    protected IEnumerator Hold(float secs, string text, Action<float, bool, float> step = null, float giveUp = 0)
    {
        Hint(text);
        needRelease = true;   // a key still down from the last line doesn't count
        float p = 0, idle = 0; holdDone = true;
        yield return Each(dt =>
        {
            bool h = Holding();
            if (h) { p = Min(1, p + dt / secs); idle = 0; } else idle += dt;
            step?.Invoke(p, h, dt);
            if (p < 1 && giveUp > 0 && idle >= giveUp) { holdDone = false; return true; }
            return p >= 1;
        });
        Hint(null);
    }
    bool Holding() { bool down = input.IsHeld("use"); if (!down) needRelease = false; return down && !needRelease && speaking == null; }

    // Hold to move her into a pose. She rests where she is if the player lets go.
    protected IEnumerator HoldPose(string pose, At? place, float secs, string text, Action<float> onProgress = null)
    {
        HerPose(pose, secs, place);
        if (!Settings.reduceMotion) { her.transRate = 0; yield return Hold(secs, text, (p, h, _) => { her.transRate = h ? 1 : 0; onProgress?.Invoke(p); }); }
        else yield return Hold(1, text);
        her.transRate = 1; onProgress?.Invoke(1);
        yield return Until(() => !her.Moving);
    }
    // Her own body changes pose. With "Reduce motion" the picture goes dark for a moment instead of moving.
    protected void HerPose(string pose, float secs = 0.9f, At? place = null) { if (Settings.reduceMotion) { dip = 1; secs = 0.01f; } her.SetPose(pose, secs, place); }

    // Tell a hand where to go ("herL", "herR", "sonL", "sonR"); with no place, it goes back.
    protected void Hand(string hand) => reach.Remove(hand);
    protected void Hand(string hand, Reach to) => reach[hand] = () => to;
    protected void Hand(string hand, Func<Reach> to) => reach[hand] = to;
    protected void Give(string hand, string thing) { if (thing == null) held.Remove(hand); else held[hand] = thing; }

    // Her eyes are led to something, once. The player's own look always wins.
    public void Look(Func<Vector3> target) => attending = new Attention { target = target };
    protected void Look(Vector3 target) => Look(() => target);
    // Her eyes rest between his face and something else, so she sees both. k: how near the other thing.
    protected void LookBetween(Func<Vector3> point, float k = 0.4f) => Look(() => Vector3.Lerp(son.Point("head"), point(), k));
    protected void LookAtSon() => Look(() => son.Point("head"));
    protected void SonLooks(Func<Vector3> target = null) => sonLooks = target;
    protected void SonLooks(Vector3 target) => sonLooks = () => target;
    protected void SonLooksAtHer() => sonLooks = Eye;
    // Her eyes go back to straight ahead, after looking up or down at something.
    protected void LookLevel() => Look(Eye().Plus(Sin(yaw) * 3, -0.25f, Cos(yaw) * 3));

    // Walk him somewhere, around the furniture.
    protected void SonGo(Vector2 to) => son.WalkTo(PathFinder.Find(son.Pos, to, solids));
    protected IEnumerator SonTo(Vector2 to, float? face = null) { SonGo(to); yield return Until(() => son.Arrived); if (face is float f) { son.TurnTo(f); yield return Wait(0.35f); } }
    protected IEnumerator SonToFacing(Vector2 to, Vector2 point) { SonGo(to); yield return Until(() => son.Arrived); son.TurnToward(point); yield return Wait(0.35f); }
    // She takes a step or two by herself, to stand just right for something.
    protected IEnumerator HerTo(Vector2 to, float face) { HerPose("stand", Max(0.5f, Vector2.Distance(to, her.Pos) / 0.8f), new At { x = to.x, z = to.y, yaw = face }); yield return Until(() => !her.Moving); }
    protected IEnumerator HerToFacing(Vector2 to, Vector3 point) => HerTo(to, Mathf.Atan2(point.x - to.x, point.z - to.y));

    // What each of them wears. mitts: the hands that wear one, "L", "R" or "LR".
    protected void DressHer(string clothes = "day", string hair = "bun", int buttons = 5, string mitts = "", bool tube = false)
    {
        wears = new Wearing { clothes = clothes, hair = hair, buttons = buttons, mitts = mitts, tube = tube };
        var hide = new List<string> { hair == "bun" ? "loose" : "bun" };
        if (clothes == "day") hide.Add("night"); else hide.AddRange(new[] { "day", "cardigan", "stockings" });
        if (!tube) hide.Add("tube");
        for (int i = 0; i < 5; i++) if (clothes != "day" || i >= buttons) hide.Add("button" + i);
        foreach (var (s, N) in new[] { ('L', "Left"), ('R', "Right") }) hide.Add((mitts.Contains(s) ? "hand" : "mitt") + N);
        her.Wear(hide);
        chest.GetComponent<MeshFilter>().sharedMesh = clothes == "day" ? chestDay : chestNight;
    }
    protected void DressSon(bool young = false, bool towel = false) => son.Wear(new[] { young ? "hairLate" : "hairYoung", towel ? "" : "towel", young ? "lines" : "" });

    // Press E (or click) once.
    protected IEnumerator Tap(string text, string id = "act") { SetControl(false, true, new[] { id }); Hint(text); yield return NextEvent(id).tick; Hint(null); SetControl(false, false); }

    // She reads the open paper aloud, line by line. E puts it down, also before she is done.
    protected IEnumerator ReadAloud(string knot)
    {
        int n = story.Knot(knot).Count, i = 0; float left = 0.6f;
        SetControl(false, true, new[] { "next" });
        Hint("<kbd>E</kbd> or click to put it down");
        var next = NextEvent("next");
        yield return Each(dt => { if ((left -= dt) <= 0 && i < n) { left = Speak($"{knot}-{i}", "her") + 0.45f; i++; } return next.tick(dt); });
        sound.Hush(); Hint(null); SetControl(false, false);
    }

    // Two things she can say (the answer is in `picked`). The mouse is let go so it can point at them.
    protected IEnumerator Choose(params (string id, string text)[] options)
    {
        ui.HushCard(); picked = null; choices = options;
        input.Free();
        ui.Choose(options.Select(o => o.text).ToArray(), i => picked = options[i].id);
        Hint("<kbd>A</kbd><kbd>D</kbd> to choose, <kbd>E</kbd> to say it, or click");
        yield return Until(() => picked != null);
        Hint(null); choices = null; input.Lock();
    }

    protected Tick Tween(float secs, Action<float> fn) { float t = 0; return dt => { t += dt; fn(Smooth(Min(1, t / secs))); return t >= secs; }; }
    protected void Cough(bool big) { sound.Cough(big); spike = Max(spike, big ? Tuning.CoughSpike : Tuning.CoughSpike * 0.35f); }
    protected float SpikeNow => Settings.reduceMotion ? 0 : spike;
    protected IEnumerator FadeOut(float rate, float until = 0.97f) { fadeRate = rate; fadeTarget = 1; yield return Until(() => fade > until); }

    // ---------- The song: he hums the first half; she can hum along ----------

    protected void StartSong(int times = 2, string herPhrase = "herA")
    {
        sound.Sing("son", "sonA", 0.4f, 1); sound.Sing("her", herPhrase, 0.4f, 0);
        song = new Song { start = elapsed + 0.4f, end = elapsed + 0.4f + Sound.Seconds(Sound.PhraseA) * times };
    }
    protected bool SongOver() => song == null || elapsed >= song.end;
    // Stop the song and say what share of it she hummed along to.
    protected float StopSong()
    {
        float share = song?.total > 0 ? song.hummed / song.total : 0;
        sound.StopVoice("son"); sound.StopVoice("her");
        song = null; humming = false;
        return share;
    }

    // ---------- Places seen from her eyes ----------

    public Vector3 Eye() => her.Eye();
    protected Vector3 Ahead(bool level = true) { float p = level ? 0 : pitch; return V(Sin(yaw) * Cos(p), Sin(p), Cos(yaw) * Cos(p)); }
    // A place in front of her body: across (+ is her right), up from her eyes, and out.
    protected Vector3 InFront(float right, float up, float ahead) { float y = her.yaw; return Eye().Plus(Sin(y) * ahead - Cos(y) * right, up, Cos(y) * ahead + Sin(y) * right); }
    // Where the bowl of a spoon stops: before her face, a little below her eyes, never through them.
    protected Vector3 SpoonTarget(bool close = false) { float y = her.yaw + Clamp(Wrap(yaw - her.yaw), -0.9f, 0.9f), o = close ? 0.2f : 0.34f; return Eye().Plus(Sin(y) * o, close ? -0.12f : -0.17f, Cos(y) * o); }
    protected Vector3 SonGrip(Vector3 tip) => tip - (tip - son.Point("chest")).Flat().normalized * 0.115f;
    // Holding a page where she can read it.
    protected Reach ReadingAt() => new() { at = InFront(0.1f, -0.24f, 0.36f), f = V(0, 0.8f, 0) + Ahead(), n = -Ahead() + V(0, 0.4f, 0), curl = 0.15f };

    // ---------- Each step ----------

    public void Update(float dt)
    {
        elapsed += dt;
        HandleInput();
        UpdateClock(dt);
        spike = Drift.Decay(spike, dt);
        bool songOn = song != null && elapsed >= song.start;
        float dipTo = (songOn ? Tuning.SongDip : 0) + (humming ? Tuning.HumDip : 0);
        humDip = Approach(humDip, dipTo, dipTo > humDip ? Tuning.HumRate : Tuning.HumRate / 8, dt);
        drift = DriftNow();
        if (songOn && elapsed < song.end) { song.total += dt; if (humming) song.hummed += dt; }

        MoveHer(dt);
        for (int s = 0; s < 2; s++) foreach (var (who, b) in new[] { ("her", her), ("son", son) })
        {
            var key = who + (s == 0 ? "L" : "R");
            b.reach[s] = reach.TryGetValue(key, out var r) ? r() : null;
            b.grip[s] = held.ContainsKey(key) ? 0.8f : null;
        }
        son.lookAt = sonLooks?.Invoke();
        float before = her.yaw;
        her.Update(dt);
        if (!control.walk) yaw += Wrap(her.yaw - before);   // her head turns with her body
        her.lookAt = Eye() + Ahead(false) * 3;
        son.Update(dt);

        ChapterUpdate(dt);
        LookAround(dt);
        if (barkUntil > 0 && elapsed > barkUntil && speaking == null) { barkUntil = 0; ui.HushCard(); }
        Think(dt);
        if (hintTimer > 0 && (hintTimer -= dt) <= 0) Hint(null);
        fade = Approach(fade, fadeTarget, fadeRate, dt);
        night = Approach(night, nightTarget, 0.35f, dt);
        dip = Approach(dip, 0, 2.5f, dt);
        int guard = 0;
        while (cur != null && cur(dt) && guard++ < 50) { Next(); dt = 0; }
    }

    // Nobody is speaking, humming, reading or choosing.
    public bool IsQuiet => speaking == null && elapsed >= barkUntil && song == null && choices == null && !Card.Visible;

    void HandleInput()
    {
        var c = control; bool hum = c.hum && input.IsHeld("hum");
        if (hum != humming) { humming = hum; sound.Gate("her", hum); }
        bool use = input.Consume("use"); var clicks = input.TakeClicks();
        if (choices != null)
        {
            if (input.Consume("left") || input.Consume("lookLeft")) ui.MoveChoice(-1);
            if (input.Consume("right") || input.Consume("lookRight")) ui.MoveChoice(1);
            if (input.Consume("one")) ui.Pick(0); else if (input.Consume("two")) ui.Pick(1); else if (use) ui.Pick();
            return;
        }
        // A line on screen: one press moves it on and does nothing else.
        if (speaking != null && (use || clicks.Count > 0)) { advance = true; return; }
        aimed = Aim(Vector2.zero);
        if (!c.use) return;
        // A single thing to do (take the spoon, take the tablets): E or a click anywhere.
        if (!c.walk && c.targets.Count == 1) { if (use || clicks.Count > 0) events.Add(c.targets.First()); return; }
        if (use) { var t = aimed ?? Nearest(); if (t != null && Near(t)) Fire(t); }
        foreach (var at in clicks)
        {
            var t = Aim(at);
            if (t != null && (!c.walk || Near(t))) Fire(t);
            else if (c.walk && t != null) GoTo(t.walk, t.id);
            else if (c.walk) { if (FloorAt(at) is Vector2 p) GoTo(p); }
            else if (Nearest() is Target n) Fire(n);
        }
    }

    public void GoTo(Vector2 p, string id = null) { goal = PathFinder.Find(her.Pos, p, solids, Tuning.Radius + 0.02f); pendingUse = id; }
    public void Fire(Target t) { events.Add(t.id); pendingUse = null; goal = null; if (control.walk) Look(t.at); }

    // The line of sight through a point of the screen (-1 to 1 across and up).
    Vector3 Ray(Vector2 at)
    {
        var (w, h) = InkRenderer.Size(); float k = Mathf.Tan(Tuning.Fov * Mathf.Deg2Rad / 2); Vector3 f = Ahead(false), right = V(-Cos(yaw), 0, Sin(yaw)), up = Vector3.Cross(right, f);
        return (f + right * (at.x * k * w / h) + up * (at.y * k)).normalized;
    }
    Vector2? FloorAt(Vector2 at) { Vector3 o = Eye(), d = Ray(at); return d.y < -0.02f ? P(o.x - d.x * o.y / d.y, o.z - d.z * o.y / d.y) : null; }
    float Far(Target t) => Vector2.Distance(t.at().Floor(), her.Pos);
    public bool Near(Target t) => Far(t) <= t.range;
    IEnumerable<Target> Active() => targets.Where(t => control.targets.Contains(t.id));
    static float Angle(Vector3 a, Vector3 b) => Vector3.Angle(a, b) * Mathf.Deg2Rad;

    // The thing she is looking at: the one nearest to the middle of her view.
    Target Aim(Vector2 at)
    {
        Vector3 o = Eye(), d = Ray(at); Target best = null; float least = float.MaxValue;
        foreach (var t in Active()) { var p = t.at() - o; float l = p.magnitude, a = Angle(p, d); if (l < 7 && a < Mathf.Atan(t.size / l) + 0.05f && a < least) { best = t; least = a; } }
        return best;
    }
    // If she looks at nothing in particular: the nearest thing in reach, roughly in front of her.
    Target Nearest() => Active().Where(t => Near(t) && Angle((t.at() - Eye()).Flat(), Ahead()) < 1.2f).OrderBy(Far).FirstOrDefault();

    // ---------- Walking and looking ----------

    void MoveHer(float dt)
    {
        if (!control.walk) return;
        float f = input.Axis("back", "ahead"), s = input.Axis("left", "right"), dx = 0, dz = 0, far = 0;
        if (f != 0 || s != 0) { goal = null; pendingUse = null; dx = Sin(yaw) * f - Cos(yaw) * s; dz = Cos(yaw) * f + Sin(yaw) * s; far = float.MaxValue; }
        else if (goal != null)
        {
            dx = goal[0].x - her.x; dz = goal[0].y - her.z; far = Dist(dx, dz);
            if (far < 0.04f) { goal.RemoveAt(0); if (goal.Count == 0) { goal = null; if (Active().FirstOrDefault(t => t.id == pendingUse) is Target t) Fire(t); } }
        }
        float len = Dist(dx, dz); var before = her.Pos;
        if (len > 0.001f)
        {
            float go = Min(her.speed * dt, far) / len; const float r = 0.16f; var all = solids;
            // She doesn't walk through him.
            if (son.Visible && Vector2.Distance(son.Pos, her.Pos) > 0.55f) all = solids.Append(new Solid { x0 = son.x - r, x1 = son.x + r, z0 = son.z - r, z1 = son.z + r }).ToList();
            var n = Walker.Slide(her.x, her.z, dx * go, dz * go, all, Tuning.Radius);
            her.x = Walker.StopAtRug(her.x, n.x, drift, out bool stopped); her.z = n.y;
            if (stopped) { goal = null; if (halted <= 0) OnHalt(); halted = 1.3f; }
            if (goal != null && Vector2.Distance(her.Pos, before) < her.speed * dt * 0.1f) { goal = null; pendingUse = null; }
            // Being led somewhere by a click, she looks where she goes.
            if (goal != null) yaw += Clamp(Wrap(Mathf.Atan2(dx, dz) - yaw), -1.6f * dt, 1.6f * dt);
        }
        halted -= dt;
        float off = Wrap(yaw - her.yaw), moved = Vector2.Distance(her.Pos, before);
        float turn = moved > 0 ? off * Min(1, 8 * dt) : Abs(off) > 0.5f ? (off - Mathf.Sign(off) * 0.5f) * Min(1, 6 * dt) : 0;
        her.yaw += turn;
        her.driven = new Vector2(moved, turn);
    }

    void LookAround(float dt)
    {
        var m = input.TakeLook();
        if (choices != null || Card.signing) return;
        float dy = 0, dp = 0;
        if (!frozenLook)
        {
            dy = -m.x * Tuning.Mouse + input.Axis("lookRight", "lookLeft") * Tuning.Turn * dt;
            dp = -m.y * Tuning.Mouse + input.Axis("lookDown", "lookUp") * Tuning.Turn * 0.7f * dt;
            if (!control.walk) dy += input.Axis("right", "left") * Tuning.Turn * 0.7f * dt;
        }
        // The player's own look always wins, however slow: a turn under way stops, and a new one waits until the mouse is still.
        bool moving = dy != 0 || dp != 0;
        still = moving ? 0 : still + dt;
        nudge = moving ? nudge + Abs(dy) + Abs(dp) : still > 0.3f ? 0 : nudge;
        if (nudge > 0.008f && attending?.t > 0) attending = null;
        looked += dy;
        yaw += dy; pitch = Clamp(pitch + dp, -1.35f, 1.1f);
        if (attending != null && (attending.t > 0 || still > 0.7f))
        {
            var a = attending; var d = a.target() - Eye();
            float oy = Wrap(Mathf.Atan2(d.x, d.z) - yaw), op = Max(-1.1f, Mathf.Atan2(d.y, Dist(d.x, d.z))) - pitch, off = Dist(oy, op);
            a.t += dt;
            float go = Min(Tuning.Attend * dt * Min(1, a.t * 2.5f), off * 3 * dt) / Max(off, 1e-6f);
            yaw += oy * go; pitch += op * go;
            // He may still be sitting down or walking: keep with him a little while.
            if ((off < 0.03f && a.t > 2.5f) || a.t > 6) attending = null;
        }
        if (!control.walk) { float off = Wrap(yaw - her.yaw); if (Abs(off) > Tuning.Sideways) yaw = her.yaw + Mathf.Sign(off) * Tuning.Sideways; }
    }

    // ---------- Things ----------

    // Show a thing somewhere this frame. key: another copy of the same thing.
    protected Transform Put(string name, Vector3 at, Quaternion turn, string key = null)
    {
        key ??= name;
        if (!things.TryGetValue(key, out var r)) things[key] = r = Shapes.Show(key, models[name], ink.solid, set);
        var t = r.transform; t.localPosition = at; t.localRotation = turn; t.localScale = Vector3.one;
        r.enabled = true; seen.Add(r);
        return t;
    }
    protected Transform Put(string name, Vector3 at, float turn = 0, string key = null) => Put(name, at, RY(turn), key);

    // How a hand holds each thing. dir is where its right side (+x) points: "mouth" (its own mouth), "her" (her
    // mouth), "hand" (where the fingers point), "pen". out, up: how far from the palm. level: must not spill. page: turned to be read.
    static readonly Dictionary<string, (string dir, float ahead, float up)> HoldAs = new()
    {
        ["spoon"] = ("her", 0.055f, 0), ["selfSpoon"] = ("mouth", 0.05f, 0), ["toothbrush"] = ("mouth", 0.06f, 0.005f), ["hairbrush"] = ("hand", 0.05f, 0), ["pen"] = ("pen", 0, 0), ["needle"] = ("pen", 0.02f, 0),
        ["tablets"] = ("level", 0.02f, 0.03f), ["bowl"] = ("level", 0.09f, -0.01f), ["whitePlate"] = ("level", 0.11f, 0), ["darkPlate"] = ("level", 0.11f, 0), ["glass"] = ("level", 0.012f, -0.06f), ["cup"] = ("level", 0.04f, -0.05f), ["bag"] = ("level", 0, -0.3f),
        ["letter"] = ("page", 0.04f, 0.05f), ["list"] = ("page", 0.03f, 0.04f), ["will"] = ("page", 0.04f, 0.05f), ["copy"] = ("page", 0.04f, 0.05f), ["note"] = ("page", 0.02f, 0.02f),
    };
    void PutHeld(string hand, string name)
    {
        bool hers = hand.StartsWith("her"); var b = hers ? her : son; var (dir, ahead, up) = HoldAs[name]; int side = hand.EndsWith("L") ? 0 : 1;
        var palm = b.Point(side == 0 ? "gripL" : "gripR"); var (f, n) = b.HandDir(side); var x = f.Flat().normalized; Quaternion q;
        if (dir == "page")
        {
            var u = ((hers ? Eye() : b.Point("head")) - palm).normalized; var right = Vector3.Cross(Vector3.up, u).normalized;
            q = Quaternion.LookRotation(Vector3.Cross(right, u), u);
            palm += Vector3.Cross(u, right) * up + u * 0.03f;
            if (name == "note") q *= RX(-HALF_PI);
        }
        else
        {
            if (dir == "mouth") x = ((hers ? InFront(0, -0.11f, 0.1f) : b.Point("mouth")) - palm).normalized;
            if (dir == "her") x = (SpoonTarget(true) - palm).Flat().normalized;
            if (dir == "hand") x = f;
            if (dir == "pen") x = (x * -0.5f - n).normalized;
            Vector3 z = Vector3.Cross(x, Vector3.up).normalized, y = Vector3.Cross(z, x);
            q = Quaternion.LookRotation(z, y);
            palm += x * ahead + (dir == "level" ? Vector3.up : y) * up;
        }
        Put(name == "selfSpoon" ? "spoon" : name, palm, q, name + " in " + hand);
        if (name == "spoon" && spoonOn == "full") Put("spoonFood", palm, q);
        if (name == "selfSpoon" && herSpoonFull) Put("spoonPorridge", palm, q);
        if (name == "bowl" && !bowlEmpty) Put("porridge", palm, q);
    }

    // White things on the white cloth sink out of sight as the print drifts.
    protected float Whiteness => Drift.SameInk(drift);
    protected static void Flatten(Transform t, float k) => t.localScale = V(1, Max(0.02f, k), 1);

    // ---------- Drawing ----------

    static readonly string[] Heads = { "head", "hair", "bun", "loose", "tube" };
    public void Render()
    {
        foreach (var r in seen) r.enabled = false;
        seen.Clear();
        foreach (var h in held.ToArray()) PutHeld(h.Key, h.Value);
        ShowThings();
        var e = Eye(); bool near = glass != null && Dist(glass.localPosition.x - e.x, glass.localPosition.z - e.z) < 4.5f;
        // Her own head is left out of what she sees, but not out of the mirror.
        var worn = Heads.Select(h => her.parts[h]).Where(p => p.enabled).ToList();
        void Whole(bool all) { foreach (var p in worn) p.enabled = all; chest.enabled = !all; }
        chest.transform.localPosition = her.On("Neck") + Ahead() * 0.03f + V(0, -0.045f, 0);
        chest.transform.localRotation = RY(her.yaw);
        Whole(false);
        ink.Draw(e, Ahead(false), drift, PaperColor(), near ? glass : null, MirrorSplit(), Settings.reduceMotion ? Tuning.Calmer : 1, Whole);
        Whole(true);
    }
    public float Shade => Max(Max(fade, night * 0.95f), dip);
    public Color ShadeColor => night > fade ? Hex("#10151b") : Tuning.Dark;

    // Where a speech card goes. Hers sits low, like a thought. His stays by his head, or at the
    // side of the screen he is on when she looks away.
    public Vector2? SpeechAnchor()
    {
        var line = speaking ?? ui.Line; float W = ui.Width, H = Ui.Height;
        if (line == null || line.who == "narration") return null;
        if (line.who == "her") return new(W / 2, H * 0.86f);
        if (line.who == "stranger") return new(W * 0.78f, H * 0.3f);
        var at = line.who == "son" ? son.Point("top") : line.who == "note" ? noteAnchor : SpeakerPoint(line.who);
        if (at is not Vector3 p) return new(W / 2, H * 0.3f);
        var d = p - Eye(); Vector3 f = Ahead(false), right = V(-Cos(yaw), 0, Sin(yaw)); float across = Vector3.Dot(d, right), depth = Vector3.Dot(d, f), k = Mathf.Tan(Tuning.Fov * Mathf.Deg2Rad / 2);
        if (depth < 0.05f) return new(across >= 0 ? W : 0, H * 0.45f);
        float x = W / 2 + across / depth / k * H / 2, y = H / 2 - Vector3.Dot(d, Vector3.Cross(right, f)) / depth / k * H / 2;
        // His head is at the top of the screen: the card goes beside it, not over his face.
        if (y < H * 0.1f) return new(x + W * (x > W * 0.6f ? -0.22f : 0.22f), H * 0.2f);
        return new(x, Min(H * 0.8f, y));
    }

    public string HintNow()
    {
        if (hintText != null) return hintText;
        if (!control.use || speaking != null) return null;
        var t = aimed != null && Near(aimed) ? aimed : control.walk || control.targets.Count > 1 ? Nearest() : null;
        return t?.label != null ? "<kbd>E</kbd> " + t.label : null;
    }
}
