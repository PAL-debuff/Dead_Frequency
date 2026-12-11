using UnityEngine;
using static DeadFrequency.View.Audio.SfxSynth;

namespace DeadFrequency.View.Audio
{
    /// <summary>
    /// Procedural soundtrack: three loops of identical length (dark pad, pulsing bass, drums) that play
    /// in sync. The mix between them follows the danger level, so the menu is a quiet pad and a full
    /// horde brings in the drums. Am - F - C - E, 96 BPM, 8 bars.
    /// </summary>
    public static class MusicBank
    {
        const float Bpm = 96f;
        const float Beat = 60f / Bpm;
        const int Bars = 8;
        const float Length = Bars * 4 * Beat;

        // Chords as semitones from A4, two bars each.
        static readonly int[][] Chords =
        {
            new[] { -12, -9, -5 },  // Am
            new[] { -16, -12, -9 }, // F
            new[] { -9, -5, -2 },   // C
            new[] { -17, -13, -10 }, // E
        };
        static readonly int[] Roots = { -24, -28, -21, -29 };

        public static AudioClip Pad { get; private set; }
        public static AudioClip Bass { get; private set; }
        public static AudioClip Drums { get; private set; }

        public static void EnsureBuilt()
        {
            if (Pad != null) return;
            Pad = BuildPad();
            Bass = BuildBass();
            Drums = BuildDrums();
        }

        static AudioClip BuildPad()
        {
            var d = Buffer(Length);
            float chordLength = 2 * 4 * Beat;
            for (int c = 0; c < Chords.Length; c++)
            {
                // Each chord fades in over the previous one's tail; the last wraps onto the start.
                float start = c * chordLength;
                foreach (int note in Chords[c])
                    for (int voice = 0; voice < 2; voice++)
                        AddPadVoice(d, start, chordLength, Note(note) * (voice == 0 ? 0.997f : 1.004f), 0.22f);
            }
            return ToClip("Music_Pad", d, 0.7f);
        }

        static void AddPadVoice(float[] d, float start, float length, float frequency, float level)
        {
            var osc = new Osc();
            var lp = new LowPass();
            int s0 = (int)(start * SampleRate);
            int n = (int)((length + 0.6f) * SampleRate);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float env = Ahr(t, 0.6f, length - 0.6f, 0.6f);
                float cutoff = 500f + 350f * Mathf.Sin(t * 0.7f);
                int idx = (s0 + i) % d.Length; // wrap the release onto the loop start
                d[idx] += lp.Process(Saw(osc.Step(frequency)), cutoff) * env * level;
            }
        }

        static AudioClip BuildBass()
        {
            var d = Buffer(Length);
            float eighth = Beat * 0.5f;
            int steps = Bars * 8;
            for (int s = 0; s < steps; s++)
            {
                int chord = s / 16;
                float f = Note(Roots[chord]) * (s % 8 == 6 ? 2f : 1f); // octave jump for movement
                float level = s % 2 == 0 ? 0.9f : 0.55f;
                AddPluck(d, s * eighth, 0.12f, f, level, p => Square(p, 0.4f), 420f);
                AddPluck(d, s * eighth, 0.12f, f * 0.5f, level * 0.6f, p => Sine(p));
            }
            return ToClip("Music_Bass", d, 0.65f);
        }

        static AudioClip BuildDrums()
        {
            var d = Buffer(Length);
            float sixteenth = Beat * 0.25f;
            int steps = Bars * 16;
            for (int s = 0; s < steps; s++)
            {
                float t = s * sixteenth;
                int inBar = s % 16;
                if (inBar == 0 || inBar == 8 || inBar == 11) AddThump(d, t, 0.18f, 150f, 42f, 1f); // kick
                if (inBar == 4 || inBar == 12)
                {
                    AddNoise(d, t, 0.002f, 0.12f, 6000f, 1800f, 0.55f); // snare
                    AddThump(d, t, 0.06f, 260f, 160f, 0.35f);
                }
                if (s % 2 == 0) AddHat(d, t, inBar % 4 == 2 ? 0.22f : 0.12f);
            }
            // Short tom fill at the end of the loop.
            for (int i = 0; i < 4; i++) AddThump(d, Length - Beat + i * sixteenth, 0.12f, 220f - i * 35f, 90f - i * 10f, 0.6f);
            return ToClip("Music_Drums", d, 0.7f);
        }

        /// <summary>Hi-hat: high-passed noise (noise minus its low-passed copy).</summary>
        static void AddHat(float[] d, float start, float level)
        {
            var lp = new LowPass();
            int s0 = (int)(start * SampleRate);
            int n = Mathf.Min(d.Length - s0, (int)(0.05f * SampleRate));
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float x = Noise();
                d[s0 + i] += (x - lp.Process(x, 6000f)) * Env(t, 0.001f, 0.03f) * level;
            }
        }
    }
}
