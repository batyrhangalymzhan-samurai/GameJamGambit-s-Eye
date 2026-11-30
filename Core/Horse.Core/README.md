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
        _session.OnMercy         += untilRow => ShowMimicRetreat();     // правило пощады: Мимик отступил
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

### Подключение: локальный UPM-пакет

`Core/Horse.Core` — локальный пакет Unity Package Manager:

* `package.json`: `"name": "com.horse.core"`, версия `0.2.0`, `"unity": "6000.0"`.
* `Horse.Core.asmdef`: сборка `Horse.Core`, `noEngineReferences: true`, так что случайно использовать
  UnityEngine в ядре не получится. `autoReferenced: true`: скрипты из `Assets/` видят ядро без
  ручных ссылок.

Unity-проект подключает пакет прямо из этой папки. Так уже сделано в `Unity/Packages/manifest.json`:

```json
"com.horse.core": "file:../../Core/Horse.Core"
```

Путь считается от папки `Packages`. Пакет «живой»: правки в `Core/Horse.Core` Unity подхватывает
сразу. `.meta`-файлы Unity создаёт рядом с исходниками, их нужно коммитить. Папку `Tests~` и скрытую
`.build` Unity не импортирует. `Horse.Core.csproj` и `Directory.Build.props` нужны только для сборки
через .NET SDK (сервер), на сборку в Unity они не влияют.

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
* **Правило пощады.** Если среди последних **10** развилок Мимик угадал **больше 80%** (то есть 9 или 10;
  считаются только «ПРОЧИТАН»/«ОБМАНУЛ»), Мимик отступает до конца текущей фазы Мимика. Развилки
  остаются, но прогнозов нет (`WindowInfo.MercyActive`, событие `OnMercy`), затем идёт обычная
  передышка. Окно из 10 развилок после этого начинается заново. Лента от пощады **не меняется**:
  метки, фазы рядов и темп зависят только от seed, поэтому у всех игроков с одним seed лента одинакова.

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

**Забывание внутри забега.** Перед учётом хода с развилки **все** счётчики умножаются на **0.90**
(`PredictorDecayPermille = 900`). Значит, Мимик помнит примерно последние 1/(1−0.9) = 10 развилок.
Длинные контексты (2–3 хода) при этом не успевают набрать вес и уступают общим привычкам, поэтому
на поздних развилках точность не уходит в 85–95%, а смену привычки Мимик замечает за несколько
развилок. Счётчики хранятся в фиксированной точке (1 наблюдение = `MimicPredictor.CountScale` = 1000),
вся арифметика целочисленная.

**Между забегами** профиль хранит таблицы Мимика на конец забега (уже с затуханием). В новый забег
переносится **30%** (`ProfileCarryOverPercent`): Мимик смутно помнит игрока с первых развилок,
а дальше быстро переучивается на текущий забег.

### Генератор и гарантия
* Лента генерируется **блоками по 8 рядов**, у каждого блока свой поток PCG32 = f(seed, номер блока).
* **Гарантия:** для **любой** клетки `(c, y)` хотя бы один легальный ход ведёт на метку в рядах
  `y+1`/`y+2`. Куда бы конь ни приземлился (после промаха и таймаута тоже), метку можно взять
  в ближайшем окне, до сдвига ленты. Ряд подбирается перебором всех 2⁵ масок; жёсткое условие
  всегда выполнимо, тупиков нет. Тест проверяет это на 450 000 рядах.
* Мягкие условия зависят от фазы. В спокойной фазе с каждой метки достижима ровно 1 метка
  (одна тропа; выполняется в 98% случаев). В фазе Мимика с каждой метки достижимы ровно 2
  (развилка; 98% для меток не у края). В передышке меток больше.
* **Типы развилок** (`MimicCrossForkPercent = 60`). Развилка бывает двух типов:
  * **«влево/вправо»**: одна метка слева, другая справа (например `LongLeft | WideRight`);
  * **«длинный/широкий в одну сторону»** (`WideLeft | LongLeft` или `LongRight | WideRight`).

  Генератор держит долю «влево/вправо» около параметра по всей ленте. Для этого он выбирает ряды
  с учётом того, какой тип получат развилки, чьи цели этот ряд окончательно определяет. Есть
  геометрическое ограничение: с метки в крайней колонке обе цели всегда по одну сторону. Поэтому
  в фазе Мимика метке у края разрешена и одна цель, то есть она может не быть развилкой. Без этого
  при 5 колонках доля «влево/вправо» упирается примерно в 50%.

  Замеры на 450 000 рядах:
  * среди сгенерированных развилок «влево/вправо» 59,9% (при параметре 40 будет 39,9%);
  * боты в симуляторе видят 60–70% таких развилок (случайный бот 64%);
  * 80% меток Мимика — развилки, остальные — метки у края с одним выходом.

### Директор волн
Циклы **спокойно (2 блока на разминке, потом 1–2) → развилки с Мимиком (1 блок, +1 каждые 2 цикла,
до 3) → передышка (1)**. С каждым циклом окна короче. План привязан к рядам, а не ко времени,
поэтому генератор может забегать вперёд, и лента зависит только от seed.

Директор же ведёт **правило пощады** (см. «Подземелье-Мимик»). Это единственная его часть, которая
зависит от игрока: `RecordMimicVerdict` учитывает исходы развилок, `IsMercyActive(row)` говорит,
отступил ли Мимик. На ленту пощада не влияет.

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
| `IsMercyActive`, `MercyRecentReads` / `MercyRecentForks` | пощада: Мимик отступил; сколько из последних учтённых развилок угадано |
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
| `OnMercy(int untilRow)` | сработало правило пощады; Мимик вернётся, когда конь дойдёт до ряда `untilRow` (конец фазы Мимика). Приходит сразу после `OnMoved` того хода |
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
| `WindowIndex`, `WasFork`, `WasMimic`, `CostWaived`, `CourageTriggered`, `MercyTriggered` | контекст |

### `MimicJournal` / `MimicJournalEntry`
`IReadOnlyList<MimicJournalEntry>`; запись создаётся в начале окна с Мимиком.
Поля: `WindowIndex`, `CommittedAtMicros`, `From`, `CandidateA/B`, `Verdict`
(`Pending / Read / Fooled / Missed / Timeout / Abandoned`), `Chosen`.
`Prediction` и `ConfidencePercent` раскрываются только после разрешения окна; до этого они `null` и `-1`.
Для «Досье» можно показать ленту прогнозов вида «Мимик был уверен на 86% — и ошибся».

### `RunSummary` — экран «Досье»
`Seed, Reason, DurationMs, Windows, Distance, Score, Hits, Misses, Timeouts, Forks, MimicForks,
ReadCount, FooledCount, MimicMissed, GuessedPercent, AvgConfidencePercent, MoveCounts[4],
MovePercents[4], RightPercent, LongPercent, BestFooledStreak, CourageCount, MercyCount, FinalEnergy,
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
  "rightPercent": 51, "longPercent": 16, "bestFooledStreak": 1, "courageCount": 0, "mercyCount": 1,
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
и `PredictorPair` (2040). В таблицах хранится знание Мимика на конец последнего забега, уже с
затуханием; одно наблюдение = 1000. Формат (~5 КБ):

```json
{
  "version": 2,
  "playerId": "local",
  "runsPlayed": 2,
  "stats": { "totalWindows": 590, "totalMoves": 590, "moveCounts": [208,75,120,187], "hits": 590, "...": 0,
             "bestDistance": 433, "bestScore": 6960, "bestFooledStreak": 7, "lastStyle": "Zigzag" },
  "predictor": { "contexts": 85, "global": [4099,1931,5424,3175, ...], "pair": [ ... ] }
}
```

Профили версии 1 (целые счётчики без фиксированной точки) читаются и конвертируются автоматически.

### Прочие типы
* `JumpDir` + расширения `DeltaCol()`, `DeltaRow()`, `IsLong()`, `IsRight()`, `Apply(Cell)`, `JumpDirs.All`.
* `Cell` — `(Col, Row)`. `RowData` — `Index, MarkMask, HasMark(col), MarkCount, Phase, Block, Cycle`.
* `WindowInfo` — `Index, OpenMicros, DeadlineMicros, DurationSeconds, Phase, Cycle, From, MarkTargets,
  IsFork, IsMimic, ForkA, ForkB, CourageActive, MercyActive`.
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
  Прогноз Мимика и пощаду сервер считает сам, клиенту их заранее знать не нужно.
* Лента (метки, фазы рядов, номера блоков и циклов) зависит **только от seed** и не зависит от
  ввода, даже с правилом пощады. Игроки с одним seed бегут по одной ленте.

---

## Параметры (`GameParams`, всё — целые)

| группа | поля (значения по умолчанию) |
|---|---|
| Лента | `Columns=5`, `BlockRows=8`, `ViewRowsAhead=14`, `StartLead=2`, `MaxLead=3`, `TapeRowsPerWindow=1` |
| Энергия | `MaxEnergy=100`, `StartEnergy=60`, `HitGain=6`, `MissPenalty=4`, `WindowCost=4`, `TimeoutPenalty=4`, `ReadPenalty=8`, `FooledMultiplier=2` |
| Темп | `BaseWindowMs=1000`, `WindowStepMsPerCycle=60`, `MinWindowMs=550`, `MimicExtraMs=150`, `BreatherExtraMs=100` |
| Волны | `IntroCalmBlocks=2`, `CalmBlocksMin=1`, `CalmBlocksMax=2`, `MimicBlocksStart=1` (0 — без Мимика), `MimicBlocksMax=3`, `MimicGrowEveryCycles=2`, `BreatherBlocks=1` |
| Пощада | `MercyWindowForks=10` (0 — выключена), `MercyReadPercent=80` (срабатывает при угадывании строго больше) |
| Генератор | `CalmTargetsFromMark=1`, `MimicTargetsFromMark=2`, `BreatherTargetsFromMark=0`, меток в ряду: Calm 1–2, Mimic 1–3, Breather 2–3, `MimicCrossForkPercent=60` (доля развилок «влево/вправо») |
| Кураж | `CourageStreak=3`, `CourageMinMs=4000`, `CourageMaxMs=5000`, `CourageStreakResetOnMiss=true` |
| Предсказатель | `PriorRightPercent=60`, `PriorLongPercent=62`, `GlobalSmoothing={6,6,8,10}`, `PairSmoothing={3,6,10,14}`, `PredictorDecayPermille=900` (×0.90 на развилку; 1000 — без забывания), `ProfileCarryOverPercent=30` |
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

### Баланс

Цель: Мимик угадывает **60–70%** у игроков с привычками и **~50%** у случайного. Замер сделан
симулятором `Core/Horse.Sim`: 50 забегов на бота, seeds 1000–1049, метрика `Read / (Read + Fooled)`.
Режим «с профилем» — 50 забегов подряд с `profile.RecordRun`.

| бот | новый игрок | с профилем | развилки 26+ |
|---|---:|---:|---:|
| Привычный правша (85% вправо) | 63,2% | 64,0% | 63,8% |
| Чередующий (детерминированный паттерн) | 67,3% | 68,6% | 73,7% |
| Случайный | 51,1% | 50,7% | 51,3% |
| Прикармливающий (диагностика) | 66,4% | 65,8% | 72,0% |

До доработок у Чередующего было 94,6% на развилках 26+ и 91,5% с профилем. На seeds 5000–5049
и 77000–77049 все строгие цели тоже в коридоре (правша 64–66%, чередующий 67–69%, случайный
49–51%). При затухании ×0.92 чередующий с профилем выходит за 70%, поэтому по умолчанию стоит ×0.90.

Раннер `Tests~` в конце дополнительно печатает свой информативный отчёт о балансе.

Сборка для сервера: `Horse.Core.csproj` (`netstandard2.1`). Вывод уходит в `.build/`
(`Directory.Build.props`), чтобы Unity не подхватила `bin/obj`.

## Структура

```
Horse.Core/
  package.json  UPM-пакет com.horse.core
  Horse.Core.asmdef   сборка без UnityEngine (noEngineReferences)
  Model/        JumpDir, Cell, RowData, GameParams, MoveResult, LegalMove, WindowInfo, InputRecord
  Generation/   WaveDirector (волны + пощада), TrackGenerator (лента, гарантия, типы развилок)
  Prediction/   MimicPredictor (n-граммы), MimicJournal (журнал прогнозов)
  Session/      GameSession (API), RunSummary + PlayStyles («Досье»)
  Profile/      PlayerProfile (JSON)
  Util/         Pcg32 + SeedMix, MiniJson
  Tests~/       консольный раннер тестов (Unity игнорирует папки с ~)
```
