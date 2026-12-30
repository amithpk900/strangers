// Turns keys and the mouse into game actions. The game asks about actions, never keys.
// While she can look around, the mouse is captured by the window. When the player needs the
// pointer (signing, choosing, the menus), the game lets it go on purpose with Free().
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class GameInput
{
    static readonly (Key key, string action)[] Keys =
    {
        (Key.W, "ahead"), (Key.S, "back"), (Key.A, "left"), (Key.D, "right"), (Key.LeftArrow, "lookLeft"), (Key.RightArrow, "lookRight"), (Key.UpArrow, "lookUp"), (Key.DownArrow, "lookDown"),
        (Key.E, "use"), (Key.Space, "use"), (Key.Enter, "use"), (Key.H, "hum"), (Key.Digit1, "one"), (Key.Numpad1, "one"), (Key.Digit2, "two"), (Key.Numpad2, "two"), (Key.Escape, "menu"),
    };
    readonly HashSet<string> held = new(), pressed = new();   // pressed: since the last step
    public readonly HashSet<string> forced = new();           // held down by a test
    List<Vector2> clicks = new();       // where, from -1 to 1 across and up; the middle while the mouse is captured
    Vector2 look; float moveX; int quietUntil; bool wantLock, wasFocused = true;
    public Func<Vector2, bool> overUi = _ => false;
    public Action onLost;               // the player went to another window

    public bool Locked => wantLock;
    public void Lock() { wantLock = true; }
    public void Free() { wantLock = false; }

    // Once for each picture drawn.
    public void Poll()
    {
        if (!Application.isBatchMode && Application.isFocused != wasFocused) { wasFocused = !wasFocused; ReleaseAll(); if (!wasFocused && wantLock) onLost?.Invoke(); }
        if (!Application.isBatchMode) { Cursor.lockState = wantLock && wasFocused ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !wantLock; }
        var kb = Keyboard.current; var mouse = Mouse.current;
        bool quiet = Time.frameCount <= quietUntil;
        if (kb != null) foreach (var (key, a) in Keys)
        {
            if (kb[key].wasPressedThisFrame && !quiet) { pressed.Add(a); held.Add(a); }
            if (kb[key].wasReleasedThisFrame) held.Remove(a);
        }
        if (mouse == null) return;
        var at = mouse.position.ReadValue(); var d = mouse.delta.ReadValue();
        // One huge jump is the window catching the mouse, not a hand.
        if (Mathf.Abs(d.x) < 400 && Mathf.Abs(d.y) < 400) { if (wantLock) look += new Vector2(d.x, -d.y); moveX += d.x; }
        if (mouse.leftButton.wasPressedThisFrame && !quiet && (wantLock || !overUi(at))) { clicks.Add(wantLock ? Vector2.zero : new Vector2(at.x / Screen.width * 2 - 1, at.y / Screen.height * 2 - 1)); held.Add("usePointer"); }
        if (mouse.leftButton.wasReleasedThisFrame) held.Remove("usePointer");
        if (mouse.rightButton.wasPressedThisFrame && !quiet) held.Add("hum");
        if (mouse.rightButton.wasReleasedThisFrame) held.Remove("hum");
    }

    public bool Consume(string action) => pressed.Remove(action);
    public List<Vector2> TakeClicks() { var c = clicks; clicks = new(); return c; }
    public Vector2 TakeLook() { var l = look; look = Vector2.zero; return l; }
    public float TakeMoveX() { float m = moveX; moveX = 0; return m; }
    public int Axis(string minus, string plus) => (IsHeld(plus) ? 1 : 0) - (IsHeld(minus) ? 1 : 0);
    public bool IsHeld(string action) => held.Contains(action) || forced.Contains(action) || (action == "use" && held.Contains("usePointer"));
    public void EndStep() => pressed.Clear();
    public void ReleaseAll() { held.Clear(); pressed.Clear(); clicks.Clear(); look = Vector2.zero; moveX = 0; }
    // The press that closed a menu must not also do something in the game.
    public void Hush() { ReleaseAll(); quietUntil = Time.frameCount + 1; }
}
