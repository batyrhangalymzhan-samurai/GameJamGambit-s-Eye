using System;
using System.IO;
using Horse.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace Horse.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class HorseGame : MonoBehaviour
    {
        [SerializeField] ThemeData theme;

        const float BufferSeconds = .1f;
        const float FpsBucketSeconds = .5f;
        const float CameraPitchDeg = 56f;
        const float CameraFovDeg = 38f;
        readonly GameParams rules = GameParams.CreateDefault();
        PlayerProfile profile;
        string profilePath;
        GameSession session;
        RunStatsStore stats;
        RibbonView ribbon;
        RideHud hud;
        Camera view;
        AudioSource voice;
        AudioClip fallbackMimicEnter;
        InputAction press;
        MoveResult flight;
        Vector2 queuedTap;
        double expires, waitingSeconds;
        long firstMoveMs;
        float scroll, jumpProgress, impact, shake;
        int runFpsFrames, fpsBucketFrames;
        float runFpsSeconds, fpsBucketSeconds, runMinFps;
        bool jumping, buffered, pendingEnd, summary, courageArmed;
        bool sawClosedMimicFork, inMimicPhase;
        int currentMimicConfidence;
        Color backgroundMimic;
        Vector3 cameraHome;

        void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.orientation = ScreenOrientation.Portrait;
            var defaults = Resources.Load<ThemeData>("Dusk");
            if (!theme) theme = defaults;
            backgroundMimic = Color.Lerp(theme.background, new Color(.13f, .05f, .11f, 1f), .58f);
            fallbackMimicEnter = BuildMimicEnterClip();
            BuildCamera();
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            ribbon = new RibbonView(transform, theme, defaults, rules.Columns);
            hud = new RideHud(transform, theme, rules.CourageStreak);
            stats = new RunStatsStore(Application.persistentDataPath);
            profilePath = Path.Combine(Application.persistentDataPath, "player-profile.json");
            profile = LoadProfile();
            press = new InputAction("Landing", InputActionType.Button, "<Pointer>/press");
            press.performed += Tap;
            Restart();
        }

        PlayerProfile LoadProfile()
        {
            try
            {
                if (File.Exists(profilePath))
                {
                    var loaded = PlayerProfile.FromJson(File.ReadAllText(profilePath));
#if DEVELOPMENT_BUILD
                    Debug.Log($"RideProfile loaded runs={loaded.RunsPlayed} mimicForks={loaded.MimicForks}");
#endif
                    return loaded;
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Ride profile load failed, starting fresh: {error.Message}");
            }
#if DEVELOPMENT_BUILD
            Debug.Log("RideProfile fresh runs=0 mimicForks=0");
#endif
            return new PlayerProfile();
        }

        void SaveProfile()
        {
            try
            {
                string dir = Path.GetDirectoryName(profilePath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                string temporary = profilePath + ".tmp";
                File.WriteAllText(temporary, profile.ToJson(false));
                if (File.Exists(profilePath)) File.Replace(temporary, profilePath, null);
                else File.Move(temporary, profilePath);
#if DEVELOPMENT_BUILD
                Debug.Log($"RideProfile saved runs={profile.RunsPlayed} mimicForks={profile.MimicForks}");
#endif
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Ride profile save failed: {error.Message}");
            }
        }

        static AudioClip BuildMimicEnterClip()
        {
            const int sampleRate = 22050;
            const float seconds = .26f;
            int samples = (int)(sampleRate * seconds);
            var data = new float[samples];
            float phase = 0;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float freq = Mathf.Lerp(112f, 68f, t);
                phase += 2f * Mathf.PI * freq / sampleRate;
                float env = Mathf.Clamp01(t / .08f) * (1f - t) * (1f - t);
                float tone = Mathf.Sin(phase) * .72f + Mathf.Sin(phase * .5f) * .28f;
                data[i] = tone * env * .55f;
            }
            var clip = AudioClip.Create("MimicEnter", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        void BuildCamera()
        {
            var rig = new GameObject("Ride camera");
            rig.transform.SetParent(transform, false);
            view = rig.AddComponent<Camera>();
            rig.AddComponent<AudioListener>();
            rig.tag = "MainCamera";
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = theme.background;
            view.orthographic = false;
            view.fieldOfView = CameraFovDeg;
            view.allowHDR = view.allowMSAA = false;
            view.nearClipPlane = 1f;
            view.farClipPlane = 64f;
            rig.transform.rotation = Quaternion.Euler(CameraPitchDeg, 0, 0);
            FitCamera();
            var sun = new GameObject("Key light").AddComponent<Light>();
            sun.transform.SetParent(transform, false);
            sun.type = LightType.Directional;
            sun.color = theme.sunlight;
            sun.intensity = theme.intensity;
            sun.shadows = LightShadows.None;
            sun.transform.rotation = Quaternion.Euler(theme.lightAngles);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.65f, .68f, .7f);
        }

        void FitCamera()
        {
            // Perspective 56 deg behind-above camera: volumetric walls/torches/jaws/knight,
            // knight locked in the bottom quarter with at most 1 passed row below him,
            // and rows +1 / +2 clearly separated for effortless tap readability.
            float aspect = Mathf.Max(.1f, view.aspect);
            float tanHalfFov = Mathf.Tan(CameraFovDeg * .5f * Mathf.Deg2Rad);
            float sinPitch = Mathf.Sin(CameraPitchDeg * Mathf.Deg2Rad);
            float cosPitch = Mathf.Cos(CameraPitchDeg * Mathf.Deg2Rad);

            float halfWidthAtKnight = rules.Columns * .5f + .62f; // 5 tiles + left/right walls & torches
            float depthAtKnight = halfWidthAtKnight / (tanHalfFov * aspect);
            float rowViewportHeight = sinPitch / (2f * depthAtKnight * tanHalfFov);
            float knightViewportY = Mathf.Clamp(.055f + 1.55f * rowViewportHeight, .14f, .21f);

            float focusZ = (.5f - knightViewportY) * (2f * depthAtKnight * tanHalfFov) / sinPitch;
            float camDistance = depthAtKnight + focusZ * cosPitch;
            cameraHome = new Vector3(0f, 0f, focusZ) - view.transform.forward * camDistance;
        }

        void OnEnable() => press?.Enable();
        void OnDisable()
        {
            press?.Disable();
            buffered = false;
        }

        void Restart()
        {
            DetachSession();
            jumping = buffered = pendingEnd = summary = courageArmed = false;
            inMimicPhase = false;
            currentMimicConfidence = 0;
            jumpProgress = impact = shake = 0;
            waitingSeconds = 0;
            firstMoveMs = -1;
            runFpsFrames = fpsBucketFrames = 0;
            runFpsSeconds = fpsBucketSeconds = 0;
            runMinFps = float.PositiveInfinity;
            hud.Reset();
            int runSeed = Random.Range(0, int.MaxValue);
            ribbon.ResetRows(runSeed);
            scroll = 0;
            FitCamera();
            view.transform.position = cameraHome;
            ribbon.Pose(rules.Columns / 2, 0, 0, 0, 0);
            session = new GameSession(runSeed, profile, rules);
            session.OnRowSpawned += ribbon.SpawnRow;
            session.OnWindowStarted += ShowMoves;
            session.OnMoved += BeginJump;
            session.OnGameOver += GameOver;
            session.Start();
            scroll = Mathf.Max(session.Horse.Row, session.TapePosition + rules.StartLead);
            ribbon.Pose(session.Horse.Col, session.Horse.Row, 0, 0, scroll);
            ribbon.UpdateMarkVisibility(session.Horse, snapReveal: true);
            ribbon.SetStartPulse(true);
            UpdateStatus();
            PlaceTutorial();
        }

        void ShowMoves(WindowInfo window)
        {
            courageArmed = false;
            bool enteringMimic = window.Phase == WavePhase.Mimic;
            if (enteringMimic && !inMimicPhase)
            {
                Sound(theme.mimicEnter ? theme.mimicEnter : fallbackMimicEnter);
            }
            inMimicPhase = enteringMimic;
            ribbon.SetMimicPhase(inMimicPhase);

            var moves = session.GetLegalMoves();
            ribbon.ShowMoves(moves, window.IsFork, window.IsOpenPrediction ? window.OpenPrediction : null);
            ribbon.UpdateMarkVisibility(session.Horse, snapReveal: session.InputLog.Count == 0);
            if (window.IsMimic && !window.IsOpenPrediction && !sawClosedMimicFork)
            {
                sawClosedMimicFork = true;
                ribbon.ShowClosedFork(moves, view.transform.rotation);
            }
            currentMimicConfidence = window.MimicConfidencePercent;
            SyncPhaseBackdrop();
#if DEVELOPMENT_BUILD
            LogWindowMoves(window, moves);
#endif
        }

#if DEVELOPMENT_BUILD
        void LogWindowMoves(WindowInfo window, System.Collections.Generic.IReadOnlyList<LegalMove> moves)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append($"RideWin idx={window.Index} phase={window.Phase} fork={window.IsFork} mimic={window.IsMimic} open={window.IsOpenPrediction} openDir={(window.IsOpenPrediction ? window.OpenPrediction.Value.ToString() : "None")} conf={window.MimicConfidencePercent} moves=");
            for (int i = 0; i < moves.Count; i++)
            {
                var m = moves[i];
                Vector3 sp = view.WorldToScreenPoint(ribbon.LandingPoint(m.Target));
                int sx = Mathf.RoundToInt(sp.x);
                int sy = Mathf.RoundToInt(Screen.height - sp.y);
                if (i > 0) sb.Append(';');
                sb.Append($"{m.Dir}:{(m.HasMark ? 1 : 0)}:{sx},{sy}");
            }
            Debug.Log(sb.ToString());
        }
#endif

        void Tap(InputAction.CallbackContext context)
        {
            if (context.control.device is not Pointer pointer) return;
            Vector2 position = pointer.position.ReadValue();
            if (summary)
            {
                if (hud.IsExportTap(position))
                {
                    bool exported = stats.TryExport();
                    hud.ShowExportResult(exported);
                }
                else Restart();
                return;
            }
            if (pendingEnd) return;
            if (jumping)
            {
                queuedTap = position;
                expires = context.time + BufferSeconds;
                buffered = true;
                return;
            }
            TryMoveAt(position);
        }

        void TryMoveAt(Vector2 position)
        {
            var moves = session.GetLegalMoves();
            if (moves.Count == 0) return;
            Ray ray = view.ScreenPointToRay(position);
            var board = new Plane(transform.up, transform.position);
            if (!board.Raycast(ray, out float distance)) return;
            Cell target = ribbon.CellAt(ray.GetPoint(distance));
            for (int i = 0; i < moves.Count; i++)
            {
                var move = moves[i];
                if (move.Target != target) continue;
                session.TryMove(move.Dir);
                return;
            }
        }

        void BeginJump(MoveResult result)
        {
            if (!result.Landed) return;
            if (firstMoveMs < 0)
            {
                firstMoveMs = (long)(waitingSeconds * 1000);
                ribbon.SetStartPulse(false);
            }
            hud.ShowTutorial(session.InputLog.Count < 3);
            flight = result;
            jumpProgress = 0;
            impact = 0;
            jumping = true;
            courageArmed |= result.CourageTriggered;
            ribbon.ShowMoves(session.GetLegalMoves(), false);
            currentMimicConfidence = 0;
            SyncPhaseBackdrop();
            Sound(theme.jump);
        }

        void GameOver(RunSummary run)
        {
            profile.RecordRun(session);
            SaveProfile();
            ComputeRunFps(out float avgFps, out float minFps);
            if (!stats.Record(run, firstMoveMs, avgFps, minFps))
                hud.ShowStatsSaveError();
            pendingEnd = true;
            buffered = false;
            inMimicPhase = false;
            currentMimicConfidence = 0;
            ribbon.SetStartPulse(false);
            ribbon.SetMimicPhase(false);
            hud.ShowTutorial(false);
            ribbon.HideClosedFork();
            ribbon.ShowMoves(session.GetLegalMoves(), false);
            SyncPhaseBackdrop();
            if (!jumping) ShowSummary();
        }

        void SampleRunFps(float unscaledDt)
        {
            if (unscaledDt <= 0f || unscaledDt > .5f) return;
            runFpsFrames++;
            runFpsSeconds += unscaledDt;
            fpsBucketFrames++;
            fpsBucketSeconds += unscaledDt;
            if (fpsBucketSeconds >= FpsBucketSeconds)
            {
                float bucketFps = fpsBucketFrames / fpsBucketSeconds;
                if (bucketFps < runMinFps) runMinFps = bucketFps;
                fpsBucketFrames = 0;
                fpsBucketSeconds = 0f;
            }
        }

        void ComputeRunFps(out float avgFps, out float minFps)
        {
            avgFps = runFpsSeconds > 0f ? runFpsFrames / runFpsSeconds : 0f;
            if (fpsBucketSeconds >= .2f)
            {
                float tailFps = fpsBucketFrames / fpsBucketSeconds;
                if (tailFps < runMinFps) runMinFps = tailFps;
            }
            minFps = float.IsFinite(runMinFps) ? Mathf.Min(runMinFps, avgFps) : avgFps;
        }

        void ShowSummary()
        {
            summary = true;
            hud.End(session.Summary);
            Sound(theme.end);
#if DEVELOPMENT_BUILD
            Debug.Log($"RideDossier score={session.Summary.Score} moves={session.Summary.MovesTotal} read={session.Summary.ReadCount} fooled={session.Summary.FooledCount}");
#endif
        }

        void Sound(AudioClip clip)
        {
            if (clip) voice.PlayOneShot(clip);
        }

        void SyncPhaseBackdrop()
        {
            Color bg = Color.Lerp(theme.background, backgroundMimic, ribbon.MimicTintBlend);
            view.backgroundColor = bg;
            hud.SetMimicEye(currentMimicConfidence, inMimicPhase, bg);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            float unscaledDt = Time.unscaledDeltaTime;
            FitCamera();
            if (!pendingEnd)
            {
                if (firstMoveMs < 0)
                    waitingSeconds += unscaledDt;
                else
                {
                    SampleRunFps(unscaledDt);
                    session.Tick(dt);
                }
            }
            if (jumping)
            {
                float duration = rules.JumpDurationMs / 1000f;
                jumpProgress = pendingEnd && duration > 0
                    ? Mathf.Min(1, jumpProgress + dt / duration)
                    : session.IsJumping ? session.JumpProgress : 1;
                AnimateJump();
            }
            else
            {
                if (!pendingEnd && firstMoveMs >= 0)
                {
                    scroll = Mathf.Max(session.Horse.Row, session.TapePosition + rules.StartLead);
                    ribbon.SweepBefore(Mathf.Max(session.SweepRow, session.Horse.Row - 1));
                }
                impact = Mathf.Max(0, impact - dt);
                float squash = .21f * Mathf.Sin(Mathf.PI * impact / .09f);
                ribbon.Pose(session.Horse.Col, session.Horse.Row, 0, squash, scroll);
            }
            shake = Mathf.Max(0, shake - dt);
            view.transform.position = cameraHome + new Vector3(
                .085f * Mathf.Sin(shake * 110), .045f * Mathf.Sin(shake * 154), 0) * (shake / .18f);
            ribbon.AnimateVisuals(dt);
            SyncPhaseBackdrop();
            PlaceTutorial();
            UpdateStatus();
            hud.Animate(unscaledDt);
#if DEVELOPMENT_BUILD
            hud.SampleFps(unscaledDt, pendingEnd ? "dossier" : firstMoveMs < 0 ? "idle" : "play");
#endif
        }

        void PlaceTutorial()
        {
            if (pendingEnd || session.InputLog.Count >= 3) return;
            var moves = session.GetLegalMoves();
            if (moves.Count == 0) return;
            float top = 0;
            for (int i = 0; i < moves.Count; i++)
                top = Mathf.Max(top, view.WorldToViewportPoint(ribbon.LandingPoint(moves[i].Target)).y);
            hud.PlaceTutorial(Mathf.Min(Mathf.Max(.58f, top + .16f), hud.BoardTopViewportY - .06f));
        }

        void UpdateStatus() => hud.Status(session.Score, (float)session.Energy / session.MaxEnergy,
            session.FooledStreak, !pendingEnd && (courageArmed || session.IsCourageActive));

        void AnimateJump()
        {
            const float preparation = .136f;
            float t = Mathf.InverseLerp(preparation, 1, jumpProgress);
            float arch = 4 * t * (1 - t);
            float prep = jumpProgress < preparation ? .24f * Mathf.Sin(Mathf.PI * jumpProgress / preparation) : 0;
            float lateral = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.20f, 1, t));
            float forward = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .83f, t));
            float column = Mathf.Lerp(flight.From.Col, flight.To.Col, lateral);
            float row = Mathf.Lerp(flight.From.Row, flight.To.Row, forward);
            scroll = Mathf.Max(row, session.TapePosition + rules.StartLead);
            ribbon.SweepBefore(Mathf.Max(session.SweepRow, flight.From.Row - 1));
            ribbon.Pose(column, row, .83f * arch, prep - .075f * arch, scroll);
            if (jumpProgress < 1) return;

            jumping = false;
            scroll = Mathf.Max(flight.To.Row, session.TapePosition + rules.StartLead);
            ribbon.SweepBefore(Mathf.Max(session.SweepRow, flight.To.Row - 1));
            ribbon.Pose(flight.To.Col, flight.To.Row, 0, 0, scroll);
            ribbon.TriggerKnightLand();
            impact = .09f;
            if (flight.Predicted)
            {
                shake = .18f;
                ribbon.TriggerMimicBite(flight.To);
            }
            else if (flight.Hit)
            {
                Color flashCol = flight.IsBluff ? theme.bluffGlow
                    : flight.Fooled ? theme.amber
                    : theme.mint;
                ribbon.ConsumeMark(flight.To, flashCol);
            }
            ribbon.UpdateMarkVisibility(flight.To, snapReveal: false);
            Sound(flight.IsBluff ? theme.bluffSound : flight.Fooled ? theme.fooledSound : flight.Predicted ? theme.read : theme.land);
            hud.Feedback(flight, view.WorldToScreenPoint(ribbon.LandingPoint(flight.To)));
#if DEVELOPMENT_BUILD
            Debug.Log($"RideLand to={flight.To} hit={flight.Hit} pred={flight.Predicted} fooled={flight.Fooled} bluff={flight.IsBluff} energy={flight.Energy} score={session.Score} moves={session.InputLog.Count}");
#endif
            if (pendingEnd) { ShowSummary(); return; }
            bool playNext = buffered && InputState.currentTime <= expires;
            buffered = false;
            if (playNext) TryMoveAt(queuedTap);
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) buffered = false;
        }

        void DetachSession()
        {
            if (session == null) return;
            session.OnRowSpawned -= ribbon.SpawnRow;
            session.OnWindowStarted -= ShowMoves;
            session.OnMoved -= BeginJump;
            session.OnGameOver -= GameOver;
        }

        void OnDestroy()
        {
            press?.Dispose();
            DetachSession();
            ribbon?.Dispose();
            if (fallbackMimicEnter) Destroy(fallbackMimicEnter);
        }
    }
}
