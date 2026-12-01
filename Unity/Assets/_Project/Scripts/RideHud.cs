using Horse.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Horse.Gameplay
{
    internal enum SettingsAction
    {
        None = 0,
        Close,
        ThemeDream,
        ThemeDungeon,
        PresetJelly,
        PresetHoney,
        BackgroundNext,
        QualityHigh,
        QualityFast,
        Width3,
        Width5,
        Width7
    }

    internal sealed class RideHud
    {
        const float ReferenceWidth = 390, HeaderBottom = 92, EyeDeckHeight = 52;
        const float TopZoneHeight = HeaderBottom + EyeDeckHeight + 8;
        const float FeedbackSeconds = .66f;

        readonly RectTransform canvasRect, safe, topBackdrop, track, fill, exportButton, settingsButton, tutorial;
        readonly RectTransform[] sparks = new RectTransform[8];
        readonly Image[] eyeSegments = new Image[5];
        readonly Image[] gearIconParts = new Image[6];
        readonly Image topBackdropImg, headerImg, trackImg, fillImg, eyeFrameImg, eyeRecess, eyeDivider;
        readonly Image settingsBtnBg, gearInnerHole, tutorialBg, cardBg, cardDivider, exportBg, flash;
        readonly Text energyLabel, scoreLabel, counter, streak;
        readonly Text titleLabel, guessedHeading, bluffsHeading, exportLabel;
        readonly Text result, total, guessed, bluffs, style, exportStatus;
        readonly GameObject card;

        // Settings modal overlay (Gear icon -> Theme, Tile Preset, Background, FX, + Debug 3/5/7 Width)
        readonly GameObject settingsOverlay;
        readonly RectTransform settingsCardRect, settingsCloseBtn;
        readonly Image settingsCardBg, settingsDivider, settingsCloseBg;
        readonly Text settingsTitle, settingsCloseLabel;
        readonly Text[] settingsRowLabels = new Text[5];
        readonly RectTransform btnThemeDream, btnThemeDungeon;
        readonly Image imgThemeDream, imgThemeDungeon;
        readonly Text lblThemeDream, lblThemeDungeon;
        readonly RectTransform btnPresetJelly, btnPresetHoney;
        readonly Image imgPresetJelly, imgPresetHoney;
        readonly Text lblPresetJelly, lblPresetHoney;
        readonly RectTransform btnBackground;
        readonly Image imgBackground;
        readonly Text lblBackground;
        readonly RectTransform btnFxHigh, btnFxFast;
        readonly Image imgFxHigh, imgFxFast;
        readonly Text lblFxHigh, lblFxFast;
#if DEVELOPMENT_BUILD || UNITY_EDITOR
        readonly RectTransform btnWidth3, btnWidth5, btnWidth7;
        readonly Image imgWidth3, imgWidth5, imgWidth7;
        readonly Text lblWidth3, lblWidth5, lblWidth7;
#endif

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
        bool doubleFlash, displayedCourage;
        int displayedScore = -1, displayedStreak = -1;
        float displayedEnergy = -1;

        // Cached Settings state for live theme re-tinting
        bool stIsDream = true, stFastMode;
        int stPresetIdx, stBoardWidth = 5;
        string stBgName = "Пэрриш";

        public bool IsSettingsOpen => settingsOverlay && settingsOverlay.activeSelf;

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

            // Top zone covering status bar + HUD + Mimic eye deck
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

            // Dedicated Mimic Eye docked cleanly above the board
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

            // Clean Settings Gear Icon button (replaces JELLY/HONEY & FX buttons on the gameplay bar)
            settingsBtnBg = Panel(safe, "Settings gear button", theme.hudButtonBg);
            settingsButton = settingsBtnBg.rectTransform;
            Place(settingsButton, new Vector2(1, 1), new Vector2(-12, -(HeaderBottom + 4 + EyeDeckHeight * .5f)),
                new Vector2(38, 38), new Vector2(1, .5f));
            BuildGearIcon(settingsButton, theme.mint, theme.hudButtonBg, gearIconParts, out gearInnerHole);

            tutorialBg = Panel(canvasRect, "First moves", theme.hudTutorialBg);
            tutorial = tutorialBg.rectTransform;
            Place(tutorial, new Vector2(.5f, .60f), Vector2.zero, new Vector2(354, 46), Vector2.one * .5f);
            var tutorialLabel = Label(tutorial, "Нажми на светящуюся клетку", 20, Color.white, TextAnchor.MiddleCenter);
            tutorialLabel.fontStyle = FontStyle.Bold;
            Stretch(tutorialLabel.rectTransform);

            // End-of-run Dossier card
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

            // Settings Modal Overlay (Theme, Tile Preset, Background, FX, + Debug 3/5/7 Width)
            var dimBg = Panel(canvasRect, "Settings overlay", new Color(0.02f, 0.04f, 0.12f, 0.62f));
            Stretch(dimBg.rectTransform);
            settingsOverlay = dimBg.gameObject;

#if DEVELOPMENT_BUILD || UNITY_EDITOR
            const float modalH = 382f;
#else
            const float modalH = 328f;
#endif
            settingsCardBg = Panel(settingsOverlay.transform, "Settings card", theme.hudPanelColor);
            settingsCardRect = settingsCardBg.rectTransform;
            Place(settingsCardRect, Vector2.one * .5f, new Vector2(0f, -12f), new Vector2(332f, modalH), Vector2.one * .5f);

            float topY = modalH * .5f - 28f;
            settingsTitle = Label(settingsCardRect, "НАСТРОЙКИ", 17, theme.mint, TextAnchor.MiddleCenter);
            settingsTitle.fontStyle = FontStyle.Bold;
            Place(settingsTitle.rectTransform, Vector2.one * .5f, new Vector2(0f, topY), new Vector2(240f, 28f), Vector2.one * .5f);

            settingsDivider = Panel(settingsCardRect, "Settings divider", theme.hudDividerColor);
            Place(settingsDivider.rectTransform, Vector2.one * .5f, new Vector2(0f, topY - 22f), new Vector2(296f, 1.5f), Vector2.one * .5f);

            float rowY = topY - 54f;
            const float rowStep = 50f;

            // Row 0: Theme (Dream / Dungeon)
            settingsRowLabels[0] = MakeSettingsRowLabel(settingsCardRect, "ТЕМА", rowY);
            btnThemeDream = MakeSettingsOption(settingsCardRect, "Dream", 24f, rowY, 84f, out imgThemeDream, out lblThemeDream);
            btnThemeDungeon = MakeSettingsOption(settingsCardRect, "Dungeon", 114f, rowY, 84f, out imgThemeDungeon, out lblThemeDungeon);
            rowY -= rowStep;

            // Row 1: Tile Preset (Желе / Мёд)
            settingsRowLabels[1] = MakeSettingsRowLabel(settingsCardRect, "ПЛИТКИ", rowY);
            btnPresetJelly = MakeSettingsOption(settingsCardRect, "Желе", 24f, rowY, 84f, out imgPresetJelly, out lblPresetJelly);
            btnPresetHoney = MakeSettingsOption(settingsCardRect, "Мёд", 114f, rowY, 84f, out imgPresetHoney, out lblPresetHoney);
            rowY -= rowStep;

            // Row 2: Background (BackgroundTheme selector)
            settingsRowLabels[2] = MakeSettingsRowLabel(settingsCardRect, "ФОН", rowY);
            btnBackground = MakeSettingsOption(settingsCardRect, "Пэрриш", 69f, rowY, 174f, out imgBackground, out lblBackground);
            rowY -= rowStep;

            // Row 3: Graphics / FX (Макс / Быстр)
            settingsRowLabels[3] = MakeSettingsRowLabel(settingsCardRect, "ГРАФИКА", rowY);
            btnFxHigh = MakeSettingsOption(settingsCardRect, "Макс", 24f, rowY, 84f, out imgFxHigh, out lblFxHigh);
            btnFxFast = MakeSettingsOption(settingsCardRect, "Быстр", 114f, rowY, 84f, out imgFxFast, out lblFxFast);
            rowY -= rowStep;

#if DEVELOPMENT_BUILD || UNITY_EDITOR
            // Row 4 (Debug only): Core 0.5.0 Board Width 3 / 5 / 7
            settingsRowLabels[4] = MakeSettingsRowLabel(settingsCardRect, "ШИРИНА", rowY);
            btnWidth3 = MakeSettingsOption(settingsCardRect, "3", 8f, rowY, 52f, out imgWidth3, out lblWidth3);
            btnWidth5 = MakeSettingsOption(settingsCardRect, "5", 69f, rowY, 52f, out imgWidth5, out lblWidth5);
            btnWidth7 = MakeSettingsOption(settingsCardRect, "7", 130f, rowY, 52f, out imgWidth7, out lblWidth7);
            rowY -= rowStep;
#endif

            settingsCloseBg = Panel(settingsCardRect, "Close settings", theme.mint);
            settingsCloseBtn = settingsCloseBg.rectTransform;
            Place(settingsCloseBtn, Vector2.one * .5f, new Vector2(0f, -modalH * .5f + 32f), new Vector2(156f, 36f), Vector2.one * .5f);
            settingsCloseLabel = Label(settingsCloseBtn, "Закрыть", 14, theme.background, TextAnchor.MiddleCenter);
            settingsCloseLabel.fontStyle = FontStyle.Bold;
            Stretch(settingsCloseLabel.rectTransform);
            settingsOverlay.SetActive(false);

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

        static void BuildGearIcon(RectTransform parent, Color gearColor, Color holeColor, Image[] parts, out Image innerHole)
        {
            // 4 rotated spokes (8 crisp gear teeth) + solid outer ring + dark center cutout
            for (int i = 0; i < 4; i++)
            {
                var spoke = Panel(parent, $"GearSpoke_{i}", gearColor);
                Place(spoke.rectTransform, Vector2.one * .5f, Vector2.zero, new Vector2(22f, 4.4f), Vector2.one * .5f);
                spoke.rectTransform.localRotation = Quaternion.Euler(0f, 0f, i * 45f);
                parts[i] = spoke;
            }
            var body = Panel(parent, "GearBody", gearColor);
            Place(body.rectTransform, Vector2.one * .5f, Vector2.zero, new Vector2(14.5f, 14.5f), Vector2.one * .5f);
            parts[4] = body;
            var bodyDiag = Panel(parent, "GearBodyDiag", gearColor);
            Place(bodyDiag.rectTransform, Vector2.one * .5f, Vector2.zero, new Vector2(14.5f, 14.5f), Vector2.one * .5f);
            bodyDiag.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            parts[5] = bodyDiag;

            innerHole = Panel(parent, "GearHole", holeColor);
            Place(innerHole.rectTransform, Vector2.one * .5f, Vector2.zero, new Vector2(7.5f, 7.5f), Vector2.one * .5f);
            innerHole.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }

        Text MakeSettingsRowLabel(RectTransform cardRoot, string text, float y)
        {
            var lbl = Label(cardRoot, text, 12, theme.ivory, TextAnchor.MiddleLeft);
            lbl.fontStyle = FontStyle.Bold;
            Place(lbl.rectTransform, Vector2.one * .5f, new Vector2(-100f, y), new Vector2(102f, 30f), Vector2.one * .5f);
            return lbl;
        }

        RectTransform MakeSettingsOption(RectTransform cardRoot, string caption, float x, float y, float width,
            out Image bgImg, out Text label)
        {
            bgImg = Panel(cardRoot, $"Opt_{caption}", theme.hudButtonBg);
            var rt = bgImg.rectTransform;
            Place(rt, Vector2.one * .5f, new Vector2(x, y), new Vector2(width, 32f), Vector2.one * .5f);
            label = Label(rt, caption, 13, Color.white, TextAnchor.MiddleCenter);
            label.fontStyle = FontStyle.Bold;
            Stretch(label.rectTransform);
            return rt;
        }

        public void ApplyTheme(ThemeData newTheme)
        {
            if (!newTheme) return;
            theme = newTheme;

            Color topCol = theme.hudTopBackdrop.a > .01f ? theme.hudTopBackdrop : theme.background;
            Color panelCol = theme.hudPanelColor.a > .01f ? theme.hudPanelColor : new Color(.054f, .11f, .14f, 1f);
            Color trackCol = theme.hudTrackColor.a > .01f ? theme.hudTrackColor : new Color(.17f, .28f, .31f, 1f);
            Color btnCol = theme.hudButtonBg.a > .01f ? theme.hudButtonBg : new Color(.065f, .14f, .175f, 1f);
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
            settingsBtnBg.color = btnCol;
            for (int i = 0; i < gearIconParts.Length; i++)
                if (gearIconParts[i]) gearIconParts[i].color = theme.mint;
            if (gearInnerHole) gearInnerHole.color = btnCol;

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

            settingsCardBg.color = new Color(panelCol.r, panelCol.g, panelCol.b, .95f);
            settingsTitle.color = theme.mint;
            settingsDivider.color = divCol;
            settingsCloseBg.color = theme.mint;
            settingsCloseLabel.color = theme.background;
            for (int i = 0; i < settingsRowLabels.Length; i++)
                if (settingsRowLabels[i]) settingsRowLabels[i].color = theme.ivory;

#if DEVELOPMENT_BUILD
            if (fpsBg) fpsBg.color = new Color(tutCol.r, tutCol.g, tutCol.b, .88f);
#endif
            RefreshSettingsVisuals();
        }

        public void OpenSettings(bool open)
        {
            if (!settingsOverlay) return;
            settingsOverlay.SetActive(open);
            if (open) RefreshSettingsVisuals();
        }

        public void SyncSettingsState(bool isDream, int presetIdx, string bgName, bool fastMode, int boardWidth)
        {
            stIsDream = isDream;
            stPresetIdx = presetIdx;
            stBgName = string.IsNullOrEmpty(bgName) ? "—" : bgName;
            stFastMode = fastMode;
            stBoardWidth = boardWidth;
            RefreshSettingsVisuals();
        }

        void RefreshSettingsVisuals()
        {
            if (!settingsOverlay) return;
            StyleToggle(imgThemeDream, lblThemeDream, active: stIsDream, enabled: true);
            StyleToggle(imgThemeDungeon, lblThemeDungeon, active: !stIsDream, enabled: true);

            StyleToggle(imgPresetJelly, lblPresetJelly, active: stIsDream && stPresetIdx == 0, enabled: stIsDream);
            StyleToggle(imgPresetHoney, lblPresetHoney, active: stIsDream && stPresetIdx != 0, enabled: stIsDream);

            if (lblBackground) lblBackground.text = stIsDream ? stBgName : "Подземелье";
            StyleToggle(imgBackground, lblBackground, active: stIsDream, enabled: stIsDream);

            StyleToggle(imgFxHigh, lblFxHigh, active: !stFastMode, enabled: true);
            StyleToggle(imgFxFast, lblFxFast, active: stFastMode, enabled: true);

#if DEVELOPMENT_BUILD || UNITY_EDITOR
            StyleToggle(imgWidth3, lblWidth3, active: stBoardWidth == 3, enabled: true);
            StyleToggle(imgWidth5, lblWidth5, active: stBoardWidth == 5, enabled: true);
            StyleToggle(imgWidth7, lblWidth7, active: stBoardWidth == 7, enabled: true);
#endif
        }

        void StyleToggle(Image bg, Text lbl, bool active, bool enabled)
        {
            if (!bg || !lbl) return;
            Color inactiveBg = theme.hudButtonBg.a > .01f ? theme.hudButtonBg : new Color(.08f, .16f, .36f, .92f);
            Color activeBg = theme.mint;
            if (!enabled)
            {
                bg.color = new Color(inactiveBg.r, inactiveBg.g, inactiveBg.b, .38f);
                lbl.color = new Color(theme.ivory.r, theme.ivory.g, theme.ivory.b, .42f);
            }
            else if (active)
            {
                bg.color = activeBg;
                lbl.color = theme.background;
            }
            else
            {
                bg.color = inactiveBg;
                lbl.color = theme.ivory;
            }
        }

        public bool IsSettingsButtonTap(Vector2 position) =>
            settingsButton.gameObject.activeInHierarchy &&
            RectTransformUtility.RectangleContainsScreenPoint(settingsButton, position);

        public SettingsAction HandleSettingsTap(Vector2 position)
        {
            if (!IsSettingsOpen) return SettingsAction.None;
            if (Hit(settingsCloseBtn, position)) return SettingsAction.Close;
            if (Hit(btnThemeDream, position)) return SettingsAction.ThemeDream;
            if (Hit(btnThemeDungeon, position)) return SettingsAction.ThemeDungeon;
            if (Hit(btnPresetJelly, position)) return SettingsAction.PresetJelly;
            if (Hit(btnPresetHoney, position)) return SettingsAction.PresetHoney;
            if (Hit(btnBackground, position)) return SettingsAction.BackgroundNext;
            if (Hit(btnFxHigh, position)) return SettingsAction.QualityHigh;
            if (Hit(btnFxFast, position)) return SettingsAction.QualityFast;
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (Hit(btnWidth3, position)) return SettingsAction.Width3;
            if (Hit(btnWidth5, position)) return SettingsAction.Width5;
            if (Hit(btnWidth7, position)) return SettingsAction.Width7;
#endif
            // Tapping outside the Settings card closes Settings cleanly
            if (!Hit(settingsCardRect, position)) return SettingsAction.Close;
            return SettingsAction.None;
        }

        static bool Hit(RectTransform rt, Vector2 screenPos) =>
            rt && rt.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(rt, screenPos);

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

        public Vector2 SettingsButtonScreenCenter()
        {
            Vector3 world = settingsButton.TransformPoint(settingsButton.rect.center);
            return new Vector2(world.x, Screen.height - world.y);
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
            OpenSettings(false);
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
