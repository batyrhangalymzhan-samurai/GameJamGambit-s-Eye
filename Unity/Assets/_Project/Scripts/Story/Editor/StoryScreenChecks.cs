using System;
using System.IO;
using Horse.Core;
using UnityEditor;
using UnityEngine;

namespace Horse.Gameplay.Story.Editor
{
    /// <summary>
    /// Автопроверки сюжетных экранов в Unity Editor / batchmode (по образцу PackAChecks)
    /// и синхронизация портретов из Art/DiceHeroes/Portraits в Resources/StoryPortraits.
    /// </summary>
    public static class StoryScreenChecks
    {
        private static readonly string[] PortraitNames =
        {
            "Fighter", "Bard", "Wizard", "Druid", "Warlock", "Ranger", "Sorcerer", "D20"
        };

        [MenuItem("Tools/Story/Sync Portraits From Art")]
        public static void SyncPortraitsFromArt()
        {
            string repoRoot = Directory.GetParent(Directory.GetParent(Application.dataPath).FullName).FullName;
            string srcDir = Path.Combine(repoRoot, "Art", "DiceHeroes", "Portraits");
            string dstDir = Path.Combine(Application.dataPath, "_Project", "Scripts", "Story", "Resources", "StoryPortraits");
            Directory.CreateDirectory(dstDir);

            int copied = 0;
            for (int i = 0; i < PortraitNames.Length; i++)
            {
                string src = Path.Combine(srcDir, PortraitNames[i] + ".png");
                string dst = Path.Combine(dstDir, PortraitNames[i] + ".png");
                if (File.Exists(src))
                {
                    File.Copy(src, dst, overwrite: true);
                    copied++;
                }
            }
            AssetDatabase.Refresh();
            for (int i = 0; i < PortraitNames.Length; i++)
            {
                string assetPath = "Assets/_Project/Scripts/Story/Resources/StoryPortraits/" + PortraitNames[i] + ".png";
                var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer == null) continue;
                bool dirty = false;
                if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; dirty = true; }
                if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; dirty = true; }
                if (importer.mipmapEnabled) { importer.mipmapEnabled = false; dirty = true; }
                if (importer.maxTextureSize > 1024) { importer.maxTextureSize = 1024; dirty = true; }
                if (dirty) importer.SaveAndReimport();
            }
            Debug.Log("StoryScreenChecks: synced and configured " + copied + " sprite portraits from Art/DiceHeroes/Portraits.");
        }

        [MenuItem("Tools/Story/Check Story Screens")]
        public static void Run()
        {
            var host = new GameObject("StoryScreensTestHost") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                // 1. Проверка загрузки всех 8 портретов
                for (int i = 0; i < PortraitNames.Length; i++)
                {
                    Sprite sp = StoryPortraitLoader.Load(PortraitNames[i]);
                    Require(sp != null && sp.texture != null && sp.texture.width >= 64,
                        "Portrait failed to load: " + PortraitNames[i]);
                }

                // 2. Проверка HeroSelectScreen (7 героев, пассивки, выбор капитана)
                var state = new StoryState(2026);
                var heroScreen = host.AddComponent<HeroSelectScreen>();
                HeroClass? confirmedCaptain = null;
                int highlights = 0;
                heroScreen.OnHeroHighlighted += _ => highlights++;
                heroScreen.OnCaptainConfirmed += cap => confirmedCaptain = cap;

                heroScreen.Show(state);
                Require(heroScreen.IsVisible, "HeroSelectScreen should be visible after Show");
                for (int h = 0; h < HeroCatalog.Count; h++)
                    heroScreen.SelectHero((HeroClass)h);
                Require(highlights >= HeroCatalog.Count, "Expected highlight events for all 7 heroes");

                heroScreen.SelectHero(HeroClass.Bard);
                heroScreen.ConfirmSelection();
                Require(confirmedCaptain == HeroClass.Bard, "OnCaptainConfirmed should fire Bard");
                Require(state.HasChosenCaptain && state.Captain == HeroClass.Bard, "StoryState captain should be Bard");
                Require(!heroScreen.IsVisible, "HeroSelectScreen should hide after ConfirmSelection");

                // 3. Проверка StoryNodeScreen + example_chapter.json + 3D DiceHero_D20 roll
                var storyScreen = host.AddComponent<StoryNodeScreen>();
                int nodesEntered = 0;
                D20RollResult lastRoll = null;
                string requestedLevel = null;
                string completedChapter = null;
                storyScreen.OnNodeEntered += _ => nodesEntered++;
                storyScreen.OnD20Rolled += r => lastRoll = r;
                storyScreen.OnBoardRunRequested += lvl => requestedLevel = lvl;
                storyScreen.OnChapterCompleted += ch => completedChapter = ch;

                storyScreen.OpenChapterById(StoryCatalogLoader.DefaultExampleChapterId, state);
                Require(storyScreen.IsVisible, "StoryNodeScreen should be visible");
                Require(storyScreen.RollVisualStage != null && storyScreen.RollVisualStage.IsUsingDiceHeroModel,
                    "Expected D20RollVisualStage to load DiceHero_D20.fbx in Editor");

                // Пролистываем реплики первого узла и делаем D20-бросок проверки Алиби
                storyScreen.AdvanceLineOrContinue();
                storyScreen.SelectChoiceById("check_alibi_now");
                Require(lastRoll != null && storyScreen.IsRollOverlayOpen, "D20 roll overlay should open on roll choice");
                storyScreen.RollVisualStage.Tick(0.4f);
                storyScreen.SkipRollAndContinue();
                Require(!storyScreen.IsRollOverlayOpen, "Roll overlay should close after continue");
                Require(storyScreen.CurrentView.Node.Id == "market_auction_medallion", "Should advance to Auction node");

                // Узел Аукциона: перебиваем ставку монетами
                storyScreen.AdvanceLineOrContinue();
                storyScreen.SelectChoiceById("bid_coins");
                Require(state.HasWonLot("lot_captain_medallion"), "Auction lot should be won");
                Require(state.HasTestimony("wit_bard_song"), "Witness card should be granted");
                Require(storyScreen.CurrentView.Node.Id == "market_nightfall", "Should advance to run node");

                // Финал главы с запросом уровня 1-05
                storyScreen.AdvanceLineOrContinue();
                storyScreen.AdvanceLineOrContinue();
                Require(requestedLevel == "1-05", "Expected board run request for level 1-05, got: " + requestedLevel);
                Require(completedChapter == StoryCatalogLoader.DefaultExampleChapterId, "Expected chapter completion callback");
                Require(nodesEntered == 3, "Expected 3 entered nodes, got: " + nodesEntered);

                // 4. Проверка «Досье Алгоритма» (AlgorithmDossierScreen)
                var dossier = host.AddComponent<AlgorithmDossierScreen>();
                bool continued = false;
                dossier.OnContinueRequested += () => continued = true;

                var snap = new AlgorithmSnapshot
                {
                    HasRun = true,
                    LevelId = "1-05",
                    Distance = 42,
                    Score = 880,
                    ReadCount = 17,
                    FooledCount = 8,
                    GuessedPercent = 68,
                    BluffCount = 2,
                    BestFooledStreak = 2,
                    Style = PlayStyle.RightHanded,
                };
                state.RecordAlgorithmSnapshot(snap, applyStoryFallout: false);
                dossier.ShowSnapshot(snap, state, "Глава II — Рынок последнего шанса");
                Require(dossier.IsVisible, "AlgorithmDossierScreen should be visible");
                Require(dossier.LastHeadline == "Глаз угадал тебя на 68%",
                    "Unexpected dossier headline: " + dossier.LastHeadline);
                dossier.Continue();
                Require(continued && !dossier.IsVisible, "AlgorithmDossierScreen should fire OnContinueRequested and hide");

                // 5. Проверка JSON-сохранения StoryState
                string savedJson = state.ToJson(false);
                StoryState loaded = StoryState.FromJson(savedJson);
                Require(loaded.ToJson(false) == savedJson, "StoryState JSON round-trip mismatch");

                Debug.Log("StoryScreenChecks PASSED: portraits, HeroSelectScreen, StoryNodeScreen (DiceHero_D20), AlgorithmDossierScreen, JSON save.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("StoryScreenChecks: " + message);
        }
    }
}
