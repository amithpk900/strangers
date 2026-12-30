// Chapter 3, "The tube": the next day, in the front room. Drift 0.9, its worst.
//
// She can only look around. A doctor stands over the bed; words drop out. "Did she ever write
// anything down?" Her son says no. A cut: she has a tube. If the player reaches toward it, she
// pulls at it, and soft mitts go on her hands because of that reach. With mitts on, nothing can
// be held. Night: he falls asleep in the chair with a box on his lap.
//
// The controls never hurt: she just can't grip. Nothing can be failed.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static M;

public class Chapter3 : FrontRoom
{
    public Chapter3(Parts p) : base(p)
    {
        number = 3;
        sections = new[] { "doctor", "tube", "mitts", "night" };
        scenes = new() { ["doctor"] = DoctorScene, ["tube"] = TubeScene, ["mitts"] = MittsScene, ["night"] = NightScene };
        doctor.Wear(new[] { "towel", "hairLate", "lines" });
    }

    protected override void ResetChapter() { base.ResetChapter(); split = 0.024f; dim = section == "night" ? 0.75f : 0.3f; }

    protected override void PlaceFor()
    {
        PlaceHer("propped", From("mitts") ? "LR" : "", From("tube"));
        DressSon();
        doctor.Reset();
        doctor.Visible = section == "doctor";
        if (section == "doctor")
        {
            son.Place("stand", Front.SonStands, -2.9f);
            son.Mood(worry: 1);
            doctor.Place("stand", Front.Doctor);
            doctor.Update(0);
        }
        else SonInChair();
        if (section == "night") box = "lap";
    }

    protected override float DriftNow() => Drift.Compute(0.9f, 0.9f, 0, SpikeNow, humDip);
    protected override void ChapterUpdate(float dt)
    {
        if (doctor.Visible) { doctor.talking = speaking?.who == "doctor"; doctor.Update(dt); }
        base.ChapterUpdate(dt);
    }
    protected override void ShowThings()
    {
        base.ShowThings();
        if (doctor.Visible) Put("folder", doctor.ToWorld(0, 1.12f, 0.3f), RX(0.5f) * RY(doctor.yaw));
    }

    IEnumerator DoctorScene()
    {
        SetControl(false, false);
        fadeRate = 0.4f;
        // The doctor keeps looking at the papers.
        doctor.lookAt = null;
        doctor.neck = 0.35f;
        for (int s = 0; s < 2; s++) doctor.reach[s] = new Reach { at = doctor.ToWorld(s == 0 ? 0.11f : -0.11f, 1.1f, 0.26f), n = V(0, 1, 0) };
        LookAtSon();
        Hint(LookHint);
        yield return Until(() => fade < 0.1f);
        // Wait for her to look about, or a little while.
        float t = 0;
        yield return Each(dt => (t += dt) > 9 || (t > 3 && Abs(looked) > 0.5f));
        Hint(null);

        Vector3 Papers() => doctor.Point("head");
        SonLooks(() => Papers()); Look(() => Papers());
        yield return Say("c3_doctor_1");
        yield return Wait(0.4f);
        yield return Say("c3_her");
        yield return Wait(0.3f);
        // Only now does the doctor look up, and at him, not at her.
        doctor.neck = 0;
        doctor.lookAt = son.Point("head");
        yield return Say("c3_doctor_2");
        // He looks at her before he answers.
        LookAtSon(); SonLooksAtHer();
        son.Mood(worry: 1, sad: 0.7f);
        yield return Wait(1.8f);
        SonLooks(() => Papers());
        yield return Say("c3_son_no");
        Look(() => Papers());
        yield return Say("c3_doctor_3");
        yield return Wait(0.4f);
        doctor.lookAt = null;
        doctor.reach[0] = doctor.reach[1] = null;
        // A cut.
        yield return FadeOut(0.7f);
        doctor.Visible = false;
        SonInChair();
        SonLooks();
        yield return Wait(0.8f);
    }

    IEnumerator TubeScene()
    {
        SetControl(false, false);
        DressHer("night", "loose", tube: true);
        fadeRate = 0.5f; fadeTarget = 0;
        son.Mood(worry: 0.8f, sad: 0.4f);
        yield return Until(() => fade < 0.1f);
        yield return Wait(2.5f);

        // Her hand goes up to her face. The player's reach, or, after a while, her own.
        float p = 0, tug = 0;
        Hand("herR", () => Vector3.Lerp(InFront(0.14f, -0.42f, 0.36f), InFront(0.09f, -0.1f, 0.15f), p) + Ahead() * Abs(Sin(tug * 7)) * 0.05f);
        yield return Hold(3, HoldTo("to raise her hand"), (prog, h, dt) => p = h ? prog : Max(prog, p - dt * 0.2f), giveUp: 25);
        if (!holdDone) yield return Tween(2.2f, e => p = Max(p, e));
        p = 1;

        // She pulls at it.
        spike = 0.2f;
        sound.Rustle();
        yield return Tween(1.4f, e => tug = e * 3);
        tug = 0;
        // He is there at once, and his hand stops hers.
        LookAtSon();
        son.speed = 1.7f;
        son.Mood(worry: 1, sad: 0.6f);
        yield return SonToFacing(P(-1.45f, -0.42f), P(-1.5f, -1.3f));
        son.speed = Tuning.SonWalk;
        son.SetPose("bend", 0.5f);
        SonLooksAtHer();
        Hand("sonR", () => her.Point("gripR").Plus(0, 0.02f, 0.03f));
        yield return Wait(0.6f);
        yield return Say("c3_pull");
        // He brings her hand down.
        yield return Tween(1.2f, e => p = 1 - e);
        yield return Wait(0.3f);

        // The mitts, because she reached.
        Look(() => her.Point("gripR"));
        Hand("sonL", () => her.Point("gripR").Plus(-0.05f, 0, 0.05f));
        yield return Wait(0.6f);
        sound.Rustle();
        DressHer("night", "loose", tube: true, mitts: "R");
        yield return Wait(0.9f);
        Hand("herL", () => InFront(-0.14f, -0.42f, 0.36f));
        Hand("sonL", () => her.Point("gripL").Plus(-0.05f, 0.02f, 0.05f)); Hand("sonR", () => her.Point("gripL").Plus(0.03f, 0.02f, 0.05f));
        yield return Wait(1);
        sound.Rustle();
        DressHer("night", "loose", tube: true, mitts: "LR");
        yield return Wait(0.5f);
        reach.Clear();
        LookAtSon();
        son.SetPose("stand", 0.8f);
        yield return Say("c3_mitts");
        SonLooks();
        yield return SonSits();
    }

    IEnumerator MittsScene()
    {
        SetControl(false, false);
        yield return Until(() => fade < 0.2f);
        // His hand lies on the edge of the bed, near hers.
        var near = V(-1.2f, 0.66f, -0.86f);
        Hand("sonR", near);
        SonLooksAtHer();
        yield return Wait(1.2f);
        // Three things in reach. Each one slides out of the mitt.
        var things = new Dictionary<string, (Func<Vector3> at, string label)>
        {
            ["blanket"] = (() => V(Front.Bed.hip + 0.52f, 0.8f, Front.Bed.z - 0.12f), "Hold the blanket"),
            ["hand"] = (() => son.Point("gripR"), "Hold his hand"),
            ["hair"] = (() => InFront(-0.17f, -0.16f, 0.16f), "Hold her own hair"),
        };
        targets = things.Select(k => new Target { id = k.Key, at = k.Value.at, range = 9, size = 0.14f, label = k.Value.label }).ToList();
        var left = things.Keys.ToList(); int tries = 0; float t = 0;
        while (left.Count > 0 && tries < 3)
        {
            SetControl(false, true, left);
            if (tries == 0) Hint("Look at something near her and press <kbd>E</kbd>");
            var ev = NextEvent(left.ToArray());
            yield return Each(dt => { t += dt; if (t > 7) Hint(null); return t > 30 || ev.tick(dt); });
            Hint(null);
            SetControl(false, false);
            if (ev.id == null) break;
            left.Remove(ev.id);
            tries++;
            var id = ev.id; var side = id == "hair" ? "herL" : "herR"; var goal = things[id].at; float slip = 0;
            Look(goal);
            Hand(side, () => goal().Plus(0, 0.05f - slip * 0.09f, slip * 0.02f));
            yield return Wait(1);
            // It slides away.
            sound.Slide();
            // He holds her hand anyway, mitt and all.
            if (id == "hand") Hand("sonR", () => her.Point("gripR").Plus(0.02f, 0.04f, 0.02f));
            yield return Tween(0.7f, e => slip = e);
            if (tries == 1) yield return Say("c3_slide"); else yield return Wait(0.6f);
            if (id == "hand") { yield return Wait(1.6f); Hand("sonR", near); }
            Hand(side);
            yield return Wait(0.6f);
        }
        targets = new();
        Hand("sonR");
        yield return Wait(0.8f);
    }

    IEnumerator NightScene()
    {
        SetControl(false, false);
        // The light goes. He has a box on his lap.
        box = "lap";
        Hand("sonL", () => OnBox(0.15f, 0.07f)); Hand("sonR", () => OnBox(-0.15f, 0.07f));
        SonLooks(BoxPoint);
        Look(() => son.Point("chest"));
        yield return Tween(5, e => dim = 0.75f + 0.2f * e);
        yield return Wait(0.8f);
        yield return Say("c3_night");
        SonLooks();
        // He falls asleep.
        son.SetPose("asleep", 3);
        yield return Wait(2);
        son.eyesClosed = true;
        sound.StartBreath();
        yield return Wait(5);
        yield return FadeOut(0.18f);
        yield return Wait(1.2f);
    }
}
