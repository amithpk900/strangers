// Where things are and where people stand, in the whole house. The house itself is a model
// (Resources/Models/house.glb), in three versions: early (chapter 1), late (chapter 2), and front
// (chapters 3 and 4, when her bed has been moved into the front room).
// Turns (yaw) are 0 toward the room (+z) and -HALF_PI toward the bedroom end.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static M;

public class Spot { public float x, z, yaw; public Spot(float x, float z, float yaw) { this.x = x; this.z = z; this.yaw = yaw; } public Vector2 Pos => new(x, z); public static implicit operator At(Spot s) => new() { x = s.x, z = s.z, yaw = s.yaw }; }
public struct At { public float? x, z, yaw; }
public class Bed { public float x, z, f, hip, yaw; }   // f = 1: the pillow is at the left end
public class NoteSpot { public Vector3 at; public float ry; public Vector2 walk; }

public static class Spots
{
    public static readonly Vector2 FrontDoor = P(10.2f, 0);
    public static readonly Bed Bed = new() { x = -6.8f, z = -1.3f, f = -1, hip = -6.5f, yaw = -HALF_PI };
    public static readonly Spot BedEdge = new(-6.45f, -0.98f, 0), Chair = new(1.12f, -0.45f, -HALF_PI), Stool = new(0.45f, -1.28f, 0.68f), Bench = new(6.75f, -1.36f, 0);
    public static readonly Vector2 Window = P(-9.1f, -1.97f), SonAtWindow = P(-9.1f, -1.4f), SonAtBed = P(-6.45f, -0.02f), SonAtBedside = P(-5.35f, -0.95f), SonAtChest = P(-4.4f, -1.15f),
        AtBag = P(-6.35f, -0.15f), ByChair = P(1.0f, 0.45f), SonBehind = P(1.68f, -0.45f), AtBowlEnd = P(-0.75f, -1.3f), AtCupboard = P(2.45f, -1.12f),
        SonAtBench = P(6.75f, -0.58f), BeforeRug = P(7.4f, 0), SonAtRug = P(7.62f, 1.0f), StoolSide = P(0.5f, -1.28f);
    public static readonly Vector3 Bedside = V(-5.38f, 0.55f, -1.5f), BagUnderBed = V(-6.35f, 0, -0.76f), BagByBed = V(-5.75f, 0, -0.62f),
        Plate = V(0.52f, 0.75f, -0.45f), Cup = V(0.55f, 0.75f, -0.78f), PillBox = V(0.42f, 0.75f, -0.86f), Glass = V(0.5f, 0.75f, -0.12f), BowlEnd = V(-0.75f, 0.75f, -0.7f), TableMirror = V(0.48f, 0.75f, -0.45f),
        BenchBag = V(7.12f, 0.5f, -1.38f), Mirror = V(5.9f, 1.42f, -1.545f), Mother = V(8.95f, 1.78f, -1.58f), Hooks = V(4.6f, 1.75f, -1.6f);

    // Her notes to herself.
    public static readonly Dictionary<string, NoteSpot> Notes = new()
    {
        ["bed"] = new() { at = V(-5.92f, 1.38f, -1.965f), walk = P(-5.92f, -0.55f) },
        ["chest"] = new() { at = V(-4.4f, 0.62f, -1.5f), walk = P(-4.4f, -1.1f) },
        ["window"] = new() { at = V(-0.5f, 1.5f, -1.965f), walk = P(-0.5f, -1.4f) },
        ["cupboard"] = new() { at = V(2.28f, 1.32f, -1.5f), walk = P(2.35f, -1.05f) },
        ["coats"] = new() { at = V(5.2f, 1.5f, -1.575f), walk = P(5.2f, -1.0f) },
        ["door"] = new() { at = V(10.52f, 1.62f, 0), ry = -HALF_PI, walk = P(9.95f, 0) },
    };
    static readonly List<string> DefaultNotes = new() { "bed", "window", "door" };
    public static List<string> ChosenNotes(Save s) => s.facts.ch1.notes.Count > 0 ? s.facts.ch1.notes : DefaultNotes;

    [Serializable] class AllSolids { public Solid[] early, late, front; }
    public static List<Solid> Solids(string era)
    {
        var a = JsonUtility.FromJson<AllSolids>(Resources.Load<TextAsset>("Data/solids").text);
        return (era == "early" ? a.early : era == "late" ? a.late : a.front).ToList();
    }
}

public static class Front
{
    public static readonly Bed Bed = new() { x = -1.3f, z = -1.3f, f = 1, hip = -1.52f, yaw = HALF_PI };
    public static readonly Spot Chair = new(-1.0f, 0, -2.51f), Doctor = new(0.12f, -0.38f, -1.9f), Kneel = new(-1.62f, -0.36f, -2.95f);
    public static readonly Vector2 BeforeChair = P(-1.45f, -0.42f), SonStands = P(-1.42f, -0.42f);
    public static readonly Vector3 Mirror = V(0.5f, 1.08f, -0.5f), Plate = V(0.27f, 0.7f, -1.45f), Cup = V(0.5f, 0.7f, -1.6f), Bag = V(-1.78f, 0, -0.6f), Box = V(-1.0f, 0.655f, -0.97f);
    public const float MirrorYaw = -1.911f;
}
