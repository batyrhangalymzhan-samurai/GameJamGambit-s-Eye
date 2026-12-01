using System;
using System.IO;
using Horse.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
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
        const float IntroDuration = 1.25f;
        const float DramaticSlowDuration = .25f;
        const float DramaticSlowScale = .35f;
        const float DeathOrbitDuration = 1.05f;
        const float QualityProbeWarmup = .60f;
        const float QualityProbeDuration = 10.0f;
        const float QualityAutoThresholdFps = 45f;
        const string PrefQualityManual = "HorseQualityManual";
        const string PrefFastMode = "HorseFastMode";

        readonly GameParams rules = GameParams.CreateDefault();
        PlayerProfile profile;
        string profilePath;
        GameSession session;
        RunStatsStore stats;
        RibbonView ribbon;
        RideHud hud;
        Camera view;
        UniversalAdditionalCameraData urpCam;
        Volume postVolume;
        Light keyLight;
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

        // Cinematic camera moments (stable during regular hops!)
        bool inIntro, inDeathOrbit;
        float introTime, deathOrbitTime;
        float dramaticSlowRemaining, dramaticPushBlend, courageZoomBlend;

        // Adaptive / manual quality mode (High URP Bloom + 3 point lights vs Fast emission + light pools)
        bool fastMode, qualityUserManual, qualityAutoChecked;
        float qualityWarmupSeconds, qualityProbeSeconds;
        int qualityProbeFrames;

        bool jumping, buffered, pendingEnd, summary, courageArmed;
        bool sawClosedMimicFork, inMimicPhase;
        int currentMimicConfidence;
        Color backgroundMimic, fogCalm, fogMimic;
        Vector3 cameraHome;
        Quaternion cameraHomeRot;

        void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.orientation = ScreenOrientation.Portrait;
            var defaults = Resources.Load<ThemeData>("Dusk");
            if (!theme) theme = defaults;
            backgroundMimic = Color.Lerp(theme.background, new Color(.14f, .04f, .12f, 1f), .62f);
            fogCalm = theme.fogColor.a > 0 ? theme.fogColor : new Color32(11, 27, 36, 255);
            fogMimic = theme.fogMimicColor.a > 0 ? theme.fogMimicColor : new Color32(28, 13, 28, 255);
            fallbackMimicEnter = BuildMimicEnterClip();
            BuildCamera(defaults);
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            ribbon = new RibbonView(transform, theme, defaults, rules.Columns);
            hud = new RideHud(transform, theme, rules.CourageStreak);
            stats = new RunStatsStore(Application.persistentDataPath);
            profilePath = Path.Combine(Application.persistentDataPath, "player-profile.json");
            profile = LoadProfile();
            InitQualityMode();
            press = new InputAction("Landing", InputActionType.Button, "<Pointer>/press");
            press.performed += Tap;
            Restart();
        }

        void InitQualityMode()
        {
            qualityUserManual = PlayerPrefs.GetInt(PrefQualityManual, 0) == 1;
            bool savedFast = qualityUserManual && PlayerPrefs.GetInt(PrefFastMode, 0) == 1;
            qualityAutoChecked = qualityUserManual;
            ApplyQualityMode(savedFast, qualityUserManual ? "saved" : "init", 0f);
        }

        void ApplyQualityMode(bool fast, string reason, float measuredFps)
        {
            fastMode = fast;
            if (urpCam) urpCam.renderPostProcessing = !fast;
            if (view) view.allowHDR = !fast;
            if (postVolume) postVolume.enabled = !fast;
            if (keyLight) keyLight.intensity = fast ? theme.intensity * 1.18f : theme.intensity;
            ribbon?.SetFastMode(fast);
            hud?.SetQualityMode(fast);
#if DEVELOPMENT_BUILD
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            Debug.Log($"RideQuality mode={(fast ? "Fast" : "High")} reason={reason} avgFps={measuredFps.ToString("0.0", culture)}");
#endif
        }

        void SampleQualityAutoGuard(float unscaledDt)
        {
            if (fastMode || qualityAutoChecked || qualityUserManual) return;
            if (qualityWarmupSeconds < QualityProbeWarmup)
            {
                qualityWarmupSeconds += unscaledDt;
                return;
            }
            qualityProbeSeconds += unscaledDt;
            qualityProbeFrames++;
            if (qualityProbeSeconds < QualityProbeDuration) return;

            qualityAutoChecked = true;
            float avgFps = qualityProbeFrames / Mathf.Max(.1f, qualityProbeSeconds);
            if (avgFps < QualityAutoThresholdFps)
                ApplyQualityMode(true, "auto", avgFps);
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

        void BuildCamera(ThemeData defaults)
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
            view.allowHDR = true;
            view.allowMSAA = false;
            view.nearClipPlane = 1f;
            view.farClipPlane = 64f;

            // Enable URP Post-Processing (Bloom, ACES Tonemapping, Color Grading, Vignette) + fast mobile FXAA
            urpCam = rig.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            urpCam.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            urpCam.requiresColorOption = CameraOverrideOption.Off;
            urpCam.requiresDepthOption = CameraOverrideOption.Off;

            VolumeProfile postProfile = theme.postProcessProfile
                ? theme.postProcessProfile
                : (defaults ? defaults.postProcessProfile : null);
            if (postProfile)
            {
                var volGo = new GameObject("PostProcessVolume");
                volGo.transform.SetParent(transform, false);
                postVolume = volGo.AddComponent<Volume>();
                postVolume.isGlobal = true;
                postVolume.priority = 1f;
                postVolume.sharedProfile = postProfile;
            }

            cameraHomeRot = Quaternion.Euler(CameraPitchDeg, 0, 0);
            rig.transform.rotation = cameraHomeRot;
            FitCamera();

            // Key directional light (cool-teal moonlight tint matching dungeon art direction)
            keyLight = new GameObject("Key light").AddComponent<Light>();
            keyLight.transform.SetParent(transform, false);
            keyLight.type = LightType.Directional;
            keyLight.color = theme.sunlight;
            keyLight.intensity = theme.intensity;
            keyLight.shadows = LightShadows.None;
            keyLight.transform.rotation = Quaternion.Euler(theme.lightAngles);

            // Subtle atmospheric dungeon distance fog
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.22f, .34f, .40f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fogCalm;
            RenderSettings.fogStartDistance = 22.5f;
            RenderSettings.fogEndDistance = 32.5f;
        }

        void FitCamera()
        {
            // Perspective 56 deg behind-above camera: volumetric walls/torches/jaws/knight,
            // knight locked in the bottom quarter with at most 1 passed row below him.
            float aspect = Mathf.Max(.1f, view.aspect);
            float tanHalfFov = Mathf.Tan(CameraFovDeg * .5f * Mathf.Deg2Rad);
            float sinPitch = Mathf.Sin(CameraPitchDeg * Mathf.Deg2Rad);
            float cosPitch = Mathf.Cos(CameraPitchDeg * Mathf.Deg2Rad);

            float halfWidthAtKnight = rules.Columns * .5f + .82f; // 5 tiles + curbs + walls + torches
            float depthAtKnight = halfWidthAtKnight / (tanHalfFov * aspect);
            float rowViewportHeight = sinPitch / (2f * depthAtKnight * tanHalfFov);
            float knightViewportY = Mathf.Clamp(.055f + 1.55f * rowViewportHeight, .14f, .21f);

            float focusZ = (.5f - knightViewportY) * (2f * depthAtKnight * tanHalfFov) / sinPitch;
            float camDistance = depthAtKnight + focusZ * cosPitch;
            Vector3 homeForward = cameraHomeRot * Vector3.forward;
            cameraHome = new Vector3(0f, 0f, focusZ) - homeForward * camDistance;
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

            // Start cinematic fly-in (1.25s, gameplay taps locked until complete!)
            inIntro = true;
            introTime = 0f;
            inDeathOrbit = false;
            deathOrbitTime = 0f;
            dramaticSlowRemaining = 0f;
            dramaticPushBlend = 0f;
            courageZoomBlend = 0f;

            hud.Reset();
            hud.ShowTutorial(false); // Shown right after intro fly-in finishes
            int runSeed = Random.Range(0, int.MaxValue);
            ribbon.ResetRows(runSeed);
            scroll = 0;
            FitCamera();
            view.transform.SetPositionAndRotation(cameraHome, cameraHomeRot);
            view.fieldOfView = CameraFovDeg;
            ribbon.Pose(rules.Columns / 2, 0, 0, 0, 0);

            // Core 0.4.1: explicitly pass profile.RunsPlayed for soft-start / newbie forgiveness
            session = new GameSession(runSeed, profile, rules, runsPlayed: profile.RunsPlayed);
            session.OnRowSpawned += ribbon.SpawnRow;
            session.OnWindowStarted += ShowMoves;
            session.OnMoved += BeginJump;
            session.OnGameOver += GameOver;
            session.Start();
            scroll = Mathf.Max(session.Horse.Row, session.TapePosition + rules.StartLead);
            ribbon.Pose(session.Horse.Col, session.Horse.Row, 0, 0, scroll);
            ribbon.UpdateMarkVisibility(session.Horse, snapReveal: true);
            ribbon.SetStartPulse(false);
            ApplyCameraPose(0f); // Position immediately at intro start frame
            UpdateStatus();
#if DEVELOPMENT_BUILD
            Debug.Log($"RideSession seed={runSeed} runsPlayed={profile.RunsPlayed} newbie={session.IsNewbieRun}");
#endif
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
                ribbon.ShowClosedFork(moves, cameraHomeRot);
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
            // Temporarily evaluate against home camera pose if intro is still playing (window 0)
            Vector3 savedPos = view.transform.position;
            Quaternion savedRot = view.transform.rotation;
            float savedFov = view.fieldOfView;
            if (inIntro)
            {
                view.transform.SetPositionAndRotation(cameraHome, cameraHomeRot);
                view.fieldOfView = CameraFovDeg;
            }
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
            if (inIntro)
            {
                view.transform.SetPositionAndRotation(savedPos, savedRot);
                view.fieldOfView = savedFov;
            }
            Debug.Log(sb.ToString());
        }
#endif

        void Tap(InputAction.CallbackContext context)
        {
            if (context.control.device is not Pointer pointer) return;
            Vector2 position = pointer.position.ReadValue();
            if (hud.IsQualityTap(position))
            {
                qualityUserManual = true;
                qualityAutoChecked = true;
                bool nextFast = !fastMode;
                PlayerPrefs.SetInt(PrefQualityManual, 1);
                PlayerPrefs.SetInt(PrefFastMode, nextFast ? 1 : 0);
                PlayerPrefs.Save();
                ApplyQualityMode(nextFast, "manual", 0f);
                return;
            }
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
            // Input locked during start cinematic fly-in and during death orbit!
            if (inIntro || pendingEnd) return;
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
            ribbon.SetKnightHeading(result.From, result.To);
            ribbon.ShowJumpTrajectory(result.From, result.To);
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
            if (!jumping) BeginDeathOrbit();
        }

        void BeginDeathOrbit()
        {
            if (inDeathOrbit || summary) return;
            inDeathOrbit = true;
            deathOrbitTime = 0f;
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
            inDeathOrbit = false;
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
            float blend = ribbon.MimicTintBlend;
            Color bg = Color.Lerp(theme.background, backgroundMimic, blend);
            Color fog = Color.Lerp(fogCalm, fogMimic, blend);
            view.backgroundColor = fog;
            RenderSettings.fogColor = fog;
            hud.SetMimicEye(currentMimicConfidence, inMimicPhase, bg);
        }

        void Update()
        {
            float rawDt = Time.deltaTime;
            float unscaledDt = Time.unscaledDeltaTime;
            SampleQualityAutoGuard(unscaledDt);
            FitCamera();

            // Micro slow-motion timer (0.25s real-time on BLUFF or Mimic bite)
            float simScale = 1f;
            if (dramaticSlowRemaining > 0f)
            {
                dramaticSlowRemaining = Mathf.Max(0f, dramaticSlowRemaining - unscaledDt);
                simScale = DramaticSlowScale;
            }
            float simDt = rawDt * simScale;

            // 1. Start cinematic fly-in (1.25s)
            if (inIntro)
            {
                introTime += unscaledDt;
                if (introTime >= IntroDuration)
                {
                    inIntro = false;
                    introTime = IntroDuration;
                    hud.ShowTutorial(true);
                    ribbon.SetStartPulse(true);
                    PlaceTutorial();
#if DEVELOPMENT_BUILD
                    Vector2 qPos = hud.QualityButtonScreenCenter();
                    Debug.Log($"RideIntroDone qualityBtn={Mathf.RoundToInt(qPos.x)},{Mathf.RoundToInt(qPos.y)}");
#endif
                }
            }
            else if (!pendingEnd)
            {
                if (firstMoveMs < 0)
                    waitingSeconds += unscaledDt;
                else
                {
                    SampleRunFps(unscaledDt);
                    session.Tick(simDt);
                }
            }

            if (jumping)
            {
                float duration = rules.JumpDurationMs / 1000f;
                jumpProgress = pendingEnd && duration > 0
                    ? Mathf.Min(1, jumpProgress + simDt / duration)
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
                impact = Mathf.Max(0, impact - simDt);
                float squash = .21f * Mathf.Sin(Mathf.PI * impact / .09f);
                ribbon.Pose(session.Horse.Col, session.Horse.Row, 0, squash, scroll);
            }

            // Death orbit (runs after any final 0.25s bite slow-mo finishes, then opens Dossier)
            if (inDeathOrbit && dramaticSlowRemaining <= 0f)
            {
                deathOrbitTime += unscaledDt;
                if (deathOrbitTime >= DeathOrbitDuration)
                    ShowSummary();
            }

            shake = Mathf.Max(0, shake - unscaledDt);
            ApplyCameraPose(unscaledDt);

            ribbon.AnimateVisuals(simDt);
            SyncPhaseBackdrop();
            if (!inIntro) PlaceTutorial();
            UpdateStatus();
            hud.Animate(unscaledDt);
#if DEVELOPMENT_BUILD
            hud.SampleFps(unscaledDt, summary ? "dossier" : (inIntro || firstMoveMs < 0) ? "idle" : "play");
#endif
        }

        void ApplyCameraPose(float unscaledDt)
        {
            // Smooth push-in on BLUFF / Mimic bite, smooth pull-back on Courage
            float pushTarget = dramaticSlowRemaining > 0f ? 1f : 0f;
            dramaticPushBlend = Mathf.MoveTowards(dramaticPushBlend, pushTarget, unscaledDt / (pushTarget > dramaticPushBlend ? .09f : .30f));

            bool courageActive = !pendingEnd && (courageArmed || (session != null && session.IsCourageActive));
            float courageTarget = courageActive ? 1f : 0f;
            courageZoomBlend = Mathf.MoveTowards(courageZoomBlend, courageTarget, unscaledDt / .45f);

            Vector3 homeForward = cameraHomeRot * Vector3.forward;
            Vector3 pos = cameraHome;
            Quaternion rot = cameraHomeRot;
            float fov = CameraFovDeg;

            if (inIntro)
            {
                float t = Mathf.Clamp01(introTime / IntroDuration);
                float ease = 1f - Mathf.Pow(1f - t, 3f); // Ease-out cubic glide into gameplay framing
                Vector3 lookTarget = new Vector3(0f, .25f, 3.6f);
                Vector3 introStartPos = cameraHome + new Vector3(3.1f, -2.1f, 3.6f);
                Quaternion introStartRot = Quaternion.LookRotation((lookTarget - introStartPos).normalized, Vector3.up);
                pos = Vector3.Lerp(introStartPos, cameraHome, ease);
                rot = Quaternion.Slerp(introStartRot, cameraHomeRot, ease);
                fov = Mathf.Lerp(CameraFovDeg + 5f, CameraFovDeg, ease);
            }
            else if (inDeathOrbit)
            {
                float t = Mathf.Clamp01(deathOrbitTime / DeathOrbitDuration);
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                // Smooth cinematic orbit centered on knight & corridor before opening Dossier
                Vector3 lookTarget = ribbon.ActorWorldPosition + new Vector3(0f, .35f, 2.2f);
                Vector3 offset = cameraHome - lookTarget;
                Quaternion orbitYaw = Quaternion.Euler(0f, 18f * ease, 0f);
                pos = lookTarget + orbitYaw * offset + (orbitYaw * homeForward) * (2.1f * ease) + new Vector3(0f, -1.6f * ease, 0f);
                Quaternion orbitRot = Quaternion.LookRotation((lookTarget - pos).normalized, Vector3.up);
                rot = Quaternion.Slerp(cameraHomeRot, orbitRot, ease);
                fov = Mathf.Lerp(CameraFovDeg, CameraFovDeg - 2.5f, ease);
            }
            else
            {
                // Stable gameplay camera + subtle cinematic push-in (bluff/bite) or pull-back (courage)
                float pushEase = dramaticPushBlend * dramaticPushBlend * (3f - 2f * dramaticPushBlend);
                float courageEase = courageZoomBlend * courageZoomBlend * (3f - 2f * courageZoomBlend);
                pos += homeForward * (1.85f * pushEase - 1.45f * courageEase);
                fov += -3.5f * pushEase + 2.5f * courageEase;
            }

            if (shake > 0f)
            {
                pos += new Vector3(.085f * Mathf.Sin(shake * 110f), .045f * Mathf.Sin(shake * 154f), 0f) * (shake / .18f);
            }

            view.transform.SetPositionAndRotation(pos, rot);
            view.fieldOfView = fov;
        }

        void PlaceTutorial()
        {
            if (pendingEnd || inIntro || session.InputLog.Count >= 3) return;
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
            ribbon.UpdateJumpTrajectoryProgress(jumpProgress);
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
                dramaticSlowRemaining = DramaticSlowDuration;
                ribbon.TriggerMimicBite(flight.To);
            }
            else if (flight.Hit)
            {
                if (flight.IsBluff)
                    dramaticSlowRemaining = DramaticSlowDuration;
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
            if (pendingEnd) { BeginDeathOrbit(); return; }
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
