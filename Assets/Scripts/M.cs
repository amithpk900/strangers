// Small building blocks used everywhere. Angles are in radians, lengths in metres.
//
// Scenes are C# iterators. They yield either a Tick (asked every frame; true means the scene may go
// on) or another scene to play first.
using System;
using UnityEngine;

public delegate bool Tick(float dt);

public static class M
{
    public const float PI = Mathf.PI, HALF_PI = PI / 2;
    public static Vector3 V(float x = 0, float y = 0, float z = 0) => new(x, y, z);
    public static Vector2 P(float x, float z) => new(x, z);          // a place on the floor
    public static Vector2 Floor(this Vector3 v) => new(v.x, v.z);
    public static Vector3 Flat(this Vector3 v) => new(v.x, 0, v.z);
    public static Vector3 Plus(this Vector3 v, float x, float y, float z) => new(v.x + x, v.y + y, v.z + z);
    public static float Sin(float a) => Mathf.Sin(a);
    public static float Cos(float a) => Mathf.Cos(a);
    public static float Abs(float a) => Mathf.Abs(a);
    public static float Min(float a, float b) => Mathf.Min(a, b);
    public static float Max(float a, float b) => Mathf.Max(a, b);
    public static float Clamp(float x, float a, float b) => Mathf.Max(a, Mathf.Min(b, x));
    public static float Clamp01(float x) => Mathf.Clamp01(x);
    public static float Smooth(float t) => t <= 0 ? 0 : t >= 1 ? 1 : t * t * (3 - 2 * t);
    public static float Wrap(float a) => Mathf.Atan2(Mathf.Sin(a), Mathf.Cos(a));
    public static float Dist(float x, float z) => Mathf.Sqrt(x * x + z * z);
    // Move `value` toward `target` at `rate` per second, never overshooting.
    public static float Approach(float value, float target, float rate, float dt) => Mathf.MoveTowards(value, target, rate * dt);

    public static Quaternion RX(float a) => Quaternion.AngleAxis(a * Mathf.Rad2Deg, Vector3.right);
    public static Quaternion RY(float a) => Quaternion.AngleAxis(a * Mathf.Rad2Deg, Vector3.up);
    public static Quaternion RZ(float a) => Quaternion.AngleAxis(a * Mathf.Rad2Deg, Vector3.forward);

    public static Color Hex(string s) { ColorUtility.TryParseHtmlString(s, out var c); return c; }

    public static Tick Wait(float secs) { float t = 0; return dt => (t += dt) >= secs; }
    public static Tick Until(Func<bool> fn) => dt => fn();
    public static Tick Each(Tick fn) => fn;
}
