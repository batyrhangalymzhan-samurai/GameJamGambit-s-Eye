using System;
using System.Collections.Generic;

namespace Horse.Core
{
    /// <summary>Подготовленная реплика с подставленными токенами {captain} и портретом.</summary>
    public sealed class ResolvedStoryLine
    {
        public string Speaker;
        public string PortraitId;
        public string Text;
    }

    /// <summary>Выбор игрока с вычисленными условиями и предварительным модификатором D20.</summary>
    public sealed class EvaluatedStoryChoice
    {
        public StoryChoice Choice;
        public bool IsVisible;
        public bool IsEnabled;
        public string LockedReason;
        public bool HasRoll => Choice != null && Choice.Roll != null;
        public HeroClass RollHero;
        public D20RollModifierBreakdown RollPreview;
    }

    /// <summary>Готовый снимок текущего узла для отображения в StoryNodeScreen.</summary>
    public sealed class StoryNodeView
    {
        public StoryChapter Chapter;
        public StoryNode Node;
        public string Title;
        public string DefaultSpeaker;
        public string DefaultPortraitId;
        public HeroClass SpotlightHero;
        public IReadOnlyList<ResolvedStoryLine> Lines;
        public IReadOnlyList<EvaluatedStoryChoice> Choices;
        public AuctionSpec Auction;
        public bool TriggersBoardRun => Node != null && !string.IsNullOrEmpty(Node.RunLevelId);
        public bool IsEndingNode => Node != null && Node.Kind == StoryNodeKind.Ending;
        public EndingEvaluation EndingPreview;
    }

    /// <summary>Результат выбора игрока: выпавший D20, текст исхода, изменения состояния и переход.</summary>
    public sealed class StoryChoiceResolution
    {
        public StoryChoice Choice;
        public D20RollResult Roll;
        public string OutcomeText;
        public string NextNodeId;
        public bool ChapterCompleted;
        public string RequestedRunLevelId;
        public EndingEvaluation ResolvedEnding;
        public bool AlibiContradictionNewlyFound;
    }

    /// <summary>
    /// Чистый детерминированный исполнитель глав Story/*.json поверх StoryState.
    /// Не зависит от UnityEngine: StoryNodeScreen лишь подписывается на события или вызывает EnterNode/Choose.
    /// </summary>
    public sealed class StoryRunner
    {
        private readonly StoryChapter _chapter;
        private readonly StoryState _state;
        private readonly HashSet<string> _enteredNodes = new HashSet<string>(StringComparer.Ordinal);
        private StoryNode _currentNode;

        public StoryChapter Chapter => _chapter;
        public StoryState State => _state;
        public StoryNode CurrentNode => _currentNode;

        public StoryRunner(StoryChapter chapter, StoryState state)
        {
            _chapter = chapter ?? throw new ArgumentNullException(nameof(chapter));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _chapter.Validate();
        }

        /// <summary>Открывает стартовый узел главы (или сохранённый CurrentNodeId, если он принадлежит этой главе).</summary>
        public StoryNodeView StartOrResume()
        {
            string target = (!string.IsNullOrEmpty(_state.CurrentNodeId) &&
                             string.Equals(_state.CurrentChapterId, _chapter.ChapterId, StringComparison.Ordinal) &&
                             _chapter.GetNode(_state.CurrentNodeId) != null)
                ? _state.CurrentNodeId
                : _chapter.EntryNodeId;
            return EnterNode(target);
        }

        /// <summary>Переходит к указанному узлу, применяет onEnter (один раз за сеанс) и возвращает снимок для UI.</summary>
        public StoryNodeView EnterNode(string nodeId)
        {
            StoryNode node = _chapter.GetNode(nodeId);
            if (node == null) throw new ArgumentException("Узел «" + nodeId + "» не найден в главе " + _chapter.ChapterId, nameof(nodeId));

            _currentNode = node;
            _state.CurrentChapterId = _chapter.ChapterId;
            _state.CurrentNodeId = node.Id;

            HeroClass spotlight = ResolveHero(node.Hero, _state.ActiveHero);
            if (!string.IsNullOrEmpty(node.Hero)) _state.ActiveHero = spotlight;

            if (_enteredNodes.Add(node.Id) && node.OnEnter != null)
                ApplyEffects(node.OnEnter, spotlight, null);

            return BuildView(node, spotlight);
        }

        /// <summary>Перестраивает представление текущего узла (например после возврата с забега по доске).</summary>
        public StoryNodeView GetCurrentView()
        {
            if (_currentNode == null) return StartOrResume();
            return BuildView(_currentNode, ResolveHero(_currentNode.Hero, _state.ActiveHero));
        }

        /// <summary>Выполняет выбор игрока, при наличии roll бросает D20 через Pcg32, применяет эффекты и возвращает результат.</summary>
        public StoryChoiceResolution Choose(string choiceId)
        {
            if (_currentNode == null) throw new InvalidOperationException("Глава не запущена: вызовите StartOrResume() или EnterNode()");

            StoryChoice choice = null;
            for (int i = 0; i < _currentNode.Choices.Count; i++)
            {
                if (string.Equals(_currentNode.Choices[i].Id, choiceId, StringComparison.Ordinal))
                {
                    choice = _currentNode.Choices[i];
                    break;
                }
            }
            if (choice == null)
                throw new ArgumentException("Выбор «" + choiceId + "» не найден в узле «" + _currentNode.Id + "»", nameof(choiceId));

            HeroClass nodeHero = ResolveHero(_currentNode.Hero, _state.ActiveHero);
            EvaluatedStoryChoice eval = EvaluateChoice(choice, nodeHero);
            if (!eval.IsVisible || !eval.IsEnabled)
                throw new InvalidOperationException("Выбор «" + choiceId + "» недоступен: " + eval.LockedReason);

            bool hadContradiction = _state.AlibiContradictionFound;
            D20RollResult rollResult = null;
            string outcomeText = string.Empty;
            string nextNode = choice.NextNodeId;

            if (choice.Effects != null && choice.Effects.Count > 0)
                ApplyEffects(choice.Effects, eval.RollHero, null);

            if (choice.Roll != null)
            {
                rollResult = D20Roll.Roll(
                    _state,
                    eval.RollHero,
                    choice.Roll.Skill,
                    choice.Roll.UseAlgorithmModifier,
                    choice.Roll.BaseModifier,
                    choice.Roll.SupportBonus);

                // Пассивка Колдуна «Сделка на грани»: при провале (1–5) получает +2 безумия
                if (eval.RollHero == HeroClass.Warlock &&
                    (rollResult.Band == D20Band.CritFail || rollResult.Band == D20Band.Fail))
                {
                    _state.AddMadness(HeroClass.Warlock, 2);
                }

                StoryRollOutcome outcome = choice.ResolveOutcome(rollResult.Band);
                if (outcome != null)
                {
                    outcomeText = ResolveTokens(outcome.Text);
                    if (outcome.Effects != null && outcome.Effects.Count > 0)
                        ApplyEffects(outcome.Effects, eval.RollHero, rollResult);
                    if (!string.IsNullOrEmpty(outcome.NextNodeId))
                        nextNode = outcome.NextNodeId;
                }
            }

            bool newlyFoundContradiction = !hadContradiction && _state.AlibiContradictionFound;

            string runLevel = string.Empty;
            EndingEvaluation ending = null;
            bool completed = string.IsNullOrEmpty(nextNode);

            if (!completed)
            {
                StoryNode target = _chapter.GetNode(nextNode);
                if (target != null && !string.IsNullOrEmpty(target.RunLevelId))
                    runLevel = target.RunLevelId;
            }
            if (_currentNode.Kind == StoryNodeKind.Ending || (!completed && _chapter.GetNode(nextNode)?.Kind == StoryNodeKind.Ending))
                ending = EndingResolver.Resolve(_state);

            return new StoryChoiceResolution
            {
                Choice = choice,
                Roll = rollResult,
                OutcomeText = outcomeText,
                NextNodeId = nextNode ?? string.Empty,
                ChapterCompleted = completed,
                RequestedRunLevelId = runLevel,
                ResolvedEnding = ending,
                AlibiContradictionNewlyFound = newlyFoundContradiction,
            };
        }

        /// <summary>Линейное продолжение узла без выборов (кнопка «Продолжить»).</summary>
        public StoryChoiceResolution ContinueLinear()
        {
            if (_currentNode == null) throw new InvalidOperationException("Глава не запущена");
            string next = _currentNode.NextNodeId ?? string.Empty;
            bool done = string.IsNullOrEmpty(next);
            return new StoryChoiceResolution
            {
                Choice = null,
                Roll = null,
                OutcomeText = string.Empty,
                NextNodeId = next,
                ChapterCompleted = done,
                RequestedRunLevelId = _currentNode.RunLevelId ?? string.Empty,
                ResolvedEnding = _currentNode.Kind == StoryNodeKind.Ending ? EndingResolver.Resolve(_state) : null,
            };
        }

        // ------------------------------------------------------------------ Построение View и условий

        private StoryNodeView BuildView(StoryNode node, HeroClass spotlight)
        {
            var lines = new List<ResolvedStoryLine>(node.Lines.Count);
            for (int i = 0; i < node.Lines.Count; i++)
            {
                StoryLine raw = node.Lines[i];
                lines.Add(new ResolvedStoryLine
                {
                    Speaker = ResolveTokens(string.IsNullOrEmpty(raw.Speaker) ? node.Speaker : raw.Speaker),
                    PortraitId = ResolvePortrait(string.IsNullOrEmpty(raw.Portrait) ? node.Portrait : raw.Portrait),
                    Text = ResolveTokens(raw.Text),
                });
            }

            var choices = new List<EvaluatedStoryChoice>(node.Choices.Count);
            for (int i = 0; i < node.Choices.Count; i++)
            {
                EvaluatedStoryChoice ev = EvaluateChoice(node.Choices[i], spotlight);
                if (ev.IsVisible) choices.Add(ev);
            }

            return new StoryNodeView
            {
                Chapter = _chapter,
                Node = node,
                Title = ResolveTokens(node.Title),
                DefaultSpeaker = ResolveTokens(node.Speaker),
                DefaultPortraitId = ResolvePortrait(node.Portrait),
                SpotlightHero = spotlight,
                Lines = lines,
                Choices = choices,
                Auction = node.Auction,
                EndingPreview = node.Kind == StoryNodeKind.Ending ? EndingResolver.Resolve(_state) : null,
            };
        }

        private EvaluatedStoryChoice EvaluateChoice(StoryChoice choice, HeroClass nodeHero)
        {
            HeroClass rollHero = choice.Roll != null
                ? ResolveHero(choice.Roll.Hero, nodeHero)
                : nodeHero;

            bool ok = true;
            string reason = string.Empty;
            StoryCondition cd = choice.Conditions;
            if (cd != null)
            {
                ok = CheckCondition(cd, rollHero, out reason);
                if (!ok && !string.IsNullOrEmpty(cd.LockedReason)) reason = cd.LockedReason;
            }

            bool visible = ok || cd == null || cd.LockedBehavior != LockedBehavior.Hide;
            D20RollModifierBreakdown preview = choice.Roll != null
                ? D20Roll.ComputeModifiers(_state, rollHero, choice.Roll.Skill, choice.Roll.UseAlgorithmModifier, choice.Roll.BaseModifier, choice.Roll.SupportBonus)
                : null;

            return new EvaluatedStoryChoice
            {
                Choice = choice,
                IsVisible = visible,
                IsEnabled = ok,
                LockedReason = ok ? string.Empty : reason,
                RollHero = rollHero,
                RollPreview = preview,
            };
        }

        private bool CheckCondition(StoryCondition cd, HeroClass hero, out string reason)
        {
            for (int i = 0; i < cd.RequiredFlags.Count; i++)
            {
                if (!_state.HasFlag(cd.RequiredFlags[i]))
                {
                    reason = "Требуется событие: " + cd.RequiredFlags[i];
                    return false;
                }
            }
            for (int i = 0; i < cd.ForbiddenFlags.Count; i++)
            {
                if (_state.HasFlag(cd.ForbiddenFlags[i]))
                {
                    reason = "Путь уже закрыт";
                    return false;
                }
            }
            for (int i = 0; i < cd.RequiredClues.Count; i++)
            {
                if (!_state.HasClue(cd.RequiredClues[i]))
                {
                    reason = "Не найдена нужная улика";
                    return false;
                }
            }
            if (!string.IsNullOrEmpty(cd.RequiredHero))
            {
                HeroClass want = ResolveHero(cd.RequiredHero, _state.Captain);
                if (_state.Captain != want && _state.ActiveHero != want)
                {
                    reason = "Доступно классу: " + HeroCatalog.NameRu(want);
                    return false;
                }
            }
            if (cd.MinCoins.HasValue && _state.Coins < cd.MinCoins.Value)
            {
                reason = "Нужно монет: " + cd.MinCoins.Value;
                return false;
            }
            if (cd.MinTestimonyCards.HasValue && _state.SharedTestimonyCount < cd.MinTestimonyCards.Value)
            {
                reason = "Нужно карт Свидетеля: " + cd.MinTestimonyCards.Value;
                return false;
            }
            if (cd.MinUnity.HasValue && _state.TeamUnity < cd.MinUnity.Value)
            {
                reason = "Нужна сплочённость ≥ " + cd.MinUnity.Value;
                return false;
            }
            if (cd.MaxHeroMadness.HasValue && _state.GetMadness(hero) > cd.MaxHeroMadness.Value)
            {
                reason = "Слишком высокое безумие героя";
                return false;
            }
            if (cd.RequireNotCaptured && _state.IsCapturedByEye(hero))
            {
                reason = HeroCatalog.NameRu(hero) + " сейчас под контролем Глаза";
                return false;
            }
            if (cd.RequireAlibiContradiction.HasValue && _state.AlibiContradictionFound != cd.RequireAlibiContradiction.Value)
            {
                reason = cd.RequireAlibiContradiction.Value ? "Нужно найти противоречие в Алиби" : "Противоречие уже найдено";
                return false;
            }
            if (cd.MinLastRunBluffs.HasValue && (!_state.LastRun.HasRun || _state.LastRun.BluffCount < cd.MinLastRunBluffs.Value))
            {
                reason = "Нужно блефов против Алгоритма: " + cd.MinLastRunBluffs.Value;
                return false;
            }
            if (cd.MaxLastRunGuessedPercent.HasValue && _state.LastRun.HasRun && _state.LastRun.GuessedPercent > cd.MaxLastRunGuessedPercent.Value)
            {
                reason = "Глаз слишком точно предсказал последний забег";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        // ------------------------------------------------------------------ Применение эффектов

        private void ApplyEffects(List<StoryEffect> effects, HeroClass contextHero, D20RollResult roll)
        {
            for (int i = 0; i < effects.Count; i++)
            {
                StoryEffect e = effects[i];
                switch (e.Type)
                {
                    case StoryEffectType.Madness:
                        ApplyMadnessEffect(e, contextHero, roll);
                        break;
                    case StoryEffectType.Liberate:
                        _state.LiberateHero(ResolveHero(e.Hero, contextHero), e.MadnessAfter);
                        break;
                    case StoryEffectType.AddClue:
                        if (!string.IsNullOrEmpty(e.Id))
                        {
                            _state.AddClue(new StoryClue
                            {
                                Id = e.Id,
                                Title = string.IsNullOrEmpty(e.Title) ? e.Id : e.Title,
                                Description = e.Description ?? string.Empty,
                                AlibiTag = e.AlibiTag ?? string.Empty,
                                ContradictsTag = e.ContradictsTag ?? string.Empty,
                                ChapterId = _chapter.ChapterId,
                            });
                        }
                        break;
                    case StoryEffectType.RemoveClue:
                        if (!string.IsNullOrEmpty(e.Id)) _state.RemoveClue(e.Id);
                        break;
                    case StoryEffectType.AddTestimony:
                        if (!string.IsNullOrEmpty(e.Id))
                        {
                            _state.AddTestimony(new TestimonyCard
                            {
                                Id = e.Id,
                                Hero = ResolveHero(e.Hero, contextHero),
                                Title = string.IsNullOrEmpty(e.Title) ? e.Id : e.Title,
                                Claim = e.Claim ?? string.Empty,
                                AlibiTag = e.AlibiTag ?? string.Empty,
                                ContradictsTag = e.ContradictsTag ?? string.Empty,
                                SharedWithParty = e.Shared,
                            });
                        }
                        break;
                    case StoryEffectType.ShareTestimony:
                        if (!string.IsNullOrEmpty(e.Id)) _state.ShareTestimony(e.Id);
                        break;
                    case StoryEffectType.RecordAlibi:
                        if (!string.IsNullOrEmpty(e.Id))
                        {
                            _state.RecordAlibi(new AlibiRecord
                            {
                                Id = e.Id,
                                Claim = e.Claim ?? string.Empty,
                                AlibiTag = e.AlibiTag ?? string.Empty,
                            });
                        }
                        break;
                    case StoryEffectType.CheckAlibi:
                        if (e.Auto)
                            _state.AutoDetectAlibiContradictions();
                        else if (!string.IsNullOrEmpty(e.IdA) && !string.IsNullOrEmpty(e.IdB))
                            _state.CompareAlibi(e.IdA, e.IdB, e.Explanation);
                        break;
                    case StoryEffectType.Flag:
                        if (!string.IsNullOrEmpty(e.Id)) _state.SetFlag(e.Id, e.Value);
                        break;
                    case StoryEffectType.Coins:
                        _state.AddCoins(e.Delta);
                        break;
                    case StoryEffectType.WinLot:
                        if (!string.IsNullOrEmpty(e.LotId))
                        {
                            _state.WinAuctionLot(
                                e.LotId,
                                string.IsNullOrEmpty(e.Title) ? e.LotId : e.Title,
                                Math.Max(0, e.CostCoins),
                                e.SacrificeMemoryId,
                                e.MadnessDelta,
                                ResolveHero(e.Hero, contextHero));
                        }
                        break;
                    case StoryEffectType.Unity:
                        _state.AddUnity(e.Delta);
                        break;
                    case StoryEffectType.EyeAlert:
                        _state.AddEyeAlert(e.Delta);
                        break;
                    case StoryEffectType.ArcProgress:
                        _state.SetArcStage(ResolveHero(e.Hero, contextHero), e.Stage);
                        break;
                    case StoryEffectType.EndingChoice:
                        if (Enum.TryParse(e.Choice, true, out EndingChoice ec) && Enum.IsDefined(typeof(EndingChoice), ec))
                            _state.PlayerEndingChoice = ec;
                        break;
                }
            }
        }

        private void ApplyMadnessEffect(StoryEffect e, HeroClass contextHero, D20RollResult roll)
        {
            int delta = e.Delta;
            // Пассивка Друида «Память корней»: при «Успехе с ценой» (6–10) снижает рост безумия на 3
            if (delta > 0 && roll != null && roll.Band == D20Band.SuccessWithCost &&
                (roll.Hero == HeroClass.Druid || _state.Captain == HeroClass.Druid))
            {
                delta = Math.Max(0, delta - 3);
            }

            if (string.Equals(e.Hero, "All", StringComparison.OrdinalIgnoreCase))
            {
                for (int h = 0; h < HeroCatalog.Count; h++)
                    _state.AddMadness((HeroClass)h, delta);
                return;
            }
            _state.AddMadness(ResolveHero(e.Hero, contextHero), delta);
        }

        private HeroClass ResolveHero(string spec, HeroClass fallback)
        {
            if (string.IsNullOrWhiteSpace(spec)) return fallback;
            string s = spec.Trim();
            if (string.Equals(s, "Captain", StringComparison.OrdinalIgnoreCase)) return _state.Captain;
            if (string.Equals(s, "Active", StringComparison.OrdinalIgnoreCase)) return _state.ActiveHero;
            return HeroCatalog.TryParse(s, out HeroClass parsed) ? parsed : fallback;
        }

        private string ResolvePortrait(string portrait)
        {
            if (string.IsNullOrWhiteSpace(portrait)) return HeroCatalog.PortraitId(_state.ActiveHero);
            string p = portrait.Trim();
            if (string.Equals(p, "Captain", StringComparison.OrdinalIgnoreCase)) return HeroCatalog.PortraitId(_state.Captain);
            if (string.Equals(p, "Active", StringComparison.OrdinalIgnoreCase)) return HeroCatalog.PortraitId(_state.ActiveHero);
            return p;
        }

        private string ResolveTokens(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            if (text.IndexOf("{captain}", StringComparison.OrdinalIgnoreCase) >= 0)
                text = text.Replace("{captain}", HeroCatalog.NameRu(_state.Captain))
                           .Replace("{Captain}", HeroCatalog.NameRu(_state.Captain));
            return text;
        }
    }
}
