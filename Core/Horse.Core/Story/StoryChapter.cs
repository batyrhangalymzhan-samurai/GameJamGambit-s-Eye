using System;
using System.Collections.Generic;

namespace Horse.Core
{
    public enum StoryNodeKind : byte
    {
        Dialogue = 0,
        Auction = 1,
        Trial = 2,
        Alibi = 3,
        Run = 4,
        Ending = 5,
    }

    public enum StoryMood : byte
    {
        Neutral = 0,
        Tense = 1,
        Eye = 2,
        Auction = 3,
        Revelation = 4,
        Madness = 5,
        Victory = 6,
    }

    public enum LockedBehavior : byte
    {
        Disable = 0,
        Hide = 1,
    }

    public enum StoryEffectType : byte
    {
        Madness = 0,
        Liberate = 1,
        AddClue = 2,
        RemoveClue = 3,
        AddTestimony = 4,
        ShareTestimony = 5,
        RecordAlibi = 6,
        CheckAlibi = 7,
        Flag = 8,
        Coins = 9,
        WinLot = 10,
        Unity = 11,
        EyeAlert = 12,
        ArcProgress = 13,
        EndingChoice = 14,
    }

    /// <summary>Одна реплика внутри сюжетного узла.</summary>
    public sealed class StoryLine
    {
        public string Speaker = string.Empty;
        public string Portrait = string.Empty;
        public string Text = string.Empty;
    }

    /// <summary>Параметры лота на Аукционе Клинка (механика «Аукцион»).</summary>
    public sealed class AuctionSpec
    {
        public string LotId = string.Empty;
        public string LotTitle = string.Empty;
        public string LotDescription = string.Empty;
        public int CoinPrice;
        public string MemoryCost = string.Empty;
        public int MemoryMadnessCost;
        public bool AllowExpose = true;
    }

    /// <summary>Условия доступности выбора.</summary>
    public sealed class StoryCondition
    {
        public List<string> RequiredFlags = new List<string>();
        public List<string> ForbiddenFlags = new List<string>();
        public List<string> RequiredClues = new List<string>();
        public string RequiredHero = string.Empty;
        public int? MinCoins;
        public int? MinTestimonyCards;
        public int? MinUnity;
        public int? MaxHeroMadness;
        public bool RequireNotCaptured;
        public bool? RequireAlibiContradiction;
        public int? MinLastRunBluffs;
        public int? MaxLastRunGuessedPercent;
        public LockedBehavior LockedBehavior = LockedBehavior.Disable;
        public string LockedReason = string.Empty;
    }

    /// <summary>Настройка броска D20, привязанного к выбору.</summary>
    public sealed class StoryRollSpec
    {
        /// <summary>"Fighter".."Sorcerer", "Captain" или "Active".</summary>
        public string Hero = "Active";
        public RollSkill Skill = RollSkill.General;
        public bool UseAlgorithmModifier = true;
        public int BaseModifier;
        public int SupportBonus;
        public string Prompt = string.Empty;
    }

    /// <summary>Исход броска D20 для одного из 6 диапазонов README.</summary>
    public sealed class StoryRollOutcome
    {
        public string Text = string.Empty;
        public List<StoryEffect> Effects = new List<StoryEffect>();
        public string NextNodeId = string.Empty;
    }

    /// <summary>Атомарный эффект изменения StoryState из Story/*.json.</summary>
    public sealed class StoryEffect
    {
        public StoryEffectType Type;
        public string Hero = string.Empty;
        public string Id = string.Empty;
        public string Title = string.Empty;
        public string Description = string.Empty;
        public string Claim = string.Empty;
        public string AlibiTag = string.Empty;
        public string ContradictsTag = string.Empty;
        public string IdA = string.Empty;
        public string IdB = string.Empty;
        public string Explanation = string.Empty;
        public string LotId = string.Empty;
        public string SacrificeMemoryId = string.Empty;
        public string Choice = string.Empty;
        public int Delta;
        public int CostCoins;
        public int MadnessDelta;
        public int MadnessAfter = 65;
        public int Stage;
        public bool Value = true;
        public bool Shared = true;
        public bool Auto;
    }

    /// <summary>Один выбор игрока в узле (2–3 выбора на экран).</summary>
    public sealed class StoryChoice
    {
        public string Id = string.Empty;
        public string Text = string.Empty;
        public string Hint = string.Empty;
        public string Tag = string.Empty;
        public StoryCondition Conditions;
        public StoryRollSpec Roll;
        public Dictionary<D20Band, StoryRollOutcome> Outcomes = new Dictionary<D20Band, StoryRollOutcome>();
        public List<StoryEffect> Effects = new List<StoryEffect>();
        public string NextNodeId = string.Empty;

        /// <summary>
        /// Возвращает исход для выпавшего диапазона D20 с цепочкой фолбэков:
        /// CritFail → Fail; CritSuccess → HighSuccess → Success; HighSuccess → Success; SuccessWithCost → Success → Fail.
        /// </summary>
        public StoryRollOutcome ResolveOutcome(D20Band band)
        {
            if (Outcomes == null || Outcomes.Count == 0) return null;
            if (Outcomes.TryGetValue(band, out StoryRollOutcome exact)) return exact;

            switch (band)
            {
                case D20Band.CritFail:
                    return TryGet(D20Band.Fail, D20Band.SuccessWithCost, D20Band.Success);
                case D20Band.Fail:
                    return TryGet(D20Band.CritFail, D20Band.SuccessWithCost, D20Band.Success);
                case D20Band.SuccessWithCost:
                    return TryGet(D20Band.Success, D20Band.Fail, D20Band.HighSuccess);
                case D20Band.Success:
                    return TryGet(D20Band.HighSuccess, D20Band.SuccessWithCost, D20Band.CritSuccess);
                case D20Band.HighSuccess:
                    return TryGet(D20Band.Success, D20Band.CritSuccess, D20Band.SuccessWithCost);
                case D20Band.CritSuccess:
                    return TryGet(D20Band.HighSuccess, D20Band.Success, D20Band.SuccessWithCost);
                default:
                    return null;
            }
        }

        private StoryRollOutcome TryGet(D20Band a, D20Band b, D20Band c)
        {
            if (Outcomes.TryGetValue(a, out StoryRollOutcome oa)) return oa;
            if (Outcomes.TryGetValue(b, out StoryRollOutcome ob)) return ob;
            if (Outcomes.TryGetValue(c, out StoryRollOutcome oc)) return oc;
            foreach (KeyValuePair<D20Band, StoryRollOutcome> kv in Outcomes) return kv.Value;
            return null;
        }
    }

    /// <summary>Сюжетный узел в файле Story/*.json.</summary>
    public sealed class StoryNode
    {
        public string Id = string.Empty;
        public StoryNodeKind Kind = StoryNodeKind.Dialogue;
        public string Title = string.Empty;
        public string Speaker = string.Empty;
        public string Portrait = string.Empty;
        public string Hero = string.Empty;
        public StoryMood Mood = StoryMood.Neutral;
        public List<StoryLine> Lines = new List<StoryLine>();
        public AuctionSpec Auction;
        public List<StoryEffect> OnEnter = new List<StoryEffect>();
        public List<StoryChoice> Choices = new List<StoryChoice>();
        public string NextNodeId = string.Empty;
        public string RunLevelId = string.Empty;
    }

    /// <summary>
    /// Глава сценария Gambit's Eye (Story/*.json). Парсится и сериализуется через MiniJson без UnityEngine.
    /// </summary>
    public sealed class StoryChapter
    {
        public const int CurrentFormatVersion = 1;

        public int FormatVersion = CurrentFormatVersion;
        public string ChapterId = string.Empty;
        public int ChapterNumber;
        public string Title = string.Empty;
        public string Subtitle = string.Empty;
        public string EntryNodeId = string.Empty;
        public List<StoryNode> Nodes = new List<StoryNode>();

        public StoryNode GetNode(string nodeId)
        {
            if (string.IsNullOrEmpty(nodeId)) return null;
            for (int i = 0; i < Nodes.Count; i++)
                if (string.Equals(Nodes[i].Id, nodeId, StringComparison.Ordinal)) return Nodes[i];
            return null;
        }

        /// <summary>Проверяет целостность главы: уникальность ID, стартовый узел и внутренние ссылки nextNodeId.</summary>
        public void Validate()
        {
            if (string.IsNullOrWhiteSpace(ChapterId))
                throw new ArgumentException("StoryChapter: пустой chapterId");
            if (string.IsNullOrWhiteSpace(EntryNodeId))
                throw new ArgumentException("StoryChapter " + ChapterId + ": пустой entryNodeId");
            if (Nodes == null || Nodes.Count == 0)
                throw new ArgumentException("StoryChapter " + ChapterId + ": нет узлов nodes");

            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < Nodes.Count; i++)
            {
                StoryNode n = Nodes[i];
                if (n == null || string.IsNullOrWhiteSpace(n.Id))
                    throw new ArgumentException("StoryChapter " + ChapterId + ": узел без id (индекс " + i + ")");
                if (!ids.Add(n.Id))
                    throw new ArgumentException("StoryChapter " + ChapterId + ": дубликат узла «" + n.Id + "»");
            }
            if (!ids.Contains(EntryNodeId))
                throw new ArgumentException("StoryChapter " + ChapterId + ": стартовый узел «" + EntryNodeId + "» не найден");

            for (int i = 0; i < Nodes.Count; i++)
            {
                StoryNode n = Nodes[i];
                CheckRef(ids, n.Id, n.NextNodeId);
                var choiceIds = new HashSet<string>(StringComparer.Ordinal);
                for (int c = 0; c < n.Choices.Count; c++)
                {
                    StoryChoice ch = n.Choices[c];
                    if (ch == null || string.IsNullOrWhiteSpace(ch.Id))
                        throw new ArgumentException("Узел «" + n.Id + "»: выбор без id");
                    if (!choiceIds.Add(ch.Id))
                        throw new ArgumentException("Узел «" + n.Id + "»: дубликат выбора «" + ch.Id + "»");
                    CheckRef(ids, n.Id + "/" + ch.Id, ch.NextNodeId);
                    if (ch.Outcomes != null)
                    {
                        foreach (KeyValuePair<D20Band, StoryRollOutcome> kv in ch.Outcomes)
                            CheckRef(ids, n.Id + "/" + ch.Id + "/" + kv.Key, kv.Value != null ? kv.Value.NextNodeId : null);
                    }
                }
            }
        }

        private void CheckRef(HashSet<string> ids, string from, string target)
        {
            if (string.IsNullOrEmpty(target)) return;
            if (!ids.Contains(target))
                throw new ArgumentException("StoryChapter " + ChapterId + ": ссылка из «" + from + "» на несуществующий узел «" + target + "»");
        }

        // ------------------------------------------------------------------ JSON Read

        public static StoryChapter FromJson(string json)
        {
            if (!(JsonReader.Parse(json) is Dictionary<string, object> root))
                throw new FormatException("StoryChapter: ожидался JSON-объект");

            int fmt = JsonReader.Int(root, "formatVersion", CurrentFormatVersion);
            if (fmt > CurrentFormatVersion)
                throw new FormatException("StoryChapter формата " + fmt + " новее поддерживаемого " + CurrentFormatVersion);

            var ch = new StoryChapter
            {
                FormatVersion = fmt,
                ChapterId = JsonReader.Str(root, "chapterId"),
                ChapterNumber = JsonReader.Int(root, "chapterNumber", 0),
                Title = JsonReader.Str(root, "title"),
                Subtitle = JsonReader.Str(root, "subtitle"),
                EntryNodeId = JsonReader.Str(root, "entryNodeId"),
            };

            List<object> nodes = JsonReader.Arr(root, "nodes");
            if (nodes != null)
            {
                for (int i = 0; i < nodes.Count; i++)
                {
                    if (!(nodes[i] is Dictionary<string, object> no))
                        throw new FormatException("StoryChapter: элемент nodes не объект");
                    ch.Nodes.Add(ReadNode(no));
                }
            }

            ch.Validate();
            return ch;
        }

        private static StoryNode ReadNode(Dictionary<string, object> o)
        {
            string kindStr = JsonReader.Str(o, "kind", "dialogue");
            if (!Enum.TryParse(kindStr, true, out StoryNodeKind kind) || !Enum.IsDefined(typeof(StoryNodeKind), kind))
                throw new FormatException("Узел «" + JsonReader.Str(o, "id") + "»: неизвестный kind «" + kindStr + "»");

            string moodStr = JsonReader.Str(o, "mood", "neutral");
            if (!Enum.TryParse(moodStr, true, out StoryMood mood) || !Enum.IsDefined(typeof(StoryMood), mood))
                mood = StoryMood.Neutral;

            var node = new StoryNode
            {
                Id = JsonReader.Str(o, "id"),
                Kind = kind,
                Title = JsonReader.Str(o, "title"),
                Speaker = JsonReader.Str(o, "speaker"),
                Portrait = JsonReader.Str(o, "portrait"),
                Hero = JsonReader.Str(o, "hero"),
                Mood = mood,
                NextNodeId = JsonReader.Str(o, "nextNodeId"),
                RunLevelId = JsonReader.Str(o, "runLevelId"),
            };

            List<object> lines = JsonReader.Arr(o, "lines");
            if (lines != null)
            {
                for (int i = 0; i < lines.Count; i++)
                {
                    if (lines[i] is Dictionary<string, object> lo)
                    {
                        node.Lines.Add(new StoryLine
                        {
                            Speaker = JsonReader.Str(lo, "speaker", node.Speaker),
                            Portrait = JsonReader.Str(lo, "portrait", node.Portrait),
                            Text = JsonReader.Str(lo, "text"),
                        });
                    }
                    else if (lines[i] is string ls)
                    {
                        node.Lines.Add(new StoryLine { Speaker = node.Speaker, Portrait = node.Portrait, Text = ls });
                    }
                }
            }
            string directText = JsonReader.Str(o, "text");
            if (node.Lines.Count == 0 && !string.IsNullOrEmpty(directText))
            {
                node.Lines.Add(new StoryLine
                {
                    Speaker = node.Speaker,
                    Portrait = node.Portrait,
                    Text = directText,
                });
            }

            Dictionary<string, object> auc = JsonReader.Obj(o, "auction");
            if (auc != null)
            {
                node.Auction = new AuctionSpec
                {
                    LotId = JsonReader.Str(auc, "lotId"),
                    LotTitle = JsonReader.Str(auc, "lotTitle"),
                    LotDescription = JsonReader.Str(auc, "lotDescription"),
                    CoinPrice = Math.Max(0, JsonReader.Int(auc, "coinPrice", 0)),
                    MemoryCost = JsonReader.Str(auc, "memoryCost"),
                    MemoryMadnessCost = Math.Max(0, JsonReader.Int(auc, "memoryMadnessCost", 0)),
                    AllowExpose = JsonReader.Bool(auc, "allowExpose", true),
                };
            }

            ReadEffects(JsonReader.Arr(o, "onEnter"), node.OnEnter);

            List<object> choices = JsonReader.Arr(o, "choices");
            if (choices != null)
            {
                for (int i = 0; i < choices.Count; i++)
                {
                    if (choices[i] is Dictionary<string, object> co)
                        node.Choices.Add(ReadChoice(co, node.Hero));
                }
            }

            return node;
        }

        private static StoryChoice ReadChoice(Dictionary<string, object> o, string defaultHero)
        {
            var c = new StoryChoice
            {
                Id = JsonReader.Str(o, "id"),
                Text = JsonReader.Str(o, "text"),
                Hint = JsonReader.Str(o, "hint"),
                Tag = JsonReader.Str(o, "tag"),
                NextNodeId = JsonReader.Str(o, "nextNodeId"),
            };

            Dictionary<string, object> cond = JsonReader.Obj(o, "conditions");
            if (cond != null)
            {
                string lockBeh = JsonReader.Str(cond, "lockedBehavior", "disable");
                LockedBehavior lb = string.Equals(lockBeh, "hide", StringComparison.OrdinalIgnoreCase)
                    ? LockedBehavior.Hide
                    : LockedBehavior.Disable;
                c.Conditions = new StoryCondition
                {
                    RequiredFlags = ReadStringList(cond, "requiredFlags"),
                    ForbiddenFlags = ReadStringList(cond, "forbiddenFlags"),
                    RequiredClues = ReadStringList(cond, "requiredClues"),
                    RequiredHero = JsonReader.Str(cond, "requiredHero"),
                    MinCoins = JsonReader.OptInt(cond, "minCoins"),
                    MinTestimonyCards = JsonReader.OptInt(cond, "minTestimonyCards"),
                    MinUnity = JsonReader.OptInt(cond, "minUnity"),
                    MaxHeroMadness = JsonReader.OptInt(cond, "maxHeroMadness"),
                    RequireNotCaptured = JsonReader.Bool(cond, "requireNotCaptured", false),
                    RequireAlibiContradiction = OptBool(cond, "requireAlibiContradiction"),
                    MinLastRunBluffs = JsonReader.OptInt(cond, "minLastRunBluffs"),
                    MaxLastRunGuessedPercent = JsonReader.OptInt(cond, "maxLastRunGuessedPercent"),
                    LockedBehavior = lb,
                    LockedReason = JsonReader.Str(cond, "lockedReason"),
                };
            }

            Dictionary<string, object> roll = JsonReader.Obj(o, "roll");
            if (roll != null)
            {
                string skillStr = JsonReader.Str(roll, "skill", "General");
                if (!D20Roll.TryParseSkill(skillStr, out RollSkill skill))
                    throw new FormatException("Выбор «" + c.Id + "»: неизвестный skill «" + skillStr + "»");
                c.Roll = new StoryRollSpec
                {
                    Hero = JsonReader.Str(roll, "hero", string.IsNullOrEmpty(defaultHero) ? "Active" : defaultHero),
                    Skill = skill,
                    UseAlgorithmModifier = JsonReader.Bool(roll, "useAlgorithmModifier", true),
                    BaseModifier = JsonReader.Int(roll, "baseModifier", 0),
                    SupportBonus = JsonReader.Int(roll, "supportBonus", 0),
                    Prompt = JsonReader.Str(roll, "prompt"),
                };
            }

            Dictionary<string, object> outcomes = JsonReader.Obj(o, "outcomes");
            if (outcomes != null)
            {
                ReadOutcomeKey(outcomes, "critFail", D20Band.CritFail, c.Outcomes);
                ReadOutcomeKey(outcomes, "fail", D20Band.Fail, c.Outcomes);
                ReadOutcomeKey(outcomes, "cost", D20Band.SuccessWithCost, c.Outcomes);
                ReadOutcomeKey(outcomes, "success", D20Band.Success, c.Outcomes);
                ReadOutcomeKey(outcomes, "high", D20Band.HighSuccess, c.Outcomes);
                ReadOutcomeKey(outcomes, "crit", D20Band.CritSuccess, c.Outcomes);
            }

            ReadEffects(JsonReader.Arr(o, "effects"), c.Effects);
            return c;
        }

        private static void ReadOutcomeKey(Dictionary<string, object> outcomes, string key, D20Band band, Dictionary<D20Band, StoryRollOutcome> dst)
        {
            Dictionary<string, object> oo = JsonReader.Obj(outcomes, key);
            if (oo == null) return;
            var outcome = new StoryRollOutcome
            {
                Text = JsonReader.Str(oo, "text"),
                NextNodeId = JsonReader.Str(oo, "nextNodeId"),
            };
            ReadEffects(JsonReader.Arr(oo, "effects"), outcome.Effects);
            dst[band] = outcome;
        }

        private static void ReadEffects(List<object> arr, List<StoryEffect> dst)
        {
            if (arr == null) return;
            for (int i = 0; i < arr.Count; i++)
            {
                if (!(arr[i] is Dictionary<string, object> eo)) continue;
                string typeStr = JsonReader.Str(eo, "type");
                if (!Enum.TryParse(typeStr, true, out StoryEffectType et) || !Enum.IsDefined(typeof(StoryEffectType), et))
                    throw new FormatException("Неизвестный тип эффекта StoryEffect: «" + typeStr + "»");
                dst.Add(new StoryEffect
                {
                    Type = et,
                    Hero = JsonReader.Str(eo, "hero"),
                    Id = JsonReader.Str(eo, "id"),
                    Title = JsonReader.Str(eo, "title"),
                    Description = JsonReader.Str(eo, "description"),
                    Claim = JsonReader.Str(eo, "claim"),
                    AlibiTag = JsonReader.Str(eo, "alibiTag"),
                    ContradictsTag = JsonReader.Str(eo, "contradictsTag"),
                    IdA = JsonReader.Str(eo, "idA"),
                    IdB = JsonReader.Str(eo, "idB"),
                    Explanation = JsonReader.Str(eo, "explanation"),
                    LotId = JsonReader.Str(eo, "lotId"),
                    SacrificeMemoryId = JsonReader.Str(eo, "sacrificeMemoryId"),
                    Choice = JsonReader.Str(eo, "choice"),
                    Delta = JsonReader.Int(eo, "delta", 0),
                    CostCoins = JsonReader.Int(eo, "costCoins", 0),
                    MadnessDelta = JsonReader.Int(eo, "madnessDelta", 0),
                    MadnessAfter = JsonReader.Int(eo, "madnessAfter", 65),
                    Stage = JsonReader.Int(eo, "stage", 1),
                    Value = JsonReader.Bool(eo, "value", true),
                    Shared = JsonReader.Bool(eo, "shared", true),
                    Auto = JsonReader.Bool(eo, "auto", false),
                });
            }
        }

        private static List<string> ReadStringList(Dictionary<string, object> o, string key)
        {
            var res = new List<string>();
            List<object> arr = JsonReader.Arr(o, key);
            if (arr == null) return res;
            for (int i = 0; i < arr.Count; i++)
                if (arr[i] is string s && !string.IsNullOrEmpty(s)) res.Add(s);
            return res;
        }

        private static bool? OptBool(Dictionary<string, object> o, string key)
        {
            if (o != null && o.TryGetValue(key, out object v) && v is bool b) return b;
            return null;
        }

        // ------------------------------------------------------------------ JSON Write

        public string ToJson(bool pretty = true)
        {
            var w = new JsonWriter(pretty);
            w.BeginObject()
                .Field("formatVersion", FormatVersion)
                .Field("chapterId", ChapterId ?? string.Empty)
                .Field("chapterNumber", ChapterNumber)
                .Field("title", Title ?? string.Empty)
                .Field("subtitle", Subtitle ?? string.Empty)
                .Field("entryNodeId", EntryNodeId ?? string.Empty)
                .Name("nodes").BeginArray();

            for (int i = 0; i < Nodes.Count; i++)
                WriteNode(w, Nodes[i]);

            w.EndArray().EndObject();
            return w.ToString();
        }

        private static void WriteNode(JsonWriter w, StoryNode n)
        {
            w.BeginObject()
                .Field("id", n.Id ?? string.Empty)
                .Field("kind", n.Kind.ToString().ToLowerInvariant())
                .Field("title", n.Title ?? string.Empty)
                .Field("speaker", n.Speaker ?? string.Empty)
                .Field("portrait", n.Portrait ?? string.Empty)
                .Field("hero", n.Hero ?? string.Empty)
                .Field("mood", n.Mood.ToString().ToLowerInvariant());

            w.Name("lines").BeginArray();
            for (int i = 0; i < n.Lines.Count; i++)
            {
                StoryLine l = n.Lines[i];
                w.BeginObject()
                    .Field("speaker", l.Speaker ?? string.Empty)
                    .Field("portrait", l.Portrait ?? string.Empty)
                    .Field("text", l.Text ?? string.Empty)
                    .EndObject();
            }
            w.EndArray();

            if (n.Auction != null)
            {
                w.Name("auction").BeginObject()
                    .Field("lotId", n.Auction.LotId ?? string.Empty)
                    .Field("lotTitle", n.Auction.LotTitle ?? string.Empty)
                    .Field("lotDescription", n.Auction.LotDescription ?? string.Empty)
                    .Field("coinPrice", n.Auction.CoinPrice)
                    .Field("memoryCost", n.Auction.MemoryCost ?? string.Empty)
                    .Field("memoryMadnessCost", n.Auction.MemoryMadnessCost)
                    .Field("allowExpose", n.Auction.AllowExpose)
                    .EndObject();
            }

            if (n.OnEnter != null && n.OnEnter.Count > 0)
            {
                w.Name("onEnter");
                WriteEffects(w, n.OnEnter);
            }

            w.Name("choices").BeginArray();
            for (int i = 0; i < n.Choices.Count; i++)
                WriteChoice(w, n.Choices[i]);
            w.EndArray();

            if (!string.IsNullOrEmpty(n.NextNodeId)) w.Field("nextNodeId", n.NextNodeId);
            if (!string.IsNullOrEmpty(n.RunLevelId)) w.Field("runLevelId", n.RunLevelId);
            w.EndObject();
        }

        private static void WriteChoice(JsonWriter w, StoryChoice c)
        {
            w.BeginObject()
                .Field("id", c.Id ?? string.Empty)
                .Field("text", c.Text ?? string.Empty);
            if (!string.IsNullOrEmpty(c.Hint)) w.Field("hint", c.Hint);
            if (!string.IsNullOrEmpty(c.Tag)) w.Field("tag", c.Tag);

            if (c.Conditions != null)
            {
                StoryCondition cd = c.Conditions;
                w.Name("conditions").BeginObject();
                WriteStrArrayIfAny(w, "requiredFlags", cd.RequiredFlags);
                WriteStrArrayIfAny(w, "forbiddenFlags", cd.ForbiddenFlags);
                WriteStrArrayIfAny(w, "requiredClues", cd.RequiredClues);
                if (!string.IsNullOrEmpty(cd.RequiredHero)) w.Field("requiredHero", cd.RequiredHero);
                if (cd.MinCoins.HasValue) w.Field("minCoins", cd.MinCoins.Value);
                if (cd.MinTestimonyCards.HasValue) w.Field("minTestimonyCards", cd.MinTestimonyCards.Value);
                if (cd.MinUnity.HasValue) w.Field("minUnity", cd.MinUnity.Value);
                if (cd.MaxHeroMadness.HasValue) w.Field("maxHeroMadness", cd.MaxHeroMadness.Value);
                if (cd.RequireNotCaptured) w.Field("requireNotCaptured", true);
                if (cd.RequireAlibiContradiction.HasValue) w.Field("requireAlibiContradiction", cd.RequireAlibiContradiction.Value);
                if (cd.MinLastRunBluffs.HasValue) w.Field("minLastRunBluffs", cd.MinLastRunBluffs.Value);
                if (cd.MaxLastRunGuessedPercent.HasValue) w.Field("maxLastRunGuessedPercent", cd.MaxLastRunGuessedPercent.Value);
                w.Field("lockedBehavior", cd.LockedBehavior == LockedBehavior.Hide ? "hide" : "disable");
                if (!string.IsNullOrEmpty(cd.LockedReason)) w.Field("lockedReason", cd.LockedReason);
                w.EndObject();
            }

            if (c.Roll != null)
            {
                w.Name("roll").BeginObject()
                    .Field("hero", c.Roll.Hero ?? "Active")
                    .Field("skill", c.Roll.Skill.ToString())
                    .Field("useAlgorithmModifier", c.Roll.UseAlgorithmModifier)
                    .Field("baseModifier", c.Roll.BaseModifier)
                    .Field("supportBonus", c.Roll.SupportBonus);
                if (!string.IsNullOrEmpty(c.Roll.Prompt)) w.Field("prompt", c.Roll.Prompt);
                w.EndObject();
            }

            if (c.Outcomes != null && c.Outcomes.Count > 0)
            {
                w.Name("outcomes").BeginObject();
                D20Band[] order = { D20Band.CritFail, D20Band.Fail, D20Band.SuccessWithCost, D20Band.Success, D20Band.HighSuccess, D20Band.CritSuccess };
                for (int i = 0; i < order.Length; i++)
                {
                    if (!c.Outcomes.TryGetValue(order[i], out StoryRollOutcome oc) || oc == null) continue;
                    w.Name(D20Roll.BandJsonKey(order[i])).BeginObject()
                        .Field("text", oc.Text ?? string.Empty);
                    if (oc.Effects != null && oc.Effects.Count > 0)
                    {
                        w.Name("effects");
                        WriteEffects(w, oc.Effects);
                    }
                    if (!string.IsNullOrEmpty(oc.NextNodeId)) w.Field("nextNodeId", oc.NextNodeId);
                    w.EndObject();
                }
                w.EndObject();
            }

            if (c.Effects != null && c.Effects.Count > 0)
            {
                w.Name("effects");
                WriteEffects(w, c.Effects);
            }
            if (!string.IsNullOrEmpty(c.NextNodeId)) w.Field("nextNodeId", c.NextNodeId);
            w.EndObject();
        }

        private static void WriteEffects(JsonWriter w, List<StoryEffect> effects)
        {
            w.BeginArray();
            for (int i = 0; i < effects.Count; i++)
            {
                StoryEffect e = effects[i];
                string typeKey = char.ToLowerInvariant(e.Type.ToString()[0]) + e.Type.ToString().Substring(1);
                w.BeginObject().Field("type", typeKey);
                if (!string.IsNullOrEmpty(e.Hero)) w.Field("hero", e.Hero);
                if (!string.IsNullOrEmpty(e.Id)) w.Field("id", e.Id);
                if (!string.IsNullOrEmpty(e.Title)) w.Field("title", e.Title);
                if (!string.IsNullOrEmpty(e.Description)) w.Field("description", e.Description);
                if (!string.IsNullOrEmpty(e.Claim)) w.Field("claim", e.Claim);
                if (!string.IsNullOrEmpty(e.AlibiTag)) w.Field("alibiTag", e.AlibiTag);
                if (!string.IsNullOrEmpty(e.ContradictsTag)) w.Field("contradictsTag", e.ContradictsTag);
                if (!string.IsNullOrEmpty(e.IdA)) w.Field("idA", e.IdA);
                if (!string.IsNullOrEmpty(e.IdB)) w.Field("idB", e.IdB);
                if (!string.IsNullOrEmpty(e.Explanation)) w.Field("explanation", e.Explanation);
                if (!string.IsNullOrEmpty(e.LotId)) w.Field("lotId", e.LotId);
                if (!string.IsNullOrEmpty(e.SacrificeMemoryId)) w.Field("sacrificeMemoryId", e.SacrificeMemoryId);
                if (!string.IsNullOrEmpty(e.Choice)) w.Field("choice", e.Choice);
                if (e.Delta != 0) w.Field("delta", e.Delta);
                if (e.CostCoins != 0) w.Field("costCoins", e.CostCoins);
                if (e.MadnessDelta != 0) w.Field("madnessDelta", e.MadnessDelta);
                if (e.Type == StoryEffectType.Liberate) w.Field("madnessAfter", e.MadnessAfter);
                if (e.Type == StoryEffectType.ArcProgress) w.Field("stage", e.Stage);
                if (e.Type == StoryEffectType.Flag) w.Field("value", e.Value);
                if (e.Type == StoryEffectType.AddTestimony) w.Field("shared", e.Shared);
                if (e.Auto) w.Field("auto", true);
                w.EndObject();
            }
            w.EndArray();
        }

        private static void WriteStrArrayIfAny(JsonWriter w, string name, List<string> list)
        {
            if (list == null || list.Count == 0) return;
            w.Name(name).BeginArray();
            for (int i = 0; i < list.Count; i++) w.Value(list[i]);
            w.EndArray();
        }
    }
}
