// Numbers to adjust after trying it. Lengths in metres, time in seconds.
using UnityEngine;

public static class Tuning
{
    public static readonly Color Warm = M.Hex("#d4843f"), Light = M.Hex("#ebe6da"), Dark = M.Hex("#1e2630");
    public static readonly Color Dawn = M.Hex("#4c5f62"), Day = M.Hex("#6c8a86"), Night = M.Hex("#3e5158");

    public const float Radius = 0.2f;       // how close she can get to things
    public const float Walk = 0.95f, SonWalk = 1.15f;
    public const float Turn = 1.5f;         // looking with the arrow keys, radians per second
    public const float Mouse = 0.0021f;     // radians per pixel
    public const float Attend = 0.75f;      // how fast her eyes are led to something
    public const float Sideways = 1.75f;    // how far round she can look while she sits or lies
    public const float Fov = 66;

    // Drift: how far out of line the print is. 0 is perfect, 1 is badly drifted.
    public const float MorningStart = 0.12f, Ch2Start = 0.45f, Ch2End = 0.85f;
    public const float CoughSpike = 0.25f, CoughDecay = 1.6f, HumDip = 0.15f, HumRate = 0.6f, SongDip = 0.05f;
    public const float Hole = 0.4f;         // above this, the hall rug is a hole
    public const float Mirror = 0.5f;       // above this, the mirror shows a stranger
    public const float SameInkFadeStart = 0.4f, SameInkFadeEnd = 0.62f;   // a white plate on a white cloth fades between these

    public const float DuskPerSecond = 1 / 420f, DuskPerSpoon = 0.07f;
    public const float MorningPerSecond = 1 / 1800f, DayEnd = 0.2f, MontageSeconds = 14;
    public const float TextSize = 30.6f, SecondsBase = 1.5f, SecondsPerChar = 0.055f, DropStart = 0.45f, DropScale = 1.1f, DropMax = 0.6f;
    public const float QuietSeconds = 2.8f, BetweenThoughts = 5;   // how long nothing is said before she thinks something, and before the next thought
    public const float VoiceLevel = 0.9f, VoiceClear = 8000, VoiceDull = 900;   // dull: the highest pitch left when the most letters are missing
    public const float PlateSwapBelow = 0.3f, HumAlong = 0.3f;

    // How far each ink slides at drift 1: x, y, turn in degrees, in 1/900ths of the screen height.
    public static readonly Vector3 OWarm = new(9.6f, 8, 0.5f), OLight = new(-11.2f, -6.4f, -0.4f), ODark = new(4.8f, -11.2f, 0.25f), OKey = new(-17.6f, 12.8f, -0.6f);
    public static readonly Vector2 PaperWarm = new(6, -5), PaperLight = new(-7, 4), PaperDark = new(3, 7);
    public const float Calmer = 0.35f;      // with "Reduce motion" the inks slide only this much
}
