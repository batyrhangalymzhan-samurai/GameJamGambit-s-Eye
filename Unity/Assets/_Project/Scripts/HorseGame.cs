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
        [Tooltip("Optional component implementing IGameSession. Empty uses the playable stub.")]
        [SerializeField] MonoBehaviour sessionProvider;

        const float JumpSeconds = .25f, BufferSeconds = .1f, BeltSpeed = .12f;
        IGameSession session;
        RibbonView ribbon;
        RideHud hud;
        Camera view;
        AudioSource voice;
        InputAction press;
        Cell origin;
        LegalMove flight;
        MoveResult contact;
        MoveDirection queued;
        double expires;
        float scroll, takeoffScroll, elapsed, impact, shake;
        bool jumping, buffered, pendingEnd, summary, ownsTheme;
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
            session = sessionProvider ? (IGameSession)sessionProvider : new StubGameSession();
            BuildCamera();
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            ribbon = new RibbonView(transform, theme);
            hud = new RideHud(transform, theme);
            session.OnRowSpawned += ribbon.SpawnRow;
            session.OnMoved += BeginJump;
            session.OnGameOver += GameOver;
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

        void FitCamera() => view.orthographicSize = Mathf.Max(3.9f, 2.94f / Mathf.Max(.1f, view.aspect));
        void OnEnable() => press?.Enable();
        void OnDisable()
        {
            press?.Disable();
            buffered = false;
        }

        void Restart()
        {
            jumping = buffered = pendingEnd = summary = false;
            elapsed = impact = shake = 0;
            hud.Reset();
            session.Start();
            origin = session.Position;
            scroll = origin.Row;
            view.transform.position = cameraHome;
            ribbon.ShowMoves(session.GetLegalMoves());
            ribbon.Pose(origin.Column, origin.Row, 0, 0, scroll);
            hud.Status(session.Score, session.Energy);
        }

        void Tap(InputAction.CallbackContext context)
        {
            if (!(context.control.device is Pointer pointer)) return;
            if (summary) { Restart(); return; }
            if (pendingEnd) return;
            var moves = session.GetLegalMoves();
            if (moves.Count == 0) return;
            Vector2 tap = pointer.position.ReadValue();
            float min = float.PositiveInfinity;
            var dir = moves[0].Direction;
            for (int i = 0; i < moves.Count; i++)
            {
                Cell target = moves[i].Target;
                Vector2 center = ScreenPoint(target);
                float distance = (center - tap).sqrMagnitude;
                if (distance >= min) continue;
                min = distance;
                dir = moves[i].Direction;
            }
            if (!jumping)
            {
                session.TryMove(dir);
                return;
            }
            queued = dir;
            expires = context.time + BufferSeconds;
            buffered = true;
        }

        Vector2 ScreenPoint(Cell cell) => view.WorldToScreenPoint(
            transform.TransformPoint(new Vector3(cell.Column - 2, .031f, cell.Row - scroll)));

        void BeginJump(LegalMove move, MoveResult result)
        {
            flight = move;
            contact = result;
            elapsed = 0;
            impact = 0;
            takeoffScroll = scroll;
            jumping = true;
            ribbon.ShowMoves(session.GetLegalMoves());
            Sound(theme.jump);
        }

        void GameOver()
        {
            pendingEnd = true;
            buffered = false;
            ribbon.ShowMoves(session.GetLegalMoves());
            if (!jumping) ShowSummary();
        }

        void ShowSummary()
        {
            summary = true;
            hud.End(session.Score);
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
            if (!pendingEnd) session.Tick(dt);
            if (jumping) AnimateJump(dt);
            else
            {
                if (!summary) scroll += BeltSpeed*dt;
                impact = Mathf.Max(0, impact - dt);
                float squash = .21f * Mathf.Sin(Mathf.PI * impact/.09f);
                ribbon.Pose(origin.Column, origin.Row, 0, squash, scroll);
            }
            shake = Mathf.Max(0, shake - dt);
            view.transform.position = cameraHome + new Vector3(
                .085f*Mathf.Sin(shake*110), .045f*Mathf.Sin(shake*154), 0)*(shake/.18f);
            hud.Status(session.Score, session.Energy);
            hud.Animate(Time.unscaledDeltaTime);
        }

        void AnimateJump(float dt)
        {
            elapsed += dt;
            float t = Mathf.Clamp01((elapsed-.034f)/(JumpSeconds-.034f));
            float arch = 4*t*(1-t);
            float prep = elapsed < .034f ? .24f*Mathf.Sin(Mathf.PI*elapsed/.034f) : 0;
            float lateral = Mathf.SmoothStep(0,1, Mathf.InverseLerp(.20f,1,t));
            float forward = Mathf.SmoothStep(0,1, Mathf.InverseLerp(0,.83f,t));
            float column = origin.Column + flight.ColumnDelta*lateral;
            float row = Mathf.Lerp(origin.Row, flight.Target.Row, forward);
            scroll = Mathf.Lerp(takeoffScroll, Mathf.Max(takeoffScroll + BeltSpeed*JumpSeconds,
                flight.Target.Row), Mathf.SmoothStep(0,1,t));
            ribbon.Pose(column, row, .83f*arch, prep - .075f*arch, scroll);
            if (elapsed < JumpSeconds) return;

            jumping = false;
            origin = flight.Target;
            impact = .09f;
            if (contact.Hit || contact.Predicted) shake = .18f;
            Sound(contact.Fooled ? theme.fooledSound : contact.Hit || contact.Predicted ? theme.read : theme.land);
            hud.Feedback(contact, ScreenPoint(origin));
            if (pendingEnd) { ShowSummary(); return; }
            bool playNext = buffered && InputState.currentTime <= expires;
            buffered = false;
            if (playNext) session.TryMove(queued);
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) buffered = false;
        }

        void OnDestroy()
        {
            press?.Dispose();
            if (session != null && ribbon != null)
            {
                session.OnRowSpawned -= ribbon.SpawnRow;
                session.OnMoved -= BeginJump;
                session.OnGameOver -= GameOver;
            }
            ribbon?.Dispose();
            if (ownsTheme) Destroy(theme);
        }
    }
}
