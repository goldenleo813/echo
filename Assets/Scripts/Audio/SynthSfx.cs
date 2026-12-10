using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Echo
{
    // Placeholder sounds synthesized at startup: no audio files, nothing to download.
    [AutoStaticsCleanup]
    public static partial class SynthSfx
    {
        const int Rate = 44100;

        public static AudioClip Build(string name, float seconds, Func<float, float, float> sample)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                data[i] = sample(t, t / seconds) * Envelope(i, n);
            }
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // 5 ms fade at both ends so no clip clicks.
        static float Envelope(int i, int n)
        {
            int fade = Rate / 200;
            if (i < fade) return (float)i / fade;
            if (i > n - fade) return (float)(n - i) / fade;
            return 1f;
        }

        static float Sine(float hz, float t) => Mathf.Sin(2f * Mathf.PI * hz * t);
        static float Square(float hz, float t) => Mathf.Sign(Sine(hz, t)) * 0.5f;
        static float Decay(float k, float u) => Mathf.Exp(-k * u);

        static uint noiseState = 22222;
        static float Noise()
        {
            noiseState ^= noiseState << 13; noiseState ^= noiseState >> 17; noiseState ^= noiseState << 5;
            return (noiseState / (float)uint.MaxValue) * 2f - 1f;
        }

        // Pitch sweeps integrate phase so the sweep is smooth.
        static AudioClip Sweep(string name, float seconds, float fromHz, float toHz, float decay, float gain, bool square = false)
        {
            float phase = 0f;
            return Build(name, seconds, (t, u) =>
            {
                float hz = Mathf.Lerp(fromHz, toHz, u);
                phase += 2f * Mathf.PI * hz / Rate;
                float s = square ? Mathf.Sign(Mathf.Sin(phase)) * 0.5f : Mathf.Sin(phase);
                return s * Decay(decay, u) * gain;
            });
        }

        // A footstep: a thump of filtered noise. Metal adds a ringing clank; carpet is barely there.
        public static AudioClip Step(string name, float lowpass, float ring, float ringHz, float gain)
        {
            float lp = 0f;
            return Build(name, 0.16f, (t, u) =>
            {
                lp += (Noise() - lp) * lowpass;
                float thump = lp * Decay(26f, u) * 2.2f + Sine(70f, t) * Decay(30f, u) * 0.5f;
                float clank = (Sine(ringHz, t) + Sine(ringHz * 2.76f, t) * 0.5f) * Decay(14f, u) * ring;
                return (thump + clank) * gain;
            });
        }

        public static AudioClip Clap()
        {
            float lp = 0f;
            return Build("clap", 0.45f, (t, u) =>
            {
                lp += (Noise() - lp) * 0.5f;
                float burst = Noise() * Decay(60f, u) + lp * Decay(9f, u) * 0.35f;   // the crack and the room tail
                return burst * 0.75f;
            });
        }

        public static AudioClip Clink() => Build("clink", 0.3f, (t, u) =>
            (Sine(2350f, t) * 0.5f + Sine(3710f, t) * 0.3f + Noise() * Decay(80f, u) * 0.6f) * Decay(12f, u) * 0.6f);

        public static AudioClip Thrum() => Build("thrum", 0.4f, (t, u) =>
            (Sine(48f, t) + Square(96f, t) * 0.35f) * Mathf.Sin(Mathf.PI * u) * 0.35f);

        // A door: a rising wooden creak, and a dull thud as it shuts.
        public static AudioClip Creak()
        {
            float phase = 0f;
            return Build("creak", 0.55f, (t, u) =>
            {
                phase += 2f * Mathf.PI * (140f + 220f * u + Mathf.Sin(t * 37f) * 30f) / Rate;
                float grain = Mathf.Max(0f, Mathf.Sin(t * 2f * Mathf.PI * 55f));
                return (Mathf.Sin(phase) * 0.6f + Noise() * 0.25f) * grain * Mathf.Sin(Mathf.PI * u) * 0.32f;
            });
        }

        public static AudioClip Thud() => Build("thud", 0.35f, (t, u) =>
            (Sine(Mathf.Lerp(110f, 55f, u), t) * 0.8f + Noise() * Decay(40f, u) * 0.5f) * Decay(9f, u) * 0.55f);

        // A steam vent: filtered noise that swells and fades over the length of one burst.
        public static AudioClip Hiss(float seconds)
        {
            float lp = 0f, hp = 0f, prev = 0f;
            return Build("hiss", seconds, (t, u) =>
            {
                float n = Noise();
                hp = 0.9f * (hp + n - prev); prev = n;
                lp += (hp - lp) * 0.55f;
                float swell = Mathf.Sin(Mathf.PI * u);
                return lp * Mathf.Sqrt(swell) * (0.85f + 0.15f * Mathf.Sin(t * 23f)) * 0.5f;
            });
        }

        public static AudioClip Beep(string name, float hz) => Build(name, 0.35f, (t, u) => (Sine(hz, t) + Sine(hz * 1.5f, t) * 0.25f) * Decay(10f, u) * 0.18f);

        public static AudioClip Huh() => Sweep("huh", 0.32f, 330f, 520f, 2.5f, 0.32f, square: true);

        public static AudioClip Alarm()
        {
            return Build("alarm", 0.55f, (t, u) => (Square(880f, t) * 0.6f + Square(1320f, t) * 0.3f) * (u < 0.45f ? 1f : Mathf.Max(0f, 1f - (u - 0.45f) * 4f)) * 0.32f);
        }

        public static AudioClip Caught()
        {
            float lp = 0f, phase = 0f;
            return Build("caught", 1.1f, (t, u) =>
            {
                lp += (Noise() - lp) * 0.05f;
                phase += 2f * Mathf.PI * Mathf.Lerp(180f, 40f, u) / Rate;
                return (lp * 1.6f + Mathf.Sin(phase) * 0.7f + Square(110f, t) * 0.15f * Decay(2f, u)) * Decay(2.6f, u) * 0.7f;
            });
        }

        public static AudioClip Arpeggio(string name, float[] notes, float noteLen, float gain)
        {
            float total = noteLen * notes.Length + 0.35f;
            return Build(name, total, (t, u) =>
            {
                float s = 0f;
                for (int i = 0; i < notes.Length; i++)
                {
                    float start = i * noteLen * 0.85f;
                    if (t < start) continue;
                    float lt = t - start;
                    s += (Sine(notes[i], t) * 0.7f + Square(notes[i] * 0.5f, t) * 0.2f) * Mathf.Exp(-lt * 5f);
                }
                return s * gain;
            });
        }

        public static AudioClip Click() { return Build("click", 0.025f, (t, u) => Noise() * Decay(8f, u) * 0.5f); }

        // Looping bed: an empty building at night. Air handling, a far-off hum, nothing else.
        public static AudioClip AmbientBed()
        {
            float brown = 0f, lp = 0f;
            const float len = 8f;
            return Build("ambient", len, (t, u) =>
            {
                brown = Mathf.Clamp(brown + Noise() * 0.015f, -1f, 1f);
                lp += (brown - lp) * 0.03f;
                float swell = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * u);
                float hum = (Sine(50f, t) * 0.6f + Sine(100f, t) * 0.25f + Sine(150f, t) * 0.08f) * 0.08f;
                return lp * 0.32f * swell + hum;
            });
        }
    }
}
