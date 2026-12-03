#if UNITY_STANDALONE_OSX || UNITY_EDITOR
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using Horse.Core;
using Horse.Intro;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Horse.Gameplay
{
    /// <summary>
    /// Optional CLI-driven demo/capture driver (active ONLY when launched with --horse-capture=PATH).
    /// Records an exact 15s 30fps video featuring full Dream vistas + large close-up jelly & honey wobble,
    /// plus standalone screenshots for Jelly vs Honey comparison, Settings menu, and debug 3/5/7 board widths.
    /// </summary>
    internal sealed class HorseDemoCapture : MonoBehaviour
    {
        const int VideoFps = 30;
        const int VideoFrames = 450; // Exact 15.0 seconds

        string outDir;
        string framesDir;
        bool shotsOnly062;
        bool shotsOnly063;
        bool capture070;
        bool capture071;
        bool capture072;
        bool testIntroFlow;
        bool testIntroSkip;
        string benchOutPath;
        HorseGame game;
        int recordedFrames;
        bool savedFullView, savedJellyClose, savedComparePair, savedHoneyClose;
        bool wasJumping;
        int framesSinceTouchdown = 999;
        float nextMoveAt;

        Texture2D readbackTex;
        byte[] tgaBuffer;
        int cachedW, cachedH;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void BootstrapIfRequested()
        {
            string argDir = FindArg("--horse-capture=");
            bool is062 = false;
            bool is063 = false;
            bool is070 = false;
            bool is071 = false;
            bool is072 = false;
            bool isIntroTest = false;
            bool isIntroSkip = false;
            string benchPath = FindArg("--horse-bench=");
            if (string.IsNullOrEmpty(argDir))
            {
                argDir = FindArg("--horse-shots-062=");
                is062 = !string.IsNullOrEmpty(argDir);
            }
            if (string.IsNullOrEmpty(argDir))
            {
                argDir = FindArg("--horse-shots-063=");
                is063 = !string.IsNullOrEmpty(argDir);
            }
            if (string.IsNullOrEmpty(argDir))
            {
                argDir = FindArg("--horse-capture-070=");
                is070 = !string.IsNullOrEmpty(argDir);
            }
            if (string.IsNullOrEmpty(argDir))
            {
                argDir = FindArg("--horse-capture-071=");
                is071 = !string.IsNullOrEmpty(argDir);
            }
            if (string.IsNullOrEmpty(argDir))
            {
                argDir = FindArg("--horse-capture-072=");
                is072 = !string.IsNullOrEmpty(argDir);
            }
            if (string.IsNullOrEmpty(argDir))
            {
                argDir = FindArg("--horse-test-intro=");
                isIntroTest = !string.IsNullOrEmpty(argDir);
            }
            if (string.IsNullOrEmpty(argDir))
            {
                argDir = FindArg("--horse-test-intro-skip=");
                isIntroSkip = !string.IsNullOrEmpty(argDir);
            }
            if (string.IsNullOrEmpty(argDir) && string.IsNullOrEmpty(benchPath)) return;
            var go = new GameObject("HorseDemoCapture");
            DontDestroyOnLoad(go);
            var runner = go.AddComponent<HorseDemoCapture>();
            runner.outDir = argDir;
            runner.shotsOnly062 = is062;
            runner.shotsOnly063 = is063;
            runner.capture070 = is070;
            runner.capture071 = is071;
            runner.capture072 = is072;
            runner.testIntroFlow = isIntroTest;
            runner.testIntroSkip = isIntroSkip;
            runner.benchOutPath = benchPath;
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
            int maxH = Display.main != null ? Display.main.systemHeight : 1600;
            int targetH = Mathf.Min(1600, Mathf.Max(800, ((maxH - 80) / 20) * 20));
            int targetW = (targetH * 9) / 20;
            targetW = (targetW / 2) * 2;
            targetH = (targetH / 2) * 2;
            Screen.SetResolution(targetW, targetH, FullScreenMode.Windowed);
            Application.runInBackground = true;
            if (!string.IsNullOrEmpty(benchOutPath))
            {
                Time.captureFramerate = 0;
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
            }
            else
            {
                Time.captureFramerate = VideoFps;
                Directory.CreateDirectory(outDir);
                framesDir = Path.Combine(outDir, "frames");
                Directory.CreateDirectory(framesDir);
            }

            if (testIntroFlow)
            {
                yield return RunIntroFlowTest();
                Application.Quit(0);
                yield break;
            }
            if (testIntroSkip)
            {
                yield return RunIntroSkipTest();
                Application.Quit(0);
                yield break;
            }

            // Intro.unity is Scene 0; wait until IntroFlowController hands off to Ride.unity & HorseGame.
            int waitForRide = 0;
            while (!game && waitForRide < 600)
            {
                game = FindFirstObjectByType<HorseGame>();
                if (game) break;
                waitForRide++;
                yield return null;
            }
            if (!game)
            {
                Debug.LogError("[HorseDemoCapture] HorseGame not found!");
                Application.Quit(1);
                yield break;
            }
            // Wait for IntroFlowController fade-out curtain to finish & self-destroy before measuring or capturing!
            int waitCurtain = 0;
            while (FindFirstObjectByType<IntroFlowController>() != null && waitCurtain < 1200)
            {
                waitCurtain++;
                yield return null;
            }
            Debug.developerConsoleVisible = false;
            for (int f = 0; f < 16; f++) yield return null;

            if (!string.IsNullOrEmpty(benchOutPath))
            {
                yield return RunProfilerBenchmark();
                Application.Quit(0);
                yield break;
            }
            if (capture072)
            {
                yield return Capture072Showcase();
                Application.Quit(0);
                yield break;
            }
            if (capture071)
            {
                yield return Capture071Showcase();
                Application.Quit(0);
                yield break;
            }
            if (capture070)
            {
                yield return Capture070Showcase();
                Application.Quit(0);
                yield break;
            }
            if (shotsOnly062)
            {
                game.DemoStartEndless(skipIntro: true);
                yield return Capture062Triplet();
                Application.Quit(0);
                yield break;
            }
            if (shotsOnly063)
            {
                game.DemoStartEndless(skipIntro: true);
                yield return Capture063EyelidSequence();
                Application.Quit(0);
                yield break;
            }
            game.DemoStartEndless(skipIntro: false);

            Debug.Log($"[HorseDemoCapture] Started 0.6.1 screen={Screen.width}x{Screen.height} out={outDir}");
            game.SetTilePreset(0); // Start on default: "Желе (оба цвета)"
            game.SetDemoCloseUp(0f);
            nextMoveAt = 1.45f;

            // Record exact 15.0 seconds (450 frames @ 30fps):
            //  0.0 - 2.9s: Full Dream vista (clouds, islands, seamless horizon fade, clean Gear HUD)
            //  2.9 - 7.5s: Close-up JELLY wobble showcase (4-5 juicy hops up close!)
            //  7.5 - 8.1s: Live switch to HONEY (1:1 comparison pair + Settings overlay glimpse)
            //  8.1 - 13.0s: Close-up HONEY wobble showcase (slower thick syrupy amber honey vs brisk black jelly!)
            // 13.0 - 15.0s: Pull back smoothly to full Dream vista
            while (recordedFrames < VideoFrames)
            {
                float t = recordedFrames / (float)VideoFps;

                if (wasJumping && !game.IsJumping)
                    framesSinceTouchdown = 0;
                else
                    framesSinceTouchdown++;
                wasJumping = game.IsJumping;

                // Camera framing choreography: full vista (0..3.6s, clears 3-move tutorial!) -> close-up wobble (3.6..12.8s) -> full vista
                bool wantCloseUp = t >= 3.60f && t < 12.80f;
                game.SetDemoCloseUp(wantCloseUp ? 1f : 0f);

                // Live switch from Jelly -> Honey mid-run at ~7.6s (calm sunlit close-up, no red text overlay!)
                if (!savedComparePair && t >= 7.20f && !game.IsJumping && !game.IsInIntro && !game.IsSummary && framesSinceTouchdown >= 8)
                {
                    yield return CaptureEndOfFrameTga(Path.Combine(outDir, "03a-Compare-Jelly-Closeup.tga"));
                    game.SetTilePreset(1); // Live switch to "Чёрное желе + белый мёд" without restart!
                    yield return CaptureVideoFrameAndShot(Path.Combine(outDir, "03b-Compare-Honey-Closeup.tga"));
                    savedComparePair = true;
                    nextMoveAt = t + 0.55f;
                    continue;
                }

                // Drive rhythmic chess-knight jumps throughout the 15s video
                if (!game.IsInIntro && !game.IsJumping && !game.IsSummary && t >= nextMoveAt)
                {
                    var moves = game.GetCurrentLegalMoves();
                    if (moves.Count > 0)
                    {
                        JumpDir pick = ChooseBestMove(moves, preferMarks: true);
                        game.ExecuteLegalMove(pick);
                        nextMoveAt = t + (wantCloseUp ? 0.92f : 0.58f);
                    }
                }

                // Curated standalone screenshots at peak visual moments
                string bonusShot = null;
                if (!savedFullView && t >= 3.45f && !game.IsJumping)
                {
                    // Clean unobstructed full Dream vista after 3-move tutorial dismisses!
                    bonusShot = Path.Combine(outDir, "01-Dream-Jelly-Full.tga");
                    savedFullView = true;
                }
                else if (!savedJellyClose && t >= 4.60f && t < 7.10f && framesSinceTouchdown == 2)
                {
                    bonusShot = Path.Combine(outDir, "02-Dream-Jelly-Closeup-Wobble.tga");
                    savedJellyClose = true;
                }
                else if (!savedHoneyClose && savedComparePair && t >= 9.00f && t < 12.60f && framesSinceTouchdown == 2)
                {
                    bonusShot = Path.Combine(outDir, "04-Dream-Honey-Closeup-Wobble.tga");
                    savedHoneyClose = true;
                }

                yield return CaptureVideoFrameAndShot(bonusShot);
            }

            // Post-video verification screenshots (not added to 15s video):
            game.SetDemoCloseUp(0f);
            for (int f = 0; f < 24; f++) yield return null;

            // 1. Settings modal (Gear menu) showing Theme, Tile Preset, Background, FX, and Debug Width 3/5/7
            game.OpenSettings(true);
            yield return null;
            yield return null;
            yield return CaptureEndOfFrameTga(Path.Combine(outDir, "05-Settings-Menu.tga"));

            // 2. Core 0.5.0 Debug Width = 3 columns (make 3 quick moves so tutorial banner dismisses!)
            game.SetBoardWidth(3);
            game.OpenSettings(false);
            game.SetTilePreset(0);
            yield return AdvanceMovesCleanly(3);
            yield return CaptureEndOfFrameTga(Path.Combine(outDir, "06-Width-3-Columns.tga"));

            // 3. Core 0.5.0 Debug Width = 7 columns (Honey preset to showcase both widths & presets!)
            game.SetBoardWidth(7);
            game.SetTilePreset(1);
            yield return AdvanceMovesCleanly(3);
            yield return CaptureEndOfFrameTga(Path.Combine(outDir, "07-Width-7-Columns.tga"));

            Debug.Log($"[HorseDemoCapture] Done 0.6.1! Recorded {recordedFrames} video frames ({recordedFrames / (float)VideoFps:F1}s), screen={Screen.width}x{Screen.height}");
            Application.Quit(0);
        }

        IEnumerator Capture062Triplet()
        {
            Debug.Log($"[HorseDemoCapture] Started 0.6.2 3-shot capture screen={Screen.width}x{Screen.height} out={outDir}");
            game.SetTilePreset(0); // Default: obsidian black jelly + milky white jelly
            game.SetDemoCloseUp(0f);

            // Wait for intro to finish, then take 3 clean hops so tutorial banner dismisses & FPS stabilizes
            yield return AdvanceMovesCleanly(3);
            for (int f = 0; f < 16; f++) yield return null;
            yield return CaptureEndOfFrameTga(Path.Combine(outDir, "01-Dream-Full.tga"));
            Debug.Log("[HorseDemoCapture] Saved 01-Dream-Full.tga");

            // Shot 2: Close-up Honey + obsidian black jelly + warm gold knight (no mimic popup!)
            game.SetTilePreset(1); // "Чёрное желе + белый мёд"
            game.SetDemoCloseUp(1f, focusMimic: false);
            for (int f = 0; f < 22; f++) yield return null;

            // Execute 1 hop onto a fresh tile and capture right after touchdown so honey wobble & knight gold are crisp
            if (!game.IsSummary)
            {
                var moves = game.GetCurrentLegalMoves();
                if (moves.Count > 0)
                    game.ExecuteLegalMove(ChooseBestMove(moves, preferMarks: true));
            }
            int waitLand = 0;
            while (game.IsJumping && waitLand < 90) { waitLand++; yield return null; }
            yield return null;
            yield return null;
            yield return CaptureEndOfFrameTga(Path.Combine(outDir, "02-Dream-Honey-Closeup.tga"));
            Debug.Log("[HorseDemoCapture] Saved 02-Dream-Honey-Closeup.tga");

            // Shot 3: Trigger a real gameplay open Mimic (predictable pattern -> Mimic opens black-and-white lacquered box!)
            game.SetTilePreset(0); // Obsidian/milky board contrasts super cleanly with golden teeth & amber eye!
            game.SetDemoCloseUp(0f, focusMimic: false);
            int maxHops = 28;
            bool capturedMimic = false;
            for (int hop = 0; hop < maxHops && !capturedMimic; hop++)
            {
                if (game.IsSummary)
                {
                    game.SetBoardWidth(5); // Clean restart if energy ran low
                    for (int f = 0; f < 30; f++) yield return null;
                }

                // Wait for any current jump to complete
                int g = 0;
                while ((game.IsJumping || game.IsInIntro) && g < 120) { g++; yield return null; }

                // Check if an open Mimic just opened wide ahead!
                for (int settle = 0; settle < 14; settle++)
                {
                    yield return null;
                    if (game.HasWideOpenMimic)
                    {
                        game.SetDemoCloseUp(1f, focusMimic: true);
                        for (int z = 0; z < 24; z++) yield return null;
                        yield return CaptureEndOfFrameTga(Path.Combine(outDir, "03-Dream-Mimic.tga"));
                        Debug.Log($"[HorseDemoCapture] Saved 03-Dream-Mimic.tga on hop {hop}");
                        capturedMimic = true;
                        break;
                    }
                }
                if (capturedMimic) break;

                // Make a consistent pattern move (prefer mark / consistent direction) so Horse.Core Mimic locks on fast!
                var moves = game.GetCurrentLegalMoves();
                if (moves.Count > 0)
                {
                    LegalMove pick = moves[0];
                    for (int i = 0; i < moves.Count; i++)
                    {
                        if (moves[i].HasMark) { pick = moves[i]; break; }
                    }
                    game.ExecuteLegalMove(pick.Dir);
                }
            }

            if (!capturedMimic)
            {
                Debug.LogWarning("[HorseDemoCapture] Did not encounter HasWideOpenMimic within 28 hops; saving fallback frame.");
                yield return CaptureEndOfFrameTga(Path.Combine(outDir, "03-Dream-Mimic.tga"));
            }
        }

        IEnumerator Capture063EyelidSequence()
        {
            Debug.Log($"[HorseDemoCapture] Started 0.6.3 Eyelid Mimic sequence capture screen={Screen.width}x{Screen.height} out={outDir}");
            game.SetTilePreset(0);
            game.SetDemoCloseUp(0f, focusMimic: false);

            // Hop predictably until an open Eyelid Mimic opens ahead, capture Shot 1 (open watching),
            // then jump RIGHT ONTO the open Mimic cell to trigger "ПРОЧИТАН!" and capture Shot 2 (narrowed pupil + spark drain)
            // and Shot 3 (blink/close)!
            bool gotOpen = false;
            bool gotDrain = false;
            bool gotBlink = false;

            for (int hop = 0; hop < 32 && !gotDrain; hop++)
            {
                if (game.IsSummary)
                {
                    game.SetBoardWidth(5);
                    for (int f = 0; f < 30; f++) yield return null;
                }

                int g = 0;
                while ((game.IsJumping || game.IsInIntro) && g < 120) { g++; yield return null; }

                // Check if an open Mimic appeared on one of the legal moves
                for (int settle = 0; settle < 12; settle++)
                {
                    yield return null;
                    if (game.HasWideOpenMimic && game.OpenMimicDir.HasValue)
                    {
                        JumpDir mimicDir = game.OpenMimicDir.Value;
                        if (!gotOpen)
                        {
                            game.SetDemoCloseUp(1f, focusMimic: true);
                            for (int z = 0; z < 24; z++) yield return null;
                            yield return CaptureEndOfFrameTga(Path.Combine(outDir, "01-Eyelid-Open.tga"));
                            Debug.Log($"[HorseDemoCapture] Saved 01-Eyelid-Open.tga on hop {hop}");
                            gotOpen = true;
                        }

                        // Jump directly onto the open Eyelid Mimic -> triggers "ПРОЧИТАН!"
                        game.ExecuteLegalMove(mimicDir);
                        for (int f = 0; f < 160; f++)
                        {
                            yield return null;
                            if (game.TryGetActiveMimicRead(out float readT))
                            {
                                if (!gotDrain && readT >= 0.20f)
                                {
                                    yield return CaptureEndOfFrameTga(Path.Combine(outDir, "02-Eyelid-Read-Drain.tga"));
                                    Debug.Log($"[HorseDemoCapture] Saved 02-Eyelid-Read-Drain.tga at readT={readT:F3}s");
                                    gotDrain = true;
                                }
                                else if (gotDrain && !gotBlink && readT >= 0.55f)
                                {
                                    yield return CaptureEndOfFrameTga(Path.Combine(outDir, "03-Eyelid-Blink-Close.tga"));
                                    Debug.Log($"[HorseDemoCapture] Saved 03-Eyelid-Blink-Close.tga at readT={readT:F3}s");
                                    gotBlink = true;
                                    break;
                                }
                            }
                        }
                        break;
                    }
                }
                if (gotDrain) break;

                var moves = game.GetCurrentLegalMoves();
                if (moves.Count > 0)
                {
                    LegalMove pick = moves[0];
                    for (int i = 0; i < moves.Count; i++)
                        if (moves[i].HasMark) { pick = moves[i]; break; }
                    game.ExecuteLegalMove(pick.Dir);
                }
            }

            Debug.Log($"[HorseDemoCapture] 0.6.3 Eyelid done: open={gotOpen} drain={gotDrain} blink={gotBlink}");
        }

        IEnumerator Capture070Showcase()
        {
            Debug.Log($"[HorseDemoCapture] Started 0.7.0 15s menu/map/screens showcase screen={Screen.width}x{Screen.height} out={outDir}");
            // Seed temporary in-memory preview progress (Levels 1-5 completed with 3/3/2/3/2 stars, Level 6 pulsing!)
            game.DemoSeedPreviewProgress(5);
            game.SetTilePreset(0);
            game.DemoEnterMainMenu();

            // Warmup a few frames so FPS counter settles cleanly
            for (int w = 0; w < 8; w++) yield return null;

            bool shotMenu = false, shotSettings = false, shotMap = false, shotPause = false, shotWin = false, shotFail = false;
            bool enteredSettings = false, closedSettings = false, enteredMap = false, startedPlay = false;
            bool openedPause = false, closedPause = false, showedWin = false, showedFail = false;
            float nextHopAt = 9.0f;

            // Exact 15.0 seconds (450 frames @ 30fps):
            //  0.0 - 2.8s : Main Menu (slow flyover over live Dream world) -> 01-Main-Menu.png
            //  2.8 - 4.1s : Settings modal opened from Main Menu -> 02-Menu-Settings.png
            //  4.1 - 8.2s : 3D Level Map (20 floating islands, smooth camera scroll past completed golden islands -> current pulsing island -> locked islands) -> 03-Level-Map.png
            //  8.2 - 10.6s: Live Level 6 gameplay + Gear-Pause modal -> 04-Gameplay-Pause.png
            // 10.6 - 13.0s: "Уровень пройден" (3 stars pop one-by-one with sparks & chimes!) -> 05-Level-Complete.png
            // 13.0 - 15.0s: "Не вышло" (with brief "Досье" + Retry / Map) -> 06-Level-Failed.png
            while (recordedFrames < VideoFrames)
            {
                float t = recordedFrames / (float)VideoFps;
                string bonusShot = null;

                if (!shotMenu && t >= 2.20f)
                {
                    bonusShot = Path.Combine(outDir, "01-Main-Menu.tga");
                    shotMenu = true;
                }
                else if (!enteredSettings && t >= 2.80f)
                {
                    game.OpenSettings(true);
                    enteredSettings = true;
                }
                else if (!shotSettings && t >= 3.40f)
                {
                    bonusShot = Path.Combine(outDir, "02-Menu-Settings.tga");
                    shotSettings = true;
                }
                else if (!closedSettings && t >= 4.10f)
                {
                    game.OpenSettings(false);
                    closedSettings = true;
                }

                if (!enteredMap && t >= 4.15f)
                {
                    // Select pulsing frontier Level 6 in bottom card, start scrolling smoothly from Island 1 -> past 5 & 6 -> up to 9!
                    game.DemoEnterLevelMap(focusIndex: 5, startScrollZ: 1.0f);
                    enteredMap = true;
                }
                if (enteredMap && !startedPlay)
                {
                    float mapPhase = Mathf.Clamp01((t - 4.35f) / 3.40f);
                    float targetZ = Mathf.Lerp(1.0f, 17.5f, Mathf.SmoothStep(0f, 1f, mapPhase));
                    game.DemoSetMapScroll(targetZ);
                    if (!shotMap && t >= 6.45f)
                    {
                        bonusShot = Path.Combine(outDir, "03-Level-Map.tga");
                        shotMap = true;
                    }
                }

                if (!startedPlay && t >= 8.20f)
                {
                    game.DemoStartLevel(5, skipIntro: true); // Launch Level 6 ("Долгий коридор")
                    startedPlay = true;
                    nextHopAt = 8.45f;
                }

                if (startedPlay && !openedPause && !game.IsJumping && t >= nextHopAt && t < 9.55f)
                {
                    var moves = game.GetCurrentLegalMoves();
                    if (moves.Count > 0)
                    {
                        game.ExecuteLegalMove(ChooseBestMove(moves, preferMarks: true));
                        nextHopAt = t + .46f;
                    }
                }

                if (!openedPause && t >= 9.65f)
                {
                    game.DemoSetPaused(true);
                    openedPause = true;
                }
                if (openedPause && !shotPause && t >= 10.10f)
                {
                    bonusShot = Path.Combine(outDir, "04-Gameplay-Pause.tga");
                    shotPause = true;
                }
                if (openedPause && !closedPause && t >= 10.55f)
                {
                    game.DemoSetPaused(false);
                    closedPause = true;
                }

                if (!showedWin && t >= 10.60f)
                {
                    game.DemoShowLevelComplete(levelIndex: 5, stars: 3, score: 1510, bluffs: 2, guessedPct: 25, isRecord: true);
                    showedWin = true;
                }
                if (showedWin && !shotWin && t >= 11.95f)
                {
                    // All 3 stars have popped in with elastic animation!
                    bonusShot = Path.Combine(outDir, "05-Level-Complete.tga");
                    shotWin = true;
                }

                if (!showedFail && t >= 13.00f)
                {
                    game.DemoShowLevelFailed(levelIndex: 6, progress: 64, score: 890, bluffs: 1, guessedPct: 58, styleTitle: "Осторожный");
                    showedFail = true;
                }
                if (showedFail && !shotFail && t >= 14.20f)
                {
                    bonusShot = Path.Combine(outDir, "06-Level-Failed.tga");
                    shotFail = true;
                }

                yield return CaptureVideoFrameAndShot(bonusShot);
            }

            Debug.Log($"[HorseDemoCapture] Done 0.7.0! Recorded {recordedFrames} video frames ({recordedFrames / (float)VideoFps:F1}s), screen={Screen.width}x{Screen.height}");
        }

        IEnumerator RunProfilerBenchmark()
        {
            // Benchmark live gameplay (180 frames) + 3D Level Map (120 frames) with Unity ProfilerRecorder + FrameTimingManager!
            var ci = CultureInfo.InvariantCulture;
            using var mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
            using var renderThread = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Render Thread", 15);
            using var drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count", 15);
            using var setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count", 15);
            using var batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count", 15);
            using var triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count", 15);

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"Resolution: {Screen.width}x{Screen.height}");

            // Phase 1: Live Gameplay (Endless Dream Jelly, actively hopping!)
            game.SetTilePreset(0);
            game.DemoStartEndless(skipIntro: true);
            for (int w = 0; w < 30; w++) yield return null;

            double sumWallMs = 0, sumCpuMs = 0, sumRenderMs = 0, sumGpuMs = 0;
            double sumDraws = 0, sumSetPass = 0, sumBatches = 0, sumTris = 0;
            int gpuSamples = 0;
            int playFrames = 180;
            var timings = new FrameTiming[4];

            for (int f = 0; f < playFrames; f++)
            {
                if (!game.IsJumping && !game.IsSummary && (f % 18 == 0))
                {
                    var moves = game.GetCurrentLegalMoves();
                    if (moves.Count > 0) game.ExecuteLegalMove(ChooseBestMove(moves, preferMarks: true));
                }
                if (game.IsSummary) game.DemoStartEndless(skipIntro: true);

                yield return null;
                FrameTimingManager.CaptureFrameTimings();
                uint got = FrameTimingManager.GetLatestTimings((uint)timings.Length, timings);
                if (got > 0 && timings[0].gpuFrameTime > 0.001)
                {
                    sumGpuMs += timings[0].gpuFrameTime;
                    gpuSamples++;
                }

                sumWallMs += Time.unscaledDeltaTime * 1000.0;
                sumCpuMs += mainThread.LastValue * 1e-6;
                sumRenderMs += renderThread.LastValue * 1e-6;
                sumDraws += drawCalls.LastValue;
                sumSetPass += setPass.LastValue;
                sumBatches += batches.LastValue;
                sumTris += triangles.LastValue;
            }

            double avgWall = sumWallMs / playFrames;
            double avgFps = 1000.0 / Math.Max(0.01, avgWall);
            double avgCpu = sumCpuMs / playFrames;
            double avgRender = sumRenderMs / playFrames;
            double avgGpu = gpuSamples > 0 ? sumGpuMs / gpuSamples : -1.0;
            sb.AppendLine($"[Gameplay] frames={playFrames} fps={avgFps.ToString("F1", ci)} wallMs={avgWall.ToString("F2", ci)} cpuMainMs={avgCpu.ToString("F2", ci)} renderThreadMs={avgRender.ToString("F2", ci)} gpuMs={avgGpu.ToString("F2", ci)} drawCalls={(sumDraws / playFrames).ToString("F1", ci)} setPass={(sumSetPass / playFrames).ToString("F1", ci)} batches={(sumBatches / playFrames).ToString("F1", ci)} tris={(sumTris / playFrames).ToString("F0", ci)}");

            // Phase 2: 3D Level Map scrolling
            game.DemoSeedPreviewProgress(5);
            game.DemoEnterLevelMap(focusIndex: 5, startScrollZ: 2.0f);
            for (int w = 0; w < 20; w++) yield return null;

            sumWallMs = sumCpuMs = sumRenderMs = sumGpuMs = sumDraws = sumSetPass = sumBatches = sumTris = 0;
            gpuSamples = 0;
            int mapFrames = 120;
            for (int f = 0; f < mapFrames; f++)
            {
                game.DemoSetMapScroll(Mathf.Lerp(2f, 24f, f / (float)mapFrames));
                yield return null;
                FrameTimingManager.CaptureFrameTimings();
                uint got = FrameTimingManager.GetLatestTimings((uint)timings.Length, timings);
                if (got > 0 && timings[0].gpuFrameTime > 0.001)
                {
                    sumGpuMs += timings[0].gpuFrameTime;
                    gpuSamples++;
                }
                sumWallMs += Time.unscaledDeltaTime * 1000.0;
                sumCpuMs += mainThread.LastValue * 1e-6;
                sumRenderMs += renderThread.LastValue * 1e-6;
                sumDraws += drawCalls.LastValue;
                sumSetPass += setPass.LastValue;
                sumBatches += batches.LastValue;
                sumTris += triangles.LastValue;
            }

            avgWall = sumWallMs / mapFrames;
            avgFps = 1000.0 / Math.Max(0.01, avgWall);
            avgCpu = sumCpuMs / mapFrames;
            avgRender = sumRenderMs / mapFrames;
            avgGpu = gpuSamples > 0 ? sumGpuMs / gpuSamples : -1.0;
            sb.AppendLine($"[LevelMap] frames={mapFrames} fps={avgFps.ToString("F1", ci)} wallMs={avgWall.ToString("F2", ci)} cpuMainMs={avgCpu.ToString("F2", ci)} renderThreadMs={avgRender.ToString("F2", ci)} gpuMs={avgGpu.ToString("F2", ci)} drawCalls={(sumDraws / mapFrames).ToString("F1", ci)} setPass={(sumSetPass / mapFrames).ToString("F1", ci)} batches={(sumBatches / mapFrames).ToString("F1", ci)} tris={(sumTris / mapFrames).ToString("F0", ci)}");

            string report = sb.ToString();
            File.WriteAllText(benchOutPath, report);
            Debug.Log("[HorseBench]\n" + report);
        }

        IEnumerator RunIntroFlowTest()
        {
            var sb = new System.Text.StringBuilder();
            string startScene = SceneManager.GetActiveScene().name;
            sb.AppendLine($"startScene={startScene}");
            sb.AppendLine($"initialHasSeenIntro={IntroFlowController.HasSeenIntro}");
            sb.AppendLine($"initialShowIntroEnabled={IntroFlowController.ShowIntroEnabled}");
            sb.AppendLine($"initialShouldPlayIntro={IntroFlowController.ShouldPlayIntroOnLaunch}");

            bool sawIntroFinished = false;
            Action onFinished = () => sawIntroFinished = true;
            IntroDirector.IntroFinished += onFinished;

            var director = FindFirstObjectByType<IntroDirector>();
            sb.AppendLine($"directorFound={director != null}");
            sb.AppendLine($"directorEnabled={director != null && director.enabled}");

            // Let intro play ~2.0s (60 frames @ 30fps) so knight is mid-sequence, capture frame, then trigger Skip()
            for (int f = 0; f < 60; f++) yield return null;
            yield return CaptureEndOfFrameTga(Path.Combine(outDir, "01-Intro-Playing.tga"));

            if (director) director.Skip();

            int waitFrames = 0;
            while (!game && waitFrames < 240)
            {
                game = FindFirstObjectByType<HorseGame>();
                if (game) break;
                waitFrames++;
                yield return null;
            }
            IntroDirector.IntroFinished -= onFinished;

            // Wait for smooth curtain fade-out (0.45s = ~14 frames + settle)
            for (int f = 0; f < 24; f++) yield return null;
            Debug.developerConsoleVisible = false;

            sb.AppendLine($"sawIntroFinished={sawIntroFinished}");
            sb.AppendLine($"endScene={SceneManager.GetActiveScene().name}");
            sb.AppendLine($"horseGameFound={game != null}");
            sb.AppendLine($"currentScreen={(game ? game.CurrentScreen.ToString() : "None")}");
            sb.AppendLine($"afterHasSeenIntro={IntroFlowController.HasSeenIntro}");

            yield return CaptureEndOfFrameTga(Path.Combine(outDir, "02-MainMenu-After-Intro.tga"));

            if (game)
            {
                game.OpenSettings(true);
                for (int f = 0; f < 4; f++) yield return null;
                yield return CaptureEndOfFrameTga(Path.Combine(outDir, "03-Settings-ShowIntro-On.tga"));

                game.SetShowIntro(false);
                for (int f = 0; f < 4; f++) yield return null;
                yield return CaptureEndOfFrameTga(Path.Combine(outDir, "04-Settings-ShowIntro-Off.tga"));
                sb.AppendLine($"toggledShowIntroEnabled={game.ShowIntroEnabled}");
                sb.AppendLine($"toggledShouldPlayIntro={IntroFlowController.ShouldPlayIntroOnLaunch}");
                game.OpenSettings(false);
            }

            File.WriteAllText(Path.Combine(outDir, "intro-flow-report.txt"), sb.ToString());
            Debug.Log("[HorseDemoCapture] IntroFlowTest:\n" + sb);
        }

        IEnumerator RunIntroSkipTest()
        {
            var sb = new System.Text.StringBuilder();
            string startScene = SceneManager.GetActiveScene().name;
            var director = FindFirstObjectByType<IntroDirector>();
            sb.AppendLine($"startScene={startScene}");
            sb.AppendLine($"hasSeenIntro={IntroFlowController.HasSeenIntro}");
            sb.AppendLine($"showIntroEnabled={IntroFlowController.ShowIntroEnabled}");
            sb.AppendLine($"shouldPlayIntro={IntroFlowController.ShouldPlayIntroOnLaunch}");
            sb.AppendLine($"directorEnabledOnStart={director != null && director.enabled}");

            int waitFrames = 0;
            while (!game && waitFrames < 240)
            {
                game = FindFirstObjectByType<HorseGame>();
                if (game) break;
                waitFrames++;
                yield return null;
            }
            for (int f = 0; f < 20; f++) yield return null;
            Debug.developerConsoleVisible = false;

            sb.AppendLine($"waitFramesToRide={waitFrames}");
            sb.AppendLine($"endScene={SceneManager.GetActiveScene().name}");
            sb.AppendLine($"currentScreen={(game ? game.CurrentScreen.ToString() : "None")}");
            yield return CaptureEndOfFrameTga(Path.Combine(outDir, "05-MainMenu-Skipped-Intro.tga"));

            // Restore ShowIntro back to ON so normal user preference isn't left disabled
            if (game) game.SetShowIntro(true);

            File.WriteAllText(Path.Combine(outDir, "intro-skip-report.txt"), sb.ToString());
            Debug.Log("[HorseDemoCapture] IntroSkipTest:\n" + sb);
        }

        IEnumerator Capture072Showcase()
        {
            // 1) Matched AFTER lighting shots (1:1 framing with 01-Before-Gameplay-Jelly, 02-Before-Gameplay-Honey, 03-Before-LevelMap!)
            game.DemoSetLightQuality(false);
            game.SetTilePreset(0);
            game.DemoStartEndless(skipIntro: true);
            yield return AdvanceMovesCleanly(5); // Odd move count lands Knight on a WHITE jelly tile -> blob shadow super clear!
            yield return CaptureEndOfFrameTga(Path.Combine(outDir, "04-After-Gameplay-Jelly.tga"));

            game.SetTilePreset(1);
            yield return AdvanceMovesCleanly(12); // Stays on odd parity -> warm HONEY tile with soft projected shadow!
            yield return CaptureEndOfFrameTga(Path.Combine(outDir, "05-After-Gameplay-Honey.tga"));

            game.DemoSeedPreviewProgress(5);
            game.DemoEnterLevelMap(focusIndex: 5, startScrollZ: 12.2f);
            for (int w = 0; w < 18; w++) yield return null;
            yield return CaptureEndOfFrameTga(Path.Combine(outDir, "06-After-LevelMap.tga"));

            // 2) Core 0.6.1 Goal UI: Level 1 CollectMarks ("Собери 8 меток" + live bar) & Level 1 selected on Level Map
            game.DemoEnterLevelMap(focusIndex: 0, startScrollZ: 0.0f);
            for (int w = 0; w < 14; w++) yield return null;
            yield return CaptureEndOfFrameTga(Path.Combine(outDir, "07a-LevelMap-CollectMarks-Goal.tga"));

            game.SetTilePreset(0);
            game.DemoStartLevel(0, skipIntro: true); // Level 1: CollectMarks (8 marks, no energy)
            yield return AdvanceMovesCleanly(4);
            yield return CaptureEndOfFrameTga(Path.Combine(outDir, "07-Goal-CollectMarks-HUD.tga"));

            // 3) Core 0.6.1 Goal UI: Level 4 ReachRow ("Дойди до ряда N" + energy bar)
            game.DemoStartLevel(3, skipIntro: true); // Level 4: ReachRow (energy + Mimic)
            yield return AdvanceMovesCleanly(4);
            yield return CaptureEndOfFrameTga(Path.Combine(outDir, "08-Goal-ReachRow-HUD.tga"));

            // 4) Galaxy A06 «Лёгкий» quality tier: no post-processing, render scale 0.7, simplified clouds
            game.DemoSetLightQuality(true);
            for (int w = 0; w < 14; w++) yield return null;
            yield return CaptureEndOfFrameTga(Path.Combine(outDir, "09-Light-Mode-A06.tga"));

            // Also capture Settings modal showing «Лёгкий» selected
            game.OpenSettings(true);
            for (int w = 0; w < 6; w++) yield return null;
            yield return CaptureEndOfFrameTga(Path.Combine(outDir, "10-Settings-Light-Mode.tga"));
            game.OpenSettings(false);
        }

        IEnumerator Capture071Showcase()
        {
            // Showcase 0.7.1: opaque jelly & honey, living scrolling background with parallax + sky shift, and new Blender Level Map pieces!
            game.DemoSeedPreviewProgress(19); // Shows completed golden islands + Boss Level 20!
            game.SetTilePreset(0);
            game.DemoEnterLevelMap(focusIndex: 19, startScrollZ: 57.5f);
            for (int w = 0; w < 18; w++) yield return null;
            yield return CaptureEndOfFrameTga(Path.Combine(outDir, "01-LevelMap-Boss20.tga"));

            game.DemoSeedPreviewProgress(5);
            game.DemoEnterLevelMap(focusIndex: 5, startScrollZ: 12.2f);
            for (int w = 0; w < 18; w++) yield return null;
            yield return CaptureEndOfFrameTga(Path.Combine(outDir, "02-LevelMap-Chapter1.tga"));

            // Live gameplay with opaque jelly & honey + living scrolling sky/clouds
            game.SetTilePreset(0);
            game.DemoStartEndless(skipIntro: true);
            yield return AdvanceMovesCleanly(4);
            yield return CaptureEndOfFrameTga(Path.Combine(outDir, "03-Gameplay-OpaqueJelly.tga"));

            game.SetTilePreset(1);
            yield return AdvanceMovesCleanly(12); // Advance deep enough to see parallax clouds & shifting sky hue!
            yield return CaptureEndOfFrameTga(Path.Combine(outDir, "04-Gameplay-OpaqueHoney-SkyShift.tga"));
        }

        IEnumerator AdvanceMovesCleanly(int moveCount)
        {
            int done = 0;
            int guard = 0;
            while (done < moveCount && guard < 180 && !game.IsSummary)
            {
                if (!game.IsJumping && !game.IsInIntro)
                {
                    var moves = game.GetCurrentLegalMoves();
                    if (moves.Count > 0)
                    {
                        game.ExecuteLegalMove(ChooseBestMove(moves, preferMarks: true));
                        done++;
                    }
                }
                guard++;
                yield return null;
            }
            for (int f = 0; f < 14; f++) yield return null;
        }

        static JumpDir ChooseBestMove(System.Collections.Generic.IReadOnlyList<LegalMove> moves, bool preferMarks)
        {
            LegalMove best = moves[0];
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < moves.Count; i++)
            {
                var m = moves[i];
                float score = 0f;
                if (preferMarks && m.HasMark) score += 10f;
                score -= Mathf.Abs(m.Target.Col - 2f) * 1.1f;
                // Slightly vary choice so Mimic doesn't trivially read every single fork during demo
                score += ((m.Target.Row + i) % 2) * 0.4f;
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
                tgaBuffer[2] = 2;
                tgaBuffer[12] = (byte)(w & 0xFF);
                tgaBuffer[13] = (byte)((w >> 8) & 0xFF);
                tgaBuffer[14] = (byte)(h & 0xFF);
                tgaBuffer[15] = (byte)((h >> 8) & 0xFF);
                tgaBuffer[16] = 32;
                tgaBuffer[17] = 8;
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
