using UnityEngine;

/// <summary>
/// Procedural audio synthesizer for the pro-sports startup lineup cinematic and the empty-roster
/// rat-eating-popcorn fallback. Generates lightweight <see cref="AudioClip"/>s in memory so no
/// external audio assets are required.
/// </summary>
public static class StartupCinematicAudio
{
    private const int SampleRate = 22050;

    /// <summary>Stadium crowd roar / cheer swell with warm filtered noise and arena-style modulation.</summary>
    public static AudioClip CreateCrowdCheer(float duration = 5.5f)
    {
        int n = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
        var data = new float[n];
        var rng = new System.Random(1042);

        float lp1 = 0f, lp2 = 0f, hp = 0f, prev = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = i / (float)n;

            float env = SmoothStep(0f, 0.14f, u) * (1f - SmoothStep(0.80f, 1.0f, u));
            float swell = 0.72f + 0.28f * Mathf.Sin(t * 1.9f) + 0.12f * Mathf.Sin(t * 4.7f + 0.9f);

            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp1 += (white - lp1) * 0.11f;
            lp2 += (lp1 - lp2) * 0.08f;
            hp = lp2 - prev;
            prev = lp2;

            // Clapping / cheering crackle texture.
            float burst = Mathf.Sin(t * 13.3f) * Mathf.Sin(t * 21.7f + 0.4f);
            float cheer = (lp2 * 2.2f + hp * 3.1f + (burst > 0.72f ? white * 0.14f : 0f)) * swell * env;
            data[i] = Mathf.Clamp(cheer * 0.55f, -0.95f, 0.95f);
        }

        return MakeClip("LineupCrowdCheer", data);
    }

    /// <summary>
    /// Inaudible / garbled gladiator-style stadium PA announcer cadence: resonant formant bursts,
    /// dramatic pitch glides, and muffled echo.
    /// </summary>
    public static AudioClip CreateAnnouncerBurst(float duration = 1.65f, int seed = 77)
    {
        int n = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
        var data = new float[n];
        var rng = new System.Random(seed);

        float baseFreq = 95f + (float)rng.NextDouble() * 38f;
        float phase = 0f, f1Phase = 0f, f2Phase = 0f;
        float lp = 0f;

        // Build 4-7 syllable pulses for a hype announcer cadence.
        int syllables = 4 + (seed % 4);
        var starts = new float[syllables];
        var lens = new float[syllables];
        float cursor = 0.04f;
        for (int s = 0; s < syllables; s++)
        {
            starts[s] = cursor;
            lens[s] = 0.10f + (float)rng.NextDouble() * 0.14f;
            if (s == syllables - 1) lens[s] *= 1.65f; // stretch final hype word!
            cursor += lens[s] + 0.035f + (float)rng.NextDouble() * 0.045f;
        }

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float amp = 0f;
            float pitchMult = 1f;
            float f1 = 520f, f2 = 1150f;

            for (int s = 0; s < syllables; s++)
            {
                float lt = t - starts[s];
                if (lt < 0f || lt > lens[s]) continue;
                float u = lt / lens[s];
                float e = Mathf.Sin(u * Mathf.PI);
                amp = Mathf.Max(amp, e);
                float rise = s == syllables - 1 ? 0.55f * Mathf.Sin(u * Mathf.PI * 0.7f) : 0.25f * Mathf.Sin(u * Mathf.PI);
                pitchMult = 1f + rise + 0.12f * ((s * 3) % 3);
                f1 = 420f + ((s * 173 + seed * 31) % 380);
                f2 = 980f + ((s * 293 + seed * 53) % 720);
            }

            float freq = baseFreq * pitchMult;
            phase += freq / SampleRate;
            f1Phase += f1 / SampleRate;
            f2Phase += f2 / SampleRate;

            float voice = (Mathf.Sin(phase * Mathf.PI * 2f) * 0.45f
                         + Mathf.Sin(phase * Mathf.PI * 4f) * 0.30f
                         + Mathf.Sin(phase * Mathf.PI * 6f) * 0.20f);
            float formant = (Mathf.Sin(f1Phase * Mathf.PI * 2f) * 0.55f
                           + Mathf.Sin(f2Phase * Mathf.PI * 2f) * 0.35f) * 0.65f;
            float grit = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.10f;

            float raw = (voice * 0.55f + voice * formant * 0.9f + grit) * amp;
            // Muffled stadium horn bandpass feel.
            lp += (raw - lp) * 0.30f;
            data[i] = lp * 0.72f;
        }

        // Arena slapback echo.
        int delay1 = Mathf.RoundToInt(0.14f * SampleRate);
        int delay2 = Mathf.RoundToInt(0.28f * SampleRate);
        for (int i = delay1; i < n; i++)
            data[i] += data[i - delay1] * 0.34f;
        for (int i = delay2; i < n; i++)
            data[i] += data[i - delay2] * 0.18f;

        for (int i = 0; i < n; i++)
            data[i] = Mathf.Clamp(data[i], -0.95f, 0.95f);

        return MakeClip($"LineupAnnouncer_{seed}", data);
    }

    /// <summary>Strobe whoosh leading into a punchy low-end impact for each performer reveal.</summary>
    public static AudioClip CreateWhooshHit(bool isMvp)
    {
        float duration = isMvp ? 1.35f : 0.75f;
        int n = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
        var data = new float[n];
        var rng = new System.Random(isMvp ? 9001 : 303);

        float lp = 0f, subPhase = 0f;
        float hitAt = isMvp ? 0.22f : 0.16f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float sample = 0f;

            if (t < hitAt)
            {
                float u = t / hitAt;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (white - lp) * Mathf.Lerp(0.05f, 0.45f, u);
                sample += lp * u * u * 0.65f;
            }
            else
            {
                float d = t - hitAt;
                float freq = Mathf.Lerp(isMvp ? 140f : 120f, 38f, Mathf.Clamp01(d * 3.8f));
                subPhase += freq / SampleRate;
                float boom = Mathf.Sin(subPhase * Mathf.PI * 2f) * Mathf.Exp(-d * (isMvp ? 2.8f : 5.0f));
                float crack = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-d * 18f) * 0.45f;
                sample += boom * (isMvp ? 0.95f : 0.78f) + crack;
            }

            data[i] = Mathf.Clamp(sample, -0.95f, 0.95f);
        }

        return MakeClip(isMvp ? "LineupMvpHit" : "LineupWhooshHit", data);
    }

    /// <summary>A handful of people going "boooo": buzzing voices that slide down, through the two resonances of an "oo".</summary>
    public static AudioClip CreateBoo(float duration = 2.4f)
    {
        int n = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
        var data = new float[n];
        var rng = new System.Random(4242);
        const int Voices = 9;
        for (int v = 0; v < Voices; v++)
        {
            float pitch = Mathf.Lerp(95f, 230f, (float)rng.NextDouble()), start = (float)rng.NextDouble() * 0.45f, phase = (float)rng.NextDouble(), wobble = 4f + (float)rng.NextDouble() * 2.5f;
            float a1 = 0f, a2 = 0f, b1 = 0f, b2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate - start;
                if (t < 0f) continue;
                float left = duration - start - t, u = t / (duration - start);
                phase += pitch * Mathf.Lerp(1.12f, 0.82f, u) * (1f + 0.012f * Mathf.Sin(t * wobble * 6.283f)) / SampleRate;
                float buzz = (phase - Mathf.Floor(phase)) * 2f - 1f + ((float)rng.NextDouble() - 0.5f) * 0.15f;
                float lo = Ring(buzz, 330f, 0.985f, ref a1, ref a2), hi = Ring(buzz, 760f, 0.98f, ref b1, ref b2);
                data[i] += (lo + hi * 0.45f) * Mathf.Clamp01(t / 0.12f) * Mathf.Clamp01(left / 0.6f);
            }
        }
        float peak = 0.0001f;
        foreach (float s in data) peak = Mathf.Max(peak, Mathf.Abs(s));
        for (int i = 0; i < n; i++) data[i] = data[i] / peak * 0.8f;
        return MakeClip("PodiumBoo", data);
    }

    private static float Ring(float x, float hz, float r, ref float y1, ref float y2)
    {
        float y = (1f - r) * x + 2f * r * Mathf.Cos(6.2831853f * hz / SampleRate) * y1 - r * r * y2;
        y2 = y1; y1 = y;
        return y;
    }

    /// <summary>Brassy stadium horn chord stab for the MVP finale.</summary>
    public static AudioClip CreateMvpFanfare(float duration = 2.1f)
    {
        int n = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
        var data = new float[n];
        float[] freqs = { 130.81f, 196.00f, 261.63f, 329.63f, 392.00f, 523.25f }; // C major stadium blast
        var phases = new float[freqs.Length];

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float env = SmoothStep(0f, 0.03f, t) * Mathf.Exp(-Mathf.Max(0f, t - 0.35f) * 1.45f);
            float sum = 0f;
            for (int f = 0; f < freqs.Length; f++)
            {
                float detune = 1f + (f % 2 == 0 ? 0.002f : -0.002f);
                phases[f] += (freqs[f] * detune) / SampleRate;
                float p = phases[f] % 1f;
                float saw = (p * 2f - 1f) * 0.45f + Mathf.Sin(p * Mathf.PI * 2f) * 0.55f;
                sum += saw;
            }
            data[i] = Mathf.Clamp((sum / freqs.Length) * env * 0.85f, -0.95f, 0.95f);
        }

        return MakeClip("LineupMvpFanfare", data);
    }

    /// <summary>Lonely distant wind and a melancholic whistle glide for the empty-roster rat stage.</summary>
    public static AudioClip CreateWhistlingWind(float duration = 6.2f)
    {
        int n = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
        var data = new float[n];
        var rng = new System.Random(555);
        float lp = 0f, wPhase = 0f;

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float u = i / (float)n;
            float fade = SmoothStep(0f, 0.10f, u) * (1f - SmoothStep(0.85f, 1f, u));

            // Distant wind bed.
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            float cutoff = 0.03f + 0.025f * Mathf.Sin(t * 0.85f);
            lp += (white - lp) * cutoff;
            float wind = lp * (0.45f + 0.2f * Mathf.Sin(t * 0.6f));

            // Soft lonely distant whistle notes.
            float whistle = 0f;
            float env1 = SmoothStep(0.6f, 0.95f, t) * (1f - SmoothStep(2.0f, 2.5f, t));
            float env2 = SmoothStep(2.9f, 3.25f, t) * (1f - SmoothStep(4.7f, 5.3f, t));
            float wEnv = Mathf.Max(env1, env2);
            if (wEnv > 0.001f)
            {
                float wf = env1 >= env2
                    ? Mathf.Lerp(740f, 622f, Mathf.Clamp01((t - 0.6f) / 1.9f))
                    : Mathf.Lerp(698f, 523f, Mathf.Clamp01((t - 2.9f) / 2.2f));
                wf += Mathf.Sin(t * 11f) * 6f; // slight quiver
                wPhase += wf / SampleRate;
                whistle = Mathf.Sin(wPhase * Mathf.PI * 2f) * wEnv * 0.14f;
            }

            data[i] = Mathf.Clamp((wind + whistle) * fade, -0.95f, 0.95f);
        }

        return MakeClip("LineupWhistlingWind", data);
    }

    /// <summary>Tiny comedic popcorn crunch bursts.</summary>
    public static AudioClip CreatePopcornCrunch(float duration = 0.24f)
    {
        int n = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
        var data = new float[n];
        var rng = new System.Random(212);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SampleRate;
            float env = Mathf.Exp(-t * 28f) + (t > 0.08f ? Mathf.Exp(-(t - 0.08f) * 34f) * 0.7f : 0f);
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            data[i] = Mathf.Clamp(noise * env * 0.48f, -0.9f, 0.9f);
        }
        return MakeClip("LineupPopcornCrunch", data);
    }

    /// <summary>Rapid tiny scurry pitter-patter taps as the rat bolts off stage.</summary>
    public static AudioClip CreateRatScurry(float duration = 0.85f)
    {
        int n = Mathf.Max(1, Mathf.RoundToInt(duration * SampleRate));
        var data = new float[n];
        var rng = new System.Random(404);
        for (int k = 0; k < 14; k++)
        {
            float at = k * 0.052f + (float)rng.NextDouble() * 0.012f;
            int start = Mathf.RoundToInt(at * SampleRate);
            float fade = 1f - (k / 16f);
            for (int j = 0; j < 220 && start + j < n; j++)
            {
                float d = j / (float)SampleRate;
                float tap = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-d * 180f) * fade * 0.42f;
                data[start + j] += tap;
            }
        }
        return MakeClip("LineupRatScurry", data);
    }

    /// <summary>Eight seconds of disco that loops: kick on every beat, open hat between, clap on two and four, octave bass, chord stabs. 120 beats a minute.</summary>
    public static AudioClip CreateDiscoLoop()
    {
        const float beat = 0.5f;
        int n = Mathf.RoundToInt(16 * beat * SampleRate);
        var data = new float[n];
        var rng = new System.Random(1977);
        float[] roots = { 55.00f, 43.65f, 65.41f, 49.00f };                        // A minor, F, C, G: one bar each
        float[][] chords = { new[] { 220f, 261.63f, 329.63f }, new[] { 220f, 261.63f, 349.23f }, new[] { 196f, 261.63f, 329.63f }, new[] { 196f, 246.94f, 293.66f } };
        void Add(float at, float length, System.Func<float, float> f)
        {
            int from = Mathf.RoundToInt(at * SampleRate), len = Mathf.RoundToInt(length * SampleRate);
            for (int i = 0; i < len; i++) { float t = i / (float)SampleRate; data[(from + i) % n] += f(t) * Mathf.Min(1f, t * 400f) * Mathf.Min(1f, (length - t) * 200f); }
        }
        float Saw(float hz, float t) { float p = hz * t % 1f; return p * 2f - 1f; }
        for (int b = 0; b < 16; b++)
        {
            float at = b * beat; int bar = b / 4; float root = roots[bar]; var chord = chords[bar];
            Add(at, 0.24f, t => Mathf.Sin(2f * Mathf.PI * (48f * t + 3.2f * (1f - Mathf.Exp(-t * 32f)))) * Mathf.Exp(-t * 13f) * 0.62f);
            float last = 0f;
            Add(at + 0.25f, 0.16f, t => { float w = (float)(rng.NextDouble() * 2.0 - 1.0), h = w - last; last = w; return h * Mathf.Exp(-t * 20f) * 0.13f; });
            if (b % 2 == 1) Add(at, 0.18f, t => (float)(rng.NextDouble() * 2.0 - 1.0) * (Mathf.Exp(-t * 26f) + (t > 0.02f ? Mathf.Exp(-(t - 0.02f) * 34f) * 0.6f : 0f)) * 0.17f);
            for (int e = 0; e < 2; e++)
            {
                float hz = root * (e == 0 ? 1f : 2f), low = 0f;
                Add(at + e * 0.25f, 0.21f, t => { low += (Saw(hz, t) - low) * 0.16f; return low * Mathf.Exp(-t * 6f) * 0.52f; });
            }
            if (b % 4 is 0 or 3 || b % 8 == 2)
            {
                float low = 0f;
                Add(at + 0.25f, 0.17f, t => { float v = 0f; foreach (float hz in chord) v += Saw(hz * 2f, t) + Saw(hz * 2.008f, t); low += (v / 6f - low) * 0.4f; return low * Mathf.Exp(-t * 11f) * 0.30f; });
            }
        }
        for (int i = 0; i < n; i++) data[i] = (float)System.Math.Tanh(data[i] * 1.15f) * 0.85f;
        return MakeClip("PodiumDisco", data);
    }

    private static float SmoothStep(float a, float b, float x)
    {
        float t = Mathf.Clamp01((x - a) / Mathf.Max(0.0001f, b - a));
        return t * t * (3f - 2f * t);
    }

    private static AudioClip MakeClip(string name, float[] samples)
    {
        var clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
