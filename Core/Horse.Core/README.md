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
        _session.OnWindowStarted += w   => ShowWindow(w);              // таймер, развилка, «Мимик уверен на 74%»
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

* `package.json`: `"name": "com.horse.core"`, версия `0.6.1`, `"unity": "6000.0"`.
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
* Ширина главы задаётся до создания сессии, например `new GameParams { Columns = 7 }`. Для глав проверяются **3, 5 и 7 колонок**, по умолчанию 5. Конь стартует в `(Columns / 2, 0)`. Для повтора передайте ту же ширину.
* Конь ходит буквой Г **только вперёд**:

  | `JumpDir`   | Δ(колонка, ряд) | тип |
  |-------------|-----------------|-----|
  | `WideLeft`  | (−2, +1)        | широкий |
  | `LongLeft`  | (−1, +2)        | длинный |
  | `LongRight` | (+1, +2)        | длинный |
  | `WideRight` | (+2, +1)        | широкий |

  За край ленты ходить нельзя (`MoveReject.OffBoard`).
* **Темп задаёт игрок.** Окно решения — это только **максимум** на решение: 800 мс в начале, каждый
  цикл волн на 60 мс меньше, минимум 550 мс; в фазе Мимика +150 мс, в передышке +100 мс.
  * **Ход сразу закрывает окно.** Конь прыгает `JumpDurationMs = 250` мс, при приземлении
    открывается следующее окно. Чем быстрее решаешь, тем быстрее едешь.
  * **Не сходил до конца окна — таймаут.** Конь стоит, следующее окно открывается сразу.
  * **Один ход за окно.** Во время прыжка `CanMove == false`, `IsJumping == true`.
* **Лента едет на игрока:** за каждое окно край ленты (`SweepRow`) сдвигается на 1 ряд, при закрытии
  окна: после приземления или по таймауту.
  Запас `Lead = Horse.Row − SweepRow`: на старте 2, максимум 3 (если конь убежал дальше, лента
  догоняет). Любой прыжок даёт ≥ +1 ряд, поэтому запас тает только от пропущенных окон.
  `Lead < 0` → конь накрыт лентой → `GameOverReason.Swept`.

### Энергия (0–100)
| событие | изменение |
|---|---|
| попадание на метку | **+6** |
| промах (пустая клетка) | **−4**; в мягком старте **−2** (ряды 0–39, к ряду 60 плавно до −4) |
| расход за каждое окно | **−4**, с 6-го цикла волн **−6** (не списывается под куражом); в мягком старте **−2** |
| окно без хода (таймаут) | **−4** + расход окна |
| «ПРОЧИТАН» | **−8** + расход окна; в первых 3 забегах профиля **−4** |
| «ОБМАНУЛ» по серии подряд | 1-й **+6**, 2-й **+10**, 3-й и дальше **+14**; + расход окна |
| «блеф» («ОБМАНУЛ» при уверенности Мимика ≥ 70%) | ещё **+8** |

Серия «ОБМАНУЛ» подряд прерывается «ПРОЧИТАН», промахом и таймаутом; обычные ходы вне развилок
Мимика её не прерывают. Текущая серия — `session.FooledStreak`, в ходе — `MoveResult.FooledStreak`.

Энергия ограничена `0..MaxEnergy`; при 0 — `GameOverReason.Exhausted`. Все числа — в `GameParams`.
Сколько стоит текущее окно, видно в `WindowInfo`: `WindowCost`, `MissPenalty`, `ReadPenalty`, `SoftStart`.

#### Мягкий старт и забеги новичка (v0.4.1)

На плейтесте новичок понял игру сразу, но все его забеги длились 14–30 с, и каждый раз он умирал от
нехватки энергии. Поэтому начало забега стало дешевле:

* **Мягкий старт — в каждом забеге.** Пока конь в начале окна стоит на рядах **0–39**, расход окна равен
  **2** вместо 4, а промах мимо метки стоит **−2** вместо −4. На рядах **40–60** оба значения линейно, с
  округлением, возвращаются к обычным: 2 → 3 (ряд 45) → 4 (ряд 55). Прибавка поздних циклов
  (`WindowCostIncrease`) идёт поверх. Таймаут и «ПРОЧИТАН» мягкий старт не трогает.
  Мягкий старт только смягчает: если обычное значение меньше мягкого (например, `WindowCost = 0` в
  тестах), берётся обычное. Параметры: `SoftStartRows=40`, `SoftStartBlendRows=20`,
  `SoftStartWindowCost=2`, `SoftStartMissPenalty=2`; кривая — `GameParams.SoftStartValue`,
  `WindowCostAt(row)`, `MissPenaltyAt(row)`.
* **Забеги новичка — первые 3 забега профиля.** «ПРОЧИТАН» стоит **−4** вместо −8 на всех развилках
  забега. Это работает поверх обучающего Мимика (6 мягких развилок): там, где действуют оба правила,
  берётся меньший штраф, а не их произведение. Параметры: `NewbieRuns=3`, `NewbieReadPenalty=4`
  (не больше `ReadPenalty`).
* **Счётчик забегов хранит вызывающая сторона.** По умолчанию сессия берёт `profile.RunsPlayed` (его
  увеличивает `profile.RecordRun`). Если профиль хранится по-другому, например на сервере, передайте
  число явно: `new GameSession(seed, profile, params, runsPlayed: n)`. Явное значение важнее профиля.
  Без профиля и без `runsPlayed` забег не считается забегом новичка, как и обучение.
  Проверка: `session.IsNewbieRun`, `session.RunsPlayedBefore`.
* **Лента не меняется.** Оба правила затрагивают только экономику: метки, фазы и темп по-прежнему
  зависят только от seed.

**Расход привязан к ряду ленты, а не ко времени.** Каждое окно сдвигает ленту на 1 ряд и стоит 4 энергии.
Значит, расход идёт за шаг ленты, и быстрый игрок за пройденный ряд платит ровно столько же, сколько
медленный. Он просто проходит этот ряд быстрее. Замер, бот-монетка, 100 seeds:

Замер v0.4.0, до мягкого старта:

| реакция | медиана рядов | медиана секунд | развилок Мимика в минуту |
|---:|---:|---:|---:|
| 150 мс | 222 | 62 | 36,6 |
| 300 мс | 220 | 84 | 26,9 |
| 450 мс | 219 | 106 | 21,3 |

Почему не другие варианты:
* **Расход по времени** (энергия в секунду) наказывал бы за обдумывание. Новичок и игрок, который
  читает уверенность Мимика перед блефом, умирали бы быстрее, а скорость стала бы главнее чтения
  Мимика. Это против жалобы с плейтеста.
* **Расход по рядам коня** (за каждый пройденный ряд) сделал бы длинный прыжок (+2 ряда) вдвое дороже
  широкого. Тогда у игрока появилась бы причина выбирать направление ради энергии, а не ради игры
  с Мимиком, и выбор на развилке перестал бы быть чистой игрой против предсказателя.

Единственное, что зависит от времени, — кураж (4–5 с): быстрый игрок успевает больше окон без расхода.
Это небольшая награда за темп, а не наказание медленных.

### Подземелье-Мимик
* **Развилка** — окно, в котором ровно **2** легальных хода ведут на метку.
* Если развилка пришлась на **фазу Мимика**, то **в момент открытия окна, до любого ввода**,
  предсказатель выбирает одну из двух меток и записывает прогноз в `session.Journal`.
  Прогноз хранится в `readonly`-поле записи и после этого не меняется. Наружу он виден только
  после разрешения окна: `entry.Prediction == null`, пока окно не закончилось.
* Прыгнул на предсказанную метку → **«ПРОЧИТАН»** (`MoveResult.Predicted`, `Outcome = Read`).
  На другую метку → **«ОБМАНУЛ»** (`MoveResult.Fooled`, `Outcome = Fooled`).
  Мимо обеих или не успел → обычный промах/таймаут (в журнале `Missed`/`Timeout`).
* Предсказатель учится **после** разрешения окна (см. «Предсказатель»).
* **Обучающий Мимик (новый профиль).** Первые **2** развилки Мимика за всю жизнь профиля идут с
  **открытым прогнозом**. В этом окне `WindowInfo.IsOpenPrediction == true`, а направление доступно до хода
  в `WindowInfo.OpenPrediction`, `session.OpenPrediction` и `Journal.Last.Prediction` (запись помечена
  `IsOpen`). Начиная с 3-й развилки прогноз обычный, запечатанный. На первых **6** развилках «ПРОЧИТАН»
  стоит вдвое меньше (−4). Обойти открытый прогноз — это «ОБМАНУЛ», но без бонуса блефа. Счёт идёт
  по `PlayerProfile.MimicForks` плюс развилки текущего забега, поэтому не забывайте
  `profile.RecordRun(session)`. Без профиля (сервер, боты) обучения нет. Параметры: `TutorialOpenForks`,
  `TutorialSoftReadForks`, `TutorialReadPenaltyPercent`. Кроме этого, в первых 3 забегах профиля
  «ПРОЧИТАН» стоит −4 на всех развилках (см. «Мягкий старт и забеги новичка»).
* **Уверенность видна, направление нет.** В окне с Мимиком `WindowInfo.MimicConfidencePercent`
  (и `session.MimicConfidencePercent`) показывает, насколько Мимик уверен в прогнозе: 50..100, 0 — прогноза
  нет. Куда он поставил, раскрывается только в журнале после окна.
* **«Блеф»:** «ОБМАНУЛ», когда уверенность была **≥ 70%**. Даёт **+8 энергии** сверх серии и **×2 очков**
  (`MoveResult.IsBluff`, `RunSummary.BluffCount`).
* **Правило пощады.** Если среди последних **10** развилок Мимик угадал **больше 80%** (то есть 9 или 10;
  считаются только «ПРОЧИТАН»/«ОБМАНУЛ») **и** его средняя уверенность на этих 10 развилках
  **≥ 65%**, Мимик отступает до конца текущей фазы Мимика. Развилки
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
Pg = P                                                  — глобальная оценка
Pp ← те же 4 уровня поверх Pg, но только по выборам на развилках с ЭТОЙ парой  κ=3,6,10,14
P  = (100·Pg + 50·Pp) / 150                             — PairWeightPercent = 50
сгладить(c, P)[d] = (c[d] + κ·P[d]) / (Σc + κ)
```

**Чему учится.** Глобальная статистика учится на **каждом ходе, где у игрока был выбор**
(достижимо 2+ метки), в любой фазе, в том числе на свободных развилках спокойной фазы. Вынужденный
ход (метка одна) задан генератором, а не привычкой. Он только сдвигает историю n-грамм и
«состаривает» статистику (`PredictorLearnForcedMoves = false`). Парная статистика учится на развилках.

**Нормировка пары.** Парная оценка смешивается с глобальной с весом `PairWeightPercent = 50`, то есть
пара весит вдвое меньше глобальной. Раньше пара шла последней в цепочке и при накопленных данных полностью перебивала
глобальную. Теперь привычка, показанная вне Мимика, продолжает влиять на прогноз на развилке, и
работает тактика **«прикормить в спокойной фазе → сломать в Мимике»**.

Пустой контекст оставляет `P` как есть, так что редкие контексты откатываются к общим.
Прогноз — та из двух меток, у которой `P` больше; при равенстве решают стартовые веса.

**Забывание внутри забега.** Перед учётом хода с развилки **все** счётчики умножаются на **0.90**
(`PredictorDecayPermille = 900`). Значит, Мимик помнит примерно последние 1/(1−0.9) = 10 развилок.
На любом другом ходе действует такое же забывание ×0.90 (`PredictorMoveDecayPermille`). За спокойную
фазу память о прошлой фазе Мимика выветривается, и в новой фазе Мимик опирается на то, что видел только что.
Длинные контексты (2–3 хода) при этом не успевают набрать вес и уступают общим привычкам, поэтому
на поздних развилках точность не уходит в 85–95%, а смену привычки Мимик замечает за несколько
развилок. Счётчики хранятся в фиксированной точке (1 наблюдение = `MimicPredictor.CountScale` = 1000),
вся арифметика целочисленная.

**Между забегами** профиль хранит таблицы Мимика на конец забега (уже с затуханием). В новый забег
переносится **30%** (`ProfileCarryOverPercent`): Мимик смутно помнит игрока с первых развилок,
а дальше быстро переучивается на текущий забег.

### Генератор и гарантия
* Лента генерируется **блоками**, у каждого блока свой поток PCG32 = f(seed, номер блока). Длина блока
  зависит от фазы: Мимик — 8 рядов (`BlockRows`), спокойная фаза — 7 (`CalmBlockRows`), передышка — 6
  (`BreatherBlockRows`).
* **Гарантия:** для **любой** клетки `(c, y)` хотя бы один легальный ход ведёт на метку в рядах
  `y+1`/`y+2`. Куда бы конь ни приземлился (после промаха и таймаута тоже), метку можно взять
  в ближайшем окне, до сдвига ленты. Ряд подбирается перебором всех `2^Columns` масок; жёсткое условие
  всегда выполнимо, тупиков нет. Тест проверяет это на 450 000 рядах.
* Мягкие условия зависят от фазы:
  * **Спокойная фаза:** с метки достижима 1 метка (тропа), а у **30%** меток — 2. Это **свободная
    развилка** без Мимика (`CalmForkPercent = 30`): игрок может выбирать, а Мимик за ним наблюдает.
    Генератор держит долю точно, на замере 30,0%.
  * **Фаза Мимика:** с метки ровно 2 цели (99% для меток не у края).
  * **Передышка:** меток больше.
* **Типы развилок** (`MimicCrossForkPercent = 60`). Развилка бывает двух типов:
  * **«влево/вправо»**: одна метка слева, другая справа (например `LongLeft | WideRight`);
  * **«длинный/широкий в одну сторону»** (`WideLeft | LongLeft` или `LongRight | WideRight`).

  Генератор держит долю «влево/вправо» около параметра по всей ленте. Для этого он выбирает ряды
  с учётом того, какой тип получат развилки, чьи цели этот ряд окончательно определяет. Есть
  геометрическое ограничение: с метки в крайней колонке обе цели всегда по одну сторону. Поэтому
  в фазе Мимика метке у края разрешена и одна цель, то есть она может не быть развилкой. Без этого
  при 5 колонках доля «влево/вправо» упирается примерно в 50%.

  Замеры на 450 000 рядах при стандартной ширине 5:
  * среди сгенерированных развилок «влево/вправо» 59,9% (при параметре 40 будет 39,9%);
  * боты в симуляторе видят 60–70% таких развилок (случайный бот 64%);
  * 80% меток Мимика — развилки, остальные — метки у края с одним выходом.

### Директор волн
Циклы **спокойно (2 блока по 7 рядов на разминке, потом 1–2 блока, то есть 7–14 рядов) → развилки
с Мимиком (1 блок, 8 рядов; `MimicBlocksMax = 1`, фаза не растёт) → передышка (1 блок, 6 рядов)**.
Цикл занимает 21–28 рядов. С каждым циклом окна короче. План привязан к рядам, а не ко времени,
поэтому генератор может забегать вперёд, и лента зависит только от seed.

С **6-го цикла** (`Cycle ≥ 5`, `WindowCostIncreaseFromCycle`) расход окна растёт на 2: 4 → 6
(`WindowCostIncrease`). Сколько спишет окно, видно в `WindowInfo.WindowCost`.

Директор же ведёт **правило пощады** (см. «Подземелье-Мимик»). Это единственная его часть, которая
зависит от игрока: `RecordMimicVerdict` учитывает исходы развилок, `IsMercyActive(row)` говорит,
отступил ли Мимик. На ленту пощада не влияет.

### Кураж
**4 «ОБМАНУЛ» подряд** (`CourageStreak = 4`) включают кураж: окна, открывшиеся в следующие **4–5 с** (длительность —
из потока seed), не списывают расход. «ПРОЧИТАН», промах и таймаут обнуляют серию
(`CourageStreakResetOnMiss`). Повторный кураж продлевает текущий.

---

## Уровни (v0.6.0, цели CollectMarks — v0.6.1)

Кроме бесконечного режима есть уровни: лента с целью `ReachRow` («дойти до ряда N») или `CollectMarks`
(«попасть на N меток»). Уровень — чистые данные (`LevelDefinition`). Сессия переводит их в `GameParams`
и следит за целью.

```csharp
List<LevelDefinition> chapter = LevelCatalog.Chapter1();       // 20 уровней, ширина 5
PlayerProgress progress = PlayerProgress.FromJson(saved);       // или new PlayerProgress()
if (!progress.IsUnlocked(chapter, i)) return;

GameSession s = chapter[i].CreateSession(profile);              // = new GameSession(level.Seed, profile, null, null, level)
s.OnWindowStarted += w => UpdateGoalHud(w.GoalType, w.GoalProgress, w.GoalTarget);
s.OnMoved         += m => UpdateGoalHud(m.GoalType, m.GoalProgress, m.GoalTarget);
s.OnLevelComplete += r => ShowStars(r.Stars, r.Score, r.BluffCount, r.GuessedPercent);
s.OnGameOver += _ =>
{
    profile.RecordRun(s);                                       // Мимик запоминает привычки, как и в бесконечном режиме
    progress.Record(s);                                         // попытка, звёзды, рекорды
    Save(profile.ToJson(), progress.ToJson());                  // два отдельных JSON
};
s.Start();
```

### `LevelDefinition`

| поле | смысл |
|---|---|
| `Id`, `Title` | id — ключ прогресса (`"1-07"`) |
| `Seed` | лента уровня. Используйте её (`CreateSession`), тогда у всех игроков и во всех попытках лента одна |
| `Columns` | ширина 3..8 |
| `GoalType` | `ReachRow` (по умолчанию) или `CollectMarks` |
| `GoalRow` | цель для `ReachRow`: конь приземлился на ряд ≥ `GoalRow` — пройден |
| `GoalMarks` | цель для `CollectMarks`: конь попал на ≥ `GoalMarks` меток — пройден |
| `GoalTarget` | вычисляемое целевое значение (`GoalRow` при `ReachRow`, `GoalMarks` при `CollectMarks`) |
| `StartEnergy` | `null` — из `GameParams` |
| `Mechanics` | `Energy`, `Mimic` (`Off` / `Open` / `Sealed`), `EyeAndBluff`, `Courage` |
| `Tempo` | `BaseWindowMs`, `MinWindowMs`, `WindowStepMsPerCycle`; `null` — из `GameParams` |
| `Director` | сила директора волн, длины фаз в блоках: `IntroCalmBlocks`, `CalmBlocksMin/Max`, `MimicBlocks`, `MimicBlocksMax`, `MimicGrowEveryCycles`, `BreatherBlocks`; `null` — из `GameParams` |
| `StarScores[3]`, `StarBluffs[3]` | звезда k — пройден, очки ≥ `StarScores[k−1]` и блефов ≥ `StarBluffs[k−1]`; звёзды идут по порядку |

Как механики переходят в параметры (`level.ApplyTo(baseParams)`, база не меняется):
* **энергия выключена** — все приходы и расходы энергии 0 (энергия стоит на старте и не кончается) и
  включается `MissTapeSurge = true`: каждый промах мимо метки дополнительно сдвигает край ленты на длину
  прыжка (запас `Lead` падает на 1), как и таймаут при медлительности. Поэтому уровень без энергии нельзя
  пройти, прыгая мимо меток: промахи и медлительность приводят к `Swept`;
* **Мимик `Off`** — фазы Мимика нет (`MimicBlocksStart = MimicBlocksMax = 0`); **`Open`** — все прогнозы
  открыты до хода (`GameParams.MimicOpenPredictions`, без бонуса блефа); **`Sealed`** — как в
  бесконечном режиме;
* **Око и Блеф выключены** — уверенность Мимика до хода не видна (`WindowInfo.MimicConfidencePercent = 0`,
  `GameParams.ShowMimicConfidence = false`), блефа нет (`BluffConfidencePercent = 101`). В журнале
  после окна уверенность есть;
* **кураж выключен** — серия «ОБМАНУЛ» считается для очков, но кураж не включается
  (`GameParams.CourageEnabled = false`).

Мягкий старт, забеги новичка и обучающий Мимик действуют и на уровнях: они зависят от ряда и профиля,
а не от режима.

**Лента не зависит от ввода.** Это функция `(Seed, ApplyTo(params))`, тест сравнивает её с
`TrackGenerator` напрямую. Повтор: `GameSession.Replay(level.Seed, inputs, endClock, profile, params, runsPlayed, level)`.

### Конец уровня, прогресс цели и `LevelResult`
* Цель достигнута (`Horse.Row ≥ GoalRow` для `ReachRow`, либо `Hits ≥ GoalMarks` для `CollectMarks`) —
  `OnMoved`, затем `OnLevelComplete(LevelResult)`, затем `OnGameOver` с `Reason = LevelComplete`.
  Цель важнее нуля энергии: выполнил последним прыжком — пройден.
* Прогресс цели доступен интерфейсу на каждом окне (`WindowInfo.GoalType / GoalProgress / GoalTarget / HasGoal`),
  на каждом ходе (`MoveResult.GoalType / GoalProgress / GoalTarget / HasGoal`) и в сессии
  (`session.GoalType`, `session.GoalProgress`, `session.GoalTarget`, `session.GoalRow`, `session.GoalMarks`, `session.Hits`).
  В бесконечном режиме `GoalTarget == 0`, `HasGoal == false`.
* `session.LevelResult` есть после любого конца уровня, и при неудаче тоже (`Completed = false`, `Stars = 0`,
  `Reason` — `Exhausted` / `Swept` / `Quit`). В бесконечном режиме — `null`.
* Поля `LevelResult`: `LevelId, Completed, Stars, Score, BluffCount, GuessedPercent, DurationMs, Distance,
  Hits, GoalType, GoalProgress, GoalTarget, GoalRow, Reason`, `ToJson()`.
* `session.IsLevel`, `session.Level` (копия); в `RunSummary` есть `LevelId` (в JSON — только у уровней).

### `PlayerProgress` — прогресс в JSON
Прогресс хранится отдельно от `PlayerProfile`: в профиле — знание Мимика о привычках, в прогрессе —
пройденные уровни. `progress.Record(session)` после конца забега пишет попытку уровня или результат
бесконечного режима. Повторно для той же сессии нельзя. Возвращает `true` при новом рекорде.

* По уровню (`Get(id)` → `LevelProgress`): `Completed, Stars` (лучшие), `BestScore, BestBluffs,
  BestDurationMs, Attempts, CompletedOnAttempt`. Есть также `IsCompleted(id)`, `StarsOf(id)`, `TotalStars`.
* Открытость: `IsUnlocked(chapter, index)` — первый уровень открыт всегда, следующий — после
  прохождения предыдущего.
* Бесконечный режим: `EndlessRuns, EndlessBestDistance, EndlessBestScore, EndlessBestDurationMs`.

```json
{ "version": 1, "playerId": "local",
  "endless": { "runs": 12, "bestDistance": 311, "bestScore": 5120, "bestDurationMs": 98000 },
  "levels": [ { "id": "1-01", "completed": true, "stars": 3, "bestScore": 925, "bestBluffs": 0,
                "bestDurationMs": 30500, "attempts": 2, "completedOnAttempt": 1 } ] }
```

### JSON без зависимостей
`System.Text.Json` в `netstandard2.1` у Unity нет, а `JsonUtility` — это UnityEngine. Поэтому уровни и
прогресс, как и профиль, пишутся и читаются внутренним мини-парсером `Util/MiniJson.cs`: около 300 строк,
только `System`, без отражения. Сериализация остаётся в ядре, чтобы сервер читал те же файлы, что и
клиент. Отсутствующее поле — значение по умолчанию; поля темпа и директора, которых нет в JSON,
остаются `null`, то есть «как в `GameParams`», а не 0. Неизвестные поля игнорируются. Ошибочный уровень
даёт `FormatException` (битый JSON, неизвестный режим Мимика) или `ArgumentException` (`Validate`:
ширина вне 3..8, пустой id, порогов не 3). Глава целиком: `LevelDefinition.ListToJson / ListFromJson`.
Клиент может подменить встроенную главу своим JSON.

```json
{ "id": "1-16", "title": "Кураж", "seed": 1016, "columns": 5, "goalRow": 135,
  "mechanics": { "energy": true, "mimic": "Sealed", "eyeAndBluff": true, "courage": true },
  "tempo": { "baseWindowMs": 780, "minWindowMs": 580 }, "director": {},
  "stars": { "score": [0, 2070, 2320], "bluffs": [0, 0, 3] } }
```

### Глава 1 (`LevelCatalog.Chapter1()`)

| уровни | что нового | цели |
|---|---|---|
| 1–3 | ход и метки: без энергии и Мимика (`CollectMarks`, лента догоняет при промахах и медлительности) | 8, 12, 15 меток |
| 4–6 | энергия (`ReachRow`) | 80, 95, 110 рядов |
| 7–9 | Мимик с открытым прогнозом, разминка 1 блок (`ReachRow`) | 100, 110, 115 рядов |
| 10–12 | закрытый Мимик (`ReachRow`) | 110, 115, 125 рядов |
| 13–15 | Око и Блеф (третья звезда требует 2–3 блефа) | 120, 125, 135 рядов |
| 16–18 | кураж и скорость: окно 780 → 740 мс, минимум 580 → 560; на 18-м стартовая энергия 55 | 135, 140, 150 рядов |
| 19 | всё вместе, фаза Мимика растёт каждый цикл, энергия 55 | 160 рядов |
| 20 | финал: фаза Мимика 2 блока, разминка 1 блок, энергия 75 | 180 рядов |

Звёзды: 1 — пройти; 2 — очки не ниже ~40-го перцентиля новичка; 3 — не ниже ~85-го и, с 13-го уровня,
блефы.

**Проверка v0.6.1 (тесты `Tests~`):**
* **Бот «хитрец»** (игнорирует метки, прыгает только короткими ходами `WideLeft`/`WideRight`, реакции 100/300/450 мс):
  **0 прохождений из 420 забегов** по всем 20 уровням главы 1 (на 1–3 его накрывает лента `Swept`, на 4–20 — кончается энергия `Exhausted`).
* **Бот-новичок** (реакция 450 ± 150 мс, 15% промахов, 70% вправо на развилках, общий `PlayerProfile`, 100 игроков):
  медиана попыток на каждом уровне 1–10 равна **1**, за 1–2 попытки проходят **93–100%** новичков
  (1–3: 6 / 9 / 11 с, 99–100% за 1–2 попытки; 4–10: 39–54 с, 93–100% за 1–2 попытки).

**Замер.** Копия `Horse.Sim` в scratchpad, бот «Новичок» есть только в копии: реакция 450 ± 150 мс
(равномерно), 15% прыжков мимо меток, на развилках 70% вправо. 500 «игроков» проходят главу по порядку:
у каждого один `PlayerProfile` на все попытки (Мимик учится), до 25 попыток на уровень, длина —
у успешных попыток:

| уровень | цель | 1-я попытка | ≤ 2 попыток | медиана попыток (P75) | не прошли за 25 | длина, с: медиана (P10–P90) |
|---|---:|---:|---:|---:|---:|---:|
| 1-01 Первые шаги | 70 | 100% | 100% | 1 (1) | 0% | 31,5 (29–34) |
| 1-02 Буква Г | 75 | 100% | 100% | 1 (1) | 0% | 34,7 (33–37) |
| 1-03 Тропа | 85 | 99% | 100% | 1 (1) | 0% | 39,8 (37–43) |
| 1-04 Свет в фонаре | 80 | 98% | 100% | 1 (1) | 0% | 38,7 (36–42) |
| 1-05 Не мимо | 95 | 92% | 99% | 1 (1) | 0% | 46,7 (44–50) |
| 1-06 Долгий коридор | 110 | 87% | 98% | 1 (1) | 0% | 53,6 (50–57) |
| 1-07 Он смотрит | 100 | 95% | 100% | 1 (1) | 0% | 45,5 (43–48) |
| 1-08 Подсказка | 110 | 87% | 98% | 1 (1) | 0% | 49,5 (47–53) |
| 1-09 Обойди его | 115 | 89% | 98% | 1 (1) | 0% | 52,3 (50–55) |
| 1-10 Запечатан | 110 | 89% | 99% | 1 (1) | 0% | 50,9 (48–53) |
| 1-11 Привычка | 115 | 76% | 92% | 1 (1) | 0% | 53,9 (51–57) |
| 1-12 Чтение | 125 | 73% | 93% | 1 (2) | 0% | 56,7 (54–59) |
| 1-13 Око | 120 | 78% | 95% | 1 (1) | 0% | 55,1 (52–58) |
| 1-14 Блеф | 125 | 85% | 98% | 1 (1) | 0% | 58,3 (55–61) |
| 1-15 Взгляд в упор | 135 | 80% | 94% | 1 (1) | 0% | 61,4 (59–65) |
| 1-16 Кураж | 135 | 78% | 95% | 1 (1) | 0% | 61,6 (58–65) |
| 1-17 Галоп | 140 | 54% | 77% | 1 (2) | 0% | 64,5 (61–68) |
| 1-18 Карьер | 150 | 24% | 41% | 3 (5) | 0% | 68,4 (65–72) |
| 1-19 Всё сразу | 160 | 13% | 25% | 5 (10) | 3% | 72,2 (69–75) |
| 1-20 Логово | 180 | 18% | 30% | 5 (10) | 2% | 83,0 (80–87) |

Уровни 1–10 проходят с первой-второй попытки 98–100% новичков; 18–20 требуют в среднем 3–5 попыток.
Все уровни — 31–83 с. Бот не пользуется открытым прогнозом (уровни 7–9), поэтому для человека они
легче, чем в таблице. Бесконечный режим от уровней не изменился: отчёт `Horse.Sim` на 0.5.0 и 0.6.0
совпадает побайтно.

## API

### `GameSession`

```csharp
new GameSession(int seed, PlayerProfile profile = null, GameParams parameters = null, int? runsPlayed = null,
                LevelDefinition level = null)
```
`level` — уровень (см. «Уровни»); `null` — бесконечный режим.
Профиль сессия только **читает**: статистику предсказателя, `MimicForks` для обучения и `RunsPlayed`
для забегов новичка. `runsPlayed` — сколько забегов профиль уже сыграл; если передан, он важнее
`profile.RunsPlayed`. Параметры копируются и проверяются (`ArgumentException`, если они несовместимы).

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
| `static RunSummary Replay(seed, inputs, endClockMicros, profile?, params?, runsPlayed?, level?)` | Детерминированный повтор по `InputLog` (сервер / античит) с теми же профилем, параметрами, `runsPlayed` и уровнем. При рассинхронизации — `InvalidOperationException`. |

| свойство | описание |
|---|---|
| `State` (`NotStarted / Running / GameOver`), `IsRunning`, `CanMove` | состояние |
| `Horse` (`Cell`), `Energy`, `MaxEnergy`, `Columns` | конь и энергия |
| `SweepRow`, `Lead`, `TapePosition` | лента; `TapePosition` — плавное значение для рендера: пока игрок думает, идёт по доле окна, во время прыжка доезжает к позиции следующего окна (догон тоже плавный) |
| `WindowIndex`, `CurrentWindow` (`WindowInfo`), `WindowProgress` (0..1 от максимума; после хода замирает), `WindowTimeLeftSeconds` (0 после хода) | окно решения |
| `IsJumping`, `JumpProgress` (0..1) | прыжок между ходом и следующим окном (`JumpDurationMs`) — для анимации |
| `OpenPrediction` (`JumpDir?`) | открытый прогноз обучающего Мимика; `null` — прогноз запечатан |
| `IsNewbieRun`, `RunsPlayedBefore` | забег новичка (первые `NewbieRuns` забегов профиля); сколько забегов сыграно до этого (−1 — неизвестно) |
| `IsCourageActive`, `FooledStreak` | кураж; текущая серия «ОБМАНУЛ» подряд |
| `MimicConfidencePercent` | уверенность Мимика в текущем окне, 50..100 (0 — прогноза нет), **без направления** |
| `Score` | очки на текущий момент |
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
| `OnLevelComplete(LevelResult)` | уровень пройден; после `OnMoved` последнего хода, перед `OnGameOver` |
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
| `IsBluff` | «блеф»: «ОБМАНУЛ» при уверенности Мимика ≥ 70% |
| `FooledStreak` | для «ОБМАНУЛ» — длина серии подряд с этим ходом (1, 2, 3...), иначе 0 |
| `WindowIndex`, `WasFork`, `WasMimic`, `CostWaived`, `CourageTriggered`, `MercyTriggered` | контекст |
| `GoalType`, `GoalProgress`, `GoalTarget`, `HasGoal` | прогресс цели уровня после этого хода (`GoalTarget == 0` в бесконечном режиме) |

### `MimicJournal` / `MimicJournalEntry`
`IReadOnlyList<MimicJournalEntry>`; запись создаётся в начале окна с Мимиком.
Поля: `WindowIndex`, `CommittedAtMicros`, `From`, `CandidateA/B`, `Verdict`
(`Pending / Read / Fooled / Missed / Timeout / Abandoned`), `Chosen`.
`Prediction` и `ConfidencePercent` раскрываются только после разрешения окна; до этого они `null` и `-1`.
Для «Досье» можно показать ленту прогнозов вида «Мимик был уверен на 86% — и ошибся».

### `RunSummary` — экран «Досье»
`Seed, LevelId, Reason` (`Exhausted / Swept / Quit / LevelComplete`), `DurationMs, Windows, Distance, Score, Hits, Misses, Timeouts, Forks, MimicForks,
ReadCount, FooledCount, MimicMissed, GuessedPercent, AvgConfidencePercent, MoveCounts[4],
MovePercents[4], RightPercent, LongPercent, BestFooledStreak, CourageCount, BluffCount, MercyCount, FinalEnergy,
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
  "rightPercent": 51, "longPercent": 16, "bestFooledStreak": 1, "courageCount": 0, "bluffCount": 2, "mercyCount": 1,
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
  IsFork, IsMimic, ForkA, ForkB, CourageActive, MercyActive, MimicConfidencePercent, WindowCost,
  MissPenalty, ReadPenalty, SoftStart, IsOpenPrediction, OpenPrediction, GoalType, GoalProgress,
  GoalTarget, HasGoal`. `DeadlineMicros` — край
  максимума на решение. `WindowCost`, `MissPenalty`, `ReadPenalty` — сколько стоит это окно с учётом
  мягкого старта, обучения и забега новичка; `SoftStart` — значения ещё не вернулись к обычным.
* `InputRecord` — `WindowIndex, ClockMicros, Dir`.
* `LevelDefinition`, `LevelGoalType`, `LevelMechanics`, `MimicMode`, `LevelTempo`, `LevelDirector`, `LevelResult`, `LevelCatalog`,
  `PlayerProgress`, `LevelProgress` — см. «Уровни».
* `GameParams` — все числа игры (см. ниже). `WaveDirector`, `TrackGenerator`, `MimicPredictor`, `Pcg32`
  — публичные, их можно использовать отдельно (инструменты, редактор уровней, ботов).

---

## Детерминизм и сервер

* Никакого `System.Random`, `float` в логике, `string.GetHashCode` и обхода `Dictionary`.
  Случайность — PCG32 с независимыми потоками от seed (лента, волны, кураж).
  Время — целые микросекунды, энергия и вероятности — целые числа. Поэтому Mono/IL2CPP на
  телефоне и CoreCLR на сервере дают одинаковый результат. `float` есть только в свойствах для UI
  (`WindowProgress`, `TapePosition`, `ClockSeconds`).
* Лента зависит только от seed. Исход хода зависит от **номера окна** и **выбранного хода**: энергия,
  «ПРОЧИТАН»/«ОБМАНУЛ», очки. Момент нажатия теперь влияет на то, **когда** откроются следующие окна
  (ход + 250 мс). От этого зависят только часы и то, попадёт ли окно в интервал куража. Поэтому в
  `InputLog` пишется время хода (`InputRecord.ClockMicros`), и `Replay` воспроизводит забег точно, в том
  числе с разной реакцией на каждом ходу.
* Схема для мультиплеера: клиент шлёт `InputLog` (или поток `InputRecord`), сервер вызывает
  `GameSession.Replay(seed, inputs, endClock, profile, params, runsPlayed, level)` и сравнивает `RunSummary`.
  Число сыгранных забегов меняет экономику (забег новичка), поэтому сервер должен знать его так же,
  как профиль.
  Прогноз Мимика и пощаду сервер считает сам, клиенту их заранее знать не нужно.
* Лента (метки, фазы рядов, номера блоков и циклов) зависит **только от seed** и не зависит от
  ввода, даже с правилом пощады. Игроки с одним seed бегут по одной ленте.

---

## Параметры (`GameParams`, всё — целые)

| группа | поля (значения по умолчанию) |
|---|---|
| Лента | `Columns=5`, `BlockRows=8` (блок Мимика), `CalmBlockRows=7`, `BreatherBlockRows=6`, `ViewRowsAhead=14`, `StartLead=2`, `MaxLead=3`, `TapeRowsPerWindow=1` |
| Энергия | `MaxEnergy=100`, `StartEnergy=60`, `HitGain=6`, `MissPenalty=4`, `WindowCost=4`, `TimeoutPenalty=4`, `ReadPenalty=8`, `FooledGains={6,10,14}` (по серии), `WindowCostIncreaseFromCycle=5`, `WindowCostIncrease=2` (поздние циклы: 4 → 6) |
| Блеф | `BluffConfidencePercent=70` (101 — выключен), `BluffBonusEnergy=8`, `BluffScoreMultiplier=2` |
| Темп | `BaseWindowMs=800` (максимум на решение), `JumpDurationMs=250`, `WindowStepMsPerCycle=60`, `MinWindowMs=550`, `MimicExtraMs=150`, `BreatherExtraMs=100` |
| Волны | `IntroCalmBlocks=2`, `CalmBlocksMin=1`, `CalmBlocksMax=2`, `MimicBlocksStart=1` (0 — без Мимика), `MimicBlocksMax=1`, `MimicGrowEveryCycles=2`, `BreatherBlocks=1` |
| Пощада | `MercyWindowForks=10` (0 — выключена), `MercyReadPercent=80` (срабатывает при угадывании строго больше), `MercyMinAvgConfidencePercent=65` |
| Генератор | `CalmTargetsFromMark=1`, `CalmForkPercent=30` (свободные развилки в спокойной фазе), `MimicTargetsFromMark=2`, `BreatherTargetsFromMark=0`, меток в ряду: Calm 1–2, Mimic 1–3, Breather 2–3, `MimicCrossForkPercent=60` (доля развилок «влево/вправо») |
| Мягкий старт | `SoftStartRows=40` (0 — выключен), `SoftStartBlendRows=20` (0 — возврат скачком), `SoftStartWindowCost=2`, `SoftStartMissPenalty=2` |
| Новичок | `NewbieRuns=3` (0 — выключено), `NewbieReadPenalty=4` |
| Обучение | `TutorialOpenForks=2`, `TutorialSoftReadForks=6`, `TutorialReadPenaltyPercent=50` |
| Кураж | `CourageStreak=4`, `CourageMinMs=4000`, `CourageMaxMs=5000`, `CourageStreakResetOnMiss=true` |
| Механики (для уровней) | `CourageEnabled=true`, `ShowMimicConfidence=true` (Око), `MimicOpenPredictions=false`, `MissTapeSurge=false` |
| Предсказатель | `PriorRightPercent=60`, `PriorLongPercent=62`, `GlobalSmoothing={6,6,8,10}`, `PairSmoothing={3,6,10,14}`, `PredictorDecayPermille=900` (×0.90 на развилку; 1000 — без забывания), `PredictorMoveDecayPermille=900` (на остальных ходах), `PairWeightPercent=50` (вес пары к глобальной), `PredictorLearnForcedMoves=false`, `ProfileCarryOverPercent=30` |
| Очки | `ScorePerRow=10`, `ScorePerHit=5` (кроме «ПРОЧИТАН»), `ScorePerFooled=25` × длина серии (× `BluffScoreMultiplier` за блеф) |
| Стиль | `StyleMinMoves=12`, `StyleMinMimicForks=4`, `StyleDominancePercent=62`, `StyleTricksterPercent=65`, `StyleOpenBookPercent=65`, `StyleChaosMaxSharePercent=31` |

---

## Сборка и тесты

```bash
./Tests~/run-tests.sh
```

Если установлен .NET SDK, скрипт запускает `dotnet run`. Если нет, он берёт `dotnet` и Roslyn,
встроенные в Unity Editor, и компилирует ядро против `netstandard.dll` 2.1 из Unity с
`-warnaserror`; это заодно проверяет совместимость с Unity. Фильтр: `./Tests~/run-tests.sh --filter Мимик`.

Тесты (51) проверяют:
* темп: ход закрывает окно, следующее открывается после прыжка, таймаут — сразу; лента плавная;
  дистанция не зависит от скорости реакции; повтор с разной реакцией на каждом ходу;
* обучающий Мимик: 2 открытых прогноза, 6 мягких «ПРОЧИТАН», счёт по жизни профиля, без профиля — нет;
* главы шириной 3, 5 и 7: детерминизм, геометрию, маски, достижимость, развилку Мимика; контрольную
  ленту ширины 5;
* генератор на 450 000 рядах: гарантию, свободные развилки спокойной фазы, метки у края,
  долю развилок «влево/вправо»;
* правила ходов и энергии, рост расхода с 6-го цикла;
* мягкий старт: кривую 2 → 4 по рядам 0–60, расход и промах в живом забеге, «бесплатная» экономика
  остаётся бесплатной, лента от мягкого старта и забега новичка не меняется;
* забеги новичка: «ПРОЧИТАН» −4 в первых 3 забегах и −8 дальше, сочетание с обучением (берётся меньший
  штраф), `runsPlayed` из профиля или параметром, повтор с `runsPlayed`;
* запись прогноза до ввода и его неизменность; публичную уверенность без направления;
* «ПРОЧИТАН», награду «ОБМАНУЛ» по серии, очки × серия, блеф, кураж на 4-м и его интервал;
* пощаду (9–10 из 10 и средняя уверенность ≥ 65%);
* стартовые веса и обучение предсказателя: привычка, чередование, вынужденные ходы не учат,
  вес парной статистики;
* «прикорм → слом» живёт дольше случайного;
* ленту (Swept, большой `dt`);
* детерминизм всех событий, повтор по `InputLog`;
* профиль JSON туда-обратно;
* стили;
* фазз на 300 забегах;
* уровни: JSON туда-обратно, умолчания и ошибки; механики → параметры (энергия и `MissTapeSurge`, Мимик выкл./открытый,
  Око и Блеф, кураж); цели `ReachRow` и `CollectMarks`, прогресс в `WindowInfo`/`MoveResult`/`LevelResult`,
  `OnLevelComplete` → `OnGameOver`, звёзды, неудача (`Swept` при медлительности/промахах), выход, цель при нуле
  энергии; бесконечный режим без изменений; лента уровня не зависит от ввода и равна генератору;
  повтор уровня;
* прогресс: попытки, лучшие звёзды, открытие уровней, рекорды бесконечного режима, JSON, отдельно от профиля;
* главу 1: 20 уровней по плану, каждый проходим; бот «хитрец» (короткие прыжки влево-вправо мимо меток)
  не проходит ни один уровень главы 1; бот-новичок проходит уровни 1–10 за 1–2 попытки.

### Баланс

Цель: Мимик угадывает **60–70%** у игроков с привычками и **~50%** у случайного. Замер сделан
симулятором `Core/Horse.Sim`: 50 забегов на бота, seeds 1000–1049, метрика `Read / (Read + Fooled)`.
Режим «с профилем» — 50 забегов подряд с `profile.RecordRun`.

Версия 0.4.0. Темп теперь задаёт игрок. Процент угадываний от времени не зависит и не изменился
относительно 0.3.2:

| бот | новый игрок | рядов за забег (ср.) |
|---|---:|---:|
| Привычный правша (85% вправо) | 64,9% | 187 |
| Чередующий (детерминированный паттерн) | 68,6% | 151 |
| Случайный | 51,6% | 277 |
| Прикармливающий (диагностика, прикорм по счётчику ходов) | 70,2% | 168 |

Ряды за забег почти те же, что в 0.3.2: расход привязан к ряду ленты. Время забега и развилки в минуту
теперь зависят от реакции (таблица в разделе «Энергия»). Боты симулятора ходят мгновенно, поэтому у них
выходит около 60 развилок в минуту. Для людей это не ориентир, ориентир — таблица по реакции.
В 0.3.2 (фиксированные окна) было 16–18 развилок в минуту за первые 90 с. При реакции 300–450 мс
теперь получается 21–27.

**«Прикорм → слом».** Бот вне Мимика (в том числе на свободных развилках спокойной фазы) берёт
правые и длинные метки. В окне Мимика он смотрит только на публичную уверенность: при ≥ 70% ломает
привычку, иначе продолжает прикармливать. Против него Мимик угадывает **около 39%**. Медиана забега
**~600 рядов против ~220 у случайного**, около 43 блефов за забег (стенд на 50 seeds; `Tests~` на
40 seeds даёт то же).

**Версия 0.4.1 — мягкий старт.** Замер на нетронутой копии `Horse.Sim` (собрана против нового ядра) с
добавленным только в копию ботом «Новичок»: реакция 450 ± 150 мс, 15% прыжков мимо меток, на
развилках 70% вправо; 200 забегов, seeds 1000–1199, длительность забега в секундах:

| «Новичок» | v0.4.0: медиана / P25 / мин | v0.4.1: медиана / P25 / мин |
|---|---:|---:|
| забеги 1–3 нового профиля | 56,0 / 42,9 / 9,1 | **71,0** / 66,1 / 51,6 |
| забег 4+ (и без профиля) | 52,3 / 31,1 / 9,1 | **64,3** / 60,1 / 36,2 |
| то же, реакция нормальная (σ = 150 мс), забеги 1–3 | 44,7 / 34,5 / 9,3 | **60,9** / 53,3 / 33,1 |
| то же, реакция нормальная, забег 4+ | 42,1 / 30,2 / 8,3 | **55,7** / 48,9 / 27,6 |

Мягкий старт срезает в первую очередь короткие забеги: нижняя четверть выросла с 31 до 60 с.
Ровно этот случай и был на плейтесте.

Опытные боты (стандартный прогон `Horse.Sim`, 50 seeds): процент угадываний остался в коридорах,
забеги стали немного длиннее, потому что первые 60 рядов дешевле:

| бот | угадано v0.4.0 → v0.4.1 | рядов за забег (ср.) |
|---|---:|---:|
| Привычный правша | 64,8% → 65,2% | 184 → 194 |
| Чередующий | 68,6% → 68,1% | 151 → 177 |
| Случайный | 51,8% → 51,6% | 246 → 257 |
| Прикармливающий (диагностика) | 70,1% → 69,9% | 164 → 182 |

С переносом профиля: 65,5 → 65,8%, 68,6 → 68,3%, 51,9 → 51,5%. Средняя длительность при реакции
300 ± 100 мс: правша 62 → 67 с, чередующий 58 → 65 с, случайный 95 → 98 с; «прикорм → слом»,
«человекоподобный обманщик» и «умный» не изменились.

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
  Level/        LevelDefinition (+ JSON), LevelResult, LevelCatalog (глава 1)
  Profile/      PlayerProfile (JSON, знание Мимика), PlayerProgress (JSON, уровни и рекорды)
  Util/         Pcg32 + SeedMix, MiniJson
  Tests~/       консольный раннер тестов (Unity игнорирует папки с ~)
```
