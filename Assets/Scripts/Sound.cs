// Sound: noises and humming made in code, and spoken lines from Resources/Voice.
// At most 8 short sounds at once. Everything stops with StopAll and waits with Pause.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using static M;

public class Sound : MonoBehaviour
{
    // Her song, first half (her son only ever learned this half). An original tune.
    // Midi note and beats; note 0 is a rest.
    public static readonly (int note, int beats)[] PhraseA =
    {
        (62, 2), (65, 1), (67, 1), (69, 2), (67, 1), (65, 1), (64, 2), (65, 1), (62, 1), (60, 3), (0, 1),
        (62, 2), (65, 1), (67, 1), (69, 1), (72, 1), (69, 2), (67, 1), (65, 1), (64, 1), (62, 4), (0, 1),
    };
    // The second half, the part only she knows: it climbs higher, then comes home.
    public static readonly (int note, int beats)[] PhraseB =
    {
        (69, 2), (72, 1), (74, 1), (76, 2), (74, 1), (72, 1), (71, 2), (72, 1), (69, 1), (67, 3), (0, 1),
        (65, 2), (67, 1), (69, 1), (72, 1), (71, 1), (69, 2), (67, 1), (65, 1), (64, 1), (62, 4), (0, 1),
    };
    const float Beat = 0.42f;
    public static float Seconds((int note, int beats)[] phrase) => phrase.Sum(p => p.beats) * Beat;

    const int Rate = 48000, HumRate = 24000;
    public bool on = true;      // off: the tests run faster than sound can
    static readonly System.Random rnd = new();
    static float Rnd() => (float)rnd.NextDouble();

    // A sound that is playing: its loudness glides to a target, and it can be told to end.
    class Voice { public AudioSource src; public float target, tau = 0.05f, kill = -1; public bool own; }
    readonly List<Voice> all = new();
    readonly Dictionary<string, AudioClip> clips = new();
    readonly Dictionary<string, Task<float[]>> hums = new();
    readonly Dictionary<string, Voice> singing = new();
    Voice line, room, rain, breath; AudioLowPassFilter lineFilter; float birdAt = -1; bool lineHeld;
    float[] noise; Task<float[]> tune; Voice music; float missing = -1;

    public void Make()
    {
        noise = new float[Rate * 3];
        for (int i = 0; i < noise.Length; i++) noise[i] = Rnd() * 2 - 1;
        if (!on) return;
        // The hummed phrases take a moment to work out, so that happens in the background.
        foreach (var (key, phrase, octave, loud, detune) in new[] { ("sonA", PhraseA, -1, 0.2f, 0f), ("herA", PhraseA, 0, 0.13f, 0f), ("herFlat", PhraseA, 0, 0.13f, 45f), ("herAsolo", PhraseA, 0, 0.11f, 0f), ("herBsolo", PhraseB, 0, 0.11f, 0f), ("herB", PhraseB, 0, 0.14f, 0f) })
            hums[key] = Task.Run(() => Hum(phrase, octave, loud, detune));
        // The quiet hum of a room.
        var brown = new float[Rate * 4]; float last = 0;
        for (int i = 0; i < brown.Length; i++) { last = (last + 0.02f * (Rnd() * 2 - 1)) / 1.02f; brown[i] = last * 3.5f; }
        room = Play("room", Clip("room", Filter(brown, false, 380, 1), Rate), 0, true);
        SetRoom(0.06f, 1.5f);
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (AudioListener.pause) return;
        if (tune?.IsCompleted == true) { if (music != null) End(music, 1.2f, 6); music = Play("music", Clip("music", tune.Result, HumRate), 0, true); music.own = true; tune = null; }
        // It makes room for a voice, and stops while anyone hums.
        if (music != null) { music.target = singing.Values.Any(v => v.src.isPlaying) ? 0 : line != null && line.src.isPlaying ? 0.45f : 1; music.tau = 0.6f; }
        for (int i = all.Count - 1; i >= 0; i--)
        {
            var v = all[i];
            v.src.volume += (v.target - v.src.volume) * (1 - Mathf.Exp(-dt / v.tau));
            if (v.kill >= 0 && (v.kill -= dt) <= 0) { if (v.own) Destroy(v.src.clip); Destroy(v.src.gameObject); all.RemoveAt(i); }
        }
        if (birdAt >= 0 && (birdAt -= dt) < 0) { Chirp(); birdAt = 1.8f + Rnd() * 4.2f; }
    }

    static AudioClip Clip(string name, float[] data, int rate) { var c = AudioClip.Create(name, data.Length, 1, rate, false); c.SetData(data, 0); return c; }
    Voice Play(string name, AudioClip clip, float volume, bool loop = false, float delay = 0)
    {
        var s = new GameObject(name).AddComponent<AudioSource>(); s.transform.SetParent(transform, false);
        s.clip = clip; s.volume = volume; s.loop = loop; s.spatialBlend = 0; s.playOnAwake = false;
        s.PlayDelayed(delay);
        var v = new Voice { src = s, target = volume };
        all.Add(v);
        return v;
    }
    static void End(Voice v, float tau, float after) { v.target = 0; v.tau = tau; v.kill = after; }

    public void SetVolume(float v) => AudioListener.volume = v;
    public void Pause(bool on) => AudioListener.pause = on;
    public void SetRoom(float level, float tau = 0.8f) { if (room != null) { room.target = level; room.tau = tau; } }

    // ---------- Spoken lines ----------

    // Get a chapter's spoken lines ready. A line without a recording is just silent.
    // Quiet and loud recordings are brought closer together, but a whisper stays quieter than a plain voice.
    public void LoadLines(IEnumerable<string> ids)
    {
        if (!on) return;
        foreach (var c in clips.Values) if (line?.src.clip != c) Destroy(c);
        clips.Clear();
        foreach (var id in ids)
        {
            var raw = Resources.Load<AudioClip>("Voice/" + id);
            if (raw == null) continue;
            var d = new float[raw.samples * raw.channels];
            raw.GetData(d, 0);
            float g = EvenGain(d);
            if (g == 0) Debug.LogError("a silent recording: " + id);
            for (int i = 0; i < d.Length; i++) d[i] = Clamp(d[i] * g, -1, 1);
            var c = AudioClip.Create(id, raw.samples, raw.channels, raw.frequency, false); c.SetData(d, 0);
            clips[id] = c;
            Resources.UnloadAsset(raw);
        }
    }
    public static float EvenGain(float[] samples)
    {
        double sum = 0; int n = 0; float peak = 0;
        foreach (float s in samples) { float a = Abs(s); if (a > peak) peak = a; if (a > 0.01f) { sum += a * a; n++; } }
        return n > 0 ? Min(0.95f / peak, Mathf.Pow(0.1f / Mathf.Sqrt((float)(sum / n)), 0.6f)) : 0;
    }
    // Say a line. blur 0..1: how muffled. Returns how many seconds it lasts, or 0 if there is nothing to hear.
    public float Speak(string id, float blur = 0)
    {
        Hush();
        if (!clips.TryGetValue(id, out var c)) return 0;
        line = Play("voice " + id, c, Tuning.VoiceLevel);
        lineHeld = false;
        if (blur > 0) { lineFilter = line.src.gameObject.AddComponent<AudioLowPassFilter>(); lineFilter.cutoffFrequency = Tuning.VoiceClear * Mathf.Pow(Tuning.VoiceDull / Tuning.VoiceClear, blur); }
        return c.length;
    }
    public bool Speaking => line != null;
    public bool Heard(string what) => all.Exists(v => v.src.name.StartsWith(what) && v.src.isPlaying && v.src.time > 0 && v.src.volume > 0.01f);
    public float LineLength(string id) => clips.TryGetValue(id, out var c) ? c.length : 0;
    // Hold the line being said where it is, or let it go on.
    public void HoldLine(bool hold)
    {
        if (line == null || lineHeld == hold) return;
        lineHeld = hold;
        if (hold) line.src.Pause(); else line.src.UnPause();
    }
    public void Hush() { if (line == null) return; End(line, 0.02f, 0.12f); line = null; }

    // ---------- Short noises ----------

    void Short(float seconds, Action<float[]> build)
    {
        if (!on || all.Count(v => v.own) >= 8) return;
        var d = new float[(int)(Rate * (seconds + 0.05f))];
        build(d);
        var s = Play("noise", Clip("noise", d, Rate), 1);
        s.own = true; s.kill = seconds + 0.1f;
    }
    // The filters every noise goes through (the same ones a browser uses).
    static float[] Filter(float[] d, bool band, float freq, float q, int rate = Rate)
    {
        float w0 = 2 * PI * freq / rate, c = Cos(w0), a = band ? Sin(w0) / (2 * q) : Sin(w0) / (2 * Mathf.Pow(10, q / 20)), a0 = 1 + a, a1 = -2 * c / a0, a2 = (1 - a) / a0;
        float b0 = (band ? a : (1 - c) / 2) / a0, b1 = band ? 0 : (1 - c) / a0, b2 = band ? -b0 : b0, x1 = 0, x2 = 0, y1 = 0, y2 = 0;
        var o = new float[d.Length];
        for (int i = 0; i < d.Length; i++) { float x = d[i], y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2; x2 = x1; x1 = x; y2 = y1; y1 = y; o[i] = y; }
        return o;
    }
    // Quick up to `gain`, then slowly away.
    static float Swell(float t, float dur, float gain, float attack) => t < attack ? 1e-4f * Mathf.Pow(gain / 1e-4f, t / attack) : t < dur ? gain * Mathf.Pow(1e-4f / gain, (t - attack) / (dur - attack)) : 0;
    void Burst(float[] d, float at, float dur, float freq, float q, float gain, float attack, bool band = true)
    {
        int n = (int)(dur * Rate), from = (int)(at * Rate), skip = rnd.Next(noise.Length - n); var x = new float[n];
        Array.Copy(noise, skip, x, 0, n);
        x = Filter(x, band, freq, q);
        for (int i = 0; i < n && from + i < d.Length; i++) d[from + i] += x[i] * Swell((float)i / Rate, dur, gain, attack);
    }

    public void Clink() => Short(0.4f, d => { foreach (var (hz, g) in new[] { (2350f, 0.05f), (3720f, 0.03f), (5100f, 0.012f) }) { float f = hz * (0.98f + Rnd() * 0.04f); for (int i = 0; i < Rate * 0.35f; i++) { float t = (float)i / Rate; d[i] += Sin(2 * PI * f * t) * g * Mathf.Pow(1e-4f / g, t / 0.35f); } } });
    public void Cough(bool big) { int n = big ? 4 : 2; Short(n * 0.34f + 0.2f, d => { for (int i = 0; i < n; i++) { float at = i * (0.26f + Rnd() * 0.08f); Burst(d, at, 0.18f, 700 + Rnd() * 300, 0.9f, big ? 0.12f : 0.07f, 0.012f); Burst(d, at, 0.12f, 240, 1.2f, big ? 0.06f : 0.03f, 0.01f, false); } }); }
    public void Step(bool soft) => Short(0.12f, d => Burst(d, 0, 0.09f, soft ? 180 : 140, 0.8f, soft ? 0.05f : 0.07f, 0.004f, false));
    public void Gasp() => Short(0.55f, d => Burst(d, 0, 0.5f, 1600, 0.7f, 0.05f, 0.18f));
    public void Rustle() => Short(0.35f, d => { for (int i = 0; i < 3; i++) Burst(d, i * 0.07f, 0.08f, 3200, 0.6f, 0.025f, 0.005f); });
    public void CurtainsOpen() => Short(0.9f, d => { Burst(d, 0, 0.7f, 2600, 0.5f, 0.03f, 0.2f); Burst(d, 0.3f, 0.5f, 1900, 0.5f, 0.02f, 0.15f); });
    public void Brush() => Short(0.15f, d => Burst(d, 0, 0.11f, 4600, 0.9f, 0.018f, 0.02f));
    public void HairStroke() => Short(0.5f, d => Burst(d, 0, 0.45f, 3400, 0.5f, 0.014f, 0.12f));
    public void Pour() => Short(0.7f, d => Burst(d, 0, 0.6f, 900, 1.4f, 0.03f, 0.08f));
    public void Click() => Short(0.15f, d => { Burst(d, 0, 0.03f, 5200, 2, 0.05f, 0.002f); Burst(d, 0.07f, 0.03f, 4100, 2, 0.025f, 0.002f); });
    public void Sip() => Short(0.35f, d => Burst(d, 0, 0.3f, 1100, 2.2f, 0.02f, 0.1f));
    public void Pen() => Short(0.25f, d => { for (int i = 0; i < 3; i++) Burst(d, i * 0.06f, 0.05f, 5200 + Rnd() * 900, 1.4f, 0.012f, 0.004f); });
    public void Stitch() => Short(0.4f, d => Burst(d, 0, 0.35f, 2400, 1.1f, 0.016f, 0.25f));
    public void Tape() => Short(0.45f, d => { Burst(d, 0, 0.22f, 3800, 0.8f, 0.03f, 0.02f); Burst(d, 0.3f, 0.06f, 1500, 1, 0.02f, 0.005f); });
    public void Door() => Short(0.5f, d => { Burst(d, 0, 0.35f, 120, 0.9f, 0.16f, 0.005f, false); Burst(d, 0.02f, 0.08f, 900, 1.2f, 0.04f, 0.003f); });
    public void Knock() => Short(0.7f, d => { for (int i = 0; i < 3; i++) Burst(d, i * 0.2f, 0.07f, 260, 1, 0.09f, 0.003f, false); });
    public void Slide() => Short(0.45f, d => Burst(d, 0, 0.4f, 1300, 0.6f, 0.018f, 0.15f));
    public void ClockTick() => Short(0.05f, d => Burst(d, 0, 0.025f, 2600, 3, 0.03f, 0.002f));
    void Chirp() => Short(0.8f, d =>
    {
        float b = 2800 + Rnd() * 1400; int n = 2 + rnd.Next(3);
        for (int k = 0; k < n; k++)
        {
            int from = (int)(k * (0.11f + Rnd() * 0.05f) * Rate); float ph = 0;
            for (int i = 0; i < Rate / 10 && from + i < d.Length; i++) { float t = (float)i / Rate, f = t < 0.05f ? b * Mathf.Pow(1.35f, t / 0.05f) : b * 1.35f * Mathf.Pow(0.9f / 1.35f, Min(1, (t - 0.05f) / 0.04f)); ph += 2 * PI * f / Rate; d[from + i] += Sin(ph) * Swell(t, 0.1f, 0.012f, 0.015f); }
        }
    });
    public void StartBirds() { if (on && birdAt < 0) birdAt = 0.6f; }
    public void StopBirds() => birdAt = -1;

    // ---------- Long noises ----------

    public void StartRain(float level)
    {
        if (!on) return;
        float tau = rain == null ? 3 : 2;
        rain ??= Play("rain", Clip("rain", Filter(noise, true, 1500, 0.4f), Rate), 0, true);
        rain.target = level; rain.tau = tau;
    }
    public void StopRain() { if (rain == null) return; End(rain, 0.5f, 3); rain = null; }

    // Her breathing at night: slow, rough. Quiet, never graphic. One breath, with a slight rattle in it, over and over.
    public void StartBreath()
    {
        if (!on || breath != null) return;
        const float len = 1 / 0.22f; var d = new float[(int)(Rate * len)];
        for (int i = 0; i < d.Length; i++) d[i] = noise[i % noise.Length];
        d = Filter(d, true, 520, 0.8f);
        for (int i = 0; i < d.Length; i++) { float t = (float)i / Rate; d[i] *= 0.035f + 0.035f * Sin(2 * PI * t / len) + 0.012f * Sin(2 * PI * t * 105 / len); }
        breath = Play("breath", Clip("breath", d, Rate), 0, true);
        breath.target = 1; breath.tau = 2;
    }
    public void StopBreath() { if (breath == null) return; End(breath, 0.3f, 1.5f); breath = null; }

    // ---------- Music ----------

    // A slow piano under everything: the half of her song he knows. `lost` is the share of its notes that are gone.
    public void Music(float lost)
    {
        if (!on || lost == missing) return;
        missing = lost;
        tune = Task.Run(() => Tune(lost));
    }
    static readonly int[][] Chords = { new[] { 38, 53, 57, 62 }, new[] { 41, 53, 57, 60 }, new[] { 45, 52, 57, 60 }, new[] { 36, 52, 55, 60 }, new[] { 46, 53, 58, 62 }, new[] { 41, 53, 57, 60 }, new[] { 36, 52, 55, 60 }, new[] { 38, 53, 57, 62 } };
    // Four times through, two minutes in all: with the melody, without it, an octave up, without it.
    public static float[] Tune(float lost)
    {
        const float beat = 0.9f; const int bars = 8, times = 4;
        var d = new float[(int)(beat * 4 * bars * times * HumRate)]; var r = new System.Random(5);
        void Note(float at, int note, float loud, float ring)
        {
            float w = 2 * PI * 440 * Mathf.Pow(2, (note - 69) / 12f) / HumRate; int from = (int)(at * HumRate), n = (int)(ring * 1.6f * HumRate);
            // The end of the last note rings on over the start, so the loop has no seam.
            for (int i = 0; i < n; i++) { float t = (float)i / HumRate, e = loud * Min(1, t / 0.012f) * Mathf.Exp(-4 * t / ring) * Min(1, (n - i) / 2400f); d[(from + i) % d.Length] += e * (Mathf.Sin(w * i) + 0.35f * Mathf.Exp(-2 * t) * Mathf.Sin(2 * w * i) + 0.12f * Mathf.Exp(-4 * t) * Mathf.Sin(3 * w * i)); }
        }
        for (int k = 0; k < times; k++)
        {
            float start = k * bars * 4 * beat;
            for (int b = 0; b < bars; b++) for (int i = 0; i < 4; i++)
                // The lowest note of each bar never goes: there is always something to hear.
                if (i == 0 || r.NextDouble() >= lost) Note(start + (b * 4 + i) * beat + (float)r.NextDouble() * 0.02f, Chords[b][i], i == 0 ? 0.09f : 0.045f, i == 0 ? 5 : 3.5f);
            if (k % 2 == 1) continue;
            float at = start;
            foreach (var (note, beats) in PhraseA) { if (note > 0 && r.NextDouble() >= lost) Note(at, note + (k == 2 ? 12 : 0), k == 2 ? 0.05f : 0.08f, 3.2f); at += beats * beat; }
        }
        return Filter(d, false, 2200, 0.7f, HumRate);
    }

    // ---------- Humming ----------

    // One hummed phrase: two waves gliding from note to note, through a soft filter. Octave -1 is her son.
    // detune (in cents) puts her a little out of tune.
    static float[] Hum((int note, int beats)[] phrase, int octave, float loud, float detune)
    {
        var d = new float[(int)(Seconds(phrase) * HumRate)];
        float hz = 440, env = 0, p1 = 0, p2 = 0, vib = octave < 0 ? 1.2f : 2.4f, vr = octave < 0 ? 4.8f : 5.0f, k1 = Mathf.Pow(2, detune / 1200), k2 = Mathf.Pow(2, detune * 1.3f / 1200), dt = 1f / HumRate; int i = 0; float at = 0;
        foreach (var (note, beats) in phrase)
        {
            float dur = beats * Beat, target = 440 * Mathf.Pow(2, (note + 12 * octave - 69) / 12f);
            if (i == 0) hz = target;
            for (; i < d.Length && i * dt < at + dur; i++)
            {
                float t = i * dt - at, soft = Min(0.25f, dur * 0.5f);
                var (to, tau) = note == 0 ? (0, 0.05f) : t < soft ? (loud, 0.04f) : t < dur - 0.06f ? (loud * 0.55f, 0.12f) : (loud * 0.2f, 0.03f);
                env += (to - env) * dt / tau;
                if (note != 0) hz += (target - hz) * dt / 0.025f;
                float v = vib * Mathf.Sin(2 * PI * vr * i * dt);
                p1 = Mathf.Repeat(p1 + (hz * k1 + v) * dt, 1); p2 = Mathf.Repeat(p2 + (hz * 2 * k2 + v) * dt, 1);
                d[i] = (1 - 4 * Mathf.Abs(Mathf.Repeat(p1 + 0.25f, 1) - 0.5f) + 0.5f * Mathf.Sin(2 * PI * p2)) * env;
            }
            at += dur;
        }
        return Filter(d, false, octave < 0 ? 620 : 1100, 2.5f, HumRate);
    }
    // Hum a phrase, over and over until StopVoice. level: how open the voice is to start with.
    public void Sing(string name, string phrase, float delay, float level, bool loop = true)
    {
        if (!on) return;
        StopVoice(name);
        singing[name] = Play(name + " hums", Clip(phrase, hums[phrase].Result, HumRate), level, loop, delay);
    }
    // Open or close her humming (the hum button).
    public void Gate(string name, bool open) { if (singing.TryGetValue(name, out var v)) { v.target = open ? 1 : 0; v.tau = 0.06f; } }
    public void StopVoice(string name) { if (singing.Remove(name, out var v)) End(v, 0.1f, 0.6f); }

    public void StopAll() { Hush(); foreach (var n in singing.Keys.ToArray()) StopVoice(n); StopBreath(); StopBirds(); StopRain(); }
}
