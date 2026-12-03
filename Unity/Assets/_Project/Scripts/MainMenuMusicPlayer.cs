using System;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Horse.Gameplay
{
    /// <summary>
    /// Generative seamless loop player for the Main Menu soundtrack.
    /// Uses two equal-power crossfading voices plus a quiet harmonic ghost layer
    /// so every loop cycle and every return to the Main Menu evolves freshly:
    /// - Shuffled non-repeating musical phrase entry points across the track
    /// - Variable phrase lengths clamped strictly before the trailing silence
    /// - Subtle key/mood variations (original key, dreamy -1/-2/+1 semitone shifts,
    ///   gentle stereo drift, and occasional sub-octave or delayed canon ghost layer)
    /// Zero per-frame allocations and zero DSP filter overhead (Galaxy A06 safe).
    /// </summary>
    internal sealed class MainMenuMusicPlayer : IDisposable
    {
        const float TargetVolume = 0.62f;
        const float MenuFadeInSeconds = 1.10f;
        const float MenuFadeOutSeconds = 0.65f;
        const float CrossfadeSeconds = 3.00f;
        const float KeyShiftCrossfadeSeconds = 2.80f;
        const float SafeTailMarginSeconds = 4.60f;
        const float MinSegmentSeconds = 17.5f;
        const float MaxSegmentSeconds = 31.0f;

        // Verified phrase anchor points in the trimmed 70.4s MainMenuTheme.wav
        static readonly float[] PhraseAnchors = { 0.0f, 10.0f, 20.0f, 38.0f, 46.0f };

        // Musical variation presets: (pitch, ghostMode: 0=off, 1=sub-octave, 2=canon)
        enum LoopFlavor
        {
            Original = 0,
            SubOctaveBed = 1,
            DreamMinusOne = 2,
            CanonEcho = 3,
            VelvetMinusTwo = 4,
            ShimmerPlusOne = 5
        }

        readonly AudioClip clip;
        readonly GameObject host;
        readonly AudioSource[] voices = new AudioSource[2];
        readonly AudioSource ghostVoice;
        readonly int[] phraseBag;

        int phraseBagCursor;
        int lastPhraseIndex = -1;
        int lastFlavor = -1;

        int activeVoice;
        float activePitch = 1f;
        float outgoingPitch = 1f;
        float activePanBase;
        float outgoingPanBase;
        float segmentElapsed;
        float segmentDuration;
        bool crossfading;
        bool keyShiftTransition;
        float crossfadeElapsed;
        float crossfadeLength = CrossfadeSeconds;

        // Subtle atmospheric ghost layer (sub-octave or delayed same-key canon)
        bool ghostActive;
        float ghostEnvelope;
        float ghostTargetGain;
        float ghostPan;

        bool menuActive;
        bool hasPlayedOnce;
        float masterFade;
        float awaySeconds;
        float driftClock;

        public MainMenuMusicPlayer(Transform parent, AudioClip menuClip)
        {
            clip = menuClip;
            phraseBag = new int[PhraseAnchors.Length];
            for (int i = 0; i < phraseBag.Length; i++) phraseBag[i] = i;
            ShuffleBag(phraseBag);

            if (!clip) return;

            host = new GameObject("MainMenuMusic");
            host.transform.SetParent(parent, false);

            for (int i = 0; i < 2; i++)
            {
                var src = host.AddComponent<AudioSource>();
                src.clip = clip;
                src.playOnAwake = false;
                src.loop = true;
                src.spatialBlend = 0f;
                src.priority = 64;
                src.volume = 0f;
                voices[i] = src;
            }

            ghostVoice = host.AddComponent<AudioSource>();
            ghostVoice.clip = clip;
            ghostVoice.playOnAwake = false;
            ghostVoice.loop = true;
            ghostVoice.spatialBlend = 0f;
            ghostVoice.priority = 96;
            ghostVoice.volume = 0f;
        }

        public void SetActive(bool active)
        {
            if (!clip) return;
            if (active == menuActive) return;
            menuActive = active;

            if (menuActive)
            {
                // First ever visit starts cleanly at the iconic opening (0.0s, original pitch).
                // Returning after leaving the menu starts a fresh phrase variation.
                bool startFresh = !hasPlayedOnce || awaySeconds > 0.45f || !voices[activeVoice].isPlaying;
                if (startFresh)
                {
                    StopAllVoices();
                    BeginInitialSegment(firstEver: !hasPlayedOnce);
                    hasPlayedOnce = true;
                }
                awaySeconds = 0f;
            }
        }

        public void Tick(float dt)
        {
            if (!clip || !host) return;
            float safeDt = Mathf.Clamp(dt, 0f, 0.1f);
            driftClock += safeDt;

            if (menuActive)
            {
                masterFade = Mathf.MoveTowards(masterFade, 1f, safeDt / MenuFadeInSeconds);
            }
            else
            {
                awaySeconds += safeDt;
                if (masterFade > 0f)
                {
                    masterFade = Mathf.MoveTowards(masterFade, 0f, safeDt / MenuFadeOutSeconds);
                    if (masterFade <= 0.0005f)
                    {
                        masterFade = 0f;
                        StopAllVoices();
                        return;
                    }
                }
                else
                {
                    return;
                }
            }

            if (!voices[activeVoice].isPlaying)
                BeginInitialSegment(firstEver: !hasPlayedOnce);

            float masterGain = SmoothStep01(masterFade) * TargetVolume;

            // Advance active phrase timer and trigger seamless evolving crossfade before tail silence
            segmentElapsed += safeDt;
            float playableLimit = Mathf.Max(6f, clip.length - SafeTailMarginSeconds);
            float currentPos = voices[activeVoice].time;
            bool nearClipEnd = currentPos >= playableLimit - CrossfadeSeconds;
            if (!crossfading && (segmentElapsed >= segmentDuration || nearClipEnd))
                StartNextLoopVariation();

            // Update main A/B voice volumes & gentle stereo breathing
            int incoming = activeVoice;
            int outgoing = 1 - activeVoice;
            float panDrift = Mathf.Sin(driftClock * 0.17f) * 0.08f;

            if (crossfading)
            {
                crossfadeElapsed += safeDt;
                float u = Mathf.Clamp01(crossfadeElapsed / Mathf.Max(0.1f, crossfadeLength));
                float outGain;
                float inGain;
                if (keyShiftTransition)
                {
                    // Staggered dreamy dissolve when changing musical key so resonances never clash
                    outGain = Mathf.Cos(Mathf.Clamp01(u / 0.85f) * Mathf.PI * 0.5f);
                    inGain = Mathf.Sin(Mathf.Clamp01((u - 0.30f) / 0.70f) * Mathf.PI * 0.5f);
                }
                else
                {
                    // Equal-power seamless crossfade in the same key
                    outGain = Mathf.Cos(u * Mathf.PI * 0.5f);
                    inGain = Mathf.Sin(u * Mathf.PI * 0.5f);
                }

                voices[outgoing].volume = masterGain * outGain;
                voices[incoming].volume = masterGain * inGain;
                voices[outgoing].panStereo = Mathf.Clamp(outgoingPanBase - panDrift, -0.35f, 0.35f);
                voices[incoming].panStereo = Mathf.Clamp(activePanBase + panDrift, -0.35f, 0.35f);

                if (u >= 1f)
                {
                    crossfading = false;
                    voices[outgoing].Stop();
                    voices[outgoing].volume = 0f;
                }
            }
            else
            {
                voices[incoming].volume = masterGain;
                voices[incoming].panStereo = Mathf.Clamp(activePanBase + panDrift, -0.35f, 0.35f);
                voices[outgoing].volume = 0f;
            }

            // Update optional quiet harmonic ghost layer (sub-octave drone or delayed canon)
            float ghostDesired = (ghostActive && !crossfading && menuActive) ? 1f : 0f;
            ghostEnvelope = Mathf.MoveTowards(ghostEnvelope, ghostDesired, safeDt / 2.6f);
            if (ghostEnvelope > 0.001f && ghostVoice.isPlaying)
            {
                float breath = 0.78f + 0.22f * Mathf.Sin(driftClock * 0.31f + 1.1f);
                ghostVoice.volume = masterGain * ghostTargetGain * SmoothStep01(ghostEnvelope) * breath;
                ghostVoice.panStereo = Mathf.Clamp(ghostPan - panDrift * 1.4f, -0.40f, 0.40f);
                if (ghostVoice.time >= playableLimit)
                    ghostVoice.time = PickSafeAnchorTime(0);
            }
            else
            {
                ghostVoice.volume = 0f;
                if (!ghostActive && ghostVoice.isPlaying)
                    ghostVoice.Stop();
            }
        }

        void BeginInitialSegment(bool firstEver)
        {
            int phraseIdx = firstEver ? 0 : PickNextPhraseIndex();
            LoopFlavor flavor = firstEver ? LoopFlavor.Original : PickNextFlavor();
            float startTime = PickSafeAnchorTime(phraseIdx);
            float pitch = PitchForFlavor(flavor);

            activeVoice = 0;
            activePitch = pitch;
            outgoingPitch = pitch;
            activePanBase = firstEver ? 0f : Random.Range(-0.08f, 0.08f);
            segmentElapsed = 0f;
            segmentDuration = ComputeSegmentDuration(startTime, pitch);
            crossfading = false;

            var src = voices[activeVoice];
            src.pitch = pitch;
            src.time = startTime;
            src.panStereo = activePanBase;
            src.volume = 0f;
            src.Play();

            ConfigureGhostLayer(flavor, startTime, pitch);
        }

        void StartNextLoopVariation()
        {
            int nextPhrase = PickNextPhraseIndex();
            LoopFlavor nextFlavor = PickNextFlavor();
            float startTime = PickSafeAnchorTime(nextPhrase);
            float nextPitch = PitchForFlavor(nextFlavor);

            outgoingPitch = activePitch;
            outgoingPanBase = activePanBase;
            activeVoice = 1 - activeVoice;
            activePitch = nextPitch;
            activePanBase = Random.Range(-0.10f, 0.10f);

            keyShiftTransition = !Mathf.Approximately(outgoingPitch, activePitch);
            crossfadeLength = keyShiftTransition ? KeyShiftCrossfadeSeconds : CrossfadeSeconds;
            crossfadeElapsed = 0f;
            crossfading = true;
            segmentElapsed = 0f;
            segmentDuration = ComputeSegmentDuration(startTime, activePitch);

            var incoming = voices[activeVoice];
            incoming.Stop();
            incoming.pitch = activePitch;
            incoming.time = startTime;
            incoming.panStereo = activePanBase;
            incoming.volume = 0f;
            incoming.Play();

            ConfigureGhostLayer(nextFlavor, startTime, activePitch);
        }

        void ConfigureGhostLayer(LoopFlavor flavor, float mainStart, float mainPitch)
        {
            if (flavor == LoopFlavor.SubOctaveBed)
            {
                ghostActive = true;
                ghostTargetGain = 0.22f;
                ghostPan = Random.value < 0.5f ? -0.26f : 0.26f;
                ghostVoice.pitch = mainPitch * 0.5f; // Exact lower octave: always harmonically consonant
                ghostVoice.time = PickSafeAnchorTime((lastPhraseIndex + 2) % PhraseAnchors.Length);
                if (!ghostVoice.isPlaying) ghostVoice.Play();
            }
            else if (flavor == LoopFlavor.CanonEcho)
            {
                ghostActive = true;
                ghostTargetGain = 0.20f;
                ghostPan = Random.value < 0.5f ? -0.30f : 0.30f;
                ghostVoice.pitch = mainPitch; // Exact same key, offset phrase canon
                float playable = Mathf.Max(12f, clip.length - SafeTailMarginSeconds);
                ghostVoice.time = Mathf.Repeat(mainStart + 10.0f, playable - 6.0f);
                if (!ghostVoice.isPlaying) ghostVoice.Play();
            }
            else
            {
                ghostActive = false;
            }
        }

        int PickNextPhraseIndex()
        {
            if (phraseBagCursor >= phraseBag.Length)
            {
                ShuffleBag(phraseBag);
                if (phraseBag.Length > 1 && phraseBag[0] == lastPhraseIndex)
                {
                    int tmp = phraseBag[0];
                    phraseBag[0] = phraseBag[phraseBag.Length - 1];
                    phraseBag[phraseBag.Length - 1] = tmp;
                }
                phraseBagCursor = 0;
            }

            int idx = phraseBag[phraseBagCursor++];
            lastPhraseIndex = idx;
            return idx;
        }

        LoopFlavor PickNextFlavor()
        {
            // Weighted toward original-key evolving textures (Original / SubOctave / Canon) + occasional tasteful key shifts
            LoopFlavor[] pool =
            {
                LoopFlavor.Original,
                LoopFlavor.SubOctaveBed,
                LoopFlavor.CanonEcho,
                LoopFlavor.DreamMinusOne,
                LoopFlavor.VelvetMinusTwo,
                LoopFlavor.ShimmerPlusOne
            };
            int pick = Random.Range(0, pool.Length);
            if (pick == lastFlavor) pick = (pick + 1 + Random.Range(0, pool.Length - 1)) % pool.Length;
            lastFlavor = pick;
            return pool[pick];
        }

        float PickSafeAnchorTime(int phraseIdx)
        {
            float playableLimit = Mathf.Max(8f, clip.length - SafeTailMarginSeconds - 8f);
            float anchor = PhraseAnchors[Mathf.Clamp(phraseIdx, 0, PhraseAnchors.Length - 1)];
            // Tiny micro-offset only on non-zero anchors stays inside natural bell sustain
            return Mathf.Clamp(anchor, 0f, playableLimit);
        }

        float ComputeSegmentDuration(float startTime, float pitch)
        {
            float playableLimit = Mathf.Max(8f, clip.length - SafeTailMarginSeconds);
            float availableClipTime = Mathf.Max(6f, playableLimit - startTime - CrossfadeSeconds);
            float maxWallSeconds = availableClipTime / Mathf.Max(0.5f, pitch);
            float desired = Random.Range(MinSegmentSeconds, MaxSegmentSeconds);
            return Mathf.Clamp(desired, Mathf.Min(10f, maxWallSeconds), maxWallSeconds);
        }

        static float PitchForFlavor(LoopFlavor flavor) => flavor switch
        {
            LoopFlavor.DreamMinusOne => 0.9438743f,  // -1 semitone
            LoopFlavor.VelvetMinusTwo => 0.8908987f, // -2 semitones
            LoopFlavor.ShimmerPlusOne => 1.0594631f, // +1 semitone
            _ => 1.0f
        };

        static void ShuffleBag(int[] arr)
        {
            for (int i = arr.Length - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                int tmp = arr[i];
                arr[i] = arr[j];
                arr[j] = tmp;
            }
        }

        static float SmoothStep01(float x)
        {
            float c = Mathf.Clamp01(x);
            return c * c * (3f - 2f * c);
        }

        void StopAllVoices()
        {
            crossfading = false;
            ghostActive = false;
            ghostEnvelope = 0f;
            for (int i = 0; i < voices.Length; i++)
            {
                if (!voices[i]) continue;
                voices[i].Stop();
                voices[i].volume = 0f;
            }
            if (ghostVoice)
            {
                ghostVoice.Stop();
                ghostVoice.volume = 0f;
            }
        }

        public void Dispose()
        {
            StopAllVoices();
            if (host) Object.Destroy(host);
        }
    }
}
