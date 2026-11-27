using System;
using UnityEngine;
using static DeadFrequency.View.Audio.SfxSynth;

namespace DeadFrequency.View.Audio
{
    public enum Sfx
    {
        Pistol, Shotgun, Axe, NailGun, Taser, Drone, Turret,
        Hit, Crit, ZombieDeath, ZombieGroan, PlayerHurt, Dash,
        XpPickup, LevelUp, ItemPickup, ItemDrop, Deliver, Rejected,
        OrderComplete, OrderFailed, NewOrder, SignalSent, EvacCalled,
        Downed, Revived, CountdownBeep, CountdownGo, Victory, Defeat, Click, Helicopter,
        Count,
    }

    /// <summary>
    /// Builds every <see cref="Sfx"/> clip once. Swapping in recorded audio later only means returning a
    /// loaded AudioClip from <see cref="Get"/> instead of a synthesized one.
    /// </summary>
    public static class SfxBank
    {
        static AudioClip[] s_Clips;
        static AudioClip[] s_Groans;

        public static AudioClip Get(Sfx sfx)
        {
            EnsureBuilt();
            if (sfx == Sfx.ZombieGroan) return s_Groans[UnityEngine.Random.Range(0, s_Groans.Length)];
            return s_Clips[(int)sfx];
        }

        public static void EnsureBuilt()
        {
            if (s_Clips != null) return;
            s_Clips = new AudioClip[(int)Sfx.Count];
            for (int i = 0; i < s_Clips.Length; i++) s_Clips[i] = Build((Sfx)i);
            s_Groans = new AudioClip[3];
            for (int i = 0; i < s_Groans.Length; i++) s_Groans[i] = Groan(i);
        }

        static AudioClip Build(Sfx sfx)
        {
            float[] d;
            switch (sfx)
            {
                case Sfx.Pistol:
                    d = Buffer(0.25f);
                    AddNoise(d, 0f, 0.001f, 0.05f, 9000f, 1500f, 1f);
                    AddThump(d, 0f, 0.07f, 220f, 70f, 0.8f);
                    return ToClip("Pistol", d, 0.8f);
                case Sfx.Shotgun:
                    d = Buffer(0.5f);
                    AddNoise(d, 0f, 0.001f, 0.16f, 6000f, 500f, 1f);
                    AddThump(d, 0f, 0.14f, 160f, 45f, 1f);
                    AddNoise(d, 0.09f, 0.01f, 0.08f, 2500f, 800f, 0.25f); // pump rattle
                    return ToClip("Shotgun", d, 0.95f);
                case Sfx.Axe:
                    d = Buffer(0.3f);
                    AddNoise(d, 0f, 0.07f, 0.09f, 700f, 4000f, 1f);
                    return ToClip("Axe", d, 0.6f);
                case Sfx.NailGun:
                    d = Buffer(0.12f);
                    AddNoise(d, 0f, 0.001f, 0.02f, 9000f, 4000f, 0.8f);
                    AddTone(d, 0f, 0.05f, 1800f, 900f, 0.4f, p => Square(p));
                    return ToClip("NailGun", d, 0.55f);
                case Sfx.Taser:
                    d = Buffer(0.3f);
                    AddTone(d, 0f, 0.28f, 95f, 70f, 0.6f, p => Square(p, 0.3f), 0.002f, 3500f);
                    AddNoise(d, 0f, 0.002f, 0.18f, 8000f, 5000f, 0.6f);
                    return ToClip("Taser", d, 0.55f);
                case Sfx.Drone:
                    d = Buffer(0.12f);
                    AddTone(d, 0f, 0.08f, 1400f, 2200f, 0.5f, p => Tri(p));
                    return ToClip("Drone", d, 0.35f);
                case Sfx.Turret:
                    d = Buffer(0.2f);
                    AddNoise(d, 0f, 0.001f, 0.04f, 7000f, 2000f, 1f);
                    AddTone(d, 0f, 0.06f, 600f, 300f, 0.3f, p => Square(p));
                    return ToClip("Turret", d, 0.5f);
                case Sfx.Hit:
                    d = Buffer(0.12f);
                    AddThump(d, 0f, 0.05f, 180f, 70f, 1f);
                    AddNoise(d, 0f, 0.001f, 0.025f, 3000f, 800f, 0.4f);
                    return ToClip("Hit", d, 0.45f);
                case Sfx.Crit:
                    d = Buffer(0.18f);
                    AddThump(d, 0f, 0.06f, 220f, 80f, 1f);
                    AddPluck(d, 0f, 0.06f, 1760f, 0.4f, p => Square(p));
                    return ToClip("Crit", d, 0.55f);
                case Sfx.ZombieDeath:
                    d = Buffer(0.5f);
                    AddNoise(d, 0f, 0.005f, 0.12f, 1800f, 300f, 1f); // squelch
                    AddTone(d, 0f, 0.35f, 140f, 55f, 0.6f, p => Saw(p), 0.01f, 600f, 7f, 0.08f);
                    return ToClip("ZombieDeath", d, 0.6f);
                case Sfx.PlayerHurt:
                    d = Buffer(0.25f);
                    AddTone(d, 0f, 0.2f, 260f, 130f, 0.8f, p => Square(p), 0.002f, 2000f);
                    AddThump(d, 0f, 0.08f, 120f, 50f, 0.8f);
                    return ToClip("PlayerHurt", d, 0.7f);
                case Sfx.Dash:
                    d = Buffer(0.3f);
                    AddNoise(d, 0f, 0.04f, 0.12f, 500f, 3500f, 1f);
                    return ToClip("Dash", d, 0.45f);
                case Sfx.XpPickup:
                    d = Buffer(0.1f);
                    AddTone(d, 0f, 0.07f, 1100f, 1650f, 0.6f, p => Sine(p));
                    return ToClip("XpPickup", d, 0.3f);
                case Sfx.LevelUp:
                    d = Buffer(0.9f);
                    Arpeggio(d, new[] { 3, 7, 10, 15 }, 0.07f, 0.35f, p => Square(p, 0.25f));
                    return ToClip("LevelUp", d, 0.6f);
                case Sfx.ItemPickup:
                    d = Buffer(0.2f);
                    AddPluck(d, 0f, 0.06f, Note(3), 0.6f, p => Tri(p));
                    AddPluck(d, 0.06f, 0.08f, Note(10), 0.6f, p => Tri(p));
                    return ToClip("ItemPickup", d, 0.5f);
                case Sfx.ItemDrop:
                    d = Buffer(0.2f);
                    AddPluck(d, 0f, 0.06f, Note(5), 0.6f, p => Tri(p));
                    AddThump(d, 0.04f, 0.06f, 150f, 60f, 0.6f);
                    return ToClip("ItemDrop", d, 0.45f);
                case Sfx.Deliver:
                    d = Buffer(0.6f);
                    AddPluck(d, 0f, 0.2f, Note(15), 0.6f, p => Sine(p));
                    AddPluck(d, 0.08f, 0.3f, Note(22), 0.5f, p => Sine(p));
                    return ToClip("Deliver", d, 0.55f);
                case Sfx.Rejected:
                    d = Buffer(0.3f);
                    AddTone(d, 0f, 0.11f, 140f, 140f, 0.6f, p => Square(p), 0.002f, 1800f);
                    AddTone(d, 0.14f, 0.12f, 110f, 110f, 0.6f, p => Square(p), 0.002f, 1800f);
                    return ToClip("Rejected", d, 0.5f);
                case Sfx.OrderComplete:
                    d = Buffer(1.3f);
                    Arpeggio(d, new[] { 3, 7, 10, 15, 19, 22 }, 0.08f, 0.5f, p => Tri(p));
                    AddPluck(d, 0.5f, 0.6f, Note(27), 0.25f, p => Sine(p));
                    return ToClip("OrderComplete", d, 0.65f);
                case Sfx.OrderFailed:
                    d = Buffer(1.4f);
                    AddTone(d, 0f, 1.3f, 73f, 65f, 1f, p => Saw(p), 0.25f, 500f, 4f, 0.02f); // horn
                    AddTone(d, 0f, 1.3f, 110f, 98f, 0.6f, p => Saw(p), 0.25f, 600f, 4.5f, 0.02f);
                    return ToClip("OrderFailed", d, 0.75f);
                case Sfx.NewOrder:
                    d = Buffer(0.45f);
                    AddTone(d, 0f, 0.09f, 1250f, 1250f, 0.5f, p => Sine(p));
                    AddTone(d, 0.15f, 0.09f, 1250f, 1250f, 0.5f, p => Sine(p));
                    AddNoise(d, 0f, 0.01f, 0.35f, 4000f, 3000f, 0.06f); // radio hiss
                    return ToClip("NewOrder", d, 0.45f);
                case Sfx.SignalSent:
                    d = Buffer(1.1f);
                    float[] morse = { 0f, 0.1f, 0.2f, 0.42f, 0.64f, 0.86f };
                    float[] lengths = { 0.06f, 0.06f, 0.06f, 0.18f, 0.18f, 0.06f };
                    for (int i = 0; i < morse.Length; i++) AddTone(d, morse[i], lengths[i], 880f, 880f, 0.6f, p => Sine(p), 0.004f);
                    AddNoise(d, 0f, 0.02f, 0.9f, 5000f, 3500f, 0.06f);
                    return ToClip("SignalSent", d, 0.55f);
                case Sfx.EvacCalled:
                    d = Buffer(2.2f);
                    for (int i = 0; i < 2; i++)
                    {
                        AddTone(d, i * 1.05f, 0.5f, 500f, 900f, 0.6f, p => Saw(p), 0.02f, 2500f);
                        AddTone(d, i * 1.05f + 0.5f, 0.5f, 900f, 500f, 0.6f, p => Saw(p), 0.005f, 2500f);
                    }
                    return ToClip("EvacCalled", d, 0.5f);
                case Sfx.Downed:
                    d = Buffer(1f);
                    AddTone(d, 0f, 0.9f, 330f, 110f, 0.7f, p => Tri(p), 0.01f, 2500f, 6f, 0.03f);
                    return ToClip("Downed", d, 0.6f);
                case Sfx.Revived:
                    d = Buffer(0.8f);
                    Arpeggio(d, new[] { 0, 4, 7, 12 }, 0.08f, 0.3f, p => Sine(p));
                    return ToClip("Revived", d, 0.55f);
                case Sfx.CountdownBeep:
                    d = Buffer(0.25f);
                    AddTone(d, 0f, 0.14f, 660f, 660f, 0.7f, p => Square(p, 0.5f), 0.003f, 3000f);
                    return ToClip("CountdownBeep", d, 0.45f);
                case Sfx.CountdownGo:
                    d = Buffer(0.6f);
                    AddTone(d, 0f, 0.45f, 1320f, 1320f, 0.6f, p => Square(p, 0.5f), 0.003f, 3500f);
                    AddTone(d, 0f, 0.45f, 660f, 660f, 0.4f, p => Square(p, 0.5f), 0.003f, 3000f);
                    return ToClip("CountdownGo", d, 0.5f);
                case Sfx.Victory:
                    d = Buffer(2.4f);
                    int[] win = { -9, -5, -2, 3 };
                    for (int i = 0; i < win.Length; i++) AddPluck(d, i * 0.16f, 0.5f, Note(win[i]), 0.6f, p => Saw(p), 2500f);
                    foreach (int n in new[] { 3, 7, 10, 15 }) AddPluck(d, 0.7f, 1.2f, Note(n), 0.35f, p => Saw(p), 2200f);
                    return ToClip("Victory", d, 0.7f);
                case Sfx.Defeat:
                    d = Buffer(2.6f);
                    int[] lose = { 3, 2, 0, -4 };
                    for (int i = 0; i < lose.Length; i++) AddTone(d, i * 0.45f, 0.55f, Note(lose[i] - 12), Note(lose[i] - 12) * 0.98f, 0.6f, p => Saw(p), 0.02f, 1200f);
                    AddTone(d, 1.8f, 0.8f, Note(-28), Note(-29), 0.5f, p => Saw(p), 0.05f, 500f);
                    return ToClip("Defeat", d, 0.7f);
                case Sfx.Click:
                    d = Buffer(0.05f);
                    AddPluck(d, 0f, 0.015f, 2400f, 0.6f, p => Square(p));
                    return ToClip("Click", d, 0.3f);
                case Sfx.Helicopter:
                    return HelicopterLoop();
                default:
                    d = Buffer(0.05f);
                    return ToClip(sfx.ToString(), d, 0f);
            }
        }

        static void Arpeggio(float[] d, int[] semitones, float step, float decay, Func<double, float> wave)
        {
            for (int i = 0; i < semitones.Length; i++) AddPluck(d, i * step, decay, Note(semitones[i]), 0.6f, wave);
        }

        static AudioClip Groan(int variant)
        {
            float length = 0.9f + variant * 0.2f;
            var d = Buffer(length + 0.1f);
            float f = 85f + variant * 18f;
            AddTone(d, 0f, length, f * 1.15f, f * 0.8f, 1f, p => Saw(p), 0.12f, 420f + variant * 60f, 5f + variant, 0.06f);
            AddNoise(d, 0f, 0.15f, length * 0.6f, 600f, 300f, 0.25f); // breath
            return ToClip("ZombieGroan" + variant, d, 0.55f);
        }

        /// <summary>A seamless 1 s loop: rotor thumps at 11 Hz over engine rumble.</summary>
        static AudioClip HelicopterLoop()
        {
            var d = Buffer(1f);
            const int beats = 11;
            for (int b = 0; b < beats; b++) AddNoise(d, b / (float)beats, 0.004f, 0.045f, 900f, 300f, 1f);
            var lp = new LowPass();
            var osc = new Osc();
            for (int i = 0; i < d.Length; i++) d[i] += lp.Process(Noise(), 250f) * 0.6f + Saw(osc.Step(44f)) * 0.12f;
            // Crossfade the tail into the head so the loop point is inaudible.
            int fade = SampleRate / 40;
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                d[i] = d[i] * k + d[d.Length - fade + i] * (1f - k);
            }
            Array.Resize(ref d, d.Length - fade);
            return ToClip("Helicopter", d, 0.6f);
        }
    }
}
