using Horse.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Horse.Gameplay
{
    internal sealed class RideHud
    {
        const float ReferenceWidth = 390, HeaderBottom = 94;
        const float FeedbackSeconds = .66f;

        readonly RectTransform canvasRect, safe, track, fill, exportButton, tutorial;
        readonly RectTransform[] sparks = new RectTransform[8];
        readonly Image flash;
        readonly Text counter, streak, result, total, guessed, bluffs, style, exportStatus;
        readonly GameObject card;
        readonly ThemeData theme;
        readonly Font font;
#if DEVELOPMENT_BUILD
        readonly Text fpsLabel;
        float fpsSeconds;
        int fpsFrames;
        string fpsPhase;
#endif
        Rect cachedSafe;
        Vector2Int screenSize;
        Vector2 burstOrigin;
        readonly int courageThreshold;
        float burstTime = 1, feedbackTime, flashStrength;
        bool doubleFlash, displayedCourage;
        int displayedScore = -1, displayedStreak = -1;
        float displayedEnergy = -1;

        public RideHud(Transform parent, ThemeData theme, int courageThreshold)
        {
            this.theme = theme;
            this.courageThreshold = courageThreshold;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            canvasRect = Rect("HUD", parent);
            var canvas = canvasRect.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasRect.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, 844);
            scaler.matchWidthOrHeight = 0;
            flash = Panel(canvasRect, "Impact", theme.danger);
            Stretch(flash.rectTransform);
            flash.enabled = false;
            safe = Rect("Safe area", canvasRect);
            Layout();

            var header = Panel(safe, "Status", new Color(.054f,.11f,.14f,.96f)).rectTransform;
            header.anchorMin = new Vector2(0,1);
            header.anchorMax = Vector2.one;
            header.offsetMin = new Vector2(12,-HeaderBottom);
            header.offsetMax = new Vector2(-12,-8);
            var label = Label(header, theme.energy, 12, theme.mint, TextAnchor.MiddleLeft);
            Place(label.rectTransform, new Vector2(0,1), new Vector2(14,-20), new Vector2(140,24), new Vector2(0,.5f));
            track = Panel(header, "Reserve", new Color(.17f,.28f,.31f)).rectTransform;
            Place(track, new Vector2(0,0), new Vector2(14,43), new Vector2(168,8), new Vector2(0,.5f));
            fill = Panel(track, "Energy", theme.mint).rectTransform;
            Stretch(fill);
            label = Label(header, theme.score, 11, theme.ivory, TextAnchor.MiddleRight);
            Place(label.rectTransform, Vector2.one, new Vector2(-14,-15), new Vector2(105,20), new Vector2(1,.5f));
            counter = Label(header, "0", 28, Color.white, TextAnchor.MiddleRight);
            Place(counter.rectTransform, Vector2.one, new Vector2(-14,-44), new Vector2(120,34), new Vector2(1,.5f));
            streak = Label(header, "", 12, theme.ivory, TextAnchor.MiddleLeft);
            Place(streak.rectTransform, Vector2.zero, new Vector2(14,16), new Vector2(210,19), new Vector2(0,.5f));

            tutorial = Panel(canvasRect, "First moves", new Color(.035f, .09f, .13f, .98f)).rectTransform;
            Place(tutorial, new Vector2(.5f, .64f), Vector2.zero, new Vector2(362, 51), Vector2.one * .5f);
            var tutorialLabel = Label(tutorial, "Нажми на светящуюся клетку", 21, Color.white, TextAnchor.MiddleCenter);
            tutorialLabel.fontStyle = FontStyle.Bold;
            Stretch(tutorialLabel.rectTransform);

            card = Panel(safe, "Dossier", new Color(.055f,.115f,.145f,.98f)).gameObject;
            Place((RectTransform)card.transform, Vector2.one*.5f, Vector2.zero, new Vector2(312,264), Vector2.one*.5f);
            var title = Label(card.transform, theme.summary, 17, theme.mint, TextAnchor.MiddleCenter);
            Center(title.rectTransform, 106, 25);
            total = Label(card.transform, "", 28, theme.ivory, TextAnchor.MiddleCenter);
            Center(total.rectTransform, 72, 36);
            guessed = Metric("УГАДАНО", -70);
            bluffs = Metric("БЛЕФЫ", 70);
            style = Label(card.transform, "", 16, theme.ivory, TextAnchor.MiddleCenter);
            Center(style.rectTransform, -24, 24);
            var divider = Panel(card.transform, "Divider", new Color(.17f,.28f,.31f));
            Center(divider.rectTransform, -43, 1);
            var prompt = Label(card.transform, theme.restart, 13, Color.white, TextAnchor.MiddleCenter);
            Place(prompt.rectTransform, Vector2.one*.5f, new Vector2(-69,-75), new Vector2(133,42), Vector2.one*.5f);
            exportButton = Panel(card.transform, "Export", theme.mint).rectTransform;
            Place(exportButton, Vector2.one*.5f, new Vector2(70,-75), new Vector2(132,42), Vector2.one*.5f);
            var exportLabel = Label(exportButton, "Экспорт", 15, theme.background, TextAnchor.MiddleCenter);
            Stretch(exportLabel.rectTransform);
            exportStatus = Label(card.transform, "", 12, theme.ivory, TextAnchor.MiddleCenter);
            Center(exportStatus.rectTransform, -111, 22);
            result = Label(safe, "", 28, theme.amber, TextAnchor.MiddleCenter);
            Place(result.rectTransform, new Vector2(.5f,.23f), Vector2.zero, new Vector2(340,44), Vector2.one*.5f);

            for (int i = 0; i < sparks.Length; i++)
            {
                var spark = sparks[i] = Panel(canvasRect, "Energy spark", i % 2 == 0 ? theme.amber : theme.mint).rectTransform;
                Place(spark, Vector2.one*.5f, Vector2.zero, new Vector2(5,9), Vector2.one*.5f);
                spark.localRotation = Quaternion.Euler(0,0,35 + 12*i);
            }
#if DEVELOPMENT_BUILD
            var meter = Panel(safe, "FPS counter", new Color(.035f, .09f, .13f, .95f)).rectTransform;
            Place(meter, new Vector2(1, 0), new Vector2(-12, 12), new Vector2(94, 31), new Vector2(1, 0));
            fpsLabel = Label(meter, "FPS", 17, Color.white, TextAnchor.MiddleCenter);
            Stretch(fpsLabel.rectTransform);
#endif
            Reset();
        }

#if DEVELOPMENT_BUILD
        public void SampleFps(float dt, string phase)
        {
            if (phase != fpsPhase)
            {
                fpsPhase = phase;
                fpsSeconds = 0;
                fpsFrames = 0;
            }
            fpsSeconds += dt;
            fpsFrames++;
            if (fpsSeconds < 1) return;

            var culture = System.Globalization.CultureInfo.InvariantCulture;
            string fps = (fpsFrames / fpsSeconds).ToString("0.0", culture);
            fpsLabel.text = $"FPS {fps}";
            Debug.Log($"RideFPS phase={phase} frames={fpsFrames} seconds={fpsSeconds.ToString("0.000", culture)} fps={fps}");
            fpsSeconds = 0;
            fpsFrames = 0;
        }
#endif

        Text Metric(string label, float x)
        {
            var heading = Label(card.transform, label, 12, theme.mint, TextAnchor.MiddleCenter);
            Place(heading.rectTransform, Vector2.one*.5f, new Vector2(x, 36), new Vector2(132, 20), Vector2.one*.5f);
            var value = Label(card.transform, "", 24, Color.white, TextAnchor.MiddleCenter);
            Place(value.rectTransform, Vector2.one*.5f, new Vector2(x, 9), new Vector2(132, 30), Vector2.one*.5f);
            return value;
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

        public float MimicWallViewportY => Mathf.Min(.795f,
            (Screen.safeArea.yMax - HeaderBottom * Screen.width / ReferenceWidth) / Mathf.Max(1, Screen.height) - .07f);

        public void Reset()
        {
            card.SetActive(false);
            ShowTutorial(true);
            exportStatus.text = "";
            result.enabled = flash.enabled = false;
            feedbackTime = 0;
            burstTime = 1;
            foreach (var spark in sparks) spark.gameObject.SetActive(false);
        }

        public void ShowTutorial(bool visible) => tutorial.gameObject.SetActive(visible);

        public void PlaceTutorial(float viewportY) =>
            tutorial.anchorMin = tutorial.anchorMax = new Vector2(.5f, viewportY);

        public void Status(int score, float energy, int fooledStreak, bool courage)
        {
            if (score != displayedScore)
            {
                displayedScore = score;
                counter.text = score.ToString();
            }
            if (fooledStreak != displayedStreak || courage != displayedCourage)
            {
                displayedStreak = fooledStreak;
                displayedCourage = courage;
                streak.text = courage ? $"КУРАЖ  •  СЕРИЯ {fooledStreak}" : $"СЕРИЯ {fooledStreak}/{courageThreshold}";
                streak.color = courage ? theme.amber : theme.ivory;
            }
            float level = Mathf.Round(Mathf.Clamp01(energy)*168f)/168f;
            if (level == displayedEnergy) return;
            displayedEnergy = level;
            fill.anchorMax = new Vector2(level,1);
        }

        public void Feedback(MoveResult move, Vector2 screen)
        {
            if (!move.Predicted && !move.Fooled) return;
            result.text = move.IsBluff ? theme.bluff : move.Predicted ? theme.predicted : theme.fooled;
            result.color = move.IsBluff ? theme.bluffGlow : move.Predicted ? theme.danger : theme.amber;
            result.enabled = true;
            feedbackTime = FeedbackSeconds;
            doubleFlash = move.IsBluff;
            flashStrength = move.Predicted ? .32f : move.IsBluff ? .24f : .14f;
            if (!move.Fooled) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out burstOrigin);
            burstTime = 0;
            for (int i = 0; i < sparks.Length; i++)
            {
                var spark = sparks[i];
                spark.GetComponent<Image>().color = i % 2 == 0 ? result.color : theme.ivory;
                spark.gameObject.SetActive(true);
            }
        }

        public void End(RunSummary run)
        {
            total.text = $"{theme.score}  {run.Score}";
            guessed.text = run.ReadCount + run.FooledCount == 0 ? "—" : $"{run.GuessedPercent}%";
            bluffs.text = run.BluffCount.ToString();
            style.text = $"СТИЛЬ  •  {run.StyleTitle}";
            card.SetActive(true);
        }

        public bool IsExportTap(Vector2 position) =>
            exportButton.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(exportButton, position);

        public void ShowStatsSaveError() => exportStatus.text = "Статистику пока не удалось записать";

        public void ShowExportResult(bool exported)
        {
            if (!exported)
            {
                exportStatus.text = "Не удалось экспортировать статистику";
                return;
            }
#if UNITY_ANDROID && !UNITY_EDITOR
            exportStatus.text = "";
#else
            exportStatus.text = "JSON скопирован";
#endif
        }

        public void Animate(float dt)
        {
            Layout();
            if (feedbackTime > 0)
            {
                feedbackTime = Mathf.Max(0, feedbackTime-dt);
                float age = FeedbackSeconds - feedbackTime;
                float pulse = Mathf.Clamp01(1 - age / (doubleFlash ? .13f : .21f));
                if (doubleFlash)
                    pulse = Mathf.Max(pulse, .65f * Mathf.Clamp01(1 - Mathf.Abs(age - .19f) / .065f));
                flash.enabled = pulse > 0;
                if (flash.enabled)
                {
                    Color tint = result.color;
                    tint.a = pulse * flashStrength;
                    flash.color = tint;
                }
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
