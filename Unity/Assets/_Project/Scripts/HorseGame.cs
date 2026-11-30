using Horse.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;

namespace Horse.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class HorseGame : MonoBehaviour
    {
        [SerializeField] ThemeData theme;

        const float BufferSeconds = .1f;
        readonly GameParams rules = GameParams.CreateDefault();
        readonly PlayerProfile profile = new PlayerProfile();
        GameSession session;
        RunStatsStore stats;
        RibbonView ribbon;
        RideHud hud;
        Camera view;
        AudioSource voice;
        InputAction press;
        MoveResult flight;
        Vector2 queuedTap;
        double expires, waitingSeconds;
        long firstMoveMs;
        float scroll, jumpProgress, impact, shake;
        bool jumping, buffered, pendingEnd, summary, courageArmed;
        bool sawClosedMimicFork;
        Vector3 cameraHome;

        void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.orientation = ScreenOrientation.Portrait;
            var defaults = Resources.Load<ThemeData>("Dusk");
            if (!theme) theme = defaults;
            BuildCamera();
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            ribbon = new RibbonView(transform, theme, defaults, rules.Columns);
            hud = new RideHud(transform, theme, rules.CourageStreak);
            stats = new RunStatsStore(Application.persistentDataPath);
            press = new InputAction("Landing", InputActionType.Button, "<Pointer>/press");
            press.performed += Tap;
            Restart();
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
            view.orthographic = true;
            view.allowHDR = view.allowMSAA = false;
            view.nearClipPlane = .3f;
            view.farClipPlane = 43;
            rig.transform.rotation = Quaternion.Euler(60, 0, 0);
            cameraHome = new Vector3(0, 0, 1.15f) - rig.transform.forward*18;
            rig.transform.position = cameraHome;
            FitCamera();
            var sun = new GameObject("Key light").AddComponent<Light>();
            sun.transform.SetParent(transform, false);
            sun.type = LightType.Directional;
            sun.color = theme.sunlight;
            sun.intensity = theme.intensity;
            sun.shadows = LightShadows.None;
            sun.transform.rotation = Quaternion.Euler(theme.lightAngles);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.65f,.68f,.7f);
        }

        void FitCamera() => view.orthographicSize = Mathf.Max(3.9f, (rules.Columns * .5f + .44f) / Mathf.Max(.1f, view.aspect));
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
            jumpProgress = impact = shake = 0;
            waitingSeconds = 0;
            firstMoveMs = -1;
            hud.Reset();
            ribbon.ResetRows();
            session = new GameSession(Random.Range(0, int.MaxValue), profile, rules);
            session.OnRowSpawned += ribbon.SpawnRow;
            session.OnWindowStarted += ShowMoves;
            session.OnMoved += BeginJump;
            session.OnGameOver += GameOver;
            session.Start();
            scroll = session.TapePosition + rules.StartLead;
            view.transform.position = cameraHome;
            ribbon.PlaceMimicWall(view, hud.MimicWallViewportY);
            ribbon.Pose(session.Horse.Col, session.Horse.Row, 0, 0, scroll);
            UpdateStatus();
            PlaceTutorial();
        }

        void ShowMoves(WindowInfo window)
        {
            courageArmed = false;
            var moves = session.GetLegalMoves();
            ribbon.ShowMoves(moves, window.IsFork, window.IsOpenPrediction ? window.OpenPrediction : null);
            if (window.IsMimic && !window.IsOpenPrediction && !sawClosedMimicFork)
            {
                sawClosedMimicFork = true;
                ribbon.ShowClosedFork(moves, view.transform.rotation);
            }
            ribbon.ShowMimicConfidence(window.MimicConfidencePercent);
        }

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
            if (firstMoveMs < 0) firstMoveMs = (long)(waitingSeconds * 1000);
            hud.ShowTutorial(session.InputLog.Count < 3);
            flight = result;
            jumpProgress = 0;
            impact = 0;
            jumping = true;
            courageArmed |= result.CourageTriggered;
            ribbon.ShowMoves(session.GetLegalMoves(), false);
            ribbon.ShowMimicConfidence(0);
            Sound(theme.jump);
        }

        void GameOver(RunSummary run)
        {
            profile.RecordRun(session);
            if (!stats.Record(run, firstMoveMs))
                hud.ShowStatsSaveError();
            pendingEnd = true;
            buffered = false;
            hud.ShowTutorial(false);
            ribbon.HideClosedFork();
            ribbon.ShowMoves(session.GetLegalMoves(), false);
            ribbon.ShowMimicConfidence(0);
            if (!jumping) ShowSummary();
        }

        void ShowSummary()
        {
            summary = true;
            hud.End(session.Summary);
            Sound(theme.end);
        }

        void Sound(AudioClip clip)
        {
            if (clip) voice.PlayOneShot(clip);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            FitCamera();
            if (!pendingEnd)
            {
                if (firstMoveMs < 0)
                    waitingSeconds += Time.unscaledDeltaTime;
                else
                {
                    session.Tick(dt);
                    scroll = session.TapePosition + rules.StartLead;
                    ribbon.SweepBefore(session.SweepRow);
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
                impact = Mathf.Max(0, impact - dt);
                float squash = .21f * Mathf.Sin(Mathf.PI * impact/.09f);
                ribbon.Pose(session.Horse.Col, session.Horse.Row, 0, squash, scroll);
            }
            shake = Mathf.Max(0, shake - dt);
            view.transform.position = cameraHome + new Vector3(
                .085f*Mathf.Sin(shake*110), .045f*Mathf.Sin(shake*154), 0)*(shake/.18f);
            ribbon.PlaceMimicWall(view, hud.MimicWallViewportY);
            ribbon.AnimateMimicMarkers(dt);
            PlaceTutorial();
            UpdateStatus();
            hud.Animate(Time.unscaledDeltaTime);
#if DEVELOPMENT_BUILD
            hud.SampleFps(Time.unscaledDeltaTime, pendingEnd ? "dossier" : firstMoveMs < 0 ? "idle" : "play");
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
            hud.PlaceTutorial(Mathf.Min(Mathf.Max(.64f, top + .082f), hud.MimicWallViewportY - .065f));
        }

        void UpdateStatus() => hud.Status(session.Score, (float)session.Energy / session.MaxEnergy,
            session.FooledStreak, !pendingEnd && (courageArmed || session.IsCourageActive));

        void AnimateJump()
        {
            const float preparation = .136f;
            float t = Mathf.InverseLerp(preparation, 1, jumpProgress);
            float arch = 4*t*(1-t);
            float prep = jumpProgress < preparation ? .24f*Mathf.Sin(Mathf.PI*jumpProgress/preparation) : 0;
            float lateral = Mathf.SmoothStep(0,1, Mathf.InverseLerp(.20f,1,t));
            float forward = Mathf.SmoothStep(0,1, Mathf.InverseLerp(0,.83f,t));
            float column = Mathf.Lerp(flight.From.Col, flight.To.Col, lateral);
            float row = Mathf.Lerp(flight.From.Row, flight.To.Row, forward);
            ribbon.Pose(column, row, .83f*arch, prep - .075f*arch, scroll);
            if (jumpProgress < 1) return;

            jumping = false;
            impact = .09f;
            if (flight.Predicted) shake = .18f;
            Sound(flight.IsBluff ? theme.bluffSound : flight.Fooled ? theme.fooledSound : flight.Predicted ? theme.read : theme.land);
            hud.Feedback(flight, view.WorldToScreenPoint(ribbon.LandingPoint(flight.To)));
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
        }
    }
}
