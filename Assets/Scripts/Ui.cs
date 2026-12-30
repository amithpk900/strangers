// Everything flat on the screen: speech cards, hints, the choice, the menus. All sizes are for a
// screen 1080 high; the panel is scaled to fit. The looks are in Resources/Ui/style.uss.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

public class Ui
{
    public readonly VisualElement root;
    readonly VisualElement fade, dot, hint, card, choices, screen; readonly Label words;
    readonly Settings settings; readonly Action<string> send; readonly Action changed;
    public readonly PaperCard paper;
    public float Width => float.IsNaN(root.layout.width) || root.layout.width <= 0 ? 1920 : root.layout.width;
    public const float Height = 1080;

    public Ui(VisualElement root, Settings settings, Action<string> send, Action changed)
    {
        this.root = root; this.settings = settings; this.send = send; this.changed = changed;
        root.styleSheets.Add(Resources.Load<StyleSheet>("Ui/style"));
        root.AddToClassList("root"); root.pickingMode = PickingMode.Ignore;
        VisualElement Box(string cls) { var e = new VisualElement { pickingMode = PickingMode.Ignore }; e.AddToClassList(cls); root.Add(e); return e; }
        fade = Box("fade"); dot = Box("dot");
        paper = new PaperCard(root);
        card = Box("card"); words = new Label { pickingMode = PickingMode.Ignore, enableRichText = true }; card.Add(words);
        choices = Box("choices"); hint = Box("hint"); screen = Box("screen");
        Show(card, false); Show(choices, false); Show(hint, false); Show(screen, false); Show(dot, false);
    }

    public static void Show(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
    // A slip of colour printed a little off, behind a card or a button.
    static T Shadow<T>(T e, float dx, float dy) where T : VisualElement
    {
        e.generateVisualContent += c =>
        {
            float w = e.layout.width, h = e.layout.height; var p = c.painter2D; p.fillColor = Tuning.Warm;
            void Rect(float x0, float y0, float x1, float y1) { p.BeginPath(); p.MoveTo(new(x0, y0)); p.LineTo(new(x1, y0)); p.LineTo(new(x1, y1)); p.LineTo(new(x0, y1)); p.ClosePath(); p.Fill(); }
            if (dx > 0) Rect(w, dy, w + dx, h + dy); else Rect(dx, dy, 0, h + dy);
            if (dy < 0) Rect(dx, dy, w + dx, 0); else Rect(dx, h, w + dx, h + dy);
        };
        return e;
    }

    // ---------- The dark that comes and goes, and where she is looking ----------

    public void Fade(float amount, Color color, bool showDot) { fade.style.opacity = amount; fade.style.backgroundColor = color; Show(dot, showDot); }

    // ---------- Hints: plain words, with keys between <kbd> and </kbd> ----------

    string shownHint = "";
    public void Hint(string text)
    {
        text ??= "";
        if (text == shownHint) return;
        shownHint = text;
        hint.Clear();
        foreach (var part in text.Replace("</kbd>", "<kbd>").Split("<kbd>").Select((s, i) => (s, key: i % 2 == 1)))
        {
            if (part.s.Trim() == "") continue;
            var l = new Label(part.s.Trim()) { pickingMode = PickingMode.Ignore };
            if (part.key) l.AddToClassList("kbd");
            hint.Add(l);
        }
        Show(hint, text != "");
    }

    // ---------- Speech cards ----------
    // Other people's words lose letters as the print drifts, like missing ink. Her own words and her notes stay whole.

    public static bool Drops(string who) => who is "son" or "stranger" or "doctor";
    public static float LineSeconds(string text) => Tuning.SecondsBase + Tuning.SecondsPerChar * text.Length;
    public Line Line { get; private set; }
    float[] numbers; float lastChance;

    public void Say(Line line)
    {
        Line = line; numbers = Letters.Numbers(line.text); lastChance = -1;
        card.ClearClassList(); card.AddToClassList("card"); card.AddToClassList(line.who);
        words.style.fontSize = Mathf.Round(Tuning.TextSize * settings.textScale * (line.who == "narration" ? 1.2f : 1));
        Show(card, true); card.style.visibility = Visibility.Hidden;     // until it is known how large it is
    }
    public void HushCard() { Line = null; Show(card, false); }

    // Place the card (its bottom edge at the anchor) and drop letters for this drift.
    public void UpdateCard(float drift, Vector2? anchor)
    {
        if (Line == null) return;
        float chance = Drops(Line.who) && !settings.fullWords ? Mathf.Round(Letters.DropChance(drift) * 50) / 50 : 0;
        if (chance != lastChance) { words.text = WithGaps(Line.text, numbers, chance); lastChance = chance; }
        float w = card.layout.width, h = card.layout.height;
        if (float.IsNaN(w) || w <= 1) return;
        card.style.visibility = Visibility.Visible;
        if (Line.who == "narration" || anchor == null) { card.style.left = Width / 2 - w / 2; card.style.top = Height * 0.42f - h / 2; return; }
        card.style.left = Mathf.Min(Width - w - 14, Mathf.Max(14, anchor.Value.x - w / 2));
        card.style.top = Mathf.Max(14, anchor.Value.y - h);
    }
    public static string WithGaps(string text, float[] numbers, float chance)
    {
        var s = new StringBuilder(); bool gone = false;
        for (int i = 0; i < text.Length; i++)
        {
            bool g = Letters.Gone(text[i], numbers[i], chance);
            if (g != gone) { s.Append(g ? "<alpha=#00>" : "<alpha=#FF>"); gone = g; }
            s.Append(text[i]);
        }
        return s.ToString();
    }

    // ---------- The one choice of the game ----------
    // Keys: A / D to move, E to say it, or 1 / 2. The mouse can click a line. Nothing is timed, and
    // nothing is picked at first: a stray press says nothing.

    int sel; Action<int> onPick;
    public void Choose(string[] texts, Action<int> pick)
    {
        onPick = pick; choices.Clear();
        for (int i = 0; i < texts.Length; i++)
        {
            int k = i; var b = Shadow(new Button(() => Pick(k)) { text = texts[i], focusable = false }, -3, 2);
            b.RegisterCallback<PointerEnterEvent>(_ => Select(k));
            choices.Add(b);
        }
        Show(choices, true); Select(-1);
    }
    void Select(int i) { sel = Mathf.Clamp(i, -1, choices.childCount - 1); for (int k = 0; k < choices.childCount; k++) choices[k].EnableInClassList("on", k == sel); }
    public void MoveChoice(int d) => Select(sel < 0 ? (d > 0 ? 0 : choices.childCount - 1) : Mathf.Max(0, sel + d));
    public void Pick(int i = -1) { if (i < 0) i = sel; if (onPick == null || i < 0) return; var f = onPick; HideChoices(); f(i); }
    public void HideChoices() { onPick = null; choices.Clear(); Show(choices, false); }
    public void ShowChoices(bool on) => Show(choices, on);

    // ---------- The screens around the chapters ----------

    const string ContentNote = "This story is about dementia, the end of a life, feeding tubes, and a choice about dying. It has no graphic detail. You can pause at any time with Esc.";
    const string Closing = "If this story touched something in your own life, it may help to talk to someone you trust, or to a local support service.";

    public void HideScreen() { screen.Clear(); Show(screen, false); }
    void Build(string cls, params VisualElement[] parts)
    {
        screen.Clear(); screen.ClearClassList(); screen.AddToClassList("screen"); screen.AddToClassList(cls);
        foreach (var p in parts) screen.Add(p);
        Show(screen, true);
        var first = screen.Q<Button>();
        first?.schedule.Execute(() => first.Focus());
    }
    static Label Text(string text, params string[] cls) { var l = new Label(text); foreach (var c in cls) l.AddToClassList(c); return l; }
    Button Btn(string text, string ev, bool quiet = false) => Btn(text, () => send(ev), quiet);
    Button Btn(string text, Action act, bool quiet = false) { var b = new Button(act) { text = text }; if (quiet) b.AddToClassList("quiet"); else Shadow(b, 3, -2); return b; }

    public void Title(int n, string title)
    {
        var top = new[] { Text("Strangers", "h1"), Text("A story in four chapters", "sub") };
        var go = n > 1 ? new[] { Btn($"Carry on: Chapter {n}, {title}", "carryOn"), Btn("Begin again", "begin", true) } : new[] { Btn("Begin", "begin") };
        Build("title", top.Concat<VisualElement>(go).Append(SettingsBox()).Append(Btn("Leave the game", Application.Quit, true)).ToArray());
    }
    public void Note() => Build("note", Text("Before you begin", "h2"), Text(ContentNote, "p"),
        Text("Look around: move the mouse, or use the arrow keys. Walk: W, A, S and D, or click the floor. Use: E, or click a thing. Some moments ask you to hold E or the mouse button. Hum: hold H, or the right mouse button.", "p", "small"), Btn("Continue", "continue"));
    public void Between(int n, string title, string when) => Build("between", Text($"Chapter {n}", "num"), Text(title, "h2"), Text(when, "sub"), Btn("Continue", "continue"));
    public void Paused() => Build("pause", Text("Paused", "h2"), Btn("Resume", "resume"), SettingsBox(), Btn("Quit to title", "quit", true));
    // Both endings were hers to choose; the card says the same for both.
    public void Ending() => Build("credits", Text("Strangers", "h1"), Text("She chose while she was still herself.", "p"), Text("Thank you for playing.", "sub"), Text(Closing, "p", "small"),
        Text("Voices made with ElevenLabs (elevenlabs.io). Pictures drawn by Codex.", "small"), Btn("Play again", "replay"), Btn("Title", "toTitle", true));

    VisualElement SettingsBox()
    {
        var box = new VisualElement(); box.AddToClassList("settings");
        void Check(string text, bool value, Action<bool> set) { var t = new Toggle { text = text, value = value }; t.RegisterValueChangedCallback(e => { set(e.newValue); changed(); }); box.Add(t); }
        Check("Always show full words", settings.fullWords, v => settings.fullWords = v);
        Check("Spoken voices", settings.voices, v => settings.voices = v);
        Check("Reduce motion", settings.reduceMotion, v => settings.reduceMotion = v);
        var sizes = new List<float> { 1, 1.25f, 1.5f }; var names = new[] { "Normal", "Large", "Larger" };
        Button size = null;
        string Name() => "Text size: " + names[Mathf.Max(0, sizes.IndexOf(settings.textScale))];
        size = new Button(() => { settings.textScale = sizes[(sizes.IndexOf(settings.textScale) + 1) % 3]; size.text = Name(); changed(); }) { text = Name() };
        size.AddToClassList("size"); box.Add(size);
        var vol = new Slider("Volume", 0, 1) { value = settings.volume }; vol.RegisterValueChangedCallback(e => { settings.volume = e.newValue; changed(); }); box.Add(vol);
        return box;
    }
}
