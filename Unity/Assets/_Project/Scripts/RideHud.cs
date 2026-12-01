using Horse.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Horse.Gameplay
{
    internal sealed class RideHud
    {
        const float ReferenceWidth = 390, HeaderBottom = 92, EyeDeckHeight = 52;
        const float TopZoneHeight = HeaderBottom + EyeDeckHeight + 8;
        const float FeedbackSeconds = .66f;

        readonly RectTransform canvasRect, safe, topBackdrop, track, fill, exportButton, qualityButton, presetButton, tutorial;
        readonly RectTransform[] sparks = new RectTransform[8];
        readonly Image[] eyeSegments = new Image[5];
        readonly Image topBackdropImg, headerImg, trackImg, fillImg, eyeFrameImg, eyeRecess, eyeDivider;
        readonly Image qualityBg, presetBg, tutorialBg, cardBg, cardDivider, exportBg, flash;
        readonly Text energyLabel, scoreLabel, counter, streak, qualityLabel, presetLabel;
        readonly Text titleLabel, guessedHeading, bluffsHeading, exportLabel;
        readonly Text result, total, guessed, bluffs, style, exportStatus;
        readonly GameObject card;
        readonly Font font;
        ThemeData theme;
        Color eyeIdleColor, eyeBrightColor, eyeMimicAccent;
#if DEVELOPMENT_BUILD
        readonly Image fpsBg;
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
        float courageFlashRemaining, courageFlashDuration, courageFlashAlpha;
        int activeSparkCount = 8;
        bool doubleFlash, displayedCourage, currentFastMode, presetAlternate;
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

            // Top zone covering status bar + HUD + Mimic eye deck (translucent cobalt glass in Dream, opaque dark teal in Dungeon)
            topBackdropImg = Panel(canvasRect, "Top backdrop", theme.hudTopBackdrop);
            topBackdrop = topBackdropImg.rectTransform;
            topBackdrop.anchorMin = new Vector2(0, .8f);
            topBackdrop.anchorMax = Vector2.one;
            topBackdrop.offsetMin = topBackdrop.offsetMax = Vector2.zero;

            eyeDivider = Panel(topBackdrop, "Board divider", theme.hudDividerColor);
            eyeDivider.rectTransform.anchorMin = Vector2.zero;
            eyeDivider.rectTransform.anchorMax = new Vector2(1, 0);
            eyeDivider.rectTransform.pivot = new Vector2(.5f, 0);
            eyeDivider.rectTransform.sizeDelta = new Vector2(0, 2);
            eyeDivider.rectTransform.anchoredPosition = Vector2.zero;

            safe = Rect("Safe area", canvasRect);
            Layout();

            headerImg = Panel(safe, "Status", theme.hudPanelColor);
            var header = headerImg.rectTransform;
            header.anchorMin = new Vector2(0, 1);
            header.anchorMax = Vector2.one;
            header.offsetMin = new Vector2(12, -HeaderBottom);
            header.offsetMax = new Vector2(-12, -8);
            energyLabel = Label(header, theme.energy, 12, theme.mint, TextAnchor.MiddleLeft);
            Place(energyLabel.rectTransform, new Vector2(0, 1), new Vector2(14, -20), new Vector2(140, 24), new Vector2(0, .5f));
            trackImg = Panel(header, "Reserve", theme.hudTrackColor);
            track = trackImg.rectTransform;
            Place(track, new Vector2(0, 0), new Vector2(14, 41), new Vector2(168, 8), new Vector2(0, .5f));
            fillImg = Panel(track, "Energy", theme.mint);
            fill = fillImg.rectTransform;
            Stretch(fill);
            scoreLabel = Label(header, theme.score, 11, theme.ivory, TextAnchor.MiddleRight);
            Place(scoreLabel.rectTransform, Vector2.one, new Vector2(-14, -15), new Vector2(105, 20), new Vector2(1, .5f));
            counter = Label(header, "0", 28, Color.white, TextAnchor.MiddleRight);
            Place(counter.rectTransform, Vector2.one, new Vector2(-14, -44), new Vector2(120, 34), new Vector2(1, .5f));
            streak = Label(header, "", 12, theme.ivory, TextAnchor.MiddleLeft);
            Place(streak.rectTransform, Vector2.zero, new Vector2(14, 15), new Vector2(210, 19), new Vector2(0, .5f));

            // Dedicated Mimic Eye docked cleanly above the board (inside TopBackdrop, below Status HUD)
            eyeFrameImg = Panel(safe, "Mimic eye frame", theme.hudPanelColor);
            var eyeFrame = eyeFrameImg.rectTransform;
            Place(eyeFrame, new Vector2(.5f, 1), new Vector2(0, -(HeaderBottom + 4 + EyeDeckHeight * .5f)),
                new Vector2(142, 42), new Vector2(.5f, .5f));
            eyeRecess = Panel(eyeFrame, "Eye recess", Color.Lerp(theme.background, Color.black, .35f));
            Place(eyeRecess.rectTransform, Vector2.one * .5f, Vector2.zero, new Vector2(128, 32), Vector2.one * .5f);
            int seg = 0;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int half = -1; half <= 1; half += 2)
                {
                    var stroke = Panel(eyeRecess.rectTransform, "Eye outline", theme.hudDividerColor);
                    Place(stroke.rectTransform, Vector2.one * .5f,
                        new Vector2(side * 24f, half * 6.5f), new Vector2(52f, 3.2f), Vector2.one * .5f);
                    stroke.rectTransform.localRotation = Quaternion.Euler(0, 0, -side * half * 18f);
                    eyeSegments[seg++] = stroke;
                }
            }
            var pupil = Panel(eyeRecess.rectTransform, "Eye pupil", theme.hudDividerColor);
            Place(pupil.rectTransform, Vector2.one * .5f, Vector2.zero, new Vector2(14f, 14f), Vector2.one * .5f);
            pupil.rectTransform.localRotation = Quaternion.Euler(0, 0, 45f);
            eyeSegments[seg] = pupil;

            // Symmetrical left pill: live Tile Material Preset switcher ("ЖЕЛЕ" / "МЁД") without restart
            presetBg = Panel(safe, "Tile preset toggle", theme.hudButtonBg);
            presetButton = presetBg.rectTransform;
            Place(presetButton, new Vector2(0, 1), new Vector2(12, -(HeaderBottom + 4 + EyeDeckHeight * .5f)),
                new Vector2(94, 28), new Vector2(0, .5f));
            presetLabel = Label(presetButton, "ЖЕЛЕ", 11, theme.mint, TextAnchor.MiddleCenter);
            presetLabel.fontStyle = FontStyle.Bold;
            Stretch(presetLabel.rectTransform);
            presetButton.gameObject.SetActive(false);

            // Compact Quality toggle pill (High / Fast mode) neatly docked right of the Mimic Eye, above the ribbon
            qualityBg = Panel(safe, "Quality toggle", theme.hudButtonBg);
            qualityButton = qualityBg.rectTransform;
            Place(qualityButton, new Vector2(1, 1), new Vector2(-12, -(HeaderBottom + 4 + EyeDeckHeight * .5f)),
                new Vector2(94, 28), new Vector2(1, .5f));
            qualityLabel = Label(qualityButton, "FX: МАКС", 11, theme.mint, TextAnchor.MiddleCenter);
            qualityLabel.fontStyle = FontStyle.Bold;
            Stretch(qualityLabel.rectTransform);

            tutorialBg = Panel(canvasRect, "First moves", theme.hudTutorialBg);
            tutorial = tutorialBg.rectTransform;
            Place(tutorial, new Vector2(.5f, .60f), Vector2.zero, new Vector2(354, 46), Vector2.one * .5f);
            var tutorialLabel = Label(tutorial, "Нажми на светящуюся клетку", 20, Color.white, TextAnchor.MiddleCenter);
            tutorialLabel.fontStyle = FontStyle.Bold;
            Stretch(tutorialLabel.rectTransform);

            cardBg = Panel(safe, "Dossier", theme.hudPanelColor);
            card = cardBg.gameObject;
            Place((RectTransform)card.transform, Vector2.one * .5f, Vector2.zero, new Vector2(312, 264), Vector2.one * .5f);
            titleLabel = Label(card.transform, theme.summary, 17, theme.mint, TextAnchor.MiddleCenter);
            Center(titleLabel.rectTransform, 106, 25);
            total = Label(card.transform, "", 28, theme.ivory, TextAnchor.MiddleCenter);
            Center(total.rectTransform, 72, 36);
            guessed = Metric("УГАДАНО", -70, out guessedHeading);
            bluffs = Metric("БЛЕФЫ", 70, out bluffsHeading);
            style = Label(card.transform, "", 16, theme.ivory, TextAnchor.MiddleCenter);
            Center(style.rectTransform, -24, 24);
            cardDivider = Panel(card.transform, "Divider", theme.hudTrackColor);
            Center(cardDivider.rectTransform, -43, 1);
            var prompt = Label(card.transform, theme.restart, 13, Color.white, TextAnchor.MiddleCenter);
            Place(prompt.rectTransform, Vector2.one * .5f, new Vector2(-69, -75), new Vector2(133, 42), Vector2.one * .5f);
            exportBg = Panel(card.transform, "Export", theme.mint);
            exportButton = exportBg.rectTransform;
            Place(exportButton, Vector2.one * .5f, new Vector2(70, -75), new Vector2(132, 42), Vector2.one * .5f);
            exportLabel = Label(exportButton, "Экспорт", 15, theme.background, TextAnchor.MiddleCenter);
            Stretch(exportLabel.rectTransform);
            exportStatus = Label(card.transform, "", 12, theme.ivory, TextAnchor.MiddleCenter);
            Center(exportStatus.rectTransform, -111, 22);

            result = Label(safe, "", 28, theme.amber, TextAnchor.MiddleCenter);
            Place(result.rectTransform, new Vector2(.5f, .44f), Vector2.zero, new Vector2(340, 44), Vector2.one * .5f);

            for (int i = 0; i < sparks.Length; i++)
            {
                var spark = sparks[i] = Panel(canvasRect, "Energy spark", i % 2 == 0 ? theme.amber : theme.mint).rectTransform;
                Place(spark, Vector2.one * .5f, Vector2.zero, new Vector2(6, 10), Vector2.one * .5f);
                spark.localRotation = Quaternion.Euler(0, 0, 35 + 12 * i);
            }
#if DEVELOPMENT_BUILD
            fpsBg = Panel(safe, "FPS counter", theme.hudTutorialBg);
            var meter = fpsBg.rectTransform;
            Place(meter, new Vector2(1, 0), new Vector2(-12, 12), new Vector2(94, 31), new Vector2(1, 0));
            fpsLabel = Label(meter, "FPS", 17, Color.white, TextAnchor.MiddleCenter);
            Stretch(fpsLabel.rectTransform);
#endif
            ApplyTheme(theme);
            Reset();
        }

        public void ApplyTheme(ThemeData newTheme)
        {
            if (!newTheme) return;
            theme = newTheme;

            Color topCol = theme.hudTopBackdrop.a > .01f ? theme.hudTopBackdrop : theme.background;
            Color panelCol = theme.hudPanelColor.a > .01f ? theme.hudPanelColor : new Color(.054f, .11f, .14f, 1f);
            Color trackCol = theme.hudTrackColor.a > .01f ? theme.hudTrackColor : new Color(.17f, .28f, .31f, 1f);
            Color divCol = theme.hudDividerColor.a > .01f ? theme.hudDividerColor : Color.Lerp(theme.dark, theme.lightTile, .4f);
            Color tutCol = theme.hudTutorialBg.a > .01f ? theme.hudTutorialBg : new Color(.035f, .09f, .13f, 1f);

            eyeIdleColor = theme.floatingBoard
                ? Color.Lerp(theme.hudTrackColor, theme.amber, .38f)
                : Color.Lerp(theme.dark, theme.lightTile, .35f);
            eyeBrightColor = Color.Lerp(theme.amber, theme.ivory, .42f);
            eyeMimicAccent = Color.Lerp(theme.danger, theme.amber, .45f);

            topBackdropImg.color = topCol;
            eyeDivider.color = divCol;
            headerImg.color = panelCol;
            energyLabel.color = theme.mint;
            trackImg.color = trackCol;
            fillImg.color = theme.mint;
            scoreLabel.color = theme.ivory;
            streak.color = displayedCourage ? theme.amber : theme.ivory;
            eyeFrameImg.color = Color.Lerp(panelCol, topCol, .35f);
            eyeRecess.color = Color.Lerp(theme.background, Color.black, .38f);
            tutorialBg.color = tutCol;
            cardBg.color = new Color(panelCol.r, panelCol.g, panelCol.b, .96f);
            titleLabel.color = theme.mint;
            total.color = theme.ivory;
            guessedHeading.color = theme.mint;
            bluffsHeading.color = theme.mint;
            style.color = theme.ivory;
            cardDivider.color = trackCol;
            exportBg.color = theme.mint;
            exportLabel.color = theme.background;
            exportStatus.color = theme.ivory;
#if DEVELOPMENT_BUILD
            if (fpsBg) fpsBg.color = new Color(tutCol.r, tutCol.g, tutCol.b, .88f);
#endif
            SetQualityMode(currentFastMode);
            RefreshPresetPillColors();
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

        Text Metric(string label, float x, out Text heading)
        {
            heading = Label(card.transform, label, 12, theme.mint, TextAnchor.MiddleCenter);
            Place(heading.rectTransform, Vector2.one * .5f, new Vector2(x, 36), new Vector2(132, 20), Vector2.one * .5f);
            var value = Label(card.transform, "", 24, Color.white, TextAnchor.MiddleCenter);
            Place(value.rectTransform, Vector2.one * .5f, new Vector2(x, 9), new Vector2(132, 30), Vector2.one * .5f);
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
            Place(t, Vector2.one * .5f, new Vector2(0, y), new Vector2(280, height), Vector2.one * .5f);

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

            float boardTop = BoardTopViewportY;
            topBackdrop.anchorMin = new Vector2(0, boardTop);
            topBackdrop.anchorMax = Vector2.one;
            topBackdrop.offsetMin = topBackdrop.offsetMax = Vector2.zero;
        }

        /// <summary>Normalized viewport Y (0..1) where the playable ribbon begins cleanly below HUD + Mimic Eye.</summary>
        public float BoardTopViewportY => Mathf.Clamp(
            (Screen.safeArea.yMax - TopZoneHeight * Screen.width / ReferenceWidth) / Mathf.Max(1, Screen.height),
            .68f, .86f);

        public void SetMimicEye(int confidencePercent, bool mimicPhase, Color backdropColor)
        {
            float topAlpha = theme.hudTopBackdrop.a > .01f ? theme.hudTopBackdrop.a : 1f;
            topBackdropImg.color = new Color(backdropColor.r, backdropColor.g, backdropColor.b, topAlpha);
            float intensity = confidencePercent > 0
                ? Mathf.Lerp(.35f, 1f, Mathf.InverseLerp(50, 100, confidencePercent))
                : (mimicPhase ? .22f : 0f);
            Color glowTarget = confidencePercent >= 70 ? eyeMimicAccent : eyeBrightColor;
            Color segColor = Color.Lerp(eyeIdleColor, glowTarget, intensity);
            for (int i = 0; i < eyeSegments.Length; i++)
                eyeSegments[i].color = segColor;
            Color calmDiv = theme.hudDividerColor.a > .01f ? theme.hudDividerColor : Color.Lerp(theme.dark, theme.lightTile, .4f);
            eyeDivider.color = mimicPhase ? Color.Lerp(calmDiv, theme.danger, .48f) : calmDiv;
        }

        public void Reset()
        {
            card.SetActive(false);
            ShowTutorial(true);
            exportStatus.text = "";
            result.enabled = flash.enabled = false;
            feedbackTime = 0;
            courageFlashRemaining = 0;
            burstTime = 1;
            foreach (var spark in sparks) spark.gameObject.SetActive(false);
            SetMimicEye(0, false, theme.hudTopBackdrop.a > .01f ? theme.hudTopBackdrop : theme.background);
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
            float level = Mathf.Round(Mathf.Clamp01(energy) * 168f) / 168f;
            if (level == displayedEnergy) return;
            displayedEnergy = level;
            fill.anchorMax = new Vector2(level, 1);
        }

        public void TriggerCourageFlash(float duration, float alpha)
        {
            courageFlashDuration = Mathf.Max(.05f, duration);
            courageFlashRemaining = courageFlashDuration;
            courageFlashAlpha = Mathf.Clamp01(alpha);
        }

        public void Feedback(MoveResult move, Vector2 screen)
        {
            // Sparks fly into the energy bar for EVERY captured mark (normal Hit, Fooled, Bluff)
            if (move.Hit && !move.Predicted)
            {
                Color sparkPrimary = move.IsBluff ? theme.bluffGlow : move.Fooled ? theme.amber : theme.mint;
                Color sparkSecondary = move.Fooled ? theme.ivory : theme.amber;
                int count = move.Fooled ? sparks.Length : 5;
                LaunchSparks(screen, sparkPrimary, sparkSecondary, count);
            }

            if (!move.Predicted && !move.Fooled) return;
            result.text = move.IsBluff ? theme.bluff : move.Predicted ? theme.predicted : theme.fooled;
            result.color = move.IsBluff ? theme.bluffGlow : move.Predicted ? theme.danger : theme.amber;
            result.enabled = true;
            feedbackTime = FeedbackSeconds;
            doubleFlash = move.IsBluff;
            flashStrength = move.Predicted ? .32f : move.IsBluff ? .24f : .14f;
        }

        void LaunchSparks(Vector2 screen, Color primary, Color secondary, int count)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out burstOrigin);
            burstTime = 0;
            activeSparkCount = Mathf.Clamp(count, 1, sparks.Length);
            for (int i = 0; i < sparks.Length; i++)
            {
                bool active = i < activeSparkCount;
                sparks[i].gameObject.SetActive(active);
                if (active)
                    sparks[i].GetComponent<Image>().color = i % 2 == 0 ? primary : secondary;
            }
        }

        public void End(RunSummary run)
        {
            feedbackTime = 0;
            result.enabled = flash.enabled = false;
            total.text = $"{theme.score}  {run.Score}";
            guessed.text = run.ReadCount + run.FooledCount == 0 ? "—" : $"{run.GuessedPercent}%";
            bluffs.text = run.BluffCount.ToString();
            style.text = $"СТИЛЬ  •  {run.StyleTitle}";
            card.SetActive(true);
        }

        public bool IsExportTap(Vector2 position) =>
            exportButton.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(exportButton, position);

        public bool IsQualityTap(Vector2 position) =>
            qualityButton.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(qualityButton, position);

        public bool IsPresetTap(Vector2 position) =>
            presetButton.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(presetButton, position);

        public void SetTilePresetLabel(string shortLabel, bool isAlternate, bool visible)
        {
            presetAlternate = isAlternate;
            presetButton.gameObject.SetActive(visible);
            if (!visible) return;
            presetLabel.text = string.IsNullOrEmpty(shortLabel) ? "ЖЕЛЕ" : shortLabel;
            RefreshPresetPillColors();
        }

        void RefreshPresetPillColors()
        {
            if (!presetBg || !presetLabel) return;
            Color bg = presetAlternate
                ? (theme.hudButtonAltBg.a > .01f ? theme.hudButtonAltBg : new Color(.22f, .16f, .07f, .92f))
                : (theme.hudButtonBg.a > .01f ? theme.hudButtonBg : new Color(.07f, .13f, .28f, .90f));
            presetBg.color = bg;
            presetLabel.color = presetAlternate ? theme.amber : theme.mint;
        }

        public void SetQualityMode(bool fastMode)
        {
            currentFastMode = fastMode;
            if (fastMode)
            {
                qualityBg.color = theme.hudButtonAltBg.a > .01f ? theme.hudButtonAltBg : new Color(.14f, .13f, .09f, 1f);
                qualityLabel.color = theme.amber;
                qualityLabel.text = "FX: БЫСТР";
            }
            else
            {
                qualityBg.color = theme.hudButtonBg.a > .01f ? theme.hudButtonBg : new Color(.065f, .14f, .175f, 1f);
                qualityLabel.color = theme.mint;
                qualityLabel.text = "FX: МАКС";
            }
        }

#if DEVELOPMENT_BUILD
        public Vector2 QualityButtonScreenCenter()
        {
            Vector3 world = qualityButton.TransformPoint(qualityButton.rect.center);
            return new Vector2(world.x, Screen.height - world.y);
        }

        public Vector2 PresetButtonScreenCenter()
        {
            Vector3 world = presetButton.TransformPoint(presetButton.rect.center);
            return new Vector2(world.x, Screen.height - world.y);
        }
#endif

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
            float flashAlpha = 0f;
            Color flashColor = result.color;
            if (feedbackTime > 0)
            {
                feedbackTime = Mathf.Max(0, feedbackTime - dt);
                float age = FeedbackSeconds - feedbackTime;
                float pulse = Mathf.Clamp01(1 - age / (doubleFlash ? .13f : .21f));
                if (doubleFlash)
                    pulse = Mathf.Max(pulse, .65f * Mathf.Clamp01(1 - Mathf.Abs(age - .19f) / .065f));
                flashAlpha = pulse * flashStrength;
                result.enabled = feedbackTime > 0;
            }
            if (courageFlashRemaining > 0)
            {
                courageFlashRemaining = Mathf.Max(0, courageFlashRemaining - dt);
                float ct = courageFlashRemaining / Mathf.Max(.01f, courageFlashDuration);
                float ca = ct * ct * courageFlashAlpha;
                if (ca > flashAlpha)
                {
                    flashAlpha = ca;
                    flashColor = Color.Lerp(theme.amber, theme.mint, .45f);
                }
            }
            flash.enabled = flashAlpha > .005f;
            if (flash.enabled)
            {
                flashColor.a = flashAlpha;
                flash.color = flashColor;
            }
            if (burstTime >= 1) return;
            burstTime = Mathf.Min(1, burstTime + dt / .48f);
            Vector2 end = canvasRect.InverseTransformPoint(track.TransformPoint(
                new Vector3(track.rect.xMin + displayedEnergy * track.rect.width, 0)));
            for (int i = 0; i < activeSparkCount; i++)
            {
                float t = Mathf.Clamp01((burstTime - .025f * i) / .80f);
                float arc = 4 * t * (1 - t);
                float spread = (i - (activeSparkCount - 1) * .5f) * 16f;
                sparks[i].anchoredPosition = Vector2.Lerp(burstOrigin, end, t) + new Vector2(spread, 56f) * arc;
                sparks[i].gameObject.SetActive(t < 1);
            }
        }
    }
}
