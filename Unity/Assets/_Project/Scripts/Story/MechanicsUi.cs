using System;
using UnityEngine;
using UnityEngine.UI;

namespace Horse.Gameplay.Story
{
    public static class MechanicsUi
    {
        public static RectTransform Frame(Transform parent, string name, out Canvas canvas)
        {
            StoryUiStyle.EnsureEventSystem();
            canvas = StoryUiStyle.CreateOverlayCanvas(parent, name, 150);
            Image background = StoryUiStyle.CreatePanel(canvas.transform, "Background", StoryUiStyle.BackdropDim, true);
            StoryUiStyle.Stretch(background.rectTransform);
            Image frame = StoryUiStyle.CreatePanel(background.transform, "Frame", StoryUiStyle.CardBg, true);
            StoryUiStyle.SetAnchors(frame.rectTransform, .06f, .06f, .94f, .94f);
            StoryUiStyle.AddBorder(frame, StoryUiStyle.PrimaryAccent);
            return frame.rectTransform;
        }

        public static Text Label(Transform parent, string text, float x, float y, float width, float height, int size = 20)
        {
            Text label = StoryUiStyle.CreateText(parent, "Label", text, size, StoryUiStyle.IvoryText, TextAnchor.MiddleLeft);
            StoryUiStyle.SetAnchors(label.rectTransform, x, y, x + width, y + height);
            return label;
        }

        public static Button Button(Transform parent, string text, float x, float y, float width, float height, Action click)
        {
            Button button = StoryUiStyle.CreateButton(parent, "Action", text, 18, StoryUiStyle.ButtonBg,
                StoryUiStyle.IvoryText, StoryUiStyle.PrimaryAccent, () => click(), out _, out _);
            StoryUiStyle.SetAnchors(button.GetComponent<RectTransform>(), x, y, x + width, y + height);
            return button;
        }
    }
}
