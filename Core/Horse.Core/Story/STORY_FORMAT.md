# Формат файлов `Story/*.json` (Gambit's Eye)

> **Статус:** зафиксированный контракт v1 для **Роли 5** (сценарий), **Ролей 3 и 4** (экраны и интеграция UI) и **Роли 1** (подключение в `HorseGame`).
> **Где лежат файлы для Unity / Windows `.exe`:** `Unity/Assets/_Project/Scripts/Story/Resources/Story/<chapterId>.json` (загружаются через `Resources.Load<TextAsset>("Story/<chapterId>")`, а также парсятся чистым ядром `Horse.Core` через `StoryChapter.FromJson(json)`).
> **Канон сюжета:** `Gambits_Eye_README_Claude.md` (не изменять).

---

## 1. Структура файла главы

```json
{
  "formatVersion": 1,
  "chapterId": "example_chapter",
  "chapterNumber": 2,
  "title": "Глава II — Рынок последнего шанса",
  "subtitle": "Подземная площадь синих факелов",
  "entryNodeId": "market_arrival",
  "nodes": [ ... ]
}
```

| Поле | Тип | Обязательно | Описание |
|---|---|---|---|
| `formatVersion` | `int` | нет (по умолчанию `1`) | Версия схемы (`1`). |
| `chapterId` | `string` | **да** | Уникальный ID главы (совпадает с именем файла без `.json`). |
| `chapterNumber` | `int` | нет (`0`) | Номер главы (`0` — Пролог, `1..6` — Главы I–VI). |
| `title` | `string` | **да** | Заголовок главы. |
| `subtitle` | `string` | нет | Подзаголовок / локация. |
| `entryNodeId` | `string` | **да** | ID стартового узла из массива `nodes`. |
| `nodes` | `StoryNode[]` | **да** | Список узлов сцены. |

---

## 2. Узел (`StoryNode`)

```json
{
  "id": "market_auction_medallion",
  "kind": "auction",
  "title": "Ставка на имя",
  "speaker": "Клинк",
  "portrait": "D20",
  "hero": "Bard",
  "mood": "auction",
  "lines": [
    { "speaker": "Клинк", "portrait": "D20", "text": "Лот второй! Медальон с именем, которого нет в ваших головах!" },
    { "speaker": "Бард", "portrait": "Bard", "text": "На крышке вырезана та самая мелодия — без седьмой ноты." }
  ],
  "auction": {
    "lotId": "lot_captain_medallion",
    "lotTitle": "Медальон капитана",
    "lotDescription": "Старый медальон с зарубкой Воина и мелодией Барда.",
    "coinPrice": 3,
    "memoryCost": "memory_gate_promise",
    "memoryMadnessCost": 15,
    "allowExpose": true
  },
  "onEnter": [],
  "choices": [ ... ],
  "nextNodeId": null,
  "runLevelId": null
}
```

### Поля узла

- `id` *(обяз.)*: уникальный идентификатор узла внутри главы.
- `kind` *(по умолч. `"dialogue"`)*:
  - `"dialogue"` — обычная сюжетная сцена;
  - `"auction"` — сцена **Аукциона** (отображает карточку лота `auction` и валюты команды);
  - `"trial"` — испытание / личная дверь (Глава III, сбор карт **Свидетеля**);
  - `"alibi"` — очная ставка / сопоставление **Алиби**;
  - `"run"` — точка запуска игрового забега по доске (`runLevelId`, после забега передаётся `RunSummary` → «Досье Алгоритма» → `nextNodeId`);
  - `"ending"` — финал (вызывает `EndingResolver` и выводит один из 4 канонических финалов).
- `title`: название сцены.
- `speaker`: имя говорящего по умолчанию для узла. Поддерживается токен `{captain}` — подставляется русский класс выбранного капитана.
- `portrait`: имя портрета из `Art/DiceHeroes/Portraits/<portrait>.png`:
  - Герои: `"Fighter"`, `"Bard"`, `"Wizard"`, `"Druid"`, `"Warlock"`, `"Ranger"`, `"Sorcerer"`
  - Дайсы / нейтральные: `"D20"`, `"D12"`, `"D10"`, `"D8"`, `"D6"`, `"D4"`, `"D100"`
  - Динамический токен: `"Captain"` (подставляет портрет выбранного капитана).
- `hero`: класс героя для узла (`"Fighter"`..`"Sorcerer"` или `"Captain"`).
- `mood`: визуальный акцент для экранов (`"neutral"`, `"tense"`, `"eye"`, `"auction"`, `"revelation"`, `"madness"`, `"victory"`).
- `lines`: массив реплик `{ "speaker": "...", "portrait": "...", "text": "..." }`.
  - **Короткая запись:** если реплика одна, можно задать прямо `"text": "..."` на самом узле без массива `lines`.
- `auction` *(опционально)*: данные лота для механики **Аукцион**.
- `onEnter` *(опционально)*: массив `StoryEffect`, применяемых один раз при входе в узел.
- `choices`: массив 0–4 выборов (рекомендуется **2–3 выбора** для `StoryNodeScreen`).
- `nextNodeId`: следующий узел, если `choices` пуст (кнопка «Продолжить»). Если `null` и `choices` пуст — глава завершается.
- `runLevelId`: ID уровня доски (например `"1-04"`), если узел запускает забег.

---

## 3. Выбор (`StoryChoice`)

```json
{
  "id": "expose_auction",
  "text": "Объединиться и разоблачить аукцион Клинка",
  "hint": "Аукцион + D20 (Бард / Убеждение)",
  "tag": "auction_expose",
  "conditions": {
    "minUnity": 40,
    "lockedBehavior": "disable",
    "lockedReason": "Нужна сплочённость команды ≥ 40"
  },
  "roll": {
    "hero": "Bard",
    "skill": "Auction",
    "useAlgorithmModifier": true,
    "baseModifier": 0,
    "supportBonus": 1,
    "prompt": "Бросок D20: поймать Клинка на повторе"
  },
  "outcomes": {
    "critFail": { "text": "...", "effects": [ ... ], "nextNodeId": "..." },
    "fail":     { "text": "...", "effects": [ ... ], "nextNodeId": "..." },
    "cost":     { "text": "...", "effects": [ ... ], "nextNodeId": "..." },
    "success":  { "text": "...", "effects": [ ... ], "nextNodeId": "..." },
    "high":     { "text": "...", "effects": [ ... ], "nextNodeId": "..." },
    "crit":     { "text": "...", "effects": [ ... ], "nextNodeId": "..." }
  },
  "effects": [ ... ],
  "nextNodeId": "market_aftermath"
}
```

- Если `roll` **не указан**: применяются `effects` выбора и происходит переход на `nextNodeId`.
- Если `roll` **указан**: сначала выполняется детерминированный бросок `D20Roll` (`Pcg32`), затем выбирается ветка из `outcomes` по диапазону из README. Общие `effects` выбора выполняются *до* эффектов конкретного `outcome`; `outcome.nextNodeId` переопределяет `choice.nextNodeId`.

---

## 4. Бросок `D20Roll` и механика «Алгоритм»

### Диапазоны D20 (канон README)

| Ключ в `outcomes` | Диапазон | Название | Смысл |
|---|---|---|---|
| `critFail` | **1** | Критический провал | Серьёзное осложнение + рост безумия, **но** всё равно открывает улику или обходной путь. |
| `fail` | **2–5** | Провал | Ловушка, потеря ресурса, ухудшение сплочённости или рост влияния Глаза; сцена идёт дальше. |
| `cost` | **6–10** | Успех с ценой | Цель достигнута, но с ценой (монеты, безумие, раскрытая привычка). |
| `success` | **11–16** | Успех | Задача решена, полезная информация или безопасный проход. |
| `high` | **17–19** | Высокий успех | Преимущество команде, доп. улика или прогресс личной арки. |
| `crit` | **20** | Критический успех | Неожиданный ход вне прогноза Глаза; срывает Алгоритм или освобождает союзника. |

> **Упрощение для Роли 5:** не обязательно писать все 6 веток для каждого броска. Если ветка опущена, ядро берёт ближайшую по цепочке:
> `critFail → fail`, `crit → high → success`, `high → success`, `cost → success → fail`.

### Как считается модификатор броска

1. **Алгоритм (из `RunSummary` последнего забега)** — если `useAlgorithmModifier: true` (по умолчанию `true`):
   - `% угаданных` (`GuessedPercent`): `≤25%` → `+2`, `26–40%` → `+1`, `41–54%` → `0`, `55–69%` → `−1`, `70–84%` → `−2`, `≥85%` → `−3`.
   - `Блефы` (`BluffCount`): `0` → `0`, `1–2` → `+1`, `3–5` → `+2`, `≥6` → `+3`.
2. **Класс героя (`hero`) и навык (`skill`)**:
   - `Fighter` (Воин): `+2` к `Force`, `Defense`; получает меньше безумия.
   - `Bard` (Бард): `+2` к `Persuasion`, `Auction`; усиливает сплочённость при обмене показаниями.
   - `Wizard` (Волшебник): `+2` к `Analysis`, `Alibi`; ослабляет штраф Алгоритма на `+1`.
   - `Druid` (Друид): `+2` к `Insight`, `Nature`; смягчает безумие при «Успехе с ценой».
   - `Warlock` (Колдун): `+1` к `Eye`, `Occult` (ещё `+1` при безумии ≥ 50).
   - `Ranger` (Следопыт): `+2` к `Track`, `Investigation`, `Alibi`.
   - `Sorcerer` (Чародей): `+2` к `Chaos`, `Arcana`; `+1` доп. бонус за блефы (`BluffCount ≥ 1`).
3. **Командная поддержка (`supportBonus`)** + `baseModifier` + штраф высокого безумия (`−1` при ≥80, `−2` при захвате Глазом на 100).
4. Итоговый модификатор ограничивается диапазоном `[-5, +5]`. Натуральная `1` всегда `critFail`, натуральная `20` всегда `crit`.

Допустимые значения `skill`: `General`, `Force`, `Defense`, `Persuasion`, `Auction`, `Analysis`, `Alibi`, `Insight`, `Nature`, `Eye`, `Occult`, `Track`, `Investigation`, `Chaos`, `Arcana`.

---

## 5. Условия (`StoryCondition`)

Все поля опциональны (не указано = не проверяется):

| Поле | Тип | Описание |
|---|---|---|
| `requiredFlags` | `string[]` | Все флаги должны быть `true`. |
| `forbiddenFlags` | `string[]` | Ни один флаг не должен быть `true`. |
| `requiredClues` | `string[]` | Все перечисленные ID улик собраны. |
| `requiredHero` | `string` | Капитан или активный герой совпадает с классом. |
| `minCoins` | `int` | Минимум монет (для **Аукциона**). |
| `minTestimonyCards` | `int` | Минимум открытых карт **Свидетеля** (например `4`). |
| `minUnity` | `int` | Сплочённость команды `0..100`. |
| `maxHeroMadness` | `int` | Максимально допустимое безумие проверяемого героя. |
| `requireNotCaptured` | `bool` | Герой не захвачен Глазом (`madness < 100`). |
| `requireAlibiContradiction` | `bool` | Требуется найденное противоречие в **Алиби**. |
| `minLastRunBluffs` | `int` | Минимум блефов против **Алгоритма** в последнем забеге. |
| `maxLastRunGuessedPercent` | `int` | Макс. % угаданных **Алгоритмом** в последнем забеге. |
| `lockedBehavior` | `string` | `"disable"` *(по умолч., кнопка видна с причиной)* или `"hide"`. |
| `lockedReason` | `string` | Текст подсказки, почему выбор недоступен. |

---

## 6. Эффекты (`StoryEffect`)

Каждый эффект — объект с обязательным полем `type`:

| `type` | Поля | Механическое действие |
|---|---|---|
| `madness` | `hero` (`Fighter`..`Sorcerer` / `Captain` / `Active` / `All`), `delta` (`int`) | Изменяет безумие `0..100`. При `100` герой временно захватывается Глазом. |
| `liberate` | `hero`, `madnessAfter` (`int`, по умолч. `65`) | Освобождает захваченного Глазом героя. |
| `addClue` | `id`, `title`, `description`, `alibiTag`, `contradictsTag` | Добавляет улику (используется в проверке **Алиби** и формуле финала). |
| `removeClue` | `id` | Удаляет/уничтожает улику (например в Лазарете или жертва памяти на **Аукционе**). |
| `addTestimony` | `id`, `hero`, `title`, `claim`, `alibiTag`, `contradictsTag`, `shared` (`bool`, по умолч. `true`) | Выдаёт карту показаний (**Свидетель**). Если `shared: true` — идёт в зачёт ≥ 4 карт и повышает сплочённость. |
| `shareTestimony` | `id` | Открывает ранее скрытую карту **Свидетеля** всей команде. |
| `recordAlibi` | `id`, `claim`, `alibiTag` | Записывает версию **Алиби** (например реконструкцию Глаза) для последующего опровержения. |
| `checkAlibi` | `idA`, `idB`, `explanation`, `auto` (`bool`) | Сопоставляет улики/показания с **Алиби**; при несовпадении (`alibiTag` ↔ `contradictsTag`) фиксирует противоречие (`AlibiContradictionFound = true`). |
| `flag` | `id`, `value` (`bool`, по умолч. `true`) | Устанавливает сюжетный флаг. |
| `coins` | `delta` (`int`) | Меняет монеты команды (**Аукцион**). |
| `winLot` | `lotId`, `title`, `costCoins` (`int`), `sacrificeMemoryId` (`string`), `madnessDelta` (`int`) | Покупка/выигрыш лота на **Аукционе** (списывает монеты и/или воспоминание). |
| `unity` | `delta` (`int`) | Меняет сплочённость команды `0..100`. |
| `eyeAlert` | `delta` (`int`) | Меняет тревогу подземелья / давление Глаза `0..100`. |
| `arcProgress` | `hero`, `stage` (`int`) | Фиксирует этап личной арки героя. |
| `endingChoice` | `choice` (`"SealAgain"` \| `"ShatterHeart"` \| `"WitnessPact"`) | Записывает финальный выбор игрока для `EndingResolver`. |

---

## 7. Четыре секретных слова в механике

1. **Алгоритм** — `RunSummary` последнего забега (`GuessedPercent`, `BluffCount`, `Style`) напрямую вычисляет модификатор бросков `D20Roll` и отображается в экране **«Досье Алгоритма»** после главы.
2. **Аукцион** — узлы `kind: "auction"` с объектом `auction`, ставками монетами (`coins`), жертвой воспоминаний (`sacrificeMemoryId` / `madnessDelta`) и разоблачением через бросок `D20` + `TeamUnity`.
3. **Свидетель** — карты показаний `TestimonyCard` (`addTestimony` / `shareTestimony`), отображаемые в статусе узла и требуемые (`≥ 4` открытых карт) для разблокировки финала **«Свидетель»**.
4. **Алиби** — теги `alibiTag` / `contradictsTag` на записях `recordAlibi`, уликах и картах показаний; эффект `checkAlibi` (или метод `StoryState.CompareAlibi`) выявляет противоречие в реконструкции Глаза и открывает путь к изменению обряда.

---

## 8. Пример файла

Полный рабочий пример главы (по мотивам Главы II «Рынок последнего шанса — Ставка на имя» из `Gambits_Eye_README_Claude.md`) лежит в:
`Unity/Assets/_Project/Scripts/Story/Resources/Story/example_chapter.json`
