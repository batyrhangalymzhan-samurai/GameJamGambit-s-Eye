using System;
using UnityEngine;

namespace Horse.Gameplay
{
    /// <summary>
    /// Procedural placeholder SFX clips (click, stone thud, crystalline chime, bluff shimmer,
    /// courage arpeggio, mimic bite crunch, mimic phase swell) with zero-latency attack
    /// for frame-exact contact synchronization. Easily swappable for final studio WAVs later.
    /// </summary>
    internal sealed class RideAudioSynth : IDisposable
    {
        const int SampleRate = 22050;

        public readonly AudioClip TapClick;
        public readonly AudioClip LandThud;
        public readonly AudioClip MarkChime;
        public readonly AudioClip BluffChime;
        public readonly AudioClip CourageChord;
        public readonly AudioClip MimicBite;
        public readonly AudioClip MimicEnter;

        public RideAudioSynth(float baseChimeHz)
        {
            float hz = Mathf.Clamp(baseChimeHz, 330f, 1046f);
            TapClick = BuildTapClick();
            LandThud = BuildLandThud();
            MarkChime = BuildMarkChime(hz);
            BluffChime = BuildBluffChime(hz);
            CourageChord = BuildCourageChord(hz);
            MimicBite = BuildMimicBite();
            MimicEnter = BuildMimicEnter();
        }

        // Short crisp wooden/ivory click (~28 ms, instant 1 ms attack) synced to tap/takeoff
        static AudioClip BuildTapClick()
        {
            const float seconds = 0.028f;
            int n = (int)(SampleRate * seconds);
            var data = new float[n];
            float p1 = 0f, p2 = 0f;
            uint noise = 0x12345678u;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float freq1 = Mathf.Lerp(1480f, 520f, t);
                float freq2 = Mathf.Lerp(3200f, 1200f, t);
                p1 += 2f * Mathf.PI * freq1 / SampleRate;
                p2 += 2f * Mathf.PI * freq2 / SampleRate;
                float env = Mathf.Clamp01(i / 18f) * Mathf.Exp(-t * 6.5f);
                float nSample = NextNoise(ref noise) * Mathf.Exp(-t * 14f) * 0.25f;
                data[i] = (Mathf.Sin(p1) * 0.62f + Mathf.Sin(p2) * 0.22f + nSample) * env * 0.72f;
            }
            return MakeClip("Placeholder_TapClick", data);
        }

        // Tactile stone/chess-piece knock (~72 ms, instant 1.5 ms attack) synced to landing contact
        static AudioClip BuildLandThud()
        {
            const float seconds = 0.072f;
            int n = (int)(SampleRate * seconds);
            var data = new float[n];
            float pLow = 0f, pTap = 0f;
            uint noise = 0x9E3779B9u;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float fLow = Mathf.Lerp(175f, 64f, Mathf.Sqrt(t));
                float fTap = Mathf.Lerp(980f, 340f, t);
                pLow += 2f * Mathf.PI * fLow / SampleRate;
                pTap += 2f * Mathf.PI * fTap / SampleRate;
                float envLow = Mathf.Clamp01(i / 24f) * Mathf.Exp(-t * 5.2f);
                float envTap = Mathf.Clamp01(i / 14f) * Mathf.Exp(-t * 13.5f);
                float grit = NextNoise(ref noise) * envTap * 0.22f;
                data[i] = (Mathf.Sin(pLow) * 0.72f * envLow + Mathf.Sin(pTap) * 0.34f * envTap + grit) * 0.85f;
            }
            return MakeClip("Placeholder_LandThud", data);
        }

        // Bright crystalline bell/marimba chime (~230 ms, pitch-shifted up by +2 semitones per consecutive FOOLED)
        static AudioClip BuildMarkChime(float f0)
        {
            const float seconds = 0.23f;
            int n = (int)(SampleRate * seconds);
            var data = new float[n];
            float p1 = 0f, p2 = 0f, p3 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                p1 += 2f * Mathf.PI * f0 / SampleRate;
                p2 += 2f * Mathf.PI * (f0 * 2.0f) / SampleRate;
                p3 += 2f * Mathf.PI * (f0 * 3.01f) / SampleRate;
                float atk = Mathf.Clamp01(i / 28f);
                float e1 = atk * Mathf.Exp(-t * 4.4f);
                float e2 = atk * Mathf.Exp(-t * 7.2f);
                float e3 = atk * Mathf.Exp(-t * 11.5f);
                data[i] = (Mathf.Sin(p1) * 0.62f * e1 + Mathf.Sin(p2) * 0.28f * e2 + Mathf.Sin(p3) * 0.14f * e3) * 0.78f;
            }
            return MakeClip("Placeholder_MarkChime", data);
        }

        // Sparkling fifth-interval double chime (~290 ms) for BLUFF
        static AudioClip BuildBluffChime(float f0)
        {
            const float seconds = 0.29f;
            int n = (int)(SampleRate * seconds);
            var data = new float[n];
            float f1 = f0 * 1.12246f; // +2 st
            float f2 = f1 * 1.49831f; // +7 st (perfect fifth)
            int secondStart = (int)(SampleRate * 0.045f);
            for (int i = 0; i < n; i++)
            {
                float s = 0f;
                float t1 = (float)i / n;
                float e1 = Mathf.Clamp01(i / 24f) * Mathf.Exp(-t1 * 5.0f);
                s += (Mathf.Sin(2f * Mathf.PI * f1 * i / SampleRate) * 0.55f +
                      Mathf.Sin(4f * Mathf.PI * f1 * i / SampleRate) * 0.22f) * e1;
                if (i >= secondStart)
                {
                    int j = i - secondStart;
                    float t2 = (float)j / (n - secondStart);
                    float e2 = Mathf.Clamp01(j / 24f) * Mathf.Exp(-t2 * 4.2f);
                    s += (Mathf.Sin(2f * Mathf.PI * f2 * j / SampleRate) * 0.60f +
                          Mathf.Sin(4f * Mathf.PI * f2 * j / SampleRate) * 0.24f) * e2;
                }
                data[i] = Mathf.Clamp(s * 0.68f, -0.95f, 0.95f);
            }
            return MakeClip("Placeholder_BluffChime", data);
        }

        // Triumphant 3-note ascending shimmer chord (~380 ms) for COURAGE activation
        static AudioClip BuildCourageChord(float f0)
        {
            const float seconds = 0.38f;
            int n = (int)(SampleRate * seconds);
            var data = new float[n];
            float[] notes = { f0, f0 * 1.25992f, f0 * 1.49831f, f0 * 2.0f }; // Major triad + octave
            int[] offsets = { 0, (int)(SampleRate * 0.045f), (int)(SampleRate * 0.09f), (int)(SampleRate * 0.135f) };
            for (int i = 0; i < n; i++)
            {
                float s = 0f;
                for (int k = 0; k < notes.Length; k++)
                {
                    if (i < offsets[k]) continue;
                    int j = i - offsets[k];
                    float t = (float)j / Mathf.Max(1, n - offsets[k]);
                    float env = Mathf.Clamp01(j / 26f) * Mathf.Exp(-t * 3.8f);
                    float phase = 2f * Mathf.PI * notes[k] * j / SampleRate;
                    s += (Mathf.Sin(phase) * 0.72f + Mathf.Sin(phase * 2f) * 0.22f) * env * 0.34f;
                }
                data[i] = Mathf.Clamp(s, -0.95f, 0.95f);
            }
            return MakeClip("Placeholder_CourageChord", data);
        }

        // Punchy low jaw snap + crunch (~200 ms) synced to Mimic bite impact
        static AudioClip BuildMimicBite()
        {
            const float seconds = 0.20f;
            int n = (int)(SampleRate * seconds);
            var data = new float[n];
            float p1 = 0f, p2 = 0f;
            uint noise = 0x517CC1B7u;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float f1 = Mathf.Lerp(210f, 52f, Mathf.Pow(t, 0.65f));
                float f2 = Mathf.Lerp(315f, 74f, Mathf.Pow(t, 0.75f));
                p1 += 2f * Mathf.PI * f1 / SampleRate;
                p2 += 2f * Mathf.PI * f2 / SampleRate;
                float atk = Mathf.Clamp01(i / 18f);
                float body = (Mathf.Sin(p1) * 0.58f + Mathf.Sin(p2) * 0.32f) * atk * Mathf.Exp(-t * 4.6f);
                float snap = NextNoise(ref noise) * atk * Mathf.Exp(-t * 11.5f) * 0.45f;
                // Second crunch spike ~48 ms in as jaws clamp shut
                float clampDist = Mathf.Abs(t - 0.24f);
                float clamp = Mathf.Exp(-clampDist * clampDist * 260f) * NextNoise(ref noise) * 0.42f;
                data[i] = Mathf.Clamp((body + snap + clamp) * 0.90f, -0.95f, 0.95f);
            }
            return MakeClip("Placeholder_MimicBite", data);
        }

        static AudioClip BuildMimicEnter()
        {
            const float seconds = 0.26f;
            int n = (int)(SampleRate * seconds);
            var data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float freq = Mathf.Lerp(112f, 68f, t);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = Mathf.Clamp01(t / 0.08f) * (1f - t) * (1f - t);
                float tone = Mathf.Sin(phase) * 0.72f + Mathf.Sin(phase * 0.5f) * 0.28f;
                data[i] = tone * env * 0.55f;
            }
            return MakeClip("Placeholder_MimicEnter", data);
        }

        static float NextNoise(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state & 0xFFFFu) / 32767.5f - 1f;
        }

        static AudioClip MakeClip(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void Dispose()
        {
            DestroyClip(TapClick);
            DestroyClip(LandThud);
            DestroyClip(MarkChime);
            DestroyClip(BluffChime);
            DestroyClip(CourageChord);
            DestroyClip(MimicBite);
            DestroyClip(MimicEnter);
        }

        static void DestroyClip(AudioClip clip)
        {
            if (clip) UnityEngine.Object.Destroy(clip);
        }
    }
}
