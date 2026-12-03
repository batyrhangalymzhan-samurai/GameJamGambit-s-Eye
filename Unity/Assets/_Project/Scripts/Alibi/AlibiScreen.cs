using System;
using System.Collections.Generic;
using Horse.Core;
using Horse.Gameplay.Story;
using UnityEngine;
using UnityEngine.UI;

namespace Horse.Gameplay.Alibi
{
    public sealed class AlibiScreen : MonoBehaviour
    {
        public event Action StateChanged;
        public event Action Finished;
        public AlibiDuel Duel { get; private set; }
        Canvas canvas;
        RectTransform frame;
        Text claim, status, feedback;
        readonly List<GameObject> cardButtons = new List<GameObject>();
        StoryState state;
        int current, cardPage;

        public void Open(StoryState state, string claimsJson)
        {
            var parsed = StoryMechanicsJson.ReadClaims(claimsJson);
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            Duel = new AlibiDuel(state, parsed);
            if (canvas == null)
            {
                frame = MechanicsUi.Frame(transform, "AlibiCanvas", out canvas);
                MechanicsUi.Label(frame, "ДУЭЛЬ АЛИБИ", .04f, .89f, .65f, .08f, 27);
                status = MechanicsUi.Label(frame, "", .04f, .81f, .92f, .07f, 19);
                claim = MechanicsUi.Label(frame, "", .04f, .63f, .92f, .17f, 22);
                feedback = MechanicsUi.Label(frame, "", .04f, .07f, .92f, .12f, 18);
                MechanicsUi.Button(frame, "Другое утверждение", .04f, .02f, .43f, .06f, NextClaim);
                MechanicsUi.Button(frame, "Завершить дуэль", .53f, .02f, .43f, .06f, Close);
                MechanicsUi.Button(frame, "Ещё карты →", .72f, .87f, .24f, .08f, () => { cardPage++; Refresh(); });
            }
            canvas.gameObject.SetActive(true);
            current = 0;
            cardPage = 0;
            feedback.text = "Ответьте открытой картой показаний. Три ошибки повышают давление и безумие команды.";
            Refresh();
        }

        public void Answer(string cardId)
        {
            AlibiAnswer answer = Duel.Answer(current, cardId);
            feedback.text = answer switch
            {
                AlibiAnswer.Contradiction => "Противоречие доказано. Алиби Глаза сломано.",
                AlibiAnswer.Pressure => "Третья ошибка: Глаз усиливает давление. Безумие команды растёт.",
                AlibiAnswer.AlreadyAnswered => "Это утверждение уже опровергнуто.",
                AlibiAnswer.UnavailableCard => "Нужна карта, открытая всей команде.",
                _ => "Эта карта не опровергает утверждение. Сопоставьте смысл показания с версией Глаза."
            };
            StateChanged?.Invoke();
            Refresh();
        }

        public void NextClaim() { current = (current + 1) % Duel.Claims.Count; Refresh(); }
        public void Close() { canvas.gameObject.SetActive(false); Finished?.Invoke(); }

        void Refresh()
        {
            claim.text = "Глаз, утверждение " + (current + 1) + "/" + Duel.Claims.Count + ":\n«" + Duel.Claims[current].Text + "»";
            status.text = "Ошибок: " + Duel.Mistakes + " • Безумие команды: " + state.AverageMadness +
                " • " + (state.HasFlag(AlibiDuel.BrokenFlag) ? "Алиби сломано" : "Противоречие ещё не доказано");
            foreach (GameObject button in cardButtons) { button.SetActive(false); Destroy(button); }
            cardButtons.Clear();
            var shared = new List<TestimonyCard>();
            foreach (TestimonyCard card in state.TestimonyCards) if (card.SharedWithParty) shared.Add(card);
            int page = cardPage % Math.Max(1, (shared.Count + 6) / 7);
            for (int i = page * 7; i < Math.Min(shared.Count, (page + 1) * 7); i++)
            {
                TestimonyCard card = shared[i];
                Button button = MechanicsUi.Button(frame, card.Title + " — " + card.Claim, .04f,
                    .56f - (i % 7) * .058f, .92f, .052f, () => Answer(card.Id));
                button.interactable = !Duel.IsAnswered(current);
                cardButtons.Add(button.gameObject);
            }
            if (shared.Count == 0) feedback.text = "Открытых карт нет. Вернитесь к свидетельствам команды; остальные финальные решения остаются доступны.";
        }
    }
}
