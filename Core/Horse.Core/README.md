# Horse.Core

Игровое ядро **Horse** на чистом C#: `netstandard2.1`, C# 9, **без UnityEngine** и без NuGet-зависимостей.
Один и тот же код работает в клиенте Unity 6 и на сервере мультиплеера (.NET 6/8).

Всё детерминировано: результат забега — чистая функция от `seed`, `GameParams`, профиля игрока
(на момент создания сессии) и последовательности вызовов `Tick` / `TryMove`.

---

## Быстрый старт (Unity)

```csharp
using Horse.Core;

public class HorseRunner : MonoBehaviour
{
    GameSession _session;
    PlayerProfile _profile;

    void Start()
    {
        _profile = PlayerPrefs.HasKey("profile")
            ? PlayerProfile.FromJson(PlayerPrefs.GetString("profile"))
            : new PlayerProfile();

        _session = new GameSession(seed: 12345, profile: _profile);
        _session.OnRowSpawned    += row => SpawnRowView(row);          // нарисовать ряд
        _session.OnWindowStarted += w   => ShowWindow(w);              // таймер, развилка, «Мимик смотрит»
        _session.OnMoved         += r   => AnimateMove(r);             // прыжок / ПРОЧИТАН / ОБМАНУЛ / таймаут
        _session.OnCourageChanged += on => SetCourageFx(on);
        _session.OnGameOver      += summary =>
        {
            _profile.RecordRun(_session);                              // Мимик запомнит привычки
            PlayerPrefs.SetString("profile", _profile.ToJson());
            ShowDossier(summary);                                      // экран «Досье»
        };
        _session.Start();
    }

    void Update() => _session.Tick(Time.deltaTime);   // не вызывайте Tick на паузе

    public void OnSwipe(JumpDir dir)
    {
        MoveResult r = _session.TryMove(dir);
        if (!r.Landed) Debug.Log($"Ход не принят: {r.Reject}");
    }
}
```

Подключение — любой из вариантов:

* **Локальный пакет:** в `Packages/manifest.json` добавить
  `"com.horse.core": "file:../../Core/Horse.Core"` (путь относительно папки `Packages`).
* **Внутри `Assets/`:** скопировать/слинковать папку — `Horse.Core.asmdef` сам соберёт сборку.

`Horse.Core.asmdef` объявлен с `noEngineReferences: true`, так что случайно использовать UnityEngine
в ядре не получится. Папка `Tests~` и скрытая `.build` Unity не импортирует.

---

## Правила (как реализовано)

### Лента и ходы
* Лента шириной **5 колонок** (`GameParams.Columns`), ряды нумеруются вперёд от 0. Конь стартует в `(2, 0)`.
* Конь ходит буквой Г **только вперёд**:

  | `JumpDir`   | Δ(колонка, ряд) | тип |
  |-------------|-----------------|-----|
  | `WideLeft`  | (−2, +1)        | широкий |
  | `LongLeft`  | (−1, +2)        | длинный |
  | `LongRight` | (+1, +2)        | длинный |
  | `WideRight` | (+2, +1)        | широкий |

  За край ленты ходить нельзя (`MoveReject.OffBoard`).
* Время делится на **окна решения** фиксированной длины (1000 мс в начале, каждый цикл волн короче
  на 60 мс, минимум 550 мс; в фазе Мимика +150 мс, в передышке +100 мс). **Один ход за окно.**
  Если сходить рано, конь приземляется сразу, а следующее окно откроется по расписанию (ритм).
* **Лента едет на игрока:** в конце каждого окна край ленты (`SweepRow`) сдвигается на 1 ряд.
  Запас `Lead = Horse.Row − SweepRow`: на старте 2, максимум 3 (если конь убежал дальше, лента
  догоняет). Любой прыжок даёт ≥ +1 ряд, поэтому запас тает только от пропущенных окон.
  `Lead < 0` → конь накрыт лентой → `GameOverReason.Swept`.

### Энергия (0–100)
| событие | изменение |
|---|---|
| попадание на метку | **+6** |
| промах (пустая клетка) | **−4** |
| расход за каждое окно | **−4** (не списывается под куражом) |
| окно без хода (таймаут) | **−4** + расход окна |
| «ПРОЧИТАН» | **−8** + расход окна |
| «ОБМАНУЛ» | **+12** (2 × попадание) + расход окна |

Энергия ограничена `0..MaxEnergy`; при 0 — `GameOverReason.Exhausted`. Все числа — в `GameParams`.

### Подземелье-Мимик
* **Развилка** — окно, в котором ровно **2** легальных хода ведут на метку.
* Если развилка пришлась на **фазу Мимика**, то **в момент открытия окна, до любого ввода**,
  предсказатель выбирает одну из двух меток и записывает прогноз в `session.Journal`.
  Прогноз хранится в `readonly`-поле записи и после этого не меняется. Наружу он виден только
  после разрешения окна: `entry.Prediction == null`, пока окно не закончилось.
* Прыгнул на предсказанную метку → **«ПРОЧИТАН»** (`MoveResult.Predicted`, `Outcome = Read`).
  На другую метку → **«ОБМАНУЛ»** (`MoveResult.Fooled`, `Outcome = Fooled`).
  Мимо обеих или не успел → обычный промах/таймаут (в журнале `Missed`/`Timeout`).
* Предсказатель учится **после** разрешения окна, на всех ходах игрока.

### Предсказатель
Целочисленная (ppm) цепочка сглаживаний Дирихле — интерполированные n-граммы:

```
P ← стартовые веса: правша 60%, длинный прыжок 62%
    (LongRight 37.2% > LongLeft 24.8% > WideRight 22.8% > WideLeft 15.2%)
P ← униграммы ходов            κ=6
P ← контекст 1 последний ход    κ=6     ┐
P ← контекст 2 последних хода   κ=8     ├ n-граммы 1–3
P ← контекст 3 последних хода   κ=10    ┘
P ← те же 4 уровня, но только по выборам на развилках с ЭТОЙ парой направлений  κ=3,6,10,14
сгладить(c, P)[d] = (c[d] + κ·P[d]) / (Σc + κ)
```

Пустой контекст оставляет `P` как есть, так что редкие контексты откатываются к общим.
Прогноз — та из двух меток, у которой `P` больше; при равенстве решают стартовые веса.
Статистика переносится между забегами через профиль: 60% счётчиков, старые привычки постепенно забываются.

### Генератор и гарантия
* Лента генерируется **блоками по 8 рядов**, у каждого блока свой поток PCG32 = f(seed, номер блока).
* **Гарантия:** для **любой** клетки `(c, y)` хотя бы один легальный ход ведёт на метку в рядах
  `y+1`/`y+2`. Куда бы конь ни приземлился (после промаха и таймаута тоже), метку можно взять
  в ближайшем окне, до сдвига ленты. Ряд подбирается перебором всех 2⁵ масок; жёсткое условие
  всегда выполнимо, тупиков нет. Тест проверяет это на 450 000 рядах.
* Мягкие условия зависят от фазы. В спокойной фазе с каждой метки достижима ровно 1 метка
  (одна тропа; выполняется в 98% случаев). В фазе Мимика с каждой метки достижимы ровно 2
  (развилка; 99%). В передышке меток больше.

### Директор волн
Циклы **спокойно (2 блока на разминке, потом 1–2) → развилки с Мимиком (1 блок, +1 каждые 2 цикла,
до 3) → передышка (1)**. С каждым циклом окна короче. План привязан к рядам, а не ко времени,
поэтому генератор может забегать вперёд, и всё по-прежнему зависит только от seed.

### Кураж
**3 «ОБМАНУЛ» подряд** включают кураж: окна, открывшиеся в следующие **4–5 с** (длительность —
из потока seed), не списывают расход. «ПРОЧИТАН», промах и таймаут обнуляют серию
(`CourageStreakResetOnMiss`). Повторный кураж продлевает текущий.

---

## API

### `GameSession`

```csharp
new GameSession(int seed, PlayerProfile profile = null, GameParams parameters = null)
```
Профиль сессия только **читает** (статистику предсказателя). Параметры копируются и проверяются
(`ArgumentException`, если они несовместимы).

| метод | описание |
|---|---|
| `void Start()` | Запуск: создаёт первые ряды (`OnRowSpawned`) и открывает окно 0. Повторный вызов → `InvalidOperationException`. |
| `void Tick(float dt)` | Продвинуть время на `dt` секунд. Внутри время хранится в целых микросекундах. Большой `dt` корректно проходит несколько окон. |
| `void TickMicros(long us)` | То же в микросекундах (для сервера и повторов). |
| `MoveResult TryMove(JumpDir dir)` | Ход. Не бросает исключений: при отказе `Landed == false` и `Reject` объясняет причину. |
| `IReadOnlyList<LegalMove> GetLegalMoves()` | Легальные ходы текущего окна (`Dir`, `Target`, `HasMark`). Пусто, если ход уже сделан или забег не идёт. |
| `void Quit()` | Завершить досрочно (`GameOverReason.Quit`). |
| `RowData GetRow(int)` / `bool TryGetRow(int, out RowData)` | Ряд ленты (ряды далеко позади отбрасываются). |
| `WavePhase GetPhase(int row)` | Фаза волны ряда. |
| `static RunSummary Replay(seed, inputs, endClockMicros, profile?, params?)` | Детерминированный повтор по `InputLog` (сервер / античит). При рассинхронизации — `InvalidOperationException`. |

| свойство | описание |
|---|---|
| `State` (`NotStarted / Running / GameOver`), `IsRunning`, `CanMove` | состояние |
| `Horse` (`Cell`), `Energy`, `MaxEnergy`, `Columns` | конь и энергия |
| `SweepRow`, `Lead`, `TapePosition` | лента; `TapePosition` — плавное значение для рендера |
| `WindowIndex`, `CurrentWindow` (`WindowInfo`), `WindowProgress` (0..1), `WindowTimeLeftSeconds` | окно решения |
| `IsCourageActive`, `FooledStreak` | кураж |
| `Journal` (`MimicJournal`) | журнал прогнозов |
| `InputLog` (`IReadOnlyList<InputRecord>`) | принятые ходы: окно, время, направление |
| `ClockMicros`, `ClockSeconds`, `Seed`, `Params` (копия) | прочее |
| `Summary` (`RunSummary`) | итоги (после конца забега) |

| событие | когда |
|---|---|
| `OnRowSpawned(RowData)` | появился ряд впереди (держится `ViewRowsAhead = 14` рядов) |
| `OnWindowStarted(WindowInfo)` | открылось окно: фаза, развилка, `IsMimic`, `ForkA/ForkB`, `CourageActive`, дедлайн |
| `OnMoved(MoveResult)` | ход разрешён; также **таймаут окна** (`Outcome = Timeout`, `Landed = false`) |
| `OnCourageChanged(bool)` | кураж включился/закончился (на границе окна) |
| `OnGameOver(RunSummary)` | забег окончен |

Порядок при открытии окна: `OnCourageChanged` (если изменилось) → `OnWindowStarted`.
Обработчики могут вызывать `TryMove`/`Quit`, но не `Tick` (будет `InvalidOperationException`).
Сессия не потокобезопасна.

### `MoveResult` (readonly struct)

| поле | смысл |
|---|---|
| `Landed` | ход принят, конь прыгнул |
| `Hit` | приземлился на метку (в т.ч. «ПРОЧИТАН»/«ОБМАНУЛ») |
| `Predicted` | «ПРОЧИТАН» |
| `Fooled` | «ОБМАНУЛ» |
| `Energy` | энергия после хода |
| `Outcome` | `Hit / Miss / Read / Fooled / Timeout / Rejected` |
| `Reject` | `NotRunning / AlreadyMoved / OffBoard / InvalidDirection` |
| `Dir`, `From`, `To` | ход (при `Timeout` `Dir` смысла не имеет) |
| `EnergyDelta` | фактическое изменение энергии с учётом расхода и ограничения 0..100 |
| `WindowIndex`, `WasFork`, `WasMimic`, `CostWaived`, `CourageTriggered` | контекст |

### `MimicJournal` / `MimicJournalEntry`
`IReadOnlyList<MimicJournalEntry>`; запись создаётся в начале окна с Мимиком.
Поля: `WindowIndex`, `CommittedAtMicros`, `From`, `CandidateA/B`, `Verdict`
(`Pending / Read / Fooled / Missed / Timeout / Abandoned`), `Chosen`.
`Prediction` и `ConfidencePercent` раскрываются только после разрешения окна; до этого они `null` и `-1`.
Для «Досье» можно показать ленту прогнозов вида «Мимик был уверен на 86% — и ошибся».

### `RunSummary` — экран «Досье»
`Seed, Reason, DurationMs, Windows, Distance, Score, Hits, Misses, Timeouts, Forks, MimicForks,
ReadCount, FooledCount, MimicMissed, GuessedPercent, AvgConfidencePercent, MoveCounts[4],
MovePercents[4], RightPercent, LongPercent, BestFooledStreak, CourageCount, FinalEnergy,
PeakEnergy, Style, StyleTitle, StyleDescription`, `ToJson()`.

* **% угаданных** `GuessedPercent = Read / (Read + Fooled)`; промахи и таймауты на развилке не считаются.
* **Частоты 4 прыжков**: `MoveCounts`/`MovePercents`, индекс = `(int)JumpDir`.
* **Стиль** (`PlayStyle` + русская подпись): `Обманщик` (обманул ≥ 65% при ≥ 4 развилках),
  `Открытая книга` (прочитан ≥ 65%), `Правша` / `Левша` / `Спринтер` (длинные) / `Зигзаг` (широкие),
  если доля ≥ 62%, `Хаос` (ни одно направление > 31%), `Универсал`, `Новичок` (< 12 ходов).

Пример `summary.ToJson()`:

```json
{
  "seed": 2026, "reason": "Exhausted", "durationMs": 80118, "windows": 81,
  "distance": 94, "score": 1405, "hits": 81, "misses": 0, "timeouts": 0,
  "forks": 26, "mimicForks": 24, "read": 18, "fooled": 6, "mimicMissed": 0,
  "guessedPercent": 75, "avgConfidencePercent": 86,
  "moveCounts": [34,6,7,34], "movePercents": [42,7,9,42],
  "rightPercent": 51, "longPercent": 16, "bestFooledStreak": 1, "courageCount": 0,
  "finalEnergy": 0, "peakEnergy": 100, "style": "OpenBook", "styleTitle": "Открытая книга"
}
```

### `PlayerProfile` — профиль в JSON

```csharp
var profile = PlayerProfile.FromJson(json);   // неизвестные поля игнорируются, отсутствующие — по умолчанию
profile.RecordRun(session);                   // после конца забега; повторно для той же сессии нельзя
string json = profile.ToJson(pretty: true);
```

Поля: `RunsPlayed, TotalWindows, TotalMoves, MoveCounts[4], Hits, Misses, Timeouts, MimicForks,
ReadCount, FooledCount, BestDistance, BestScore, BestFooledStreak, LastStyle`,
`LifetimeGuessedPercent`, `LifetimeStyle()`, а также таблицы предсказателя `PredictorGlobal` (340)
и `PredictorPair` (2040). Формат (~5 КБ):

```json
{
  "version": 1,
  "playerId": "local",
  "runsPlayed": 1,
  "stats": { "totalWindows": 81, "totalMoves": 81, "moveCounts": [34,6,7,34], "hits": 81, "...": 0,
             "bestDistance": 94, "bestScore": 1405, "bestFooledStreak": 1, "lastStyle": "OpenBook" },
  "predictor": { "contexts": 85, "global": [34,6,7,34, ...], "pair": [9,1,0,0, ...] }
}
```

### Прочие типы
* `JumpDir` + расширения `DeltaCol()`, `DeltaRow()`, `IsLong()`, `IsRight()`, `Apply(Cell)`, `JumpDirs.All`.
* `Cell` — `(Col, Row)`. `RowData` — `Index, MarkMask, HasMark(col), MarkCount, Phase, Block, Cycle`.
* `WindowInfo` — `Index, OpenMicros, DeadlineMicros, DurationSeconds, Phase, Cycle, From, MarkTargets,
  IsFork, IsMimic, ForkA, ForkB, CourageActive`.
* `InputRecord` — `WindowIndex, ClockMicros, Dir`.
* `GameParams` — все числа игры (см. ниже). `WaveDirector`, `TrackGenerator`, `MimicPredictor`, `Pcg32`
  — публичные, их можно использовать отдельно (инструменты, редактор уровней, ботов).

---

## Детерминизм и сервер

* Никакого `System.Random`, `float` в логике, `string.GetHashCode` и обхода `Dictionary`.
  Случайность — PCG32 с независимыми потоками от seed (лента, волны, кураж).
  Время — целые микросекунды, энергия и вероятности — целые числа. Поэтому Mono/IL2CPP на
  телефоне и CoreCLR на сервере дают одинаковый результат. `float` есть только в свойствах для UI
  (`WindowProgress`, `TapePosition`, `ClockSeconds`).
* Итог зависит только от того, **в каком окне** и **какой** ход сделан. Момент нажатия внутри окна
  на исход не влияет (кроме `DurationMs`, если забег закончился на этом ходу).
* Схема для мультиплеера: клиент шлёт `InputLog` (или поток `InputRecord`), сервер вызывает
  `GameSession.Replay(seed, inputs, endClock, profile)` и сравнивает `RunSummary`.
  Прогноз Мимика сервер считает сам, клиенту его заранее знать не нужно.

---

## Параметры (`GameParams`, всё — целые)

| группа | поля (значения по умолчанию) |
|---|---|
| Лента | `Columns=5`, `BlockRows=8`, `ViewRowsAhead=14`, `StartLead=2`, `MaxLead=3`, `TapeRowsPerWindow=1` |
| Энергия | `MaxEnergy=100`, `StartEnergy=60`, `HitGain=6`, `MissPenalty=4`, `WindowCost=4`, `TimeoutPenalty=4`, `ReadPenalty=8`, `FooledMultiplier=2` |
| Темп | `BaseWindowMs=1000`, `WindowStepMsPerCycle=60`, `MinWindowMs=550`, `MimicExtraMs=150`, `BreatherExtraMs=100` |
| Волны | `IntroCalmBlocks=2`, `CalmBlocksMin=1`, `CalmBlocksMax=2`, `MimicBlocksStart=1` (0 — без Мимика), `MimicBlocksMax=3`, `MimicGrowEveryCycles=2`, `BreatherBlocks=1` |
| Генератор | `CalmTargetsFromMark=1`, `MimicTargetsFromMark=2`, `BreatherTargetsFromMark=0`, меток в ряду: Calm 1–2, Mimic 1–3, Breather 2–3 |
| Кураж | `CourageStreak=3`, `CourageMinMs=4000`, `CourageMaxMs=5000`, `CourageStreakResetOnMiss=true` |
| Предсказатель | `PriorRightPercent=60`, `PriorLongPercent=62`, `GlobalSmoothing={6,6,8,10}`, `PairSmoothing={3,6,10,14}`, `ProfileCarryOverPercent=60` |
| Очки | `ScorePerRow=10`, `ScorePerHit=5` (кроме «ПРОЧИТАН»), `ScorePerFooled=25` |
| Стиль | `StyleMinMoves=12`, `StyleMinMimicForks=4`, `StyleDominancePercent=62`, `StyleTricksterPercent=65`, `StyleOpenBookPercent=65`, `StyleChaosMaxSharePercent=31` |

---

## Сборка и тесты

```bash
./Tests~/run-tests.sh
```

Если установлен .NET SDK, скрипт запускает `dotnet run`. Если нет, он берёт `dotnet` и Roslyn,
встроенные в Unity Editor, и компилирует ядро против `netstandard.dll` 2.1 из Unity с
`-warnaserror`; это заодно проверяет совместимость с Unity. Фильтр: `./Tests~/run-tests.sh --filter Мимик`.

Тесты (21) проверяют:
* гарантию генератора на 450 000 рядах;
* правила ходов и энергии;
* запись прогноза до ввода и его неизменность;
* «ПРОЧИТАН», «ОБМАНУЛ», кураж и его интервал;
* стартовые веса и обучение предсказателя (привычка, чередование);
* ленту (Swept, большой `dt`);
* детерминизм всех событий, повтор по `InputLog`;
* профиль JSON туда-обратно;
* стили;
* фазз на 300 забегах.

В конце печатается информативный отчёт о балансе (бот, который всегда берёт метки):

```
честная монетка на развилке : медиана 371 рядов / 219 с, Мимик угадал 50%
правша 80% на развилке     : медиана 207 рядов / 136 с, Мимик угадал 57%
```

Сборка для сервера: `Horse.Core.csproj` (`netstandard2.1`). Вывод уходит в `.build/`
(`Directory.Build.props`), чтобы Unity не подхватила `bin/obj`.

## Структура

```
Horse.Core/
  Model/        JumpDir, Cell, RowData, GameParams, MoveResult, LegalMove, WindowInfo, InputRecord
  Generation/   WaveDirector (волны), TrackGenerator (лента + гарантия)
  Prediction/   MimicPredictor (n-граммы), MimicJournal (журнал прогнозов)
  Session/      GameSession (API), RunSummary + PlayStyles («Досье»)
  Profile/      PlayerProfile (JSON)
  Util/         Pcg32 + SeedMix, MiniJson
  Tests~/       консольный раннер тестов (Unity игнорирует папки с ~)
```
