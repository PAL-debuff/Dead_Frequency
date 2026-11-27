using System;
using UnityEngine;

namespace DeadFrequency.View.Audio
{
    /// <summary>
    /// Tiny offline synthesizer: every sound effect and the music loops are generated as AudioClips at
    /// startup, so the game ships with audio and no third-party files. Each clip is built from a few
    /// primitives (oscillators, noise, one-pole filters and envelopes) mixed into a float buffer.
    /// </summary>
    public static class SfxSynth
    {
        public const int SampleRate = 22050;

        static System.Random s_Random = new(1337);

        public static float Noise() => (float)(s_Random.NextDouble() * 2.0 - 1.0);

        public static float[] Buffer(float seconds) => new float[Mathf.CeilToInt(seconds * SampleRate)];

        public static AudioClip ToClip(string name, float[] data, float gain = 1f)
        {
            // Normalize to a safe peak, then apply the requested gain.
            float peak = 0.0001f;
            for (int i = 0; i < data.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            float scale = gain * 0.9f / peak;
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(data[i] * scale, -1f, 1f);

            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ------------------------------------------------------------------ envelopes and oscillators

        /// <summary>Linear attack then exponential-ish decay. <paramref name="t"/> in seconds.</summary>
        public static float Env(float t, float attack, float decay)
        {
            if (t < 0f) return 0f;
            if (t < attack) return t / attack;
            float d = (t - attack) / Mathf.Max(decay, 0.0001f);
            return Mathf.Exp(-4.5f * d);
        }

        /// <summary>Attack, hold at full level, then release; zero after.</summary>
        public static float Ahr(float t, float attack, float hold, float release)
        {
            if (t < 0f) return 0f;
            if (t < attack) return t / attack;
            t -= attack;
            if (t < hold) return 1f;
            t -= hold;
            return t < release ? 1f - t / release : 0f;
        }

        public static float Sine(double phase) => (float)Math.Sin(phase * 2.0 * Math.PI);
        public static float Saw(double phase) => (float)(2.0 * (phase - Math.Floor(phase + 0.5)));
        public static float Square(double phase, float duty = 0.5f) => phase - Math.Floor(phase) < duty ? 1f : -1f;
        public static float Tri(double phase) => 1f - 4f * Mathf.Abs((float)(phase - Math.Floor(phase + 0.25)) - 0.25f) - 0f;

        public static float Note(int semitonesFromA4) => 440f * Mathf.Pow(2f, semitonesFromA4 / 12f);

        /// <summary>One-pole low-pass. Cutoff in Hz.</summary>
        public struct LowPass
        {
            float m_State;

            public float Process(float x, float cutoff)
            {
                float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / SampleRate);
                m_State += a * (x - m_State);
                return m_State;
            }
        }

        /// <summary>Phase accumulator so frequency sweeps stay continuous.</summary>
        public struct Osc
        {
            public double Phase;

            public double Step(float frequency)
            {
                Phase += frequency / SampleRate;
                return Phase;
            }
        }

        // ------------------------------------------------------------------ building blocks

        /// <summary>Filtered noise burst: gunshots, impacts, whooshes.</summary>
        public static void AddNoise(float[] d, float start, float attack, float decay, float cutoffStart, float cutoffEnd, float level)
        {
            var lp = new LowPass();
            int s0 = (int)(start * SampleRate);
            float length = attack + decay * 1.6f;
            int n = Mathf.Min(d.Length - s0, (int)(length * SampleRate));
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float cutoff = Mathf.Lerp(cutoffStart, cutoffEnd, Mathf.Clamp01(t / length));
                d[s0 + i] += lp.Process(Noise(), cutoff) * Env(t, attack, decay) * level;
            }
        }

        /// <summary>Pitched tone with a frequency sweep and a waveform choice.</summary>
        public static void AddTone(float[] d, float start, float length, float f0, float f1, float level,
            Func<double, float> wave, float attack = 0.005f, float cutoff = 8000f, float vibratoHz = 0f, float vibratoDepth = 0f)
        {
            var osc = new Osc();
            var lp = new LowPass();
            int s0 = (int)(start * SampleRate);
            int n = Mathf.Min(d.Length - s0, (int)(length * SampleRate));
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float k = t / length;
                float f = Mathf.Lerp(f0, f1, k);
                if (vibratoHz > 0f) f *= 1f + Mathf.Sin(t * vibratoHz * 2f * Mathf.PI) * vibratoDepth;
                float env = Ahr(t, attack, length * 0.25f, length * 0.75f - attack);
                d[s0 + i] += lp.Process(wave(osc.Step(f)), cutoff) * env * level;
            }
        }

        /// <summary>A plucked/struck note with exponential decay (chimes, arpeggios).</summary>
        public static void AddPluck(float[] d, float start, float decay, float frequency, float level, Func<double, float> wave, float cutoff = 6000f)
        {
            var osc = new Osc();
            var lp = new LowPass();
            int s0 = (int)(start * SampleRate);
            int n = Mathf.Min(d.Length - s0, (int)(decay * 1.6f * SampleRate));
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                d[s0 + i] += lp.Process(wave(osc.Step(frequency)), cutoff) * Env(t, 0.004f, decay) * level;
            }
        }

        /// <summary>Sine with a falling pitch: kicks and body thumps.</summary>
        public static void AddThump(float[] d, float start, float decay, float f0, float f1, float level)
        {
            var osc = new Osc();
            int s0 = (int)(start * SampleRate);
            int n = Mathf.Min(d.Length - s0, (int)(decay * 1.6f * SampleRate));
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float f = Mathf.Lerp(f1, f0, Mathf.Exp(-t * 30f));
                d[s0 + i] += Sine(osc.Step(f)) * Env(t, 0.002f, decay) * level;
            }
        }
    }
}
