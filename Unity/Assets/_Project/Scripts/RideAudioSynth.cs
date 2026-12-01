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
        public readonly AudioClip UiClick;
        public readonly AudioClip StarChime1;
        public readonly AudioClip StarChime2;
        public readonly AudioClip StarChime3;
        public readonly AudioClip LevelFailTone;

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
            UiClick = BuildUiClick();
            StarChime1 = BuildStarChime(523.25f, withSparkle: false); // C5
            StarChime2 = BuildStarChime(659.25f, withSparkle: false); // E5
            StarChime3 = BuildStarChime(783.99f, withSparkle: true);  // G5 + C6 sparkle!
            LevelFailTone = BuildLevelFailTone();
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

        static AudioClip BuildUiClick()
        {
            const float seconds = 0.042f;
            int n = (int)(SampleRate * seconds);
            var data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float freq = Mathf.Lerp(920f, 640f, t);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = Mathf.Clamp01(i / 20f) * Mathf.Exp(-t * 7.5f);
                data[i] = Mathf.Sin(phase) * env * 0.45f;
            }
            return MakeClip("Placeholder_UiClick", data);
        }

        // Ascending crystalline bell chime for Level Complete star reveal (1 -> 2 -> 3)
        static AudioClip BuildStarChime(float f0, bool withSparkle)
        {
            float seconds = withSparkle ? 0.56f : 0.34f;
            int n = (int)(SampleRate * seconds);
            var data = new float[n];
            float fOct = f0 * 1.33484f; // +5 st (C6 over G5) for triumphant 3rd star shimmer
            int sparkleOffset = (int)(SampleRate * 0.055f);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float atk = Mathf.Clamp01(i / 28f);
                float env = atk * Mathf.Exp(-t * (withSparkle ? 3.4f : 4.6f));
                float ph = 2f * Mathf.PI * f0 * i / SampleRate;
                float s = (Mathf.Sin(ph) * 0.62f + Mathf.Sin(ph * 2f) * 0.25f + Mathf.Sin(ph * 3.01f) * 0.12f) * env;
                if (withSparkle && i >= sparkleOffset)
                {
                    int j = i - sparkleOffset;
                    float t2 = (float)j / Mathf.Max(1, n - sparkleOffset);
                    float e2 = Mathf.Clamp01(j / 24f) * Mathf.Exp(-t2 * 3.8f);
                    float ph2 = 2f * Mathf.PI * fOct * j / SampleRate;
                    s += (Mathf.Sin(ph2) * 0.55f + Mathf.Sin(ph2 * 2f) * 0.24f) * e2 * 0.72f;
                }
                data[i] = Mathf.Clamp(s * 0.72f, -0.95f, 0.95f);
            }
            return MakeClip($"Placeholder_StarChime_{(int)f0}", data);
        }

        // Gentle descending twilight fifth for Level Failed screen
        static AudioClip BuildLevelFailTone()
        {
            const float seconds = 0.44f;
            int n = (int)(SampleRate * seconds);
            var data = new float[n];
            int secondStart = (int)(SampleRate * 0.14f);
            for (int i = 0; i < n; i++)
            {
                float s = 0f;
                float t1 = (float)i / n;
                float e1 = Mathf.Clamp01(i / 40f) * Mathf.Exp(-t1 * 4.8f);
                s += Mathf.Sin(2f * Mathf.PI * 330f * i / SampleRate) * 0.48f * e1;
                if (i >= secondStart)
                {
                    int j = i - secondStart;
                    float t2 = (float)j / Mathf.Max(1, n - secondStart);
                    float e2 = Mathf.Clamp01(j / 45f) * Mathf.Exp(-t2 * 4.0f);
                    s += (Mathf.Sin(2f * Mathf.PI * 220f * j / SampleRate) * 0.58f +
                          Mathf.Sin(2f * Mathf.PI * 110f * j / SampleRate) * 0.22f) * e2;
                }
                data[i] = Mathf.Clamp(s * 0.65f, -0.95f, 0.95f);
            }
            return MakeClip("Placeholder_LevelFail", data);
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
            DestroyClip(UiClick);
            DestroyClip(StarChime1);
            DestroyClip(StarChime2);
            DestroyClip(StarChime3);
            DestroyClip(LevelFailTone);
        }

        static void DestroyClip(AudioClip clip)
        {
            if (clip) UnityEngine.Object.Destroy(clip);
        }
    }
}
