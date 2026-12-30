// A person: moves between poses, walks, reaches for things and looks at them.
//
// Every bone points straight ahead when the model is at rest, so a bone's turn is simply
// "how far it is from rest". All the maths is done as seen from the person (x left, y up,
// z forward) and handed to the bones at the end.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static M;

// Where a hand goes. f, n: which way the fingers point and the palm faces.
public class Reach
{
    public Vector3 at; public Vector3? f, n; public float? curl;
    public static implicit operator Reach(Vector3 v) => new() { at = v };
}

public class Body
{
    public static Transform World;      // the mirrored root everything stands in
    static readonly string[] Side = { "Left", "Right" };
    static readonly Vector3 X = Vector3.right, Y = Vector3.up;

    public readonly GameObject obj;
    public readonly Dictionary<string, Renderer> parts = new();
    public readonly Dictionary<string, Transform> bones = new();
    readonly List<SkinnedMeshRenderer> faces = new();
    readonly Dictionary<string, Vector3> rest = new(), at = new();
    readonly Dictionary<string, Quaternion> w = new();
    readonly Dictionary<string, Pose> poses;
    readonly float sizeHip, sizeArm;
    class HandRest { public Vector3 f, n, grip, curl, thumb; }
    class Hand { public Vector3 p; public Quaternion q; public float curl; }
    class Move { public float x0, z0, yaw0, x, z, turn; }
    readonly HandRest[] hand0 = new HandRest[2];
    readonly Hand[] hands = new Hand[2];

    public float x, z, yaw, speed = 1, transRate, lean, hunch, neck, head, tilt;
    public string pose;
    public Vector2? driven;             // the player walks her: metres and turn this frame
    public readonly float?[] grip = new float?[2];
    public readonly Reach[] reach = new Reach[2];
    public Vector3? lookAt;
    public bool eyesClosed, talking;
    public string mouth;
    public float smile, worry, sad;
    public Action onStep;
    public float? WantYaw { get; private set; }

    Pose cur, from, to; float t, secs, gait, phase, stepping, blink, time; Move root; List<Vector2> path = new(); Quaternion? headQ; Vector2 eyeAim;
    readonly float[] face = new float[5];

    public Body(string model, Material material, float stoop)
    {
        obj = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("Models/" + model), World, false);
        obj.name = model;
        foreach (var r in obj.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            parts[r.name] = r; r.sharedMaterial = material; r.updateWhenOffscreen = false;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (r.sharedMesh.blendShapeCount > 0) faces.Add(r);
            foreach (var b in r.bones) bones[b.name] = b;
        }
        void Walk(Transform b, Vector3 p) { rest[b.name] = b.localPosition + p; foreach (Transform c in b) if (bones.ContainsKey(c.name)) Walk(c, rest[b.name]); }
        Walk(bones["Hips"], Vector3.zero);
        float Len(string a, string b) => Vector3.Distance(rest[a], rest[b]);
        sizeHip = rest["Hips"].y; sizeArm = Len("LeftArm", "LeftForeArm") + Len("LeftForeArm", "LeftHand");
        poses = Pose.Make(sizeHip, rest["LeftFoot"].y, sizeArm, Len("LeftUpLeg", "LeftLeg"), stoop);
        for (int s = 0; s < 2; s++)
        {
            var N = Side[s]; var f = (rest[N + "HandMiddle1"] - rest[N + "Hand"]).normalized; var th = rest[N + "HandThumb1"] - rest[N + "Hand"];
            var n = (Vector3.Cross(f, th) * (s == 0 ? 1 : -1)).normalized;
            hand0[s] = new() { f = f, n = n, grip = f * sizeArm * 0.19f + n * sizeArm * 0.07f, curl = Vector3.Cross(f, n).normalized, thumb = Vector3.Cross(th.normalized, n).normalized };
        }
        Reset();
    }

    public bool Visible { get => obj.activeSelf; set => obj.SetActive(value); }

    public void Reset()
    {
        Visible = true;      // he may have walked out of the last chapter
        x = z = yaw = 0; pose = "stand"; cur = from = to = poses["stand"]; t = 1; secs = 1; transRate = 1; root = null; driven = null; path = new(); WantYaw = null; gait = phase = stepping = 0;
        lean = hunch = neck = head = tilt = 0; lookAt = null; headQ = null; eyeAim = Vector2.zero; eyesClosed = talking = false; mouth = "neutral"; Mood();
        for (int s = 0; s < 2; s++) { grip[s] = null; reach[s] = null; hands[s] = null; }
        blink = 2; time = UnityEngine.Random.value * 9; speed = 1; face[0] = 0.12f; for (int i = 1; i < 5; i++) face[i] = 0;
    }
    public void Mood(float smile = 0, float worry = 0, float sad = 0) { this.smile = smile; this.worry = worry; this.sad = sad; }

    // Hide these clothes and hair (names of the model's parts), show the rest.
    public void Wear(IEnumerable<string> hidden) { foreach (var (n, p) in parts.Select(k => (k.Key, k.Value))) p.enabled = !hidden.Contains(n); }

    // ---------- Going places ----------

    public bool Arrived => path.Count == 0;
    public bool Moving => t < 1;
    public Vector2 Pos => new(x, z);

    public void WalkTo(List<Vector2> points) { path = points.ToList(); if (pose != "stand") SetPose("stand", 0.5f); }
    public void TurnTo(float yaw) => WantYaw = yaw;
    public void TurnToward(Vector2 p) => WantYaw = Mathf.Atan2(p.x - x, p.y - z);
    public void TurnToward(Vector3 p) => TurnToward(p.Floor());

    // place: where to move to along with the pose.
    public void SetPose(string name, float secs = 0.9f, At? place = null)
    {
        from = cur; to = poses[name]; pose = name; t = 0; this.secs = secs;
        root = place is At a ? new() { x0 = x, z0 = z, yaw0 = yaw, x = a.x ?? x, z = a.z ?? z, turn = Wrap((a.yaw ?? yaw) - yaw) } : null;
    }
    public void Place(string name, float x, float z, float yaw)
    {
        this.x = x; this.z = z; this.yaw = yaw; path = new(); WantYaw = null; gait = 0; pose = name; cur = from = to = poses[name]; t = 1; root = null; hands[0] = hands[1] = null; headQ = null;
    }
    public void Place(string name, Spot s) => Place(name, s.x, s.z, s.yaw);
    public void Place(string name, Vector2 p, float yaw) => Place(name, p.x, p.y, yaw);

    // ---------- From the person's own view to the house, and back ----------

    public Vector3 ToWorld(Vector3 p) => RY(yaw) * p + V(x, 0, z);
    public Vector3 ToWorld(float px, float py, float pz) => ToWorld(V(px, py, pz));
    Vector3 ToLocal(Vector3 p) => RY(-yaw) * (p - V(x, 0, z));

    public void Update(float dt)
    {
        time += dt;
        if (t < 1 || root != null)
        {
            t = Clamp01(t + dt * transRate / secs);
            float e = Smooth(t);
            cur = Pose.Mix(from, to, e);
            if (root != null) { x = root.x0 + (root.x - root.x0) * e; z = root.z0 + (root.z - root.z0) * e; yaw = root.yaw0 + root.turn * e; if (t >= 1) root = null; }
        }
        Step(dt); Solve(dt); Expression(dt);
    }

    void Step(float dt)
    {
        // The player walks her: only the legs are moved here.
        if (driven is Vector2 d0) { Moved(d0.x, d0.y, dt); return; }
        float going = 0, turning = 0;
        if (path.Count > 0 && t >= 0.6f)
        {
            float dx = path[0].x - x, dz = path[0].y - z, d = Dist(dx, dz); bool last = path.Count == 1;
            if (d < (last ? 0.03f : 0.25f)) path.RemoveAt(0);
            else
            {
                float off = Wrap(Mathf.Atan2(dx, dz) - yaw);
                turning = Clamp(off * 6, -3.6f, 3.6f) * dt; yaw += turning;
                going = Min(d, speed * dt * Clamp01(1.3f - Abs(off)) * (last ? Clamp(d / 0.25f, 0.35f, 1) : 1));
                x += dx / d * going; z += dz / d * going;
            }
        }
        else if (WantYaw is float want)
        {
            float off = Wrap(want - yaw);
            turning = Clamp(off * 4, -2.6f, 2.6f) * dt; yaw += turning;
            if (Abs(off) < 0.01f) WantYaw = null;
        }
        Moved(going, turning, dt);
    }

    // The legs follow: `going` metres and `turning` radians since the last frame.
    void Moved(float going, float turning, float dt)
    {
        float d = Max(dt, 1e-4f), pace = going / d / Max(speed, 0.1f), k = 1 - Mathf.Exp(-9 * dt);
        gait += (Clamp01(pace * 1.6f) - gait) * k;
        stepping += ((Abs(turning) / d > 0.35f ? 1 : 0) - stepping) * k;
        float old = phase;
        phase += going / Stride + (going == 0 ? Abs(turning) / 1.6f : 0);
        if (Mathf.Floor(old * 2) != Mathf.Floor(phase * 2) && going > 0) onStep?.Invoke();
    }
    float Stride => sizeHip * (0.55f + 0.45f * speed);

    // ---------- Setting the bones ----------

    static Quaternion Basis(Vector3 d, Vector3 p)
    {
        var x = d.normalized; var z = Vector3.Cross(x, p).normalized;
        if (z.sqrMagnitude < 0.5f) z = Vector3.Cross(x, Abs(x.y) < 0.9f ? Y : X).normalized;
        return Quaternion.LookRotation(z, Vector3.Cross(z, x));
    }
    // The turn that takes direction d0 to d1, and side p0 to p1 as nearly as it can.
    static Quaternion Turn(Vector3 d0, Vector3 p0, Vector3 d1, Vector3 p1) => Basis(d1, p1) * Quaternion.Inverse(Basis(d0, p0));

    // Two bones that must end at `end`: where the elbow or knee goes.
    static (Vector3 mid, Vector3 end) Joint(Vector3 start, Vector3 end, float a, float b, Vector3 pole)
    {
        var d = end - start; float l = Clamp(d.magnitude, Abs(a - b) + 0.01f, (a + b) * 0.999f);
        d = d.normalized;
        float x = (a * a - b * b + l * l) / (2 * l), h = Mathf.Sqrt(Max(0, a * a - x * x));
        var p = (pole - d * Vector3.Dot(pole, d)).normalized;
        return (start + d * x + p * h, start + d * l);
    }

    static Quaternion Bend(float a, float tilt = 0) => RX(a) * RZ(tilt);
    void Set(string bone, Quaternion q, string parent) { w[bone] = q; bones[bone].localRotation = parent == null ? q : Quaternion.Inverse(w[parent]) * q; }
    Vector3 Child(string b, string p) => at[p] + w[p] * (rest[b] - rest[p]);

    void Solve(float dt)
    {
        var c = cur; float amp = gait, ph = phase;
        // Hips and spine.
        at["Hips"] = V(Sin(ph * PI * 2) * 0.012f * amp, c.hip.x - 0.012f * amp + Cos(ph * PI * 4) * 0.008f * amp, c.hip.y);
        bones["Hips"].localPosition = at["Hips"];
        float spine = (c.bend + hunch + 0.012f * Sin(time * 1.5f)) / 3;
        Set("Hips", Bend(c.lean + lean + 0.03f * amp), null);
        var q = w["Hips"]; string prev = "Hips";
        foreach (var b in new[] { "Spine", "Spine1", "Spine2" }) { q *= Bend(spine); at[b] = Child(b, prev); Set(b, q, prev); prev = b; }
        at["Neck"] = Child("Neck", "Spine2");

        // Head: as the pose has it, or turned to what it looks at.
        var want = w["Spine2"] * Bend(c.neck + neck + c.head + head, tilt); var aim = Vector2.zero;
        if (lookAt is Vector3 look)
        {
            var d = ToLocal(look) - (at["Neck"] + V(0, 0.12f, 0.05f));
            float yw = Mathf.Atan2(d.x, d.z), pitch = -Mathf.Atan2(d.y, Dist(d.x, d.z)), hy = Clamp(yw * 0.85f, -1.15f, 1.15f), hp = Clamp(pitch * 0.75f, -0.6f, 0.75f);
            want = RY(hy) * RX(hp + neck * 0.5f) * RZ(tilt);
            aim = new(Clamp(yw - hy, -0.5f, 0.5f), Clamp(pitch - hp, -0.35f, 0.35f));
        }
        var hq = headQ is Quaternion was ? Quaternion.Slerp(was, want, 1 - Mathf.Exp(-5 * dt)) : want;
        headQ = hq;
        Set("Neck", Quaternion.Slerp(w["Spine2"], hq, 0.45f), "Spine2");
        Set("Head", hq, "Neck");
        eyeAim += (aim - eyeAim) * (1 - Mathf.Exp(-14 * dt));
        for (int s = 0; s < 2; s++) bones[Side[s] + "Eye"].localRotation = RY(eyeAim.x) * RX(eyeAim.y);

        for (int s = 0; s < 2; s++) { Leg(s, c, amp, ph); Arm(s, c, amp, ph, dt); }
        obj.transform.localPosition = V(x, 0, z);
        obj.transform.localRotation = RY(yaw);
    }

    (float u, float swing) Swing(int s, float ph) { float u = Mathf.Repeat(ph + (s == 0 ? 0 : 0.5f), 1); return (u, u > 0.6f ? (u - 0.6f) / 0.4f : 0); }

    void Leg(int s, Pose c, float amp, float ph)
    {
        var N = Side[s]; float sx = s == 0 ? 1 : -1; var hip = Child(N + "UpLeg", "Hips"); var ft = c.feet[s]; var (u, swing) = Swing(s, ph);
        float reachZ = Stride * 0.3f, zz = u < 0.6f ? reachZ * (1 - u / 0.3f) : reachZ * (2 * Smooth(swing) - 1), lift = Sin(swing * PI) * 0.07f * Max(amp, stepping * 0.6f);
        Vector3 rU = rest[N + "UpLeg"], rL = rest[N + "Leg"], rF = rest[N + "Foot"], pole = c.knee[s];
        var (knee, ank) = Joint(hip, V(ft.x, ft.y + lift, ft.z + zz * amp), Vector3.Distance(rU, rL), Vector3.Distance(rL, rF), pole);
        Set(N + "UpLeg", Turn(rL - rU, Vector3.forward, knee - hip, pole), "Hips");
        Set(N + "Leg", Turn(rF - rL, Vector3.forward, ank - knee, pole), N + "UpLeg");
        Set(N + "Foot", RX(ft.w + (swing > 0 ? Sin(swing * PI) * 0.35f : 0) * amp) * RY(sx * 0.1f), N + "Leg");
    }

    void Arm(int s, Pose c, float amp, float ph, float dt)
    {
        var N = Side[s]; float sx = s == 0 ? 1 : -1; var h0 = hand0[s]; var (u, swing) = Swing(s, ph);
        at[N + "Shoulder"] = Child(N + "Shoulder", "Spine2"); w[N + "Shoulder"] = w["Spine2"];
        var sh = Child(N + "Arm", N + "Shoulder");
        var p = Vector3.Lerp(sh, at["Hips"], c.from) + c.hands[s] + V(0, 0, -(u < 0.6f ? 1 - u / 0.3f : 2 * Smooth(swing) - 1) * 0.11f * amp * (1 - c.from));
        Vector3 f = c.f[s], n = c.n[s]; var goal = reach[s];
        if (goal != null)
        {
            p = ToLocal(goal.at);
            f = goal.f is Vector3 gf ? RY(-yaw) * gf : (p - sh).normalized + V(-sx * 0.25f, 0.15f, 0.25f);
            n = goal.n is Vector3 gn ? RY(-yaw) * gn : V(-sx * 0.8f, -0.7f, 0);
        }
        var wq = Turn(h0.f, h0.n, f, n);
        var hand = hands[s] ??= new() { p = p, q = wq, curl = c.curl };
        float k = 1 - Mathf.Exp(-(goal != null ? 8 : 6) * dt);
        hand.p = Vector3.Lerp(hand.p, p, k); hand.q = Quaternion.Slerp(hand.q, wq, k); hand.curl += ((goal != null ? goal.curl ?? 0.75f : grip[s] ?? c.curl) - hand.curl) * k;
        Vector3 rS = rest[N + "Arm"], rE = rest[N + "ForeArm"], rW = rest[N + "Hand"], pe = c.elbow[s], bent = V(sx * 0.35f, 0, -1);
        var (el, wr) = Joint(sh, hand.p - hand.q * h0.grip, Vector3.Distance(rS, rE), Vector3.Distance(rE, rW), pe);
        Set(N + "Arm", Turn(rE - rS, bent, el - sh, pe), "Spine2");
        var fore = Turn(rW - rE, bent, wr - el, pe);
        // The forearm takes half of the wrist's twist.
        var axis = (wr - el).normalized; var rel = hand.q * Quaternion.Inverse(fore);
        float tw = Wrap(2 * Mathf.Atan2(Vector3.Dot(V(rel.x, rel.y, rel.z), axis), rel.w));
        fore = Quaternion.AngleAxis(Clamp(tw, -1.8f, 1.8f) * 0.5f * Mathf.Rad2Deg, axis) * fore;
        Set(N + "ForeArm", fore, N + "Arm");
        Set(N + "Hand", hand.q, N + "ForeArm");
        foreach (var finger in new[] { "Index", "Middle", "Ring", "Pinky" }) for (int i = 1; i <= 3; i++) bones[$"{N}Hand{finger}{i}"].localRotation = Quaternion.AngleAxis((hand.curl * (i == 1 ? 1 : 1.25f) + (finger == "Pinky" ? 0.08f : 0)) * Mathf.Rad2Deg, h0.curl);
        for (int i = 1; i <= 3; i++) bones[$"{N}HandThumb{i}"].localRotation = Quaternion.AngleAxis(hand.curl * 0.35f * Mathf.Rad2Deg, h0.thumb);
    }

    static readonly string[] FaceNames = { "blink", "open", "smile", "worry", "sad" };
    static readonly float[] FaceSpeed = { 24, 18, 4, 3, 3 };
    void Expression(float dt)
    {
        blink -= dt;
        if (blink < -0.16f) blink = 2 + UnityEngine.Random.value * 4;
        float talk = talking ? 0.28f + 0.24f * Sin(time * 13) * Sin(time * 5.3f) : 0;
        var want = new[] { eyesClosed || blink < 0 ? 1 : 0.12f, mouth == "open" ? 0.7f : talk, mouth == "smile" ? 0.75f : smile, worry, sad };
        for (int i = 0; i < 5; i++)
        {
            face[i] += (want[i] - face[i]) * (1 - Mathf.Exp(-FaceSpeed[i] * dt));
            foreach (var r in faces) { int k = r.sharedMesh.GetBlendShapeIndex(FaceNames[i]); if (k >= 0) r.SetBlendShapeWeight(k, face[i] * 100); }
        }
    }

    // ---------- Places on the body, in the house ----------

    public Vector3 On(string bone, float px = 0, float py = 0, float pz = 0) => World.InverseTransformPoint(bones[bone].TransformPoint(V(px, py, pz)));
    public Vector3 Point(string name)
    {
        float k = sizeHip / 0.985f; int s = name[^1] == 'L' ? 0 : 1; var N = Side[s];
        switch (name)
        {
            case "head": return On("Head", 0, 0.09f, 0.08f);
            case "top": return On("Head", 0, 0.24f, 0);
            case "mouth": return On("Head", 0, 0.035f, 0.125f);
            case "bun": return On("Head", 0, 0.08f, -0.13f);
            case "chest": return On("Spine2", 0, 0.02f, 0.13f * k);
            case "lap": return On("Hips", 0, 0.1f, 0.25f * k);
            case "gripL": case "gripR": var g = hand0[s].grip; return On(N + "Hand", g.x, g.y, g.z);
            case "forearmL": case "forearmR": return Vector3.Lerp(On(N + "ForeArm"), On(N + "Hand"), 0.6f);
            case "shoulderL": case "shoulderR": return On(N + "Arm");
            default: throw new Exception("no place on the body called " + name);
        }
    }
    // Which way a hand points: fingers and palm.
    public (Vector3 f, Vector3 n) HandDir(int s) { var q = RY(yaw) * w[Side[s] + "Hand"]; return (q * hand0[s].f, q * hand0[s].n); }
    public Vector3 Eye() => ToWorld(cur.eye);
}
