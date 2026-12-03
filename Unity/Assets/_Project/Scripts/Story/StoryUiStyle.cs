using System;
using Horse.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Horse.Gameplay.Story
{
    /// <summary>
    /// Общая визуальная система и утилиты построения uGUI для экранов сюжета Gambit's Eye.
    /// Согласована с палитрой Dream/Dungeon проекта и работает под Windows .exe (16:9) и портретный экран.
    /// </summary>
    public static class StoryUiStyle
    {
        public static readonly Color BackdropDim = new Color(0.02f, 0.035f, 0.09f, 0.88f);
        public static readonly Color CardBg = new Color(0.055f, 0.095f, 0.215f, 0.96f);
        public static readonly Color CardInnerBg = new Color(0.035f, 0.062f, 0.145f, 0.94f);
        public static readonly Color TopBarBg = new Color(0.030f, 0.052f, 0.125f, 0.96f);
        public static readonly Color ButtonBg = new Color(0.088f, 0.145f, 0.305f, 0.96f);
        public static readonly Color ButtonHoverBg = new Color(0.135f, 0.215f, 0.420f, 0.98f);
        public static readonly Color ButtonDisabledBg = new Color(0.055f, 0.075f, 0.140f, 0.72f);
        public static readonly Color PrimaryAccent = new Color(0.92f, 0.73f, 0.32f, 1f);     // тёплое золото рун
        public static readonly Color MintAccent = new Color(0.42f, 1.00f, 0.84f, 1f);        // бирюза/мятный свет
        public static readonly Color AmberAccent = new Color(1.00f, 0.72f, 0.28f, 1f);       // янтарь Аукциона
        public static readonly Color DangerAccent = new Color(1.00f, 0.30f, 0.34f, 1f);      // алый Глаза и безумия
        public static readonly Color EyeViolet = new Color(0.76f, 0.52f, 1.00f, 1f);         // фиолет Алгоритма
        public static readonly Color IvoryText = new Color(0.96f, 0.92f, 0.82f, 1f);
        public static readonly Color MutedText = new Color(0.72f, 0.76f, 0.84f, 0.88f);
        public static readonly Color DividerGold = new Color(0.86f, 0.68f, 0.34f, 0.55f);
        public static readonly Color DarkInk = new Color(0.06f, 0.08f, 0.14f, 1f);

        private static Font _cachedFont;

        public static Font UiFont
        {
            get
            {
                if (_cachedFont == null)
                    _cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _cachedFont;
            }
        }

        /// <summary>Гарантирует наличие EventSystem с InputSystemUIInputModule (проект использует New Input System).</summary>
        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
            {
                if (EventSystem.current.GetComponent<InputSystemUIInputModule>() == null &&
                    EventSystem.current.GetComponent<BaseInputModule>() == null)
                {
                    EventSystem.current.gameObject.AddComponent<InputSystemUIInputModule>();
                }
                return;
            }

            var esGo = new GameObject("StoryEventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();
        }

        /// <summary>Создаёт ScreenSpaceOverlay Canvas с адаптивным CanvasScaler (1280×720, match 0.5).</summary>
        public static Canvas CreateOverlayCanvas(Transform parent, string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static void Stretch(RectTransform rt, float padX = 0f, float padY = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        public static void SetAnchors(RectTransform rt, float minX, float minY, float maxX, float maxY,
            float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = new Vector2(minX, minY);
            rt.anchorMax = new Vector2(maxX, maxY);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        public static Image CreatePanel(Transform parent, string name, Color color, bool raycast = false)
        {
            var rt = CreateRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        public static Outline AddBorder(Graphic target, Color color, float thickness = 1.5f)
        {
            var outline = target.gameObject.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = new Vector2(thickness, -thickness);
            return outline;
        }

        public static Text CreateText(Transform parent, string name, string content, int fontSize, Color color,
            TextAnchor align = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
        {
            var rt = CreateRect(name, parent);
            var txt = rt.gameObject.AddComponent<Text>();
            txt.font = UiFont;
            txt.text = content ?? string.Empty;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = align;
            txt.fontStyle = style;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Truncate;
            txt.raycastTarget = false;
            return txt;
        }

        public static Button CreateButton(Transform parent, string name, string caption, int fontSize,
            Color bgColor, Color textColor, Color borderColor, Action onClick, out Image bgImage, out Text label)
        {
            bgImage = CreatePanel(parent, name, bgColor, raycast: true);
            AddBorder(bgImage, borderColor, 1.5f);

            var btn = bgImage.gameObject.AddComponent<Button>();
            btn.targetGraphic = bgImage;
            ColorBlock colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            colors.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.60f, 0.72f);
            btn.colors = colors;
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            label = CreateText(bgImage.transform, "Label", caption, fontSize, textColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(label.rectTransform, 12f, 6f);
            return btn;
        }

        public static Color ParseHex(string hex, Color fallback)
        {
            return !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color c) ? c : fallback;
        }

        public static Color HeroAccentColor(HeroClass hero)
        {
            return ParseHex(HeroCatalog.Get(hero).AccentHex, PrimaryAccent);
        }

        public static Color BandColor(D20Band band)
        {
            switch (band)
            {
                case D20Band.CritFail: return DangerAccent;
                case D20Band.Fail: return new Color(0.95f, 0.45f, 0.34f, 1f);
                case D20Band.SuccessWithCost: return AmberAccent;
                case D20Band.Success: return MintAccent;
                case D20Band.HighSuccess: return new Color(0.55f, 0.92f, 1.00f, 1f);
                case D20Band.CritSuccess: return PrimaryAccent;
                default: return IvoryText;
            }
        }

        public static Color MoodAccentColor(StoryMood mood)
        {
            switch (mood)
            {
                case StoryMood.Tense: return AmberAccent;
                case StoryMood.Eye: return EyeViolet;
                case StoryMood.Auction: return PrimaryAccent;
                case StoryMood.Revelation: return MintAccent;
                case StoryMood.Madness: return DangerAccent;
                case StoryMood.Victory: return MintAccent;
                default: return DividerGold;
            }
        }

        public static Color MadnessColor(int madness)
        {
            if (madness >= 100) return DangerAccent;
            if (madness >= 70) return new Color(1.00f, 0.45f, 0.28f, 1f);
            if (madness >= 40) return AmberAccent;
            return MintAccent;
        }
    }
}
