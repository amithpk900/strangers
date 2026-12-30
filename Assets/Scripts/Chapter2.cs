// Chapter 2, "The spoon": one day, from waking to night.
//
// Morning: her son gets her up, helps with her teeth, her buttons, her hair, her tablets,
// and she feeds herself. The day passes. Dusk: he feeds her, she goes looking for home,
// the rug is a hole, he hums, one more spoon, night.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static M;

public class Chapter2 : Stage
{
    static readonly string[] Morning = { "wake", "teeth", "dress", "walk", "hair", "pills", "breakfast", "day" };
    // Where the day stands if you jump straight to a section.
    static readonly Dictionary<string, float> Clock = new() { ["wake"] = 0, ["teeth"] = 0.03f, ["dress"] = 0.05f, ["walk"] = 0.08f, ["hair"] = 0.1f, ["pills"] = 0.12f, ["breakfast"] = 0.14f, ["day"] = 0.16f };
    static readonly Dictionary<string, (int spoons, float clock)> DuskSetup = new() { ["table"] = (0, 0), ["wander"] = (5, 60), ["rug"] = (5, 150), ["last"] = (5, 200) };
    static readonly Vector3 TableGlassAt = Spots.TableMirror.Plus(0.012f, 0.34f, 0);

    readonly Blanket blanket; readonly Curtains curtains; readonly Transform hallGlass, tableGlass;
    bool morning, sonReturning, noteRead, clothes, glassOn, mirrorOnTable; int spoons; float duskClock, dayT, dusk, wanderTime, curtain, curtainTarget, light, lid; float? dayTarget;
    string brushes, bowl, pills, plate; Vector3 cupAt;

    public Chapter2(Parts p) : base(p, "late", Spots.ChosenNotes(p.save))
    {
        number = 2;
        sections = Morning.Concat(new[] { "table", "wander", "rug", "last" }).ToArray();
        scenes = new() { ["wake"] = WakeScene, ["teeth"] = TeethScene, ["dress"] = DressScene, ["walk"] = WalkScene, ["hair"] = HairScene, ["pills"] = PillsScene, ["breakfast"] = BreakfastScene, ["day"] = DayScene,
            ["table"] = TableScene, ["wander"] = WanderScene, ["rug"] = RugScene, ["last"] = LastScene };
        blanket = MakeBlanket(Spots.Bed); curtains = MakeCurtains();
        hallGlass = AddGlass(Spots.Mirror, 0); tableGlass = AddGlass(TableGlassAt, HALF_PI, 0.62f);
        var note = Spots.Notes["bed"];
        targets = new()
        {
            new() { id = "chair", At = V(1.15f, 0.7f, -0.45f), walk = Spots.ByChair, label = "Sit down", size = 0.6f, range = 1.4f },
            new() { id = "note", At = note.at, walk = note.walk, label = "Read the note", size = 0.25f, range = 1.9f },
            new() { id = "bed", At = V(Spots.BagUnderBed.x, 0.25f, -0.8f), walk = Spots.AtBag, label = "Look under the bed", size = 0.75f, range = 1.5f },
            new() { id = "hooks", At = Spots.Hooks, walk = P(4.6f, -0.9f), label = "Coat hooks", size = 0.45f, range = 1.8f },
            new() { id = "mirror", At = Spots.Mirror, walk = P(5.9f, -0.7f), label = "The mirror", size = 0.4f, range = 1.6f },
            new() { id = "photo", At = Spots.Mother, walk = Spots.BeforeRug, label = "The photograph", size = 0.35f, range = 2.5f },
            new() { id = "door", At = V(10.5f, 1.3f, 0), walk = Spots.BeforeRug, label = "The front door", size = 0.7f, range = 3.4f },
            new() { id = "bench", At = V(6.9f, 0.55f, -1.4f), walk = P(6.75f, -0.85f), label = "Sit down", size = 0.6f, range = 1.6f },
        };
    }

    protected override void OnHalt() { events.Add("halt"); sound.Gasp(); Look(V(8.3f, 0, 0)); }

    protected override void ResetChapter()
    {
        morning = Morning.Contains(section);
        (spoons, duskClock) = DuskSetup.GetValueOrDefault(section);
        dayT = Clock.GetValueOrDefault(section, Tuning.DayEnd); dayTarget = null;
        dusk = morning ? 0 : DuskNow;
        sonReturning = noteRead = false; wanderTime = 0;
    }
    float DuskNow => Clamp01(duskClock * Tuning.DuskPerSecond + spoons * Tuning.DuskPerSpoon);

    // Put everyone and everything where a section starts.
    protected override void PlaceFor()
    {
        curtain = curtainTarget = light = section == "wake" ? 0 : 1;
        blanket.Set(section == "wake" ? "over" : From("walk") ? "made" : "back");
        brushes = "cup"; clothes = !From("walk");
        bowl = From("table") ? "none" : From("day") ? "front" : "end";
        bowlEmpty = From("day"); herSpoonFull = false;
        cupAt = Spots.Cup;
        pills = From("day") ? "away" : From("breakfast") ? "gone" : "box"; lid = 0;
        plate = From("table") ? "white" : "none"; glassOn = From("wander");
        bag = "under"; mirrorOnTable = section == "hair";
        DressHer(From("walk") ? "day" : "night", From("pills") ? "bun" : "loose");
        DressSon(towel: !From("walk"));

        var B = Spots.Bed; var edge = Spots.BedEdge;
        switch (section)
        {
            case "wake": her.Place("lie", B.hip, B.z, B.yaw); pitch = 0.02f; son.Place("stand", -3.6f, 0.55f, -HALF_PI); break;
            case "teeth": case "dress": her.Place("sitBed", edge); son.Place("stand", Spots.SonAtBed, PI); break;
            case "walk": her.Place("stand", edge.x, -0.55f, 0); son.Place("stand", edge.x, 0.35f, PI); break;
            case "hair": her.Place("table", Spots.Chair); son.Place("stand", Spots.SonBehind, -HALF_PI); break;
            case "wander": her.Place("stand", 1.05f, 0.5f, -HALF_PI); son.Place("stool", Spots.Stool); SadSon(); plate = "dark"; break;
            case "rug": her.Place("stand", Spots.BeforeRug, HALF_PI); son.Place("stand", 3.2f, 0.55f, HALF_PI); plate = "dark"; bag = "held"; break;
            case "last": her.Place("sit", Spots.Bench); son.Place("kneel", Spots.SonAtBench, PI); plate = "held"; bag = "bench"; break;
            default: her.Place("table", Spots.Chair); son.Place("stool", Spots.Stool); break;
        }
        if (bag == "held") Give("herR", "bag");
    }
    void SadSon(bool on = true) { son.neck = on ? 0.3f : 0; son.head = on ? 0.2f : 0; if (on) son.Mood(sad: 0.6f, worry: 0.7f); else son.Mood(); }

    // The clock: a slow morning, a quick afternoon, then dusk.
    protected override void UpdateClock(float dt)
    {
        if (!morning) { duskClock += dt; dusk = DuskNow; }
        else dayT = dayTarget is float to ? Approach(dayT, to, 1 / Tuning.MontageSeconds, dt) : Min(Tuning.DayEnd, dayT + Tuning.MorningPerSecond * dt);
    }
    protected override float DriftNow() => morning ? Drift.Compute(Tuning.MorningStart, Tuning.Ch2Start, dayT, SpikeNow, humDip) : Drift.Compute(Tuning.Ch2Start, Tuning.Ch2End, dusk, SpikeNow, humDip);
    protected override float MirrorSplit() => drift > Tuning.Mirror ? 0.004f + (drift - Tuning.Mirror) * 0.05f : 0;

    protected override void ChapterUpdate(float dt)
    {
        curtain = Approach(curtain, curtainTarget, 0.8f, dt);
        light = Approach(light, curtain, 0.5f, dt);
        curtains.Set(curtain);
        blanket.Update(dt, section == "wake" && her.pose != "sitBed" ? her : null);
        glass = mirrorOnTable ? tableGlass : hallGlass;
        tableGlass.gameObject.SetActive(mirrorOnTable);
        if (sonReturning && son.Arrived) { sonReturning = false; glassOn = true; Give("sonR", null); Hand("sonR"); son.SetPose("stool", 0.9f, Spots.Stool); SadSon(); }
        if (section != "wander") return;
        // Passing the mirror.
        if (Dist(her.x - 5.9f, her.z + 1) < 0.75f && control.targets.Contains("mirror") && once.Add("mirror")) events.Add("mirror");
        // Lost for a while: a gentle nudge, never a fail.
        if (bag != "under") return;
        wanderTime += dt;
        if (wanderTime > 45 && speaking == null && once.Add("lost")) Bark("lost");
        if (wanderTime > 80 && !noteRead && once.Add("nudge")) { Hint("Her note is on the wall by her bed"); hintTimer = 9; }
    }

    // Dim behind the curtains, then daylight, then the afternoon greying, then on toward night.
    protected override Color PaperColor()
    {
        if (!morning) return Color.Lerp(Tuning.Day, Tuning.Night, 0.2f + dusk * 0.68f);
        return Color.Lerp(Tuning.Dawn, Color.Lerp(Tuning.Day, Tuning.Night, Min(1, dayT) * 0.2f), her.x < -3.5f ? light : 1);
    }

    protected override void ShowThings()
    {
        var mug = Spots.Bedside.Plus(0.05f, 0, 0.06f);
        Put("brushCup", mug);
        if (brushes == "cup") Put("brushesInCup", mug);
        if (clothes) Put("clothes", V(-4.42f, 0.85f, -1.7f));
        if (bag is "under" or "bench" or "byBed") Put("bag", bag == "under" ? Spots.BagUnderBed : bag == "bench" ? Spots.BenchBag : Spots.BagByBed);
        if (mirrorOnTable) Put("tableMirror", Spots.TableMirror);
        if (pills != "away") { Put("pillBox", Spots.PillBox); Put("pillLid", Spots.PillBox.Plus(-0.029f, 0.035f, -0.019f), RX(-lid * 2)); }
        if (bowl is "end" or "front")
        {
            var at = bowl == "end" ? Spots.BowlEnd : Spots.Plate;
            Flatten(Put("bowl", at), Whiteness);
            if (!bowlEmpty) Flatten(Put("porridge", at), Whiteness);
            if (bowl == "front" && !held.ContainsKey("herR")) Put("spoon", at.Plus(0.02f, 0.002f, -0.19f), 0.15f);
        }
        if (plate == "white") Flatten(Put("whitePlate", Spots.Plate), Whiteness);
        if (plate == "dark") Put("darkPlate", Spots.Plate);
        if (plate == "floor") Put("darkPlate", V(Spots.SonAtRug.x - 0.35f, 0.002f, Spots.SonAtRug.y - 0.25f));
        if (glassOn) Put("glass", Spots.Glass);
        Put("cup", cupAt, HALF_PI);
    }

    // ---------- Morning ----------
    //
    // Her son gets her up the way carers are taught: one step at a time, showing rather than
    // telling, letting her do what she still can, never taking over. Holding E is her doing it herself.

    const float HerSide = PI;   // facing her when she sits on the edge of the bed
    Vector3 SonFront(float x, float y, float z) => son.ToWorld(x, y, z);

    IEnumerator WakeScene()
    {
        var w = Spots.Window;
        SetControl(false, false);
        fadeRate = 0.3f;
        yield return Wait(2.2f);
        // He comes in quietly and opens the curtains.
        LookAtSon();
        yield return SonToFacing(Spots.SonAtWindow, w);
        Look(V(w.x, 1.45f, w.y));
        Vector3 Rail(int s) => V(w.x + s * (0.08f + 0.42f * curtain), 1.45f, w.y + 0.14f);
        Hand("sonL", () => Rail(1)); Hand("sonR", () => Rail(-1));
        yield return Wait(0.7f);
        curtainTarget = 1;
        sound.CurtainsOpen();
        yield return Until(() => curtain >= 1);
        sound.StartBirds();
        Hand("sonL"); Hand("sonR");
        yield return Wait(0.5f);

        // To her bedside.
        SonGo(P(-6.95f, -0.42f));
        LookAtSon();
        yield return Say("m_curtains");
        yield return Until(() => son.Arrived);
        son.TurnToward(her.Point("head"));
        SonLooksAtHer();
        son.mouth = "smile";
        yield return Wait(1.4f);
        yield return Say("m_wake");

        // Sitting up: his hand behind her shoulders; she does the work.
        yield return Say("m_sit_up");
        SonGo(P(-6.35f, -0.5f));
        yield return Until(() => son.Arrived);
        son.TurnToward(P(-6, -1.3f));
        son.SetPose("bend", 0.9f);
        Hand("sonL", () => her.Point("shoulderL").Plus(0.04f, 0.02f, 0.05f));
        yield return Wait(0.8f);
        blanket.Move("lap");
        yield return HoldPose("sitUp", null, 3.2f, HoldTo("to sit up"));
        Hand("sonL");
        son.SetPose("stand", 0.9f);
        yield return Wait(0.5f);

        // Legs over the side. He folds the blanket back.
        LookAtSon();
        yield return Say("m_legs");
        Hand("sonR", V(-6.7f, 0.72f, -1));
        yield return Wait(0.6f);
        blanket.Move("back");
        sound.Rustle();
        yield return Wait(0.6f);
        Hand("sonR");
        SonGo(Spots.SonAtBed);
        yield return Until(() => son.Arrived);
        son.TurnTo(HerSide);
        HerPose("sitBed", 2.4f, Spots.BedEdge);
        yield return Until(() => !her.Moving);
        son.mouth = "neutral";
        yield return Wait(0.3f);
    }

    // Teeth: he does it with her, and she copies.
    IEnumerator TeethScene()
    {
        var mug = Spots.Bedside.Plus(0.05f, 0.16f, 0.1f);
        SetControl(false, false);
        // The toothbrushes, from the glass on the bedside table.
        SonLooks();
        yield return SonToFacing(Spots.SonAtBedside, mug.Floor());
        son.SetPose("bend", 0.7f);
        Hand("sonR", mug);
        yield return Wait(0.9f);
        brushes = "none";
        Give("sonR", "toothbrush"); Give("sonL", "toothbrush");
        Hand("sonR");
        yield return SonTo(Spots.SonAtBed, HerSide);
        SonLooksAtHer(); LookAtSon();

        // One for her: she reaches up for it.
        son.SetPose("kneel", 1);
        yield return Wait(1);
        Look(() => son.Point("chest").Plus(0, 0.16f, 0));
        Vector3 Between() => InFront(0.08f, -0.28f, 0.42f);
        Vector3 Ready() => InFront(0.13f, -0.3f, 0.3f);
        Hand("sonL", () => Between()); Hand("herR", () => Between().Plus(0, 0.02f, 0));
        yield return Wait(1);
        Give("sonL", null); Give("herR", "toothbrush");
        Hand("sonL"); Hand("herR", () => Ready());
        yield return Wait(0.4f);
        yield return Say("m_teeth");

        // He brushes slowly, so she can follow. Holding E, she brushes with him.
        Hand("sonR", () => son.Point("mouth").Plus(Sin(son.yaw) * 0.06f + 0.075f + Sin(elapsed * 11) * 0.014f, -0.015f, -0.055f));
        son.mouth = "open";
        float noise = 0;
        yield return Hold(4, HoldTo("to brush with him"), (p, h, dt) =>
        {
            if (h) Hand("herR", () => InFront(0.1f + Sin(elapsed * 13) * 0.012f, -0.13f, 0.2f)); else Hand("herR", () => Ready());
            if (h && (noise += dt) > 0.3f) { noise = 0; sound.Brush(); }
        }, giveUp: 14);
        bool done = holdDone;
        Hand("sonR");
        son.mouth = done ? "smile" : "neutral";
        facts.ch2.brushed = done;
        Hand("herR", () => Ready());
        yield return Wait(0.4f);
        yield return Say(done ? "m_teeth_done" : "m_teeth_later");

        // He takes hers back and puts them both away.
        Hand("sonL", () => Between()); Hand("herR", () => Between());
        yield return Wait(0.8f);
        Give("herR", null); Give("sonL", "toothbrush");
        Hand("sonL"); Hand("herR");
        son.mouth = "neutral";
        SonLooks();
        yield return SonToFacing(Spots.SonAtBedside, mug.Floor());
        Hand("sonR", mug);
        yield return Wait(0.7f);
        brushes = "cup";
        Give("sonR", null); Give("sonL", null);
        Hand("sonR");
        yield return Wait(0.2f);
    }

    // Dressing, the buttons, and standing up.
    IEnumerator DressScene()
    {
        SetControl(false, false);
        yield return SonTo(Spots.SonAtBed, HerSide);
        SonLooksAtHer(); LookAtSon();
        yield return Say("m_dress");
        // The clothes he laid out last night, in the order they go on.
        SonLooks();
        yield return SonTo(Spots.SonAtChest, HerSide);
        Hand("sonR", V(-4.42f, 0.95f, -1.6f));
        yield return Wait(0.7f);
        clothes = false;
        sound.Rustle();
        Hand("sonR");
        yield return SonTo(Spots.SonAtBed, HerSide);

        // Dressing happens out of sight: the picture goes dark for a moment.
        yield return FadeOut(1.6f, 0.98f);
        sound.Rustle();
        yield return Wait(0.8f);
        sound.Rustle();
        DressHer("day", "loose", 0); DressSon();
        SonLooksAtHer();
        son.SetPose("kneel", 0.1f);
        LookAtSon();
        yield return Wait(0.7f);
        fadeRate = 1; fadeTarget = 0;
        yield return Until(() => fade < 0.05f);
        fadeRate = 0.45f;

        // Her buttons, herself.
        SonLooks(() => her.Point("chest"));
        yield return Say("m_buttons");
        Look(() => InFront(0, -0.42f, 0.2f));
        Vector3 Fiddle(float side, float up) => InFront(side + Sin(elapsed * 9 + side * 40) * 0.008f, -0.27f + up - wears.buttons * 0.03f, 0.17f);
        yield return Hold(5, HoldTo("to do the buttons"), (p, h, _) =>
        {
            if (h || p > 0) { Hand("herR", () => Fiddle(0.05f, 0)); Hand("herL", () => Fiddle(-0.05f, 0.01f)); } else { Hand("herR"); Hand("herL"); }
            int n = Mathf.Min(5, Mathf.FloorToInt(p * 5.2f));
            if (n != wears.buttons) DressHer("day", "loose", n);
        });
        Hand("herR"); Hand("herL");
        facts.ch2.buttonsHerself = true;

        // One hole out. He reaches to put it right, stops, and leaves it.
        yield return Wait(0.6f);
        Hand("sonR", () => InFront(-0.02f, -0.38f, 0.36f));
        yield return Wait(1.1f);
        Hand("sonR");
        LookAtSon(); SonLooksAtHer();
        yield return Wait(0.5f);
        son.mouth = "smile";
        yield return Say("m_buttons_done");
        son.mouth = "neutral";

        // Standing, the way carers are taught: her hands on his forearms, nose over toes, a count.
        son.SetPose("stand", 0.8f);
        yield return Wait(0.8f);
        son.SetPose("offer", 0.8f, new At { z = 0.02f });
        yield return Wait(0.8f);
        Look(() => son.Point("chest").Plus(0, 0.12f, 0));
        Hand("herR", () => son.Point("forearmL").Plus(0, 0.05f, 0)); Hand("herL", () => son.Point("forearmR").Plus(0, 0.05f, 0));
        yield return Say("m_stand");
        HerPose("sitLean", 1.2f);
        yield return Wait(1.2f);
        yield return Say("m_stand_count");
        // He steps back with her as she rises.
        float z0 = son.z;
        yield return HoldPose("held", new At { z = -0.6f }, 2.8f, HoldTo("to stand up with him"), p => son.z = z0 + 0.3f * Smooth(p));
        facts.ch2.stood = true;
        LookAtSon();
        yield return Say("m_stood");
    }

    // To the table.
    IEnumerator WalkScene()
    {
        SetControl(false, false);
        Hand("herR"); Hand("herL");
        HerPose("stand", 0.6f);
        son.SetPose("stand", 0.7f);
        blanket.Move("made");
        yield return Wait(0.7f);
        SonLooks();
        SonGo(P(-4.6f, 0.55f));
        LookAtSon();
        yield return Say("m_walk");
        SetControl(true, true, new[] { "chair" });
        Hint($"Walk to the table: {WalkKeys} or click the floor");
        // He keeps a few steps ahead of her, then waits behind her chair.
        var ev = NextEvent("chair"); int leg = 0;
        var legs = new[] { P(-4.6f, 0.55f), P(-2.2f, 0.7f), P(0.4f, 0.9f), Spots.SonBehind };
        yield return Each(dt =>
        {
            float gap = Vector2.Distance(son.Pos, her.Pos);
            if (son.Arrived && leg < 3 && gap < 2.1f) SonGo(legs[++leg]);
            else if (son.Arrived && son.WantYaw == null && gap > 0.8f) son.TurnToward(her.Pos);
            if (son.Arrived) SonLooksAtHer(); else SonLooks();
            if (Vector2.Distance(her.Pos, Spots.ByChair) < 0.55f && !events.Contains("chair")) events.Add("chair");
            return ev.tick(dt);
        });
        Hint(null);
        SetControl(false, false);
        SonGo(Spots.SonBehind);
        HerPose("table", 2.2f, Spots.Chair);
        yield return Until(() => son.Arrived && !her.Moving);
        son.TurnTo(-HALF_PI);
        yield return Wait(0.6f);
    }

    // Her hair, and the song.
    IEnumerator HairScene()
    {
        SetControl(false, false);
        // A small mirror on the table, so she can watch him.
        if (!mirrorOnTable) { sound.Clink(); mirrorOnTable = true; }
        Look(Spots.TableMirror.Plus(0, 0.34f, 0));
        SonLooks(() => her.Point("top"));
        Give("sonR", "hairbrush");
        yield return Say("m_hair");

        // Long strokes from the crown down the back of her head. He hums her song.
        const float T = 1.7f;
        Hand("sonR", () =>
        {
            float u = Smooth(Min(1, Mathf.Repeat(elapsed, T) / T * 1.2f)); Vector3 top = her.Point("top").Plus(0.02f, 0.06f, 0), back = her.Point("bun").Plus(0.05f, 0, 0), low = back.Plus(0, -0.14f, 0);
            return new Reach { at = u < 0.5f ? Vector3.Lerp(top, back, u * 2) : Vector3.Lerp(back, low, u * 2 - 1), f = V(-1, -0.2f, 0), n = V(-0.6f, -0.8f, 0) };
        });
        Hand("sonL", () => her.Point("shoulderL").Plus(0.03f, 0.05f, 0));
        SetControl(false, false, null, true);
        Hint("Hold <kbd>H</kbd> or the right mouse button to hum with him");
        StartSong(1);
        int last = -1;
        yield return Each(_ =>
        {
            int k = Mathf.FloorToInt(elapsed / T);
            if (k != last) { last = k; sound.HairStroke(); }
            her.mouth = son.mouth = humming ? "smile" : "neutral";
            return SongOver();
        });
        float share = StopSong();
        Hint(null);
        SetControl(false, false);
        her.mouth = son.mouth = "neutral";
        facts.ch2.morningHum = share >= Tuning.HumAlong; facts.ch2.morningHumShare = share;

        // Her hair up. He is not good at it, so the bun sits a little crooked.
        Give("sonR", null);
        Vector3 Knot(int s) => her.Point("bun").Plus(0.03f, Sin(elapsed * 7 + s) * 0.012f, s * 0.04f);
        Hand("sonR", () => Knot(-1)); Hand("sonL", () => Knot(1));
        yield return Wait(2.6f);
        DressHer();
        sound.Rustle();
        yield return Wait(0.5f);
        Hand("sonR"); Hand("sonL");
        son.mouth = "smile";
        yield return Say("m_hair_done");
        son.mouth = "neutral";
    }

    // Tablets and the cup.
    IEnumerator PillsScene()
    {
        var box = Spots.PillBox.Plus(-0.03f, 0.05f, 0);
        SetControl(false, false);
        if (son.pose != "stool")
        {
            mirrorOnTable = false;
            yield return SonTo(Spots.StoolSide, Spots.Stool.yaw);
            son.SetPose("stool", 0.9f, Spots.Stool);
            SonLooksAtHer();
        }
        LookBetween(() => box, 0.45f);
        yield return Wait(0.8f);
        // Today's lid on the pill box.
        SonLooks(box); Hand("sonR", box);
        yield return Wait(0.8f);
        sound.Click();
        lid = 1;
        yield return Wait(0.6f);
        Give("sonR", "tablets");
        SonLooksAtHer();
        Hand("sonR", () => new Reach { at = InFront(0.12f, -0.26f, 0.42f), n = V(0, 1, 0), curl = 0.25f });
        son.lean = 0.2f;
        yield return Wait(0.6f);
        yield return Say("m_pills");
        yield return Tap("<kbd>E</kbd> or click to take the tablets", "tablets");
        Hand("herR", () => InFront(0.12f, -0.23f, 0.4f));
        yield return Wait(0.8f);
        Give("sonR", null); Give("herR", "tablets");
        Hand("sonR");
        son.lean = 0;
        Hand("herR", () => new Reach { at = InFront(0.04f, -0.17f, 0.19f), n = V(0, 1, 0) - Ahead() * 0.6f, curl = 0.4f });
        yield return Wait(0.9f);
        Give("herR", null);
        pills = "gone";
        Hand("herR");
        yield return Wait(0.4f);

        // Water, from the cup with two handles.
        yield return Say("m_cup");
        yield return Tap("<kbd>E</kbd> or click to drink", "cup");
        Vector3 Lips() => InFront(0, -0.2f, 0.21f);
        Vector3 Across(float s) => InFront(s, 0, 0) - InFront(0, 0, 0);
        Reach Handle(int s) => new() { at = cupAt.Plus(0, 0.055f, 0) + Across(s * 0.075f), n = Across(-s), f = Ahead().Plus(0, 0.3f, 0), curl = 0.7f };
        Look(() => cupAt.Plus(0, 0.08f, 0));
        Hand("herR", () => Handle(1)); Hand("herL", () => Handle(-1));
        yield return Wait(0.9f);
        yield return Tween(1.1f, e => cupAt = Vector3.Lerp(Spots.Cup, Lips(), e));
        sound.Sip();
        yield return Wait(0.8f);
        sound.Sip();
        yield return Wait(0.6f);
        var up = cupAt;
        yield return Tween(1, e => cupAt = Vector3.Lerp(up, Spots.Cup, e));
        Hand("herR"); Hand("herL");
        LookBetween(() => box, 0.45f);
        Hand("sonR", box);
        yield return Wait(0.7f);
        lid = 0;
        sound.Click();
        Hand("sonR");
        yield return Wait(0.4f);
    }

    // Breakfast: she feeds herself.
    IEnumerator BreakfastScene()
    {
        Vector3 at = Spots.Plate, end = Spots.BowlEnd;
        SetControl(false, false);
        SonLooks();
        // He brings the porridge from where it was cooling at the end of the table.
        son.SetPose("stand", 0.8f);
        yield return Wait(0.7f);
        yield return SonToFacing(Spots.AtBowlEnd, end.Floor());
        Hand("sonR", end.Plus(0, 0.05f, -0.1f));
        yield return Wait(0.7f);
        bowl = "held";
        Give("sonR", "bowl");
        Hand("sonR", () => SonFront(-0.1f, 1.08f, 0.34f));
        yield return SonTo(Spots.StoolSide, 0);
        son.SetPose("bend", 0.6f);
        Hand("sonR", at.Plus(-0.02f, 0.06f, -0.12f));
        yield return Wait(0.8f);
        sound.Clink();
        bowl = "front";
        Give("sonR", null); Hand("sonR");
        son.SetPose("stool", 0.9f, Spots.Stool);
        SonLooksAtHer();
        yield return Wait(0.7f);
        yield return Say("m_breakfast");

        // She picks up her spoon.
        Look(at.Plus(0, 0.05f, 0));
        Hand("herR", at.Plus(0.05f, 0.04f, -0.18f));
        yield return Wait(0.9f);
        Give("herR", "selfSpoon");
        Hand("herR", at.Plus(0.2f, 0.1f, -0.14f));
        yield return Wait(0.5f);
        for (int i = 1; i <= 3; i++)
        {
            yield return Tap(i == 1 ? "<kbd>E</kbd> or click to eat" : null, "eat");
            Hand("herR", at.Plus(0.09f, 0.11f, -0.03f));
            yield return Wait(0.9f);
            sound.Clink();
            herSpoonFull = true;
            Hand("herR", () => InFront(0.05f, -0.14f, 0.24f));
            yield return Wait(1.1f);
            herSpoonFull = false;
            yield return Wait(0.4f);
            Hand("herR", at.Plus(0.2f, 0.1f, -0.14f));
            yield return Wait(0.7f);
            if (i == 1) LookBetween(() => at, 0.45f);
            yield return Say("m_eat_" + i);
        }
        facts.ch2.ateHerself = true;
        bowlEmpty = true;
        Hand("herR", at.Plus(0.06f, 0.05f, -0.18f));
        yield return Wait(0.7f);
        Give("herR", null); Hand("herR");
        yield return Wait(0.4f);
    }

    // The day goes by.
    IEnumerator DayScene()
    {
        SetControl(false, false);
        SonLooks();
        // He clears the table.
        son.SetPose("bend", 0.8f, new At { x = Spots.StoolSide.x, z = Spots.StoolSide.y, yaw = 0 });
        yield return Wait(0.8f);
        Hand("sonR", Spots.Plate.Plus(-0.02f, 0.06f, -0.12f));
        yield return Wait(0.7f);
        bowl = "held";
        Give("sonR", "bowl");
        pills = "away";
        Hand("sonR", () => SonFront(-0.1f, 1.08f, 0.34f));
        SonGo(Spots.AtCupboard);
        // The light moves; the clock ticks; she dozes; the rain comes.
        dayTarget = 1;
        sound.StopBirds();
        float acc = 0; bool rain = false; int back = 0;
        yield return Each(dt =>
        {
            if ((acc += dt) >= 1) { acc -= 1; sound.ClockTick(); }
            if (!rain && dayT > 0.45f) { rain = true; sound.StartRain(0.04f); }
            if (back == 0 && son.Arrived) { back = 1; bowl = "none"; Give("sonR", null); Hand("sonR"); SonGo(Spots.StoolSide); }
            else if (back == 1 && son.Arrived) { back = 2; son.SetPose("stool", 0.9f, Spots.Stool); }
            // Her eyelids get heavy.
            fadeTarget = dayT > 0.6f ? 1 : 0; fadeRate = 0.28f;
            return dayT >= 1 && back == 2 && !son.Moving;
        });
        yield return Until(() => fade > 0.97f);
        yield return Wait(0.8f);
        // Dusk. He brings her plate; this time she will not manage the spoon.
        sound.StartRain(0.022f);
        morning = false; duskClock = 0; dusk = 0; spoons = 0; plate = "white"; fadeTarget = 0; fadeRate = 0.5f;
        yield return Until(() => fade < 0.05f);
        fadeRate = 0.45f;
    }

    // ---------- Dusk: he feeds her now ----------

    static Vector3 OnTable => Spots.Plate;

    IEnumerator DarkPlate()
    {
        // He fetches a dark plate from the cupboard with the plate picture on it.
        Hand("sonR"); Give("sonR", null);
        spoonOn = "none";
        SonLooks();
        yield return SonTo(Spots.AtCupboard, PI);
        Hand("sonR", V(2.7f, 1.1f, -1.5f));
        yield return Wait(0.9f);
        sound.Clink();
        plate = "none";
        Give("sonR", "darkPlate");
        Hand("sonR", () => SonFront(-0.1f, 1.05f, 0.32f));
        yield return SonTo(Spots.StoolSide, 0);
        son.SetPose("bend", 0.6f);
        Hand("sonR", OnTable.Plus(0, 0.04f, -0.12f));
        yield return Wait(0.8f);
        sound.Clink();
        Give("sonR", null);
        plate = "dark";
        Hand("sonR");
        son.SetPose("stool", 0.9f, Spots.Stool);
        SonLooksAtHer();
        yield return Wait(0.7f);
        yield return Say("plate_swap");
    }

    IEnumerator TableScene()
    {
        SetControl(false, false);
        SonLooksAtHer();
        LookBetween(() => OnTable, 0.45f);
        yield return Wait(2.2f);
        yield return Say("offer");
        for (int i = 1; i <= 5; i++)
        {
            yield return Scoop(() => OnTable);
            yield return Tap(i == 1 ? "<kbd>E</kbd> or click to take the spoon" : null, "spoon");
            yield return TakeSpoon();
            spoons = i;
            yield return Wait(0.5f);
            if (i is 2 or 4)
            {
                Cough(true);
                son.Mood(worry: 1);
                yield return Wait(1.2f);
                yield return Say("cough");
                son.Mood();
            }
            else { Cough(false); yield return Wait(0.6f); }
            if (i is 1 or 3 or 4) yield return Say("spoon_" + i);
            if (plate == "white" && Whiteness < Tuning.PlateSwapBelow && i < 5) yield return DarkPlate();
            yield return Wait(0.6f);
        }
        if (plate == "white") yield return DarkPlate();
        yield return Say("spoon_5");
        LookAtSon();
        son.Mood(worry: 0.8f, sad: 0.5f);
        yield return Say("who_are_you");
        // He goes for water. She is left at the table.
        Give("sonR", null);
        spoonOn = "none";
        SonLooks();
        yield return SonTo(Spots.AtCupboard, PI);
        Hand("sonR", V(2.3f, 1.05f, -1.5f));
        yield return Wait(0.9f);
        sound.Pour();
        Give("sonR", "glass");
        Hand("sonR", () => SonFront(-0.12f, 1.12f, 0.3f));
        yield return Wait(0.6f);
        yield return Say("wants_home");
        HerPose("stand", 1.8f, new At { x = Spots.ByChair.x, z = Spots.ByChair.y, yaw = -HALF_PI });
        yield return Wait(1.2f);
        son.TurnToward(her.Pos);
        SonLooksAtHer(); LookAtSon();
        yield return Say("you_are_home");
        SonLooks();
        yield return Until(() => !her.Moving);
    }

    IEnumerator MirrorLine() => Say(drift > Tuning.Mirror ? "mirror_stranger" : "mirror_self");

    // She goes looking for home.
    IEnumerator WanderScene()
    {
        var everything = new[] { "note", "bed", "hooks", "mirror", "photo", "door" };
        SetControl(true, true, everything);
        Hint($"{WalkKeys} or click to walk, <kbd>E</kbd> or click to use"); hintTimer = 8;
        // He puts the water down and sits, with his head down.
        if (held.GetValueOrDefault("sonR") == "glass") { SonGo(Spots.StoolSide); sonReturning = true; }
        while (true)
        {
            var ev = NextEvent(everything.Append("halt").ToArray());
            yield return ev.tick;
            switch (ev.id)
            {
                case "note":
                    sound.Rustle();
                    noteAnchor = Spots.Notes["bed"].at.Plus(0, 0.12f, 0);
                    yield return Say(noteRead ? "note_again" : "note");
                    noteRead = true;
                    break;
                case "bed":
                    if (bag != "under") { yield return Say("bed_empty"); break; }
                    var b = Spots.BagUnderBed;
                    SetControl(false, false);
                    yield return HerTo(Spots.AtBag, PI);
                    HerPose("crouch", 1.2f);
                    Look(b.Plus(0, 0.2f, 0));
                    Hand("herR", b.Plus(0, 0.3f, 0.02f));
                    yield return Wait(1.5f);
                    sound.Rustle();
                    bag = "held"; Give("herR", "bag");
                    Hand("herR", () => InFront(0.12f, -0.36f, 0.34f));
                    yield return Wait(0.7f);
                    HerPose("stand", 1.3f);
                    yield return Wait(0.8f);
                    LookLevel();
                    yield return Say("bag");
                    Hand("herR");
                    SetControl(true, true, everything.Where(x => x != "bed"));
                    break;
                case "hooks": case "photo": yield return Say(ev.id); break;
                case "mirror": yield return MirrorLine(); break;
                case "door": if (bag != "held") yield return Say("not_without_bag"); else GoTo(P(9.9f, 0)); break;
                case "halt":
                    SetControl(false, false);
                    yield return Wait(0.9f);
                    yield return Say("rug_hole");
                    if (bag == "held") yield break;
                    yield return Say("not_without_bag");
                    SetControl(true, true, everything);
                    break;
            }
        }
    }

    // The rug is a hole. He stops arguing and sits on the floor by it.
    IEnumerator RugScene()
    {
        SetControl(false, false);
        Hint(null);
        sonReturning = false;
        SadSon(false);
        if (held.GetValueOrDefault("sonR") == "glass") { Give("sonR", null); glassOn = true; }
        Hand("sonR");
        // He takes the dark plate with him, and comes round to where she can see him.
        plate = "held"; Give("sonL", "darkPlate");
        son.speed = 1.6f;
        SonGo(Spots.SonAtRug);
        yield return Until(() => son.x > 5.4f);
        LookAtSon();
        yield return Until(() => son.Arrived);
        son.speed = Tuning.SonWalk;
        son.TurnToward(her.Pos);
        SonLooksAtHer();
        son.Mood(worry: 0.8f);
        yield return Wait(0.6f);
        yield return Say("son_arrives");
        son.Mood(worry: 0.4f, smile: 0.2f);
        son.SetPose("floor", 1.6f);
        LookAtSon();
        yield return Wait(1.2f);
        Give("sonL", null); plate = "floor";
        yield return Wait(0.8f);

        // The song: he hums the first half, twice. She can hum along.
        SetControl(false, false, null, true);
        Hint("Hold <kbd>H</kbd> or the right mouse button to hum along");
        StartSong(2);
        yield return Each(_ => { son.mouth = humming ? "smile" : "neutral"; son.tilt = Sin(elapsed * 1.9f) * 0.05f; return SongOver(); });
        son.tilt = 0;
        float share = StopSong(); bool hummed = share >= Tuning.HumAlong;
        Hint(null);
        SetControl(false, false);
        facts.ch2.hummedAlong = hummed; facts.ch2.humShare = share;
        yield return Wait(0.6f);
        son.mouth = "smile";
        yield return Say(hummed ? "after_hum_yes" : "after_hum_no");
        yield return Wait(0.5f);
        yield return Say("come_sit");
        son.mouth = "neutral";
        var near = new[] { "bench", "mirror", "hooks", "photo" };
        Look(V(6.8f, 0.6f, -1.4f));
        SetControl(true, true, near);
        Hint("Walk to the bench");
        while (true)
        {
            var ev = NextEvent(near.Append("halt").ToArray());
            yield return ev.tick;
            if (ev.id == "bench") break;
            if (ev.id == "mirror") yield return MirrorLine();
            if (ev.id is "hooks" or "photo") yield return Say(ev.id);
        }
        Hint(null);
        SetControl(false, false);
        HerPose("sit", 1.8f, Spots.Bench);
        yield return Wait(1.4f);
        Give("herR", null); bag = "bench";
        son.SetPose("stand", 1);
        plate = "held"; Give("sonL", "darkPlate");
        yield return Wait(1);
        yield return SonTo(Spots.SonAtBench, PI);
        son.SetPose("kneel", 0.9f);
        LookAtSon();
        yield return Wait(0.9f);
    }

    // One more spoon, and night.
    IEnumerator LastScene()
    {
        SetControl(false, false);
        SonLooksAtHer();
        LookBetween(() => son.Point("gripL"), 0.35f);
        Give("sonL", "darkPlate");
        Hand("sonL", () => InFront(-0.06f, -0.42f, 0.52f));
        yield return Scoop(() => son.Point("gripL").Plus(0, 0.01f, 0));
        yield return Say("last_spoon");
        yield return Tap("<kbd>E</kbd> or click to take the spoon", "spoon");
        yield return TakeSpoon();
        facts.ch2.lastSpoon = true;
        son.mouth = "smile";
        yield return Wait(0.8f);
        yield return Say("there");
        yield return Wait(0.6f);
        nightTarget = 1;
        sound.SetRoom(0.025f);
        sound.StopRain();
        yield return Until(() => night > 0.97f);
        bag = "byBed";
        sound.StartBreath();
        yield return Wait(1.5f);
        yield return Say("night");
        yield return Wait(3.5f);
    }

    // He fills the spoon, then holds it out to her.
    IEnumerator Scoop(Func<Vector3> from)
    {
        Give("sonR", "spoon");
        spoonOn = "empty";
        son.lean = 0.28f;
        SonLooks(from);
        Hand("sonR", () => from().Plus(-Sin(son.yaw) * 0.08f, 0.09f, -Cos(son.yaw) * 0.08f));
        yield return Wait(0.9f);
        sound.Clink();
        spoonOn = "full";
        SonLooksAtHer();
        Hand("sonR", () => SonGrip(SpoonTarget()));
        yield return Wait(1);
    }
    // She leans in and takes it: the spoon stops just below her sight and comes back empty.
    IEnumerator TakeSpoon()
    {
        Hand("sonR", () => SonGrip(SpoonTarget(true)));
        son.mouth = "open";               // people do this when they feed someone
        yield return Wait(0.6f);
        spoonOn = "empty";
        son.mouth = "neutral";
        yield return Wait(0.35f);
        Hand("sonR");
        son.lean = 0;
        yield return Wait(0.5f);
    }
}
