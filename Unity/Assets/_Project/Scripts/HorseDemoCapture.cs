#if UNITY_STANDALONE_OSX || UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using Horse.Core;
using UnityEngine;

namespace Horse.Gameplay
{
    /// <summary>
    /// Optional CLI-driven demo/capture driver (active ONLY when launched with --horse-capture=PATH).
    /// Produces exact 15s 30fps video frames + side-by-side tile preset comparison screenshots
    /// + Mimic and secondary Dungeon theme verification shots. Completely dormant during normal play.
    /// </summary>
    internal sealed class HorseDemoCapture : MonoBehaviour
    {
        const int VideoFps = 30;
        const int VideoFrames = 450; // Exact 15.0 seconds

        string outDir;
        string framesDir;
        HorseGame game;
        int recordedFrames;
        bool savedOverview, savedJellyAction, savedComparePair, savedHoneyAction, savedMimic;
        bool wasJumping;
        int framesSinceTouchdown = 999;
        int openMimicFrames;
        float nextMoveAt;

        Texture2D readbackTex;
        byte[] tgaBuffer;
        int cachedW, cachedH;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void BootstrapIfRequested()
        {
            string argDir = FindArg("--horse-capture=");
            if (string.IsNullOrEmpty(argDir)) return;
            var go = new GameObject("HorseDemoCapture");
            DontDestroyOnLoad(go);
            var runner = go.AddComponent<HorseDemoCapture>();
            runner.outDir = argDir;
        }

        static string FindArg(string prefix)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i].StartsWith(prefix, StringComparison.Ordinal))
                    return args[i].Substring(prefix.Length);
            }
            return null;
        }

        IEnumerator Start()
        {
            // Portrait 9:20 mobile capture resolution (720x1600 target; gracefully uses highest portrait size if display is smaller)
            int maxH = Display.main != null ? Display.main.systemHeight : 1600;
            int targetH = Mathf.Min(1600, Mathf.Max(800, ((maxH - 80) / 20) * 20));
            int targetW = (targetH * 9) / 20;
            targetW = (targetW / 2) * 2;
            targetH = (targetH / 2) * 2;
            Screen.SetResolution(targetW, targetH, FullScreenMode.Windowed);
            Application.runInBackground = true;
            Time.captureFramerate = VideoFps;

            Directory.CreateDirectory(outDir);
            framesDir = Path.Combine(outDir, "frames");
            Directory.CreateDirectory(framesDir);

            yield return null;
            yield return null;
            yield return null;

            game = FindFirstObjectByType<HorseGame>();
            if (!game)
            {
                Debug.LogError("[HorseDemoCapture] HorseGame not found!");
                Application.Quit(1);
                yield break;
            }

            Debug.Log($"[HorseDemoCapture] Started requested={targetW}x{targetH} actual={Screen.width}x{Screen.height} display={maxH} out={outDir}");
            game.SetTilePreset(0); // Default preset: "Желе (оба цвета)"
            nextMoveAt = 1.55f;

            // Record exact 15.0 seconds (450 frames @ 30fps)
            while (recordedFrames < VideoFrames)
            {
                float t = recordedFrames / (float)VideoFps;

                if (wasJumping && !game.IsJumping)
                    framesSinceTouchdown = 0;
                else
                    framesSinceTouchdown++;
                wasJumping = game.IsJumping;

                if (game.HasOpenMimic && !game.IsJumping)
                    openMimicFrames++;
                else
                    openMimicFrames = 0;

                // 1. Exact 1:1 side-by-side preset comparison mid-run on a clean sunlit board (live switch WITHOUT restart!)
                if (!savedComparePair && savedOverview && t >= 5.55f && !game.IsJumping && !game.IsInIntro && !game.IsSummary && framesSinceTouchdown >= 8)
                {
                    yield return CaptureEndOfFrameTga(Path.Combine(outDir, "03a-Compare-Preset1-Jelly.tga"));
                    game.SetTilePreset(1); // Live switch to "Чёрное желе + белый мёд" without restart!
                    yield return CaptureVideoFrameAndShot(Path.Combine(outDir, "03b-Compare-Preset2-Honey.tga"));
                    savedComparePair = true;
                    nextMoveAt = t + 0.55f;
                    continue;
                }

                // 2. Drive smooth rhythmic chess-knight jumps throughout the 15s video
                if (!game.IsInIntro && !game.IsJumping && !game.IsSummary && t >= nextMoveAt)
                {
                    var moves = game.GetCurrentLegalMoves();
                    if (moves.Count > 0)
                    {
                        JumpDir pick = ChooseBestMove(moves, preferMarks: true, allowMimicBite: false);
                        game.ExecuteLegalMove(pick);
                        nextMoveAt = t + 0.72f;
                    }
                }

                // 3. Curated screenshots at peak visual moments
                string bonusShot = null;
                if (!savedOverview && t >= 3.85f && !game.IsJumping && framesSinceTouchdown >= 10)
                {
                    // Clean unobstructed hero overview (after 3-move tutorial banner dismisses!)
                    bonusShot = Path.Combine(outDir, "01-Dream-Jelly-Overview.tga");
                    savedOverview = true;
                }
                else if (!savedJellyAction && savedOverview && !savedComparePair && framesSinceTouchdown == 2)
                {
                    // Peak jelly tile depression + neighbor ripple + golden sparks right after touchdown!
                    bonusShot = Path.Combine(outDir, "02-Dream-Jelly-Wobble.tga");
                    savedJellyAction = true;
                }
                else if (!savedHoneyAction && savedComparePair && t >= 9.20f && framesSinceTouchdown == 2)
                {
                    // Peak honey tile undulation + golden sparks in Honey preset!
                    bonusShot = Path.Combine(outDir, "04-Dream-Honey-Gameplay.tga");
                    savedHoneyAction = true;
                }
                else if (!savedMimic && openMimicFrames == 7)
                {
                    // Open Mimic jaws at peak hold showing the single glowing amber eye!
                    bonusShot = Path.Combine(outDir, "05-Dream-Mimic.tga");
                    savedMimic = true;
                }

                yield return CaptureVideoFrameAndShot(bonusShot);
            }

            // Extra post-video verification shots (not appended to the 15s video):
            // Ensure we have a wide-open Mimic shot if it hadn't triggered yet, + Dungeon secondary theme check!
            int safetySteps = 0;
            while (!savedMimic && safetySteps < 360 && !game.IsSummary)
            {
                if (game.HasOpenMimic && !game.IsJumping)
                {
                    for (int f = 0; f < 7; f++) yield return null;
                    yield return CaptureEndOfFrameTga(Path.Combine(outDir, "05-Dream-Mimic.tga"));
                    savedMimic = true;
                    break;
                }
                if (!game.IsJumping)
                {
                    var moves = game.GetCurrentLegalMoves();
                    if (moves.Count > 0)
                        game.ExecuteLegalMove(ChooseBestMove(moves, preferMarks: true, allowMimicBite: true));
                }
                safetySteps++;
                yield return null;
            }

            // Switch live to secondary Dungeon theme to verify it remains intact!
            if (game.SecondaryTheme)
            {
                game.ToggleTheme();
                yield return null;
                yield return null;
                yield return CaptureEndOfFrameTga(Path.Combine(outDir, "06-Dungeon-Secondary-Theme.tga"));
            }

            Debug.Log($"[HorseDemoCapture] Done! Recorded {recordedFrames} video frames ({recordedFrames / (float)VideoFps:F1}s), screen={Screen.width}x{Screen.height}");
            Application.Quit(0);
        }

        static JumpDir ChooseBestMove(System.Collections.Generic.IReadOnlyList<LegalMove> moves, bool preferMarks, bool allowMimicBite)
        {
            LegalMove best = moves[0];
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < moves.Count; i++)
            {
                var m = moves[i];
                float score = 0f;
                if (preferMarks && m.HasMark) score += 10f;
                score -= Mathf.Abs(m.Target.Col - 2f) * 1.2f;
                if (!allowMimicBite) score += (i % 2) * 0.1f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = m;
                }
            }
            return best.Dir;
        }

        IEnumerator CaptureVideoFrameAndShot(string extraShotPath)
        {
            yield return new WaitForEndOfFrame();
            byte[] tga = CaptureScreenTga();
            string framePath = Path.Combine(framesDir, $"frame_{recordedFrames:D4}.tga");
            File.WriteAllBytes(framePath, tga);
            if (!string.IsNullOrEmpty(extraShotPath))
                File.WriteAllBytes(extraShotPath, tga);

            recordedFrames++;
        }

        IEnumerator CaptureEndOfFrameTga(string shotPath)
        {
            yield return new WaitForEndOfFrame();
            byte[] tga = CaptureScreenTga();
            File.WriteAllBytes(shotPath, tga);
        }

        byte[] CaptureScreenTga()
        {
            int w = Screen.width;
            int h = Screen.height;
            if (!readbackTex || cachedW != w || cachedH != h)
            {
                if (readbackTex) Destroy(readbackTex);
                readbackTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                cachedW = w;
                cachedH = h;
                tgaBuffer = new byte[18 + w * h * 4];
                tgaBuffer[2] = 2; // Uncompressed true-color
                tgaBuffer[12] = (byte)(w & 0xFF);
                tgaBuffer[13] = (byte)((w >> 8) & 0xFF);
                tgaBuffer[14] = (byte)(h & 0xFF);
                tgaBuffer[15] = (byte)((h >> 8) & 0xFF);
                tgaBuffer[16] = 32; // 32-bit BGRA
                tgaBuffer[17] = 8;  // 8-bit alpha, bottom-left origin
            }

            readbackTex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            var pixels = readbackTex.GetRawTextureData<Color32>();
            int count = w * h;
            int dst = 18;
            for (int i = 0; i < count; i++)
            {
                Color32 c = pixels[i];
                tgaBuffer[dst++] = c.b;
                tgaBuffer[dst++] = c.g;
                tgaBuffer[dst++] = c.r;
                tgaBuffer[dst++] = 255;
            }
            return tgaBuffer;
        }

        void OnDestroy()
        {
            if (readbackTex) Destroy(readbackTex);
        }
    }
}
#endif
