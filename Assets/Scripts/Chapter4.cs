// Chapter 4, "The clear moment": that night. For the first time, every ink lines up.
//
// She looks around: the edges meet, the white plate shows on the white cloth, the mirror shows
// her own face. She works one hand out of a mitt, reaches her bag, opens the lining and finds
// the copy she signed. She wakes her son, shows him, and chooses with one of two lines. No
// timer: the longer she waits, the more the inks creep apart, but never past 0.1 before she speaks.
//
// Ending A, keep it: the tube comes out, small tastes from a spoon, she hums the half he never
// learned, the print stays in line. Ending B, take it back: the tube stays, the morning drifts
// again, he hums and she hums along out of tune. Either way, he opens the box: he kept every note.
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using static M;

public class Chapter4 : FrontRoom
{
    const float CreepMax = 0.1f, CreepSeconds = 90;   // how long waiting takes to reach the most it can creep
    float baseDrift, creep; bool waiting;

    public Chapter4(Parts p) : base(p)
    {
        number = 4;
        sections = new[] { "wake", "mitt", "bag", "son", "choice", "ending" };
        scenes = new() { ["wake"] = WakeScene, ["mitt"] = MittScene, ["bag"] = BagScene, ["son"] = SonScene, ["choice"] = ChoiceScene, ["ending"] = EndingScene };
    }

    protected override void ResetChapter() { base.ResetChapter(); dim = 0.85f; baseDrift = creep = 0; waiting = false; }

    protected override void PlaceFor()
    {
        PlaceHer(From("son") ? "sitUp" : "propped", From("bag") ? "L" : "LR", true);
        DressSon();
        looseMitt = From("bag");
        bag = From("son") ? "lap" : "floor";
        if (From("choice")) { son.Place("kneel", Front.Kneel); box = "bed"; Give("sonR", "copy"); return; }
        SonInChair("asleep");
        son.eyesClosed = true;
        box = "lap";
        // His hands rest on the box; the near one hangs by her bed.
        Hand("sonL", () => OnBox(0.12f, 0.11f)); Hand("sonR", V(-1.28f, 0.66f, -0.84f));
        if (From("son")) Give("herR", "copy");
    }

    protected override float DriftNow() { float b = Max(baseDrift, creep); return Drift.Compute(b, b, 0, SpikeNow, humDip); }
    protected override void ChapterUpdate(float dt) { base.ChapterUpdate(dt); if (waiting) creep = Min(CreepMax, creep + CreepMax / CreepSeconds * dt); }

    // ---------- The scenes ----------

    IEnumerator WakeScene()
    {
        SetControl(false, false);
        fadeRate = 0.25f;
        yield return Until(() => fade < 0.3f);
        yield return Say("c4_wake");
        // Everything is sharp. She looks about; then her eyes find him.
        Hint(LookHint);
        float t = 0;
        yield return Each(dt => (t += dt) > 14 || (t > 5 && Abs(looked) > 0.6f));
        Hint(null);
        LookAtSon();
        yield return Wait(2.2f);
        yield return Say("c4_son_seen");
        yield return Wait(0.4f);
    }

    IEnumerator MittScene()
    {
        SetControl(false, false);
        Look(() => her.Point("gripR"));
        float wig = 0, p = 0, travel = 0, noise = 0, lastDir = 0; string lastKey = null;
        // Up where she can see them, one mitt over the other.
        Hand("herR", () => InFront(0.07f + wig * 0.035f + p * 0.05f, -0.29f + Abs(wig) * 0.012f, 0.36f));
        Hand("herL", () => InFront(0.03f, -0.32f, 0.36f));
        yield return Wait(1.6f);
        Hint("Work her hand free: tap <kbd>A</kbd> and <kbd>D</kbd>, or move the mouse from side to side");
        frozenLook = true;       // the mouse moves her hand now, not her head
        input.TakeMoveX();
        yield return Each(dt =>
        {
            float got = 0;
            foreach (var (key, d) in new[] { ("left", -1), ("right", 1) }) if (input.Consume(key)) { if (lastKey != key) got += 0.07f; lastKey = key; wig = d; }
            float mx = input.TakeMoveX();
            if (Abs(mx) > 0.5f)
            {
                float dir = Mathf.Sign(mx);
                travel += Abs(mx);
                if (dir != lastDir) { if (lastDir != 0 && travel > 24) got += 0.055f; lastDir = dir; travel = 0; }
                wig = Clamp(wig + dir * 0.25f, -1, 1);
            }
            // Holding E works it free too, slowly.
            if (input.IsHeld("use")) { got += dt / 9; wig = Sin(elapsed * 9); }
            p = Min(1, p + got);
            noise -= dt;
            if (got > 0.02f && noise <= 0) { sound.Rustle(); noise = 0.35f; }
            wig *= Mathf.Exp(-4 * dt);
            return p >= 1;
        });
        Hint(null);
        frozenLook = false;
        DressHer("night", "loose", mitts: "L", tube: true);
        looseMitt = true;
        sound.Slide();
        yield return Wait(0.8f);
        yield return Say("c4_mitt_free");
        Hand("herR"); Hand("herL");
    }

    IEnumerator BagScene()
    {
        SetControl(false, false);
        blanket.Move("lap");
        yield return HoldPose("sitUp", null, 2.6f, HoldTo("to sit up"));
        Look(Front.Bag.Plus(0, 0.3f, 0));
        yield return Tap("<kbd>E</kbd> or click: reach for her bag", "bag");
        // Her hand stays on the handle the whole way up to her lap.
        Hand("herR", () => BagSpot().Plus(0, 0.34f, 0));
        yield return Tween(1, e => { her.lean = 0.3f * e; her.hunch = 0.1f * e; });
        sound.Rustle();
        bag = "lift";
        yield return Tween(1.1f, e => { bagLift = e; her.lean = 0.3f * (1 - e); her.hunch = 0.1f * (1 - e); });
        bag = "lap";
        Vector3 OnBag(float dy = 0, float dz = 0) => BagSpot().Plus(-0.03f, 0.24f + dy, -0.02f + dz);
        Hand("herR", () => OnBag());
        Look(() => BagSpot().Plus(0, 0.18f, 0));
        yield return Wait(0.8f);
        yield return Say("c4_bag");

        // The lining.
        float acc = 0;
        yield return Hold(3, HoldTo("to open the lining"), (p, h, dt) =>
        {
            if (h) Hand("herR", () => OnBag(-0.04f, Sin(elapsed * 6) * 0.05f)); else Hand("herR", () => OnBag());
            if (h && (acc += dt) > 0.5f) { acc = 0; sound.Rustle(); }
        });
        Give("herR", "copy");
        Hand("herR", ReadingAt);
        sound.Rustle();
        yield return Wait(0.9f);
        var signed = save.facts.ch1.signature; var copy = MakeDoc("doc_copy", "copy");
        copy.signLabel = "Signed"; copy.witnesses = 2; copy.witnessP = new[] { 1f, 1f }; copy.signature = signed.Count > 0 ? signed : null;
        Card.Open(copy);
        if (signed.Count == 0) Card.AutoSign(1);
        yield return Wait(2.2f);
        yield return Say("c4_found");
        yield return Tap("<kbd>E</kbd> or click to put it down", "next");
        Card.Hide();
        yield return Wait(0.4f);
    }

    IEnumerator SonScene()
    {
        SetControl(false, false);
        // He is right there, his hand on the edge of her bed.
        Give("herR", null); Give("herL", "copy");
        Hand("herR"); Hand("herL", () => InFront(-0.1f, -0.42f, 0.34f));
        Look(() => son.Point("gripR"));
        targets = new() { new() { id = "sonHand", at = () => son.Point("gripR"), range = 9, label = "Touch his hand" } };
        yield return Tap("<kbd>E</kbd> or click: touch his hand", "sonHand");
        targets = new();
        Hand("herR", () => son.Point("gripR").Plus(0, 0.045f, 0));
        yield return Wait(1.1f);
        LookAtSon();
        yield return Say("c4_wake_him");
        // He wakes.
        sound.StopBreath();
        son.eyesClosed = false;
        son.SetPose("armchair", 1.2f);
        SonLooksAtHer();
        yield return Wait(1.4f);
        Hand("herR");
        son.Mood(worry: 0.8f, smile: 0.2f);
        yield return Say("c4_he_wakes");
        // He puts the box on the bed by her feet, and kneels where she can see him.
        box = "held";
        Hand("sonL"); Hand("sonR");
        son.SetPose("stand", 0.8f, new At { x = -0.6f, z = -0.42f });
        yield return Wait(0.9f);
        son.TurnToward(Front.Box);
        son.SetPose("bend", 0.7f);
        yield return Wait(0.8f);
        box = "bed";
        sound.Rustle();
        son.SetPose("stand", 0.6f);
        yield return Wait(0.6f);
        yield return SonTo(Front.Kneel.Pos, Front.Kneel.yaw);
        son.SetPose("kneel", 0.9f, Front.Kneel);
        LookAtSon();
        yield return Wait(1.2f);
        // She shows him.
        Give("herL", null); Give("herR", "copy");
        Hand("herL");
        Vector3 Between() => Vector3.Lerp(her.Point("chest"), son.Point("chest"), 0.5f);
        Hand("herR", () => Between());
        yield return Say("c4_show_her");
        Hand("sonR", () => Between());
        yield return Wait(0.8f);
        Give("herR", null); Give("sonR", "copy");
        sound.Rustle();
        Hand("herR"); Hand("sonR", HeReads);
        SonLooks(() => son.Point("gripR"));
        yield return Wait(1.6f);
        son.Mood(worry: 1, sad: 0.8f);
        yield return Say("c4_show_son");
        SonLooksAtHer();
        yield return Wait(0.4f);
        yield return Say("c4_ask");
    }
    Reach HeReads() => son.ToWorld(-0.1f, 0.86f, 0.34f);

    IEnumerator ChoiceScene()
    {
        SetControl(false, false);
        SonLooksAtHer(); LookAtSon();
        son.Mood(worry: 1, sad: 0.5f);
        Hand("sonR", HeReads);
        waiting = true;
        yield return Choose(("keep", "Take it out."), ("take_back", "Leave it in. Stay."));
        waiting = false;
        facts.ch4.promise = picked;
        // Whatever crept apart while she waited settles again.
        float from = creep;
        yield return Tween(1.5f, e => creep = from * (1 - e));
    }

    IEnumerator EndingScene()
    {
        if (facts.ch4.promise == "") facts.ch4.promise = save.facts.ch4.promise == "take_back" ? "take_back" : "keep";
        SetControl(false, false);
        yield return facts.ch4.promise == "keep" ? KeepEnding() : StayEnding();
    }

    // He takes her hand.
    IEnumerator TakeHand()
    {
        Give("sonR", null);
        Hand("herR", V(-1.42f, 0.78f, -0.95f));
        Hand("sonR", () => her.Point("gripR").Plus(0, 0.04f, 0.03f)); Hand("sonL", () => her.Point("gripR").Plus(0.03f, -0.03f, 0.03f));
        yield return Wait(0.8f);
    }

    // ---------- Ending A: keep it ----------

    IEnumerator KeepEnding()
    {
        yield return Say("c4_keep");
        yield return TakeHand();
        yield return Say("c4_keep_son");
        yield return Wait(1.2f);
        yield return ToMorning("c4_keep_morning", () =>
        {
            // The tube is gone, and the mitts. She lies back on the pillows.
            PlaceHer("propped");
            son.Place("kneel", Front.Kneel);
            son.Mood(worry: 0.6f, smile: 0.3f);
        });

        // Small tastes from a spoon.
        Give("sonR", "spoon");
        spoonOn = "full";
        Hand("sonR", () => SonGrip(SpoonTarget()));
        yield return Say("c4_taste");
        yield return Tap("<kbd>E</kbd> or click: a taste", "taste");
        Hand("sonR", () => SonGrip(SpoonTarget(true)));
        yield return Wait(1);
        spoonOn = "empty";
        sound.Clink();
        yield return Wait(0.8f);
        Hand("sonR");
        yield return Wait(1.2f);
        Give("sonR", null);
        spoonOn = "none";

        // He hums the half he knows. She can hum the rest.
        LookAtSon();
        StartSong(1);
        yield return Until(SongOver);
        StopSong();
        yield return HumTheRest();
        son.Mood(smile: 0.6f, worry: 0.6f);
        yield return Say("c4_keep_song");
        yield return OpenBox();
        yield return Closing("c4_keep_end");
    }

    // She hums the second half, the part he never learned. If the player never holds H,
    // she hums it anyway after a while. Once begun it carries on by itself.
    IEnumerator HumTheRest()
    {
        SetControl(false, false, null, true);
        Hint("Hold <kbd>H</kbd> or the right mouse button to hum the rest");
        float t = 0;
        yield return Each(dt => (t += dt) > 15 || humming);
        Hint(null);
        SetControl(false, false);
        yield return Wait(0.05f);     // the hum key has let go of her voice by now
        sound.Sing("her", "herB", 0.1f, 1, false);
        yield return Wait(Sound.Seconds(Sound.PhraseB) + 0.8f);
        sound.StopVoice("her");
    }

    // ---------- Ending B: take it back ----------

    IEnumerator StayEnding()
    {
        yield return Say("c4_stay");
        yield return TakeHand();
        yield return Say("c4_stay_son");
        yield return Wait(1.2f);
        yield return ToMorning("c4_stay_morning", () =>
        {
            // The tube stays. The mitts go back on. The print drifts again.
            PlaceHer("propped", "LR", true);
            SonInChair();
            son.Mood(worry: 0.6f, smile: 0.3f);
            Hand("sonR", V(-1.22f, 0.7f, -0.88f)); Hand("herR", V(-1.24f, 0.75f, -0.95f));
            baseDrift = 0.6f; split = 0.01f;
        });

        // He hums. She can hum along, out of tune.
        SetControl(false, false, null, true);
        Hint("Hold <kbd>H</kbd> or the right mouse button to hum along");
        StartSong(2, "herFlat");
        yield return Each(_ => { if (humming) Hint(null); return SongOver(); });
        Hint(null);
        bool hummed = StopSong() >= Tuning.HumAlong;
        SetControl(false, false);
        facts.ch4.hummedAlong = hummed;
        if (hummed) yield return Say("c4_stay_song"); else yield return Wait(0.8f);
        Hand("herR");
        yield return OpenBox();
        yield return Closing("c4_stay_end");
    }

    // ---------- Both endings ----------

    // Dark, a line of narration, then morning light.
    IEnumerator ToMorning(string knot, Action setUp)
    {
        yield return FadeOut(0.5f);
        reach.Clear(); held.Clear();
        looseMitt = false; bag = "floor"; box = "bed"; boxOpen = 0;
        setUp();
        SonLooksAtHer(); LookAtSon();
        yield return Say(knot);
        dim = 0.15f; dawn = 1;
        fadeRate = 0.35f; fadeTarget = 0;
        yield return Until(() => fade < 0.15f);
        yield return Wait(0.8f);
    }

    // He opens the box. He kept every note.
    IEnumerator OpenBox()
    {
        SonLooks(BoxPoint);
        LookBetween(() => BoxPoint().Plus(0, 0.1f, 0), 0.45f);
        Hand("sonR", () => BoxPoint().Plus(-0.02f, 0.16f, 0.1f));
        yield return Wait(1);
        yield return Tween(1.4f, e => boxOpen = e);
        sound.Rustle();
        Hand("sonR");
        yield return Say("c4_box");
        noteAnchor = BoxPoint().Plus(0, 0.32f, 0);
        foreach (var id in notes.Where(n => n != "bed").Prepend("bed").Take(3)) { yield return Say("note_" + id); yield return Wait(0.3f); }
        noteAnchor = null;
        SonLooksAtHer(); LookAtSon();
        yield return Wait(0.6f);
    }

    IEnumerator Closing(string knot)
    {
        yield return Wait(1);
        yield return FadeOut(0.2f);
        yield return Say(knot);
        yield return Wait(1.5f);
    }
}
