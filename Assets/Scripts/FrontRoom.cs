// The front room, for chapters 3 and 4. Her bed was moved down here, by the window, with
// his armchair beside it and her packed bag on the floor. She can't get up: she looks around
// from her pillows, and everything comes to her.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static M;

public abstract class FrontRoom : Stage
{
    protected readonly List<string> notes; protected readonly Blanket blanket;
    protected float bagLift;            // bag "lift": 0 on the floor, 1 on her lap
    protected string box;               // "none", "lap", "held" or "bed"
    protected float boxOpen, dim, dawn, split;   // dim: 0 daylight, 1 night. dawn: morning light in the endings. split: how far her face comes apart in the mirror
    protected bool looseMitt;

    protected FrontRoom(Parts p) : base(p, "front", Spots.ChosenNotes(p.save))
    {
        notes = Spots.ChosenNotes(p.save);
        blanket = MakeBlanket(Front.Bed);
        float a = Front.MirrorYaw;
        glass = AddGlass(Front.Mirror.Plus(Sin(a) * 0.022f, 0, Cos(a) * 0.022f), a);
    }

    protected override void ResetChapter() { bag = "floor"; bagLift = 0; box = "none"; boxOpen = 0; looseMitt = false; dim = 0.3f; dawn = split = 0; targets = new(); looked = 0; pitch = -0.12f; }

    // Her, in bed, looking down the room.
    protected void PlaceHer(string pose, string mitts = "", bool tube = false)
    {
        her.Place(pose, Front.Bed.hip, Front.Bed.z, Front.Bed.yaw);
        DressHer("night", "loose", mitts: mitts, tube: tube);
        blanket.Set(pose == "sitUp" ? "lap" : "over");
    }
    protected void SonInChair(string pose = "armchair") => son.Place(pose, Front.Chair);
    // Sitting down in the armchair, from wherever he stands.
    protected IEnumerator SonSits() { yield return SonTo(Front.BeforeChair, Front.Chair.yaw); son.SetPose("armchair", 1.2f, Front.Chair); yield return Until(() => !son.Moving); }

    protected override float MirrorSplit() => split;
    protected override void ChapterUpdate(float dt) => blanket.Update(dt, her);

    protected Vector3 BoxPoint() => box == "bed" ? Front.Box : son.Point("lap").Plus(0, 0.02f, 0);
    // Where the bag is. Lifting, it swings up in an arc from the floor to her lap.
    protected Vector3 BagSpot()
    {
        var lap = her.Point("lap").Plus(0.04f, 0.02f, 0); float arc = Sin(PI * bagLift);
        return bag == "floor" ? Front.Bag : bag == "lap" ? lap : Vector3.Lerp(Front.Bag, lap, bagLift).Plus(0, 0.2f * arc, 0.1f * arc);
    }
    // A place on his box, along its long side.
    protected Vector3 OnBox(float across, float up) => BoxPoint().Plus(Cos(son.yaw) * across, up, -Sin(son.yaw) * across);

    protected override Vector3? SpeakerPoint(string who) => who == "doctor" ? doctor.Point("top") : null;

    protected override void ShowThings()
    {
        Flatten(Put("whitePlate", Front.Plate), Whiteness);
        Put("cup", Front.Cup);
        if (wears.tube) Put("tubeEnd", Eye(), her.yaw);
        Put("bag", BagSpot(), bag == "floor" ? 0 : HALF_PI);
        if (looseMitt) Put("mitt", V(Front.Bed.hip + 0.5f, 0.66f, Front.Bed.z - 0.28f), 0.6f);
        if (box == "none") return;
        var p = BoxPoint(); float turn = box == "bed" ? HALF_PI : son.yaw, o = boxOpen;
        Put("box", p, turn);
        Put("boxLid", p.Plus(0.2f * o, 0.105f - 0.09f * o + 0.1f * Sin(o * PI), 0), RX(0.35f * o) * RY(turn));
        if (o > 0.6f) Put("boxNotes", p, turn);
    }

    protected override Color PaperColor()
    {
        var c = Color.Lerp(Tuning.Day, Tuning.Night, dim);
        return dawn > 0 ? Color.Lerp(c, Color.Lerp(Tuning.Dawn, Tuning.Day, 0.6f), dawn) : c;
    }
}
