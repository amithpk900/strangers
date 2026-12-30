// Where a body's parts go in each pose. Plain numbers, so any two poses can be mixed.
//
// Lengths in metres, seen from the person: x to their left, y up, z forward. Pairs are left, right.
//   hip: how high and how far forward the hips are. lean, bend, neck, head: bending forward, in radians.
//   feet: the ankle, and (w) how far the toes point down. knee: which way the knees point.
//   hands: the palm. It is measured from the shoulder (from: 0) or from the hips (from: 1).
//   f, n: which way the fingers point and which way the palm faces.
//   eye: where she sees from, measured from the floor under her. Only used for her.
using System;
using System.Collections.Generic;
using UnityEngine;
using static M;

public class Pose
{
    public Vector2 hip; public float lean, bend, neck, head, from, curl; public Vector4[] feet; public Vector3[] knee, hands, f, n, elbow; public Vector3 eye;

    public Pose With(Action<Pose> change) { var p = (Pose)MemberwiseClone(); change(p); return p; }
    static Vector3[] Both(float x, float y, float z) => new[] { V(x, y, z), V(-x, y, z) };

    public static Dictionary<string, Pose> Make(float hip, float ankle, float arm, float thigh, float stoop)
    {
        Vector4[] Feet(float x, float z, float? y = null, float down = 0) => new Vector4[] { new(x, y ?? ankle, z, down), new(-x, y ?? ankle, z, down) };
        var stand = new Pose
        {
            hip = new(hip - 0.02f, 0), lean = 0.03f, bend = stoop, neck = 0.05f, head = -stoop * 0.9f, feet = Feet(0.1f, 0), knee = Both(0.15f, 0, 1),
            from = 0, hands = Both(0.03f, -1.14f * arm, 0.09f), f = Both(0.02f, -1, 0.25f), n = Both(-1, -0.1f, -0.2f), elbow = Both(0.25f, 0, -1), curl = 0.35f, eye = V(0, 1.38f, 0.19f),
        };
        Action<Pose> lap = p => { p.from = 1; p.hands = Both(0.09f, 0.1f, thigh * 0.62f); p.f = Both(-0.45f, -0.25f, 1); p.n = Both(0, -1, -0.1f); p.elbow = Both(0.8f, -0.3f, -0.7f); p.curl = 0.3f; };
        Pose SitAt(float seat) => stand.With(p => { p.hip = new(seat + 0.1f, 0); p.lean = -0.02f; p.bend = stoop * 0.7f; p.head = -stoop * 0.6f; p.feet = Feet(0.1f, thigh * 0.98f); p.knee = Both(0.12f, 0.3f, 1); lap(p); p.eye = V(0, seat + 0.7f, 0.16f); });
        var sit = SitAt(0.47f);
        // In bed: a long way back, legs out in front along the mattress, hands on top of the blanket.
        Pose InBed(float lean, float bend, Vector3 eye) => stand.With(p =>
        {
            p.hip = new(0.68f, 0); p.lean = lean; p.bend = bend; p.neck = 0.1f; p.head = 0.15f; p.feet = Feet(0.09f, thigh * 2.05f, 0.66f, -0.75f); p.knee = Both(0.2f, 1, 0.1f);
            lap(p); p.hands = Both(0.1f, 0.21f, 0.17f); p.f = Both(-0.6f, 0, 1); p.n = Both(0, -1, -0.2f); p.eye = eye;
        });
        return new()
        {
            ["stand"] = stand,
            ["sit"] = sit,
            ["sitBed"] = SitAt(0.6f),   // on the edge of a bed
            ["sitLean"] = SitAt(0.6f).With(p => { p.lean = 0.55f; p.eye = V(0, 1.2f, 0.4f); }),
            ["held"] = stand.With(p => { p.lean = 0.12f; p.hands = Both(0.02f, -0.5f * arm, 0.75f * arm); p.f = Both(0, -0.1f, 1); p.n = Both(0, -1, 0); }),
            ["table"] = sit.With(p => { p.hands = Both(0.17f, 0.235f, 0.33f); p.f = Both(-0.35f, 0, 1); p.curl = 0.45f; }),
            ["stool"] = sit.With(p => { p.lean = 0.12f; p.bend = stoop + 0.1f; }),
            ["armchair"] = sit.With(p => { p.hip = new(0.6f, 0); p.lean = -0.12f; p.feet = Feet(0.12f, thigh * 1.05f); }),
            ["asleep"] = sit.With(p => { p.hip = new(0.58f, 0.04f); p.lean = -0.2f; p.bend = stoop + 0.25f; p.neck = 0.35f; p.head = 0.25f; p.feet = Feet(0.14f, thigh * 1.2f); }),
            ["bend"] = stand.With(p => { p.hip = new(hip - 0.06f, -0.12f); p.lean = 0.55f; p.bend = stoop + 0.2f; p.head = -0.35f; p.hands = Both(0.02f, -0.9f * arm, 0.15f); }),
            ["offer"] = stand.With(p => { p.lean = 0.12f; p.hip = new(hip - 0.05f, -0.04f); p.hands = Both(0.02f, -0.55f * arm, 0.72f * arm); p.f = Both(0, 0.1f, 1); p.n = Both(-0.3f, 1, 0); p.curl = 0.15f; }),
            ["crouch"] = stand.With(p => { p.hip = new(0.36f, -0.12f); p.lean = 0.5f; p.bend = stoop + 0.1f; p.feet = Feet(0.12f, 0.05f, ankle + 0.02f, 0.2f); p.hands = Both(0, -0.8f * arm, 0.3f * arm); p.eye = V(0, 0.88f, 0.4f); }),
            ["kneel"] = stand.With(p => { p.hip = new(thigh + 0.08f, 0); p.lean = 0.08f; p.feet = new Vector4[] { new(0.12f, ankle, thigh * 0.95f, 0), new(-0.1f, 0.09f, -thigh * 0.85f, 1.2f) }; p.knee = new[] { V(0.2f, 0.4f, 1), V(-0.1f, -1, 0.6f) }; lap(p); p.hands = Both(0.06f, 0.12f, 0.26f); }),
            ["floor"] = sit.With(p => { p.hip = new(0.12f, 0); p.lean = 0.05f; p.bend = stoop + 0.2f; p.feet = new Vector4[] { new(-0.1f, 0.07f, thigh * 0.75f, 0.6f), new(0.12f, 0.07f, thigh * 0.6f, 0.6f) }; p.knee = Both(1, 0.35f, 0.4f); p.hands = Both(0.2f, 0.12f, 0.24f); }),
            ["lie"] = InBed(-1.25f, 0.1f, V(0, 1.06f, -0.45f)),
            ["propped"] = InBed(-0.85f, 0.15f, V(0, 1.25f, -0.27f)),
            ["sitUp"] = InBed(-0.3f, 0.3f, V(0, 1.28f, 0.1f)),
        };
    }

    // t of the way from pose a to pose b.
    public static Pose Mix(Pose a, Pose b, float t)
    {
        float M1(float x, float y) => x + (y - x) * t;
        Vector3[] M3(Vector3[] x, Vector3[] y) => new[] { Vector3.LerpUnclamped(x[0], y[0], t), Vector3.LerpUnclamped(x[1], y[1], t) };
        return new Pose
        {
            hip = Vector2.LerpUnclamped(a.hip, b.hip, t), lean = M1(a.lean, b.lean), bend = M1(a.bend, b.bend), neck = M1(a.neck, b.neck), head = M1(a.head, b.head), from = M1(a.from, b.from), curl = M1(a.curl, b.curl),
            feet = new[] { Vector4.LerpUnclamped(a.feet[0], b.feet[0], t), Vector4.LerpUnclamped(a.feet[1], b.feet[1], t) },
            knee = M3(a.knee, b.knee), hands = M3(a.hands, b.hands), f = M3(a.f, b.f), n = M3(a.n, b.n), elbow = M3(a.elbow, b.elbow), eye = Vector3.LerpUnclamped(a.eye, b.eye, t),
        };
    }
}
