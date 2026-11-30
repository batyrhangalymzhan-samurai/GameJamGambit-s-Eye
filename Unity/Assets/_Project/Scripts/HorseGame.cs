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

        const float JumpSeconds = .25f, BufferSeconds = .1f;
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
        JumpDir queued;
        int queuedWindow;
        double expires;
        float scroll, elapsed, impact, shake;
        bool jumping, buffered, pendingEnd, summary, ownsTheme, courageArmed;
        Vector3 cameraHome;

        void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.orientation = ScreenOrientation.Portrait;
            if (!theme)
            {
                theme = ScriptableObject.CreateInstance<ThemeData>();
                ownsTheme = true;
            }
            BuildCamera();
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            ribbon = new RibbonView(transform, theme, rules.Columns);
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
            elapsed = impact = shake = 0;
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
        }

        void ShowMoves(WindowInfo window)
        {
            courageArmed = false;
            ribbon.ShowMoves(session.GetLegalMoves(), window.IsFork);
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
                if (jumping)
                {
                    queued = move.Dir;
                    queuedWindow = session.WindowIndex;
                    expires = context.time + BufferSeconds;
                    buffered = true;
                }
                else
                {
                    session.TryMove(move.Dir);
                }
                return;
            }
        }

        void BeginJump(MoveResult result)
        {
            if (!result.Landed) return;
            flight = result;
            elapsed = 0;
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
            if (!stats.Record(run, session.InputLog))
                hud.ShowStatsSaveError();
            pendingEnd = true;
            buffered = false;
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
                session.Tick(dt);
                scroll = Mathf.MoveTowards(scroll, session.TapePosition + rules.StartLead, 8f * dt);
                ribbon.SweepBefore(session.SweepRow);
            }
            if (jumping) AnimateJump(dt);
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
            UpdateStatus();
            hud.Animate(Time.unscaledDeltaTime);
        }

        void UpdateStatus() => hud.Status(session.Score, (float)session.Energy / session.MaxEnergy,
            session.FooledStreak, !pendingEnd && (courageArmed || session.IsCourageActive));

        void AnimateJump(float dt)
        {
            elapsed += dt;
            float t = Mathf.Clamp01((elapsed-.034f)/(JumpSeconds-.034f));
            float arch = 4*t*(1-t);
            float prep = elapsed < .034f ? .24f*Mathf.Sin(Mathf.PI*elapsed/.034f) : 0;
            float lateral = Mathf.SmoothStep(0,1, Mathf.InverseLerp(.20f,1,t));
            float forward = Mathf.SmoothStep(0,1, Mathf.InverseLerp(0,.83f,t));
            float column = Mathf.Lerp(flight.From.Col, flight.To.Col, lateral);
            float row = Mathf.Lerp(flight.From.Row, flight.To.Row, forward);
            ribbon.Pose(column, row, .83f*arch, prep - .075f*arch, scroll);
            if (elapsed < JumpSeconds) return;

            jumping = false;
            impact = .09f;
            if (flight.Predicted) shake = .18f;
            Sound(flight.IsBluff ? theme.bluffSound : flight.Fooled ? theme.fooledSound : flight.Predicted ? theme.read : theme.land);
            hud.Feedback(flight, view.WorldToScreenPoint(ribbon.LandingPoint(flight.To)));
            if (pendingEnd) { ShowSummary(); return; }
            bool playNext = buffered && queuedWindow == session.WindowIndex && InputState.currentTime <= expires;
            buffered = false;
            if (playNext) session.TryMove(queued);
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
            if (ownsTheme) Destroy(theme);
        }
    }
}
