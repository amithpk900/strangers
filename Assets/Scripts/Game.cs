// The game: owns the screens (through the flow table), the chapter being played, saving
// and settings. Four chapters, each with a card before it, then the end.
// "Strangers.exe -jump 2 hair" goes straight to a chapter and a section.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

public class Game : MonoBehaviour
{
    static readonly (string title, string when)[] Cards = { default, ("The paper", "Years before"), ("The spoon", "Years later"), ("The tube", "The next day"), ("The clear moment", "That night") };
    public const int Last = 4;
    const float Step = 1 / 60f;

    public PanelSettings panel;
    [NonSerialized] public Save save; public Flow flow = new(); public Stage chapter; public GameInput input = new(); public Ui ui; public Sound sound; public InkRenderer ink;
    readonly Story[] stories = new Story[Last + 1]; Body her, son, doctor;
    (int n, string section)? want; float left, pausedAt;

    void Start()
    {
        Application.targetFrameRate = -1; QualitySettings.vSyncCount = 1;
        var args = Environment.GetCommandLineArgs().ToList();
        Save.Off |= args.Contains("-selftest");
        save = Save.Load();
        Body.World = new GameObject("World").transform; Body.World.localScale = new Vector3(1, 1, -1);
        ink = gameObject.AddComponent<InkRenderer>(); ink.Make();
        sound = new GameObject("Sound").AddComponent<Sound>(); sound.gameObject.AddComponent<AudioListener>(); sound.on = !args.Contains("-selftest") || args.Contains("-real"); sound.Make(); sound.SetVolume(args.Contains("-selftest") ? 0 : save.settings.volume);
        her = new Body("her", ink.people, 0.3f); son = new Body("son", ink.people, 0.05f); doctor = new Body("doctor", ink.people, 0.03f);
        for (int n = 1; n <= Last; n++) stories[n] = new Story(Resources.Load<TextAsset>("Ink/chapter-" + n).text);
        var doc = gameObject.AddComponent<UIDocument>(); doc.panelSettings = panel;
        ui = new Ui(doc.rootVisualElement, save.settings, ev => flow.Send(ev), SettingsChanged);
        input.overUi = OverUi;
        input.onLost = () => { if (flow.State == "chapter") flow.Send("pause"); };
        flow.OnEnter = Enter; flow.OnExit = Exit;
        Backdrop();
        flow.Send("loaded");
        int at = args.IndexOf("-jump");
        if (at >= 0 && at + 1 < args.Count && int.TryParse(args[at + 1], out int k) && k is >= 1 and <= Last) Jump(k, at + 2 < args.Count && !args[at + 2].StartsWith("-") ? args[at + 2] : null);
        if (args.Contains("-selftest")) gameObject.AddComponent<SelfTest>();
    }

    bool OverUi(Vector2 at) { var p = RuntimePanelUtils.ScreenToPanel(ui.root.panel, new Vector2(at.x, Screen.height - at.y)); return ui.root.panel.Pick(p) != null; }

    void Make(int n)
    {
        chapter?.Release();
        var parts = new Parts { ink = ink, her = her, son = son, doctor = doctor, sound = sound, story = stories[n], ui = ui, input = input, save = save, onDone = Done };
        chapter = n switch { 1 => new Chapter1(parts), 2 => new Chapter2(parts), 3 => new Chapter3(parts), _ => new Chapter4(parts) };
    }
    // The music loses notes as she does, and is whole again on the clear night.
    void LoadVoices(int n) { sound.LoadLines(stories[n].Names.SelectMany(k => stories[n].Knot(k).Select((_, i) => $"{k}-{i}"))); sound.Music(n switch { 2 => 0.35f, 3 => 0.6f, _ => 0 }); }

    // Behind the title, the two of them sit still at the table, lightly out of line.
    void Backdrop() { if (chapter?.number != 2) Make(2); chapter.Start("table"); chapter.yaw -= 0.45f; chapter.fade = chapter.fadeTarget = 0.35f; }

    void Enter(string to, string from)
    {
        switch (to)
        {
            case "title":
                sound.Music(0);
                if (from != "boot") Backdrop();
                ui.Title(save.chapter, Cards[save.chapter].title);
                break;
            case "note":
                // A new game: chapter 1, nothing remembered (settings kept).
                save.chapter = 1; save.facts = new(); save.Write();
                ui.Note();
                break;
            case "between":
                chapter.fadeTarget = 1;
                int n = want?.n ?? save.chapter;
                LoadVoices(n);
                ui.Between(n, Cards[n].title, Cards[n].when);
                break;
            case "chapter":
                ui.HideScreen();
                input.Hush();
                if (from != "paused")
                {
                    var (k, section) = want ?? (save.chapter, null);
                    want = null; left = 0;
                    save.Clear(k);
                    Make(k);
                    chapter.Start(section);
                    input.Lock();
                }
                else
                {
                    sound.Pause(false);
                    ui.ShowChoices(chapter.choices != null); ui.paper.ShowBox(true);
                    if (chapter.choices == null && !ui.paper.signing) input.Lock();
                }
                break;
            case "paused":
                pausedAt = Time.unscaledTime;
                sound.Pause(true);
                ui.ShowChoices(false); ui.paper.ShowBox(false);
                ui.Paused();
                break;
            case "ending": ui.paper.Hide(); ui.Ending(); break;
        }
    }
    void Exit(string from, string to)
    {
        if (from == "chapter") { input.ReleaseAll(); input.Free(); }
        if (from == "paused" && to == "title") { sound.Pause(false); ui.paper.Hide(); ui.HideChoices(); }
        if (from == "ending") sound.StopAll();
    }
    void Done(Facts facts)
    {
        int n = chapter.number;
        save.Keep(facts, n);
        save.chapter = n < Last ? n + 1 : 1;
        save.Write();
        flow.Send(n < Last ? "chapterDone" : "storyDone");
    }
    void SettingsChanged() { sound.SetVolume(save.settings.volume); if (!save.settings.voices) sound.Hush(); save.Write(); }

    // Straight to a chapter and a section.
    public void Jump(int n, string section = null)
    {
        want = (n, section);
        foreach (var (state, ev) in new[] { ("paused", "quit"), ("ending", "toTitle"), ("title", "carryOn"), ("between", "continue") }) if (flow.State == state) flow.Send(ev);
        if (want == null) return;
        want = null; save.Clear(n); LoadVoices(n); Make(n); chapter.Start(section);
    }

    void Update()
    {
        input.Poll();
        if (input.Consume("menu"))
        {
            if (flow.State == "chapter") flow.Send("pause");
            else if (flow.State == "paused" && Time.unscaledTime - pausedAt > 0.3f) flow.Send("resume");
        }
        if (flow.State == "chapter")
        {
            // Fixed steps, so the game goes at the same speed on every screen. After a long hitch the lost time is dropped.
            for (left = Mathf.Min(left + Time.unscaledDeltaTime, 5 * Step); left >= Step && flow.State == "chapter"; left -= Step) { chapter.Update(Step); input.EndStep(); }
        }
        else if (flow.State != "paused") { input.TakeClicks(); input.TakeLook(); input.EndStep(); chapter.fade += (chapter.fadeTarget - chapter.fade) * (1 - Mathf.Exp(-3 * Time.unscaledDeltaTime)); }
    }

    void LateUpdate() => Draw();
    public void Draw()
    {
        chapter.Render();
        bool playing = flow.State == "chapter";
        ui.Fade(chapter.Shade, chapter.ShadeColor, playing && (chapter.control.walk || chapter.control.targets.Count > 1) && !ui.paper.Visible && chapter.Shade < 0.5f);
        if (playing || flow.State == "paused") ui.UpdateCard(chapter.drift, chapter.SpeechAnchor()); else ui.HushCard();
        if (playing && ui.paper.Visible) ui.paper.Update(chapter.drift);
        ui.Hint(playing ? chapter.HintNow() : null);
    }
}
