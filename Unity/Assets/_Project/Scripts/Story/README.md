# Story Subsystem (`Horse.Core` + `Horse.Gameplay.Story`)

Самостоятельные сюжетные экраны и ядро Gambit's Eye. Все компоненты работают независимо и подключаются Ролью 1 в `HorseGame` через события.

## Подключение Ролью 1 в `HorseGame`

```csharp
using Horse.Core;
using Horse.Gameplay.Story;

var saveStore = new StorySaveStore(); // persistentDataPath/story-state.json
var heroSelect = gameObject.AddComponent<HeroSelectScreen>();
var storyNode = gameObject.AddComponent<StoryNodeScreen>();
var dossier = gameObject.AddComponent<AlgorithmDossierScreen>();

// Опционально: привязать модель DiceHero_D20 из сцены/ассета для Windows .exe
// storyNode.SetD20Prefab(diceHeroD20Prefab);

heroSelect.OnCaptainConfirmed += captain =>
{
    saveStore.Save();
    storyNode.OpenChapterById("example_chapter", saveStore.Data);
};

storyNode.OnBoardRunRequested += levelId =>
{
    saveStore.Save();
    // Запустить уровень доски по levelId; после завершения передать RunSummary в dossier:
};

storyNode.OnEndingReached += ending =>
{
    saveStore.Save();
    Debug.Log($"Финал: {ending.TitleRu} ({ending.Ending})");
};

// После забега по доске (RunSummary summary):
// saveStore.Data.RecordRun(summary);
// saveStore.Save();
// dossier.Show(summary, saveStore.Data, "Глава II — Рынок последнего шанса");
// dossier.OnContinueRequested += () => storyNode.OpenChapterById(nextChapterId, saveStore.Data);
```

## Где лежат главы `Story/*.json`

- Встроенные (автоматически попадают в Windows `.exe`): `Unity/Assets/_Project/Scripts/Story/Resources/Story/<chapterId>.json`
- Переопределение на лету (для быстрой правки Ролью 5): `Unity/Assets/StreamingAssets/Story/<chapterId>.json`
- Формат JSON описан в `Core/Horse.Core/Story/STORY_FORMAT.md`.

## Автопроверки

- Ядро (без UnityEngine): `bash Core/Horse.Core/Tests~/run-tests.sh --filter Story`
- Экраны Unity: меню `Tools > Story > Check Story Screens` (или batchmode `-executeMethod Horse.Gameplay.Story.Editor.StoryScreenChecks.Run`)
