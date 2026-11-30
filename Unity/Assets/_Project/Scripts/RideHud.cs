using Horse.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Horse.Gameplay
{
    internal sealed class RideHud
    {
        readonly RectTransform canvasRect, safe, track, fill;
        readonly RectTransform[] sparks = new RectTransform[8];
        readonly Image flash;
        readonly Text counter, result, total;
        readonly GameObject card;
        readonly ThemeData theme;
        readonly Font font;
        Rect cachedSafe;
        Vector2Int screenSize;
        Vector2 burstOrigin;
        float burstTime = 1, feedbackTime;
        bool red;
        int displayedScore = -1;
        float displayedEnergy = -1;

        public RideHud(Transform parent, ThemeData theme)
        {
            this.theme = theme;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            canvasRect = Rect("HUD", parent);
            var canvas = canvasRect.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasRect.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(390, 844);
            scaler.matchWidthOrHeight = 0;
            flash = Panel(canvasRect, "Impact", theme.danger);
            Stretch(flash.rectTransform);
            flash.enabled = false;
            safe = Rect("Safe area", canvasRect);
            Layout();

            var header = Panel(safe, "Status", new Color(.054f,.11f,.14f,.96f)).rectTransform;
            header.anchorMin = new Vector2(0,1);
            header.anchorMax = Vector2.one;
            header.offsetMin = new Vector2(12,-78);
            header.offsetMax = new Vector2(-12,-8);
            var label = Label(header, theme.energy, 12, theme.mint, TextAnchor.MiddleLeft);
            Place(label.rectTransform, new Vector2(0,1), new Vector2(14,-20), new Vector2(140,24), new Vector2(0,.5f));
            track = Panel(header, "Reserve", new Color(.17f,.28f,.31f)).rectTransform;
            Place(track, new Vector2(0,0), new Vector2(14,19), new Vector2(168,8), new Vector2(0,.5f));
            fill = Panel(track, "Energy", theme.mint).rectTransform;
            Stretch(fill);
            label = Label(header, theme.score, 11, theme.ivory, TextAnchor.MiddleRight);
            Place(label.rectTransform, Vector2.one, new Vector2(-14,-15), new Vector2(105,20), new Vector2(1,.5f));
            counter = Label(header, "0", 28, Color.white, TextAnchor.MiddleRight);
            Place(counter.rectTransform, Vector2.one, new Vector2(-14,-44), new Vector2(120,34), new Vector2(1,.5f));

            card = Panel(safe, "Run summary", new Color(.055f,.115f,.145f,.98f)).gameObject;
            Place((RectTransform)card.transform, Vector2.one*.5f, Vector2.zero, new Vector2(292,154), Vector2.one*.5f);
            var title = Label(card.transform, theme.summary, 15, theme.mint, TextAnchor.MiddleCenter);
            Center(title.rectTransform, 47, 28);
            total = Label(card.transform, "", 32, theme.ivory, TextAnchor.MiddleCenter);
            Center(total.rectTransform, 6, 45);
            var prompt = Label(card.transform, theme.restart, 15, Color.white, TextAnchor.MiddleCenter);
            Center(prompt.rectTransform, -47, 30);
            result = Label(safe, "", 28, theme.amber, TextAnchor.MiddleCenter);
            Place(result.rectTransform, new Vector2(.5f,.23f), Vector2.zero, new Vector2(340,44), Vector2.one*.5f);

            for (int i = 0; i < sparks.Length; i++)
            {
                var spark = sparks[i] = Panel(canvasRect, "Energy spark", i % 2 == 0 ? theme.amber : theme.mint).rectTransform;
                Place(spark, Vector2.one*.5f, Vector2.zero, new Vector2(5,9), Vector2.one*.5f);
                spark.localRotation = Quaternion.Euler(0,0,35 + 12*i);
            }
            Reset();
        }

        static RectTransform Rect(string name, Transform parent)
        {
            var t = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            t.SetParent(parent, false);
            return t;
        }

        static Image Panel(Transform parent, string name, Color color)
        {
            var image = Rect(name, parent).gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.color = color;
            return image;
        }

        Text Label(Transform parent, string value, int size, Color color, TextAnchor align)
        {
            var text = Rect("Label", parent).gameObject.AddComponent<Text>();
            text.font = font;
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = align;
            text.raycastTarget = false;
            return text;
        }

        static void Stretch(RectTransform t)
        {
            t.anchorMin = t.offsetMin = t.offsetMax = Vector2.zero;
            t.anchorMax = Vector2.one;
            t.offsetMax = Vector2.zero;
        }

        static void Place(RectTransform t, Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot)
        {
            t.anchorMin = t.anchorMax = anchor;
            t.pivot = pivot;
            t.sizeDelta = size;
            t.anchoredPosition = pos;
        }

        static void Center(RectTransform t, float y, float height) =>
            Place(t, Vector2.one*.5f, new Vector2(0,y), new Vector2(280,height), Vector2.one*.5f);

        void Layout()
        {
            var size = new Vector2Int(Screen.width, Screen.height);
            var area = Screen.safeArea;
            if (cachedSafe == area && screenSize == size) return;
            screenSize = size;
            cachedSafe = area;
            safe.anchorMin = new Vector2(area.xMin / size.x, area.yMin / size.y);
            safe.anchorMax = new Vector2(area.xMax / size.x, area.yMax / size.y);
            safe.offsetMin = safe.offsetMax = Vector2.zero;
        }

        public void Reset()
        {
            card.SetActive(false);
            result.enabled = flash.enabled = false;
            feedbackTime = 0;
            burstTime = 1;
            foreach (var spark in sparks) spark.gameObject.SetActive(false);
        }

        public void Status(int score, float energy)
        {
            if (score != displayedScore)
            {
                displayedScore = score;
                counter.text = score.ToString();
            }
            float level = Mathf.Round(Mathf.Clamp01(energy)*168f)/168f;
            if (level == displayedEnergy) return;
            displayedEnergy = level;
            fill.anchorMax = new Vector2(level,1);
        }

        public void Feedback(MoveResult move, Vector2 screen)
        {
            if (!move.Predicted && !move.Fooled) return;
            red = !move.Fooled;
            result.text = red ? theme.predicted : theme.fooled;
            result.color = red ? theme.danger : theme.amber;
            result.enabled = true;
            feedbackTime = .66f;
            if (red) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out burstOrigin);
            burstTime = 0;
            foreach (var spark in sparks) spark.gameObject.SetActive(true);
        }

        public void End(int score)
        {
            total.text = theme.score + "  " + score;
            card.SetActive(true);
        }

        public void Animate(float dt)
        {
            Layout();
            if (feedbackTime > 0)
            {
                feedbackTime = Mathf.Max(0, feedbackTime-dt);
                float opacity = Mathf.Clamp01((feedbackTime-.44f)/.22f)*.35f;
                flash.enabled = red && opacity > 0;
                if (flash.enabled) flash.color = new Color(theme.danger.r,theme.danger.g,theme.danger.b,opacity);
                result.enabled = feedbackTime > 0;
            }
            if (burstTime >= 1) return;
            burstTime = Mathf.Min(1, burstTime + dt/.52f);
            Vector2 end = canvasRect.InverseTransformPoint(track.TransformPoint(
                new Vector3(track.rect.xMin + displayedEnergy*track.rect.width, 0)));
            for (int i = 0; i < sparks.Length; i++)
            {
                float t = Mathf.Clamp01((burstTime - .023f*i)/.82f);
                float arc = 4*t*(1-t);
                float spread = (i - 3.5f)*14;
                sparks[i].anchoredPosition = Vector2.Lerp(burstOrigin,end,t) + new Vector2(spread,58)*arc;
                sparks[i].gameObject.SetActive(t < 1);
            }
        }
    }
}
