using System;
using Horse.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Horse.Intro
{
    public sealed class IntroDirector : MonoBehaviour
    {
        public static event Action IntroFinished;

        [SerializeField] ThemeData dream;
        [SerializeField] GameObject heroModel;
        [SerializeField] AnimationClip hop, settle;
        [SerializeField] Shader skyShader, shadowShader, glowShader;
        [SerializeField] AudioClip score;
        [SerializeField] Texture2D titleArt;

        internal const float Duration = 8.5f;
        internal const float FirstContact = 1.76f, SecondContact = 2.88f, LastContact = 4.54f;
        const float FirstLift = .88f, SecondLift = 1.98f, LastLift = 3.08f;
        internal static readonly Vector3 StartTile = new(-1, 0, 0);
        internal static readonly Vector3 FirstTile = new(0, 0, 2);
        internal static readonly Vector3 SecondTile = new(-1, 0, 4);
        internal static readonly Vector3 LastTile = new(0, 0, 6);

        IntroStage stage;
        Transform rider;
        GameObject model;
        Camera lens;
        InputAction tap;
        UniversalAdditionalCameraData cameraData;
        VolumeProfile profile;
        DepthOfField focus;
        ColorAdjustments grade;
        AudioSource audioSource;
        CanvasGroup titles;
        Image shutter;
        float clock, skipTime = -1, skipFrom;
        int previousRate;
        UniversalRenderPipelineAsset mobilePipeline;
        float previousScale, introScale;
        bool finished, lightTier;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSubscribers() => IntroFinished = null;

        void Awake()
        {
            previousRate = Application.targetFrameRate;
            Application.targetFrameRate = 60;
            lightTier = Application.isMobilePlatform &&
                (SystemInfo.systemMemorySize <= 4608 || SystemInfo.graphicsDeviceName.Contains("G52"));
            if (lightTier && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                mobilePipeline = urp;
                previousScale = urp.renderScale;
                introScale = Mathf.Min(previousScale, .78f);
                urp.renderScale = introScale;
            }
            lens = Node("Tracking camera").AddComponent<Camera>();
            lens.tag = "MainCamera";
            lens.clearFlags = CameraClearFlags.SolidColor;
            lens.backgroundColor = Color.black;
            lens.nearClipPlane = .06f;
            lens.farClipPlane = 90;
            lens.allowHDR = false;
            lens.allowMSAA = false;
            lens.gameObject.AddComponent<AudioListener>();
            cameraData = lens.GetUniversalAdditionalCameraData();
            cameraData.requiresColorTexture = false;
            cameraData.requiresDepthTexture = false;

            var volume = Node("Final focus and desaturation").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 20;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.sharedProfile = profile;
            grade = profile.Add<ColorAdjustments>();
            focus = profile.Add<DepthOfField>();
            focus.mode.Override(DepthOfFieldMode.Gaussian);
            focus.gaussianMaxRadius.Override(lightTier ? .5f : .85f);
            focus.highQualitySampling.Override(false);
            focus.active = false;

            var key = Node("Sunset key").AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = dream.sunlight;
            key.intensity = 1.2f;
            key.transform.rotation = Quaternion.LookRotation(new Vector3(-.30f, -1, -.80f));

            rider = Node("Knight dolly").transform;
            model = Instantiate(heroModel ? heroModel : dream.horseModel, rider);
            if (model.TryGetComponent<Animator>(out var animator)) animator.enabled = false;
            stage = new IntroStage(transform, dream, lens, key, model, skyShader, shadowShader, glowShader);
            BuildTitles();
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.clip = score;
            audioSource.spatialBlend = 0;
            Frame(0);
        }

        GameObject Node(string label)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            return go;
        }

        void OnEnable()
        {
            tap = new InputAction("Skip intro", InputActionType.Button);
            tap.AddBinding("<Touchscreen>/primaryTouch/press");
            tap.AddBinding("<Mouse>/leftButton");
            tap.performed += OnTap;
            tap.Enable();
        }

        void OnDisable()
        {
            tap?.Dispose();
            tap = null;
        }

        void OnTap(InputAction.CallbackContext context) => Skip();

        void Start() => audioSource.Play();

        void Update()
        {
            if (finished) return;

            float dt = Time.unscaledDeltaTime;
            if (skipTime >= 0)
            {
                skipTime += dt;
                SetBlack(Mathf.Lerp(skipFrom, 1, Ease(0, .18f, skipTime)));
                audioSource.volume = 1 - Ease(0, .18f, skipTime);
                if (skipTime >= .18f) Finish();
                return;
            }

            // The soundtrack is the master clock. Muted or suspended audio still has a visual fallback.
            clock = audioSource.isPlaying
                ? Mathf.Max(clock, (float)audioSource.timeSamples / score.frequency)
                : clock + dt;
            Frame(Mathf.Min(clock, Duration));
            if (clock >= Duration) Finish();
        }

        public void Skip()
        {
            if (finished || skipTime >= 0) return;
            skipTime = 0;
            skipFrom = shutter.color.a;
        }

        void Finish()
        {
            if (finished) return;
            finished = true;
            audioSource.Stop();
            IntroFinished?.Invoke();
        }

        internal static float Ease(float from, float to, float time)
        {
            float u = Mathf.InverseLerp(from, to, time);
            return u * u * (3 - 2 * u);
        }

        static float ApexTime(float u)
        {
            // The integral of a cosine velocity profile reaches its minimum speed at the apex.
            return u + .85f * Mathf.Sin(2 * Mathf.PI * u) / (2 * Mathf.PI);
        }

        static Vector3 Ground(float time)
        {
            Vector3 p = Vector3.Lerp(StartTile, FirstTile, Ease(FirstLift, FirstContact, time));
            p += (SecondTile - FirstTile) * Ease(SecondLift, SecondContact, time);
            float flight = ApexTime(Mathf.InverseLerp(LastLift, LastContact, time));
            p.z += 2 * Ease(0, .63f, flight);
            p.x += Ease(.54f, 1, flight);
            return p;
        }

        static float Arc(float u) => 4 * u * (1 - u);

        internal void Frame(float time)
        {
            float u1 = Mathf.InverseLerp(FirstLift, FirstContact, time);
            float u2 = Mathf.InverseLerp(SecondLift, SecondContact, time);
            float u3 = ApexTime(Mathf.InverseLerp(LastLift, LastContact, time));
            float lift = .66f * Arc(u1) + .78f * Arc(u2) + 1.22f * Arc(u3);
            Vector3 foot = Ground(time);
            float contact = Impact(time - FirstContact) + Impact(time - SecondContact) + Impact(time - LastContact);
            // Match the tile top, including both its dip and compression.
            rider.position = foot + Vector3.up * (lift - (.08f + .30f * .14f) * contact);
            float yaw = 14 - 36 * Ease(1.76f, 2.36f, time) + 48 * Ease(2.92f, 4.46f, time);
            rider.rotation = Quaternion.Euler(-6 * Mathf.Sin(u1 * 2 * Mathf.PI) - 8 * Mathf.Sin(u3 * 2 * Mathf.PI), yaw, 0);
            if (heroModel && hop)
                AnimateHero(time, u1, u2, u3);
            else
            {
                float gather = Gather(time, FirstLift) + Gather(time, SecondLift) + Gather(time, LastLift);
                float squash = 1 - .14f * gather - .13f * contact + .055f * lift;
                rider.localScale = new Vector3(1 / Mathf.Sqrt(squash), squash, 1 / Mathf.Sqrt(squash));
            }

            // The camera tracks its own eased rail, independent of the piece's airborne velocity.
            float crane = Ease(2.53f, 3.65f, time);
            float orbit = Ease(4.22f, 5.62f, time);
            float push = Ease(5.5f, 7, time);
            float angle = (161 - 68 * crane - 31 * orbit) * Mathf.Deg2Rad;
            float radius = 3.62f + 1.17f * crane - .24f * orbit - .39f * push;
            var track = Vector3.Lerp(StartTile, FirstTile, Ease(.8f, 1.89f, time))
                + (SecondTile - FirstTile) * Ease(1.91f, 3.04f, time)
                + (LastTile - SecondTile) * Ease(3, 4.76f, time);
            float boom = 1.30f + 1.83f * crane - 1.62f * orbit - .12f * push;
            lens.transform.position = track + new Vector3(Mathf.Sin(angle) * radius, boom, Mathf.Cos(angle) * radius);
            var sight = .5f * foot + .25f * (Ground(time - .12f) + Ground(time + .12f));
            float softLift = .66f * Mathf.Pow(Arc(u1), 2) + .78f * Mathf.Pow(Arc(u2), 2)
                + 1.22f * Mathf.Pow(Arc(u3), 2);
            sight.z -= .50f * Ease(3.04f, 3.64f, time) * (1 - Ease(4.18f, 4.72f, time));
            float headroom = .61f + .37f * crane - .52f * orbit - .11f * push + .53f * softLift;
            var aim = sight + new Vector3(0, headroom, .07f * (1 - orbit));
            lens.transform.LookAt(aim);
            lens.fieldOfView = 47 + 4 * crane - 6 * orbit - 2 * push;

            float mono = Ease(5.5f, 6.9f, time);
            stage.Frame(time, foot, lift, mono);
            grade.saturation.Override(-100 * mono);
            focus.active = time >= 5.55f && (!lightTier || time >= 6.8f);
            focus.gaussianStart.Override(radius + .16f);
            focus.gaussianEnd.Override(radius + 2.8f);
            cameraData.requiresDepthTexture = focus.active;
            cameraData.renderPostProcessing = time >= 5.5f;
            titles.alpha = Ease(6.88f, 7.32f, time);
            SetBlack(Mathf.Max(1 - Ease(0, .8f, time), Ease(8.30f, Duration, time)));
        }

        void AnimateHero(float time, float first, float second, float last)
        {
            const float secondGather = SecondLift - .10f;
            const float lastGather = LastLift - .09f;
            const float settleAt = LastContact + .16f;
            if (time >= settleAt && settle)
            {
                settle.SampleAnimation(model, Mathf.Min(time - settleAt, settle.length));
                return;
            }

            // The FBX take lifts at frame 7 and contacts at 24 of 36.
            // Only the airborne section uses the slow-motion trajectory clock.
            float frame;
            if (time < secondGather)
                frame = HopFrame(time, FirstLift - .12f, FirstLift, first, FirstContact, secondGather);
            else if (time < lastGather)
                frame = HopFrame(time, secondGather, SecondLift, second, SecondContact, lastGather);
            else
                frame = HopFrame(time, lastGather, LastLift, last, LastContact, settleAt);
            hop.SampleAnimation(model, frame / 36f * hop.length);
        }

        static float HopFrame(float t, float gather, float lift, float flight, float contact, float rest) =>
            7 * Mathf.InverseLerp(gather, lift, t) + 17 * flight + 12 * Mathf.InverseLerp(contact, rest, t);

        static float Gather(float t, float lift) =>
            Ease(lift - .16f, lift - .045f, t) * (1 - Ease(lift - .045f, lift + .06f, t));

        internal static float Impact(float age) =>
            age <= 0 || age >= .45f ? 0 : Mathf.Exp(-8 * age) * Mathf.Sin(24 * age);

        void BuildTitles()
        {
            var canvas = Node("Title card").AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = canvas.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0;

            var card = new GameObject("Titles", typeof(RectTransform), typeof(CanvasGroup));
            var group = (RectTransform)card.transform;
            group.SetParent(canvas.transform, false);
            group.anchorMin = Vector2.zero;
            group.anchorMax = Vector2.one;
            group.sizeDelta = Vector2.zero;
            titles = card.GetComponent<CanvasGroup>();
            var title = new GameObject("HORSE", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            title.transform.SetParent(group, false);
            title.texture = titleArt;
            title.raycastTarget = false;
            title.rectTransform.anchorMin = title.rectTransform.anchorMax = new Vector2(.5f, .263f);
            title.rectTransform.sizeDelta = new Vector2(660, 125);

            var prompt = new GameObject("Start prompt", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            prompt.transform.SetParent(group, false);
            prompt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            prompt.fontSize = 32;
            prompt.text = "Коснитесь, чтобы начать";
            prompt.color = new Color(.79f, .79f, .79f);
            prompt.alignment = TextAnchor.MiddleCenter;
            prompt.raycastTarget = false;
            prompt.rectTransform.anchorMin = prompt.rectTransform.anchorMax = new Vector2(.5f, .157f);
            prompt.rectTransform.sizeDelta = new Vector2(960, 85);

            shutter = new GameObject("Fade", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            shutter.transform.SetParent(canvas.transform, false);
            shutter.rectTransform.anchorMin = Vector2.zero;
            shutter.rectTransform.anchorMax = Vector2.one;
            shutter.rectTransform.sizeDelta = Vector2.zero;
            shutter.raycastTarget = false;

        }

        void SetBlack(float alpha)
        {
            shutter.enabled = alpha > 0;
            shutter.color = new Color(0, 0, 0, alpha);
        }

        void OnDestroy()
        {
            if (Application.targetFrameRate == 60) Application.targetFrameRate = previousRate;
            if (mobilePipeline && Mathf.Approximately(mobilePipeline.renderScale, introScale))
                mobilePipeline.renderScale = previousScale;
            stage?.Dispose();
            if (profile)
            {
                foreach (var component in profile.components) Destroy(component);
                Destroy(profile);
            }
        }
    }
}
