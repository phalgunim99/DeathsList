using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Placeholder sound for the prologue chase, synthesised as WAV files (the project has no rain, breathing, dog
/// or siren recordings). Deterministic, so a rebuild writes identical files. Replace any of them with recordings
/// of the same name and the scene picks them up. Mono, 22.05 kHz, 16-bit; loops crossfade their own ends.
/// </summary>
public static class ChaseSoundSynth
{
    const int Rate = 22050;

    public class Set
    {
        public AudioClip rainBed, rainTarmac, rainSoft, rainMetal, rainRoof, rainTunnel;
        public AudioClip breathCalm, breathLaboured, dog, siren, bin, engine;
        public AudioClip[] boots;
        public AudioClip breathOther;
        public AudioClip[] whistles;
    }

    public static Set Generate(string dir)
    {
        Directory.CreateDirectory(dir);
        var s = new Set();
        s.rainBed = Write(dir, "Rain_Bed", Loop(RainBed(6f), 0.5f));
        s.rainTarmac = Write(dir, "Rain_Tarmac", Loop(Rain(4f, 1, 900, 0.55f, 0.18f, 4000f), 0.4f));
        s.rainSoft = Write(dir, "Rain_GrassMud", Loop(Rain(4f, 2, 500, 0.35f, 0.06f, 1200f), 0.4f));
        s.rainMetal = Write(dir, "Rain_Metal", Loop(RainMetal(4f, 3), 0.4f));
        s.rainRoof = Write(dir, "Rain_FlatRoof", Loop(Rain(4f, 4, 1400, 0.4f, 0.3f, 1800f), 0.4f));
        s.rainTunnel = Write(dir, "Rain_Subway", Loop(Tunnel(6f, 5), 0.5f));
        s.breathCalm = Write(dir, "Breath_Calm", Loop(Breath(4.2f, 6, 2, 0.35f, 0f), 0.1f));
        s.breathLaboured = Write(dir, "Breath_Laboured", Loop(Breath(2.4f, 7, 2, 0.75f, 0.5f), 0.08f));
        s.dog = Write(dir, "Dog_Barking", Loop(Dog(3.2f, 8), 0.05f));
        s.siren = Write(dir, "Siren_TwoTone", Loop(Siren(2.6f), 0.02f));
        s.bin = Write(dir, "Bin_Clatter", Bin(0.7f, 9));
        s.engine = Write(dir, "Car_Engine", Loop(Engine(2f, 10), 0.2f));
        s.breathOther = Write(dir, "Breath_TheirsClose", Loop(Breath(3.0f, 31, 2, 0.55f, 0.2f), 0.08f));
        s.whistles = new[] { Write(dir, "Whistle_Low_1", Whistle(0, 880f, 690f, 760f)), Write(dir, "Whistle_Low_2", Whistle(1, 760f, 760f, 600f)) };
        s.boots = new AudioClip[3];
        for (int i = 0; i < 3; i++) s.boots[i] = Write(dir, $"Boot_Wet_{i + 1}", Boot(0.32f, 20 + i));
        return s;
    }

    /// <summary>
    /// The custody cell's room tone, for the last arrest panel (GameFlow): air handling and a low mains hum, nothing
    /// else. Written on its own so the chase scene need not be rebuilt for it.
    /// </summary>
    public static AudioClip RoomTone(string dir)
    {
        Directory.CreateDirectory(dir);
        return Write(dir, "RoomTone_Cell", Loop(CellHum(8f, 41), 1f));
    }

    // ---------------------------------------------------------------- generators

    /// <summary>Dark, still air (heavily low-passed noise) under a 50 Hz hum and its first harmonics, barely moving.</summary>
    static float[] CellHum(float seconds, int seed)
    {
        var r = new System.Random(seed);
        int n = (int)(seconds * Rate);
        var x = new float[n];
        float lp = 0, lp2 = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float w = (float)(r.NextDouble() * 2 - 1);
            lp += (w - lp) * 0.03f; lp2 += (lp - lp2) * 0.05f;
            float air = lp2 * 6f;
            float wobble = 1f + 0.08f * Mathf.Sin(2f * Mathf.PI * 0.13f * t);
            float hum = (Mathf.Sin(2f * Mathf.PI * 50f * t) * 0.5f
                       + Mathf.Sin(2f * Mathf.PI * 100f * t) * 0.3f
                       + Mathf.Sin(2f * Mathf.PI * 150f * t) * 0.12f) * 0.35f * wobble;
            x[i] = air * 0.65f + hum;
        }
        return Normalise(x, 0.5f);
    }

    static float[] RainBed(float seconds)
    {
        var r = new System.Random(11);
        int n = (int)(seconds * Rate);
        var x = new float[n];
        float lp = 0, lp2 = 0;
        for (int i = 0; i < n; i++)
        {
            float w = (float)(r.NextDouble() * 2 - 1);
            lp += (w - lp) * 0.35f; lp2 += (lp - lp2) * 0.2f;
            x[i] = (lp - lp2 * 0.6f) * 0.45f;
        }
        Drops(x, r, 2500, 0.12f, 0.004f, 0.6f);
        return Normalise(x, 0.6f);
    }

    /// <summary>Hiss filtered to a brightness, plus a density of small splashes.</summary>
    static float[] Rain(float seconds, int seed, int dropsPerSecond, float hiss, float dropLevel, float cutoff)
    {
        var r = new System.Random(seed);
        int n = (int)(seconds * Rate);
        var x = new float[n];
        float a = Mathf.Clamp01(2f * Mathf.PI * cutoff / Rate), lp = 0;
        for (int i = 0; i < n; i++)
        {
            float w = (float)(r.NextDouble() * 2 - 1);
            lp += (w - lp) * a;
            x[i] = lp * hiss;
        }
        Drops(x, r, (int)(dropsPerSecond * seconds), dropLevel, 0.003f, a);
        return Normalise(x, 0.7f);
    }

    static void Drops(float[] x, System.Random r, int count, float level, float length, float brightness)
    {
        int len = Mathf.Max(8, (int)(length * Rate));
        for (int d = 0; d < count; d++)
        {
            int at = r.Next(x.Length - len);
            float amp = level * (float)(0.3 + r.NextDouble());
            float lp = 0;
            for (int j = 0; j < len; j++)
            {
                float w = (float)(r.NextDouble() * 2 - 1);
                lp += (w - lp) * Mathf.Clamp01(brightness + 0.3f);
                x[at + j] += lp * amp * Mathf.Exp(-j / (len * 0.25f));
            }
        }
    }

    static float[] RainMetal(float seconds, int seed)
    {
        var x = Rain(seconds, seed, 500, 0.3f, 0.05f, 3000f);
        var r = new System.Random(seed + 100);
        int pings = (int)(seconds * 260);
        for (int p = 0; p < pings; p++)
        {
            float f = (float)(1800 + r.NextDouble() * 3200);
            int at = r.Next(x.Length - 2000);
            float amp = (float)(0.05 + r.NextDouble() * 0.12);
            for (int j = 0; j < 1600; j++) x[at + j] += Mathf.Sin(2 * Mathf.PI * f * j / Rate) * amp * Mathf.Exp(-j / 260f);
        }
        return Normalise(x, 0.7f);
    }

    static float[] Tunnel(float seconds, int seed)
    {
        var r = new System.Random(seed);
        int n = (int)(seconds * Rate);
        var x = new float[n];
        float lp = 0, lp2 = 0;
        for (int i = 0; i < n; i++)
        {
            float w = (float)(r.NextDouble() * 2 - 1);
            lp += (w - lp) * 0.05f; lp2 += (lp - lp2) * 0.05f;
            x[i] = lp2 * 1.6f;
        }
        // Drips with a short, dark echo.
        for (int d = 0; d < (int)(seconds * 1.3f); d++)
        {
            int at = r.Next(n - Rate);
            float f = (float)(900 + r.NextDouble() * 700);
            for (int echo = 0; echo < 4; echo++)
            {
                int o = at + echo * (int)(0.11f * Rate);
                float amp = 0.35f * Mathf.Pow(0.45f, echo);
                for (int j = 0; j < 900 && o + j < n; j++)
                    x[o + j] += Mathf.Sin(2 * Mathf.PI * (f - j * 0.4f) * j / Rate) * amp * Mathf.Exp(-j / 160f);
            }
        }
        return Normalise(x, 0.6f);
    }

    /// <summary>Breaths: band-limited noise in an inhale/exhale envelope; 'rasp' adds a voiced edge.</summary>
    static float[] Breath(float seconds, int seed, int breaths, float effort, float rasp)
    {
        var r = new System.Random(seed);
        int n = (int)(seconds * Rate);
        var x = new float[n];
        float cycle = seconds / breaths;
        float lp = 0, bp = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float c = (t % cycle) / cycle;
            // In for 40% of the cycle, out for 50%, a short gap.
            float env = c < 0.4f ? Mathf.Sin(c / 0.4f * Mathf.PI) * 0.75f : c < 0.9f ? Mathf.Sin((c - 0.4f) / 0.5f * Mathf.PI) : 0f;
            env = Mathf.Pow(Mathf.Max(0, env), 1.4f);
            float w = (float)(r.NextDouble() * 2 - 1);
            lp += (w - lp) * (c < 0.4f ? 0.25f : 0.15f);
            bp += (lp - bp) * 0.08f;
            float s = (lp - bp) * (0.6f + effort);
            if (rasp > 0 && c >= 0.4f && c < 0.9f) s += Mathf.Sign(Mathf.Sin(2 * Mathf.PI * 95f * t)) * 0.05f * rasp * env * (float)(0.6 + r.NextDouble() * 0.4);
            x[i] = s * env;
        }
        return Normalise(x, 0.55f + effort * 0.3f);
    }

    static float[] Dog(float seconds, int seed)
    {
        var r = new System.Random(seed);
        int n = (int)(seconds * Rate);
        var x = new float[n];
        float[] starts = { 0.05f, 0.42f, 0.78f, 1.55f, 1.9f, 2.6f };
        foreach (float st in starts)
        {
            int at = (int)(st * Rate), len = (int)(0.2f * Rate);
            float f0 = (float)(430 + r.NextDouble() * 80);
            float phase = 0;
            for (int j = 0; j < len && at + j < n; j++)
            {
                float k = j / (float)len;
                float f = f0 * (1.15f - 0.35f * k);
                phase += 2 * Mathf.PI * f / Rate;
                float tone = Mathf.Sin(phase) + 0.6f * Mathf.Sin(2 * phase) + 0.35f * Mathf.Sin(3 * phase) + 0.2f * Mathf.Sin(5 * phase);
                float noise = (float)(r.NextDouble() * 2 - 1) * 0.35f;
                float env = Mathf.Min(1f, k * 18f) * Mathf.Exp(-k * 3.2f);
                x[at + j] += (tone * 0.5f + noise) * env;
            }
        }
        return Normalise(x, 0.8f);
    }

    /// <summary>UK two-tone: high and low, square-ish, alternating.</summary>
    static float[] Siren(float seconds)
    {
        int n = (int)(seconds * Rate);
        var x = new float[n];
        float phase = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float f = (t % 1.3f) < 0.65f ? 960f : 760f;
            phase += 2 * Mathf.PI * f / Rate;
            float v = Mathf.Sin(phase) + 0.33f * Mathf.Sin(3 * phase) + 0.2f * Mathf.Sin(5 * phase);
            x[i] = v * 0.4f;
        }
        return Normalise(x, 0.7f);
    }

    static float[] Bin(float seconds, int seed)
    {
        var r = new System.Random(seed);
        int n = (int)(seconds * Rate);
        var x = new float[n];
        // A hollow plastic thunk, then the lid rattling.
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            x[i] = Mathf.Sin(2 * Mathf.PI * 140f * t) * Mathf.Exp(-t * 18f) * 0.9f + Mathf.Sin(2 * Mathf.PI * 310f * t) * Mathf.Exp(-t * 25f) * 0.4f;
        }
        for (int k = 0; k < 6; k++)
        {
            int at = (int)((0.08f + k * 0.07f + (float)r.NextDouble() * 0.02f) * Rate);
            for (int j = 0; j < 600 && at + j < n; j++) x[at + j] += (float)(r.NextDouble() * 2 - 1) * 0.5f * Mathf.Exp(-j / 90f) * Mathf.Pow(0.7f, k);
        }
        return Normalise(x, 0.9f);
    }

    static float[] Engine(float seconds, int seed)
    {
        var r = new System.Random(seed);
        int n = (int)(seconds * Rate);
        var x = new float[n];
        float lp = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float w = (float)(r.NextDouble() * 2 - 1);
            lp += (w - lp) * 0.02f;
            x[i] = Mathf.Sin(2 * Mathf.PI * 42f * t) * 0.5f + Mathf.Sin(2 * Mathf.PI * 84f * t) * 0.25f + lp * 2f;
        }
        return Normalise(x, 0.6f);
    }

    /// <summary>A short, low, two-note whistle: breathy, not shrill. Their only signal to each other.</summary>
    static float[] Whistle(int seed, float f0, float f1, float f2)
    {
        var r = new System.Random(40 + seed);
        int n = (int)(0.62f * Rate);
        var x = new float[n];
        float phase = 0f, lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float f, env;
            if (t < 0.24f) { f = Mathf.Lerp(f0, f1, t / 0.24f); env = Mathf.Sin(t / 0.24f * Mathf.PI); }
            else if (t < 0.34f) { f = f1; env = 0f; }
            else { float k = (t - 0.34f) / 0.26f; f = Mathf.Lerp(f1, f2, k); env = Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI); }
            phase += 2 * Mathf.PI * f / Rate;
            float w = (float)(r.NextDouble() * 2 - 1);
            lp += (w - lp) * 0.3f;
            x[i] = (Mathf.Sin(phase) * 0.8f + lp * 0.35f) * env;
        }
        return Normalise(x, 0.6f);
    }

    /// <summary>A boot on wet ground: a low heel thud and a splash.</summary>
    static float[] Boot(float seconds, int seed)
    {
        var r = new System.Random(seed);
        int n = (int)(seconds * Rate);
        var x = new float[n];
        float lp = 0;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float thud = Mathf.Sin(2 * Mathf.PI * (75f + r.Next(10)) * t) * Mathf.Exp(-t * 35f);
            float w = (float)(r.NextDouble() * 2 - 1);
            lp += (w - lp) * 0.5f;
            float splash = lp * Mathf.Exp(-Mathf.Max(0, t - 0.015f) * 22f) * (t > 0.01f ? 1f : t / 0.01f);
            x[i] = thud * 0.8f + splash * 0.55f;
        }
        return Normalise(x, 0.9f);
    }

    // ---------------------------------------------------------------- utilities

    static float[] Normalise(float[] x, float peak)
    {
        float m = 1e-6f;
        foreach (var v in x) m = Mathf.Max(m, Mathf.Abs(v));
        for (int i = 0; i < x.Length; i++) x[i] = x[i] / m * peak;
        return x;
    }

    /// <summary>Crossfades the last <paramref name="fadeSeconds"/> into the start so the clip loops without a click.</summary>
    static float[] Loop(float[] x, float fadeSeconds)
    {
        int f = Mathf.Min((int)(fadeSeconds * Rate), x.Length / 3);
        if (f <= 0) return x;
        var y = new float[x.Length - f];
        Array.Copy(x, y, y.Length);
        for (int i = 0; i < f; i++)
        {
            float k = i / (float)f;
            y[i] = x[i] * k + x[y.Length + i] * (1 - k);
        }
        return y;
    }

    static AudioClip Write(string dir, string name, float[] samples)
    {
        string path = $"{dir}/{name}.wav";
        using (var fs = new FileStream(path, FileMode.Create))
        using (var w = new BinaryWriter(fs))
        {
            int bytes = samples.Length * 2;
            w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + bytes);
            w.Write(new[] { 'W', 'A', 'V', 'E' }); w.Write(new[] { 'f', 'm', 't', ' ' });
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(bytes);
            foreach (var s in samples) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(s * 32767f), -32768, 32767));
        }
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }
}
