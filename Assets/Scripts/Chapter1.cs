// Chapter 1, "The paper": years before. She has just been told.
//
// She reads the clinic letter and her own list, and remembers her mother's tied hands.
// She writes what she wants and signs it. Her son won't witness it; two strangers do.
// She sews a copy into the lining of her handbag, tapes notes to her future self, sees
// her own face in the hall mirror, and puts the bag under the bed.
//
// The print is only a hair out of line. Nothing can be failed.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static M;

public class Chapter1 : Stage
{
    const float DriftHere = 0.08f, Top = 0.752f;
    static readonly Vector2 SonReads = P(-0.55f, 0.42f);     // across the corner of the table from her
    // Where things lie on the table, in front of her.
    static readonly Dictionary<string, Vector3> OnTable = new() { ["letter"] = V(0.66f, Top, -0.42f), ["list"] = V(0.6f, Top, -0.72f), ["will"] = V(0.64f, Top, -0.44f), ["pen"] = V(0.7f, Top, -0.62f), ["bag"] = V(0.42f, Top, -0.12f) };
    static Vector3 Over(string name, float up = 0.03f) => OnTable[name].Plus(0, up, 0);

    readonly Blanket blanket; readonly HashSet<string> table = new(); List<string> notesUp = new(); bool spotsShown; float secondHalf;

    public Chapter1(Parts p) : base(p, "early", new())
    {
        number = 1;
        sections = new[] { "letter", "write", "son", "witness", "sew", "notes", "mirror", "bag" };
        scenes = new() { ["letter"] = LetterScene, ["write"] = WriteScene, ["son"] = SonScene, ["witness"] = WitnessScene, ["sew"] = SewScene, ["notes"] = NotesScene, ["mirror"] = MirrorScene, ["bag"] = BagScene };
        blanket = MakeBlanket(Spots.Bed);
        glass = AddGlass(Spots.Mirror, 0);
        targets = Spots.Notes.Select(n => new Target { id = "spot_" + n.Key, At = n.Value.at, walk = n.Value.walk, range = 1.7f, label = "Tape a note here" }).ToList();
        targets.Add(new() { id = "mirror", At = Spots.Mirror, walk = P(5.9f, -0.7f), label = "The mirror", size = 0.4f, range = 1.6f });
        targets.Add(new() { id = "bed", At = V(Spots.BagUnderBed.x, 0.35f, -0.8f), walk = Spots.AtBag, label = "Put the bag under the bed", size = 0.8f, range = 1.6f });
    }

    protected override void ResetChapter() { notesUp = new(); table.Clear(); table.UnionWith(new[] { "letter", "list", "pen" }); spotsShown = false; secondHalf = float.MaxValue; }

    protected override void PlaceFor()
    {
        DressHer(); DressSon(young: true);
        // Years younger: she stands straighter and walks a little quicker.
        her.hunch = -0.14f; her.speed *= 1.12f;
        blanket.Set("made");
        if (From("write") && !From("notes")) table.Add("will");
        if (From("sew") && !From("notes")) table.Add("bag");
        if (From("notes")) { bag = "held"; Give("herL", "bag"); }
        if (From("mirror")) notesUp = Spots.ChosenNotes(save).ToList();
        son.Place("stand", Spots.FrontDoor.x - 0.3f, 0.1f, -HALF_PI);
        son.Visible = section == "son";
        if (section == "notes") her.Place("stand", Spots.ByChair, -HALF_PI);
        else if (section == "mirror") her.Place("stand", 2.9f, 0.55f, HALF_PI);
        else if (section == "bag") her.Place("stand", 5.0f, 0.3f, -HALF_PI);
        else { her.Place("table", Spots.Chair); pitch = -0.45f; }
    }

    protected override float DriftNow() => Drift.Compute(DriftHere, DriftHere, 0, SpikeNow, humDip);
    protected override void ChapterUpdate(float dt)
    {
        blanket.Update(dt);
        if (elapsed >= secondHalf) { secondHalf = float.MaxValue; sound.Sing("her", "herBsolo", 0, 0.8f, false); }
    }

    protected override void ShowThings()
    {
        foreach (var (id, s) in Spots.Notes.Select(n => (n.Key, n.Value)))
        {
            if (notesUp.Contains(id)) Put("note", s.at, s.ry, "note " + id);
            // While she is choosing: only the tape, where a note could go.
            else if (spotsShown && control.targets.Contains("spot_" + id)) Put("tape", s.at, s.ry, "tape " + id);
        }
        if (bag == "under") Put("bag", Spots.BagUnderBed);
        foreach (var name in table) if (!(name == "pen" && held.GetValueOrDefault("herR") == "pen")) Put(name, OnTable[name], name == "bag" ? HALF_PI : name == "pen" ? 0.5f : -HALF_PI + (name == "list" ? 0.12f : 0));
    }

    // ---------- The scenes ----------

    // She picks a paper up from the table and reads it.
    IEnumerator PickUp(string name)
    {
        Look(Over(name)); Hand("herR", Over(name));
        yield return Wait(0.8f);
        sound.Rustle(); table.Remove(name); Give("herR", name);
        Hand("herR", ReadingAt);
        yield return Wait(0.8f);
    }
    IEnumerator PutDown(string name) { Hand("herR", Over(name)); yield return Wait(0.6f); Give("herR", null); table.Add(name); }

    IEnumerator LetterScene()
    {
        SetControl(false, false);
        fadeRate = 0.5f;
        yield return Wait(2.2f);
        yield return Tap("<kbd>E</kbd> or click to read the letter", "read");
        yield return PickUp("letter");
        Card.Open(MakeDoc("doc_letter", "letter"));
        yield return ReadAloud("doc_letter");
        Card.Hide();
        yield return Say("c1_letter");
        yield return PutDown("letter");

        // Her list, in her own hand.
        yield return PickUp("list");
        var list = MakeDoc("doc_list", "list"); list.struck = "Sort the photos.";
        Card.Open(list);
        yield return Wait(1.2f);
        yield return ReadAloud("doc_list");
        Card.Hide();
        yield return Say("c1_list");

        // Her mother's hands, tied, years ago. The print jolts.
        spike = 0.22f;
        Card.Open(new Doc { kind = "memory" });
        yield return Wait(2.8f);
        Card.Hide();
        yield return PutDown("list");
        Hand("herR");
        yield return Say("c1_mother");
        yield return Wait(0.5f);
    }

    IEnumerator WriteScene()
    {
        SetControl(false, false);
        table.Remove("letter"); table.Add("will");
        Look(Over("will"));
        yield return Say("c1_write");
        // The pen.
        Hand("herR", Over("pen", 0.02f));
        yield return Wait(0.7f);
        Give("herR", "pen");
        var will = MakeDoc("doc_will", "will"); will.signLabel = "Signed"; will.witnesses = 2; will.shown = 0;
        Card.Open(will);
        void Writing(bool on) { if (on) Hand("herR", () => Over("will", 0.06f).Plus(0.02f + Sin(elapsed * 17) * 0.004f, 0, -0.03f + Sin(elapsed * 2.1f) * 0.05f)); else Hand("herR", Over("will", 0.06f)); }
        float acc = 0;
        void Scratch(float dt) { if ((acc += dt) > 0.27f) { acc = 0; sound.Pen(); } }
        // She says the words as she writes them. Let go, and the pen and her voice both stop.
        yield return Wait(Speak("doc_will-0", "her"));
        float secs = 0; int chars = 0, now = -1, total = Card.TotalChars;
        var parts = new List<(float from, float say, int chars, int n)>();
        for (int i = 0; i < will.lines.Count; i++)
        {
            float say = Settings.voices ? sound.LineLength($"doc_will-{i + 1}") : 0; int n = will.lines[i].Length;
            if (say <= 0) say = 7f * n / total;
            parts.Add((secs, say, chars, n)); secs += say + 0.35f; chars += n;
        }
        yield return Hold(secs, HoldTo("to write it"), (p, h, dt) =>
        {
            int i = parts.FindLastIndex(x => p * secs >= x.from); var part = parts[i];
            if (h && i != now) { now = i; Speak($"doc_will-{i + 1}", "her"); }
            sound.HoldLine(!h);
            Card.SetShown(part.chars + Mathf.FloorToInt(part.n * Min(1, (p * secs - part.from) / part.say)));
            Writing(h);
            if (h) Scratch(dt);
        });
        Card.SetShown(int.MaxValue);

        // Her signature: drawn with the mouse, or written for her while E is held.
        Card.BeginSigning();
        input.Free();
        Hint("Sign it: draw with the mouse, or hold <kbd>E</kbd>");
        float sign = 0, idle = 0;
        yield return Each(dt =>
        {
            if (input.IsHeld("use")) { sign = Min(1, sign + dt / 2.4f); Card.AutoSign(sign); Writing(true); Scratch(dt); return sign >= 1; }
            Writing(Card.live != null);
            if (Card.live != null) { idle = 0; Scratch(dt); } else idle += dt;
            return Card.Signed && Card.live == null && idle > 0.7f;
        });
        Hint(null);
        Card.EndSigning();
        input.Lock();
        facts.ch1.signature = Card.Signature();
        Writing(false);
        yield return Wait(0.6f);
        yield return Say("c1_written");
        Card.Hide();
        Give("herR", null); Hand("herR");
        yield return Wait(0.5f);
    }

    IEnumerator SonScene()
    {
        SetControl(false, false);
        // He lets himself in.
        sound.Door();
        son.Visible = true;
        yield return Wait(0.6f);
        SonGo(SonReads);
        yield return Until(() => son.x < 3.3f);
        LookAtSon();
        yield return Until(() => son.Arrived);
        son.TurnToward(her.Pos);
        SonLooksAtHer();
        son.mouth = "smile";
        yield return Say("c1_son_in");
        son.mouth = "neutral";
        // He picks up the paper and reads it. She slides it toward him.
        SonLooks(Over("will"));
        son.SetPose("bend", 0.7f);
        var near = V(-0.15f, Top + 0.03f, -0.22f);
        table.Remove("will"); Give("herR", "will");
        Hand("herR", V(0.32f, Top + 0.12f, -0.35f)); Hand("sonR", near);
        yield return Wait(0.9f);
        Give("herR", null); Give("sonR", "will");
        sound.Rustle();
        Hand("herR");
        son.SetPose("stand", 0.7f);
        Hand("sonR", () => son.ToWorld(-0.1f, 1.2f, 0.36f));
        SonLooks(() => son.Point("gripR"));
        yield return Wait(1.4f);
        son.Mood(worry: 1);
        yield return Say("c1_son_reads");
        SonLooksAtHer();
        son.Mood(worry: 1, sad: 0.8f);
        yield return Say("c1_son_no");
        // He puts it down and goes.
        son.SetPose("bend", 0.6f);
        Hand("sonR", near);
        yield return Wait(0.8f);
        Give("sonR", null); table.Add("will"); Hand("sonR");
        son.SetPose("stand", 0.5f);
        SonLooks();
        yield return Wait(0.5f);
        SonGo(P(Spots.FrontDoor.x - 0.3f, 0.1f));
        yield return Until(() => son.Arrived);
        sound.Door();
        son.Visible = false;
        yield return Wait(1.6f);
        Look(Over("will"));
        yield return Say("c1_after_door");
    }

    IEnumerator WitnessScene()
    {
        SetControl(false, false);
        yield return FadeOut(1.2f);
        yield return Say("c1_afternoon");
        sound.Knock();
        yield return Wait(0.8f);
        var will = MakeDoc("doc_will", "will"); will.signLabel = "Signed"; will.witnesses = 2;
        will.signature = facts.ch1.signature.Count > 0 ? facts.ch1.signature : save.facts.ch1.signature;
        Card.Open(will);
        fadeRate = 0.8f; fadeTarget = 0;
        yield return Wait(1);
        // Two hands at the edge of the paper: people she barely knows.
        for (int k = 0; k < 2; k++)
        {
            int i = k; float last = 0;
            yield return Say($"c1_witness_{i + 1}");
            yield return Tween(2.4f, e => { Card.Witness(i, e); if (elapsed - last > 0.25f) { last = elapsed; sound.Pen(); } });
            yield return Wait(0.5f);
        }
        yield return Wait(0.8f);
        Card.Hide();
        yield return Say("c1_witnesses_gone");
    }

    IEnumerator SewScene()
    {
        SetControl(false, false);
        table.Add("bag"); table.Add("will");
        Vector3 lining = Over("bag", 0.25f).Plus(0.1f, 0, 0);
        Look(Over("bag", 0.15f));
        yield return Say("c1_sew");
        // The copy goes into the lining.
        Hand("herR", Over("will"));
        yield return Wait(0.7f);
        table.Remove("will"); Give("herR", "copy");
        Hand("herR", lining);
        yield return Wait(0.9f);
        Give("herR", "needle");
        sound.Rustle();
        Hand("herL", Over("bag", 0.2f).Plus(0.12f, 0, 0.12f));
        // Her whole song, quietly, in her own voice: the half he learns, and the half he never will.
        sound.Sing("her", "herAsolo", 0.3f, 0.8f, false);
        secondHalf = elapsed + 0.3f + Sound.Seconds(Sound.PhraseA);
        float acc = 0;
        yield return Hold(5, HoldTo("to sew it into the lining"), (p, h, dt) =>
        {
            if (h) Hand("herR", () => lining.Plus(0, Abs(Sin(elapsed * 3)) * 0.09f, Sin(elapsed * 3) * 0.05f)); else Hand("herR", lining);
            if (h && (acc += dt) > 1) { acc = 0; sound.Stitch(); }
        });
        Give("herR", null); Hand("herR");
        yield return Wait(0.4f);
        yield return Say("c1_sewn");
        // Up, with the bag.
        table.Remove("bag"); bag = "held"; Give("herL", "bag"); Hand("herL");
        HerPose("stand", 1.8f, new At { x = Spots.ByChair.x, z = Spots.ByChair.y, yaw = -HALF_PI });
        yield return Until(() => !her.Moving);
        yield return Wait(0.3f);
    }

    IEnumerator NotesScene()
    {
        SetControl(false, false);
        yield return Say("c1_notes");
        spotsShown = true;
        var chosen = new List<string>();
        IEnumerator TapeOne(string id)
        {
            var spot = Spots.Notes[id]; var at = spot.at; var wall = V(Sin(spot.ry), 0, Cos(spot.ry));
            SetControl(false, false);
            yield return HerToFacing(spot.walk, at);
            Look(at);
            Give("herR", "note");
            // Her hand stops at the paper, a little off the wall.
            Hand("herR", new Reach { at = at + wall * 0.05f + V(0, -0.03f, 0), n = -wall, f = V(0, 1, 0), curl = 0.1f });
            yield return Wait(1);
            sound.Tape();
            notesUp.Add(id); chosen.Add(id);
            Give("herR", null);
            yield return Wait(0.4f);
            Hand("herR");
            noteAnchor = at.Plus(0, 0.16f, 0);
            yield return Say("note_" + id);
        }
        // The first by her bed.
        SetControl(true, true, new[] { "spot_bed" });
        Hint($"Walk to her bed: {WalkKeys} or click the floor");
        yield return NextEvent("spot_bed").tick;
        Hint(null);
        yield return TapeOne("bed");
        yield return Say("c1_notes_more");
        // Two more, wherever the player chooses.
        for (int k = 0; k < 2; k++)
        {
            var left = Spots.Notes.Keys.Where(id => !chosen.Contains(id)).Select(id => "spot_" + id).ToArray();
            SetControl(true, true, left);
            if (k == 0) { Hint("Choose a place for a note. Look for the tape on the walls"); hintTimer = 8; }
            var ev = NextEvent(left);
            yield return ev.tick;
            Hint(null);
            yield return TapeOne(ev.id[5..]);
        }
        spotsShown = false;
        facts.ch1.notes = chosen;
        LookLevel();
        yield return Say("c1_notes_done");
    }

    IEnumerator MirrorScene()
    {
        var m = Spots.Mirror;
        SetControl(true, true, new[] { "mirror" });
        Hint($"Walk to the mirror in the hall: {WalkKeys} or click the floor"); hintTimer = 10;
        yield return NextEvent("mirror").tick;
        Hint(null);
        SetControl(false, false);
        yield return HerToFacing(P(m.x, -0.78f), m);
        Look(() => V(m.x, (her.Point("head").y + Eye().y) / 2 - 0.05f, m.z));
        yield return Wait(1.2f);
        her.mouth = "smile";
        yield return Say("c1_mirror");
        her.mouth = "neutral";
        yield return Wait(0.4f);
    }

    IEnumerator BagScene()
    {
        var b = Spots.BagUnderBed;
        SetControl(true, true, new[] { "bed" });
        Hint($"Back to the bedroom: {WalkKeys} or click the floor"); hintTimer = 10;
        yield return NextEvent("bed").tick;
        Hint(null);
        SetControl(false, false);
        yield return HerTo(Spots.AtBag, PI);
        Look(V(b.x, 0.25f, b.z));
        HerPose("crouch", 1);
        Hand("herL", b.Plus(0, 0.31f, 0.12f));
        yield return Wait(1.4f);
        Give("herL", null); bag = "under";
        sound.Rustle();
        yield return Wait(0.4f);
        Hand("herL");
        yield return Wait(0.5f);
        HerPose("stand", 1.3f);
        yield return Until(() => !her.Moving);
        yield return Say("c1_bag");
        yield return Wait(0.6f);
        yield return FadeOut(0.35f);
        yield return Wait(0.8f);
    }
}
