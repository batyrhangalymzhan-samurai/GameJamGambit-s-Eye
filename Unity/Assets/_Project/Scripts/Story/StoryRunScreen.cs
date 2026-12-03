using System;
using Horse.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Horse.Gameplay.Story
{
    /// <summary>Small board view over the existing deterministic GameSession. No HorseGame changes.</summary>
    public sealed class StoryRunScreen : MonoBehaviour
    {
        public event Action<RunSummary> Finished;
        Canvas canvas;
        Text status, prediction;
        readonly Text[,] cells = new Text[8, 5];
        readonly Button[] moves = new Button[4];
        GameSession session;
        bool hints;

        public void Open(StoryState state)
        {
            Build();
            canvas.gameObject.SetActive(true);
            hints = AuctionRewards.ConsumeRunHint(state);
            GameParams parameters = GameParams.CreateDefault();
            parameters.MimicOpenPredictions = hints;
            session = new GameSession(unchecked(state.Seed + state.TotalRunsRecorded), parameters: parameters);
            session.OnGameOver += Complete;
            session.Start();
            Refresh();
        }

        void Update()
        {
            if (session == null || !session.IsRunning || !canvas.gameObject.activeSelf) return;
            session.Tick(Time.unscaledDeltaTime);
            Refresh();
            // A finite story expedition; failure also continues the narrative.
            if (session.IsRunning && session.Horse.Row >= 65) session.Quit();
        }

        void Complete(RunSummary summary)
        {
            canvas.gameObject.SetActive(false);
            session.OnGameOver -= Complete;
            Finished?.Invoke(summary);
        }

        void Move(JumpDir dir) { if (session != null && session.IsRunning) session.TryMove(dir); Refresh(); }

        void Refresh()
        {
            if (session == null) return;
            status.text = "ГАЛЕРЕЯ ПРЕДСКАЗАНИЙ • ряд " + session.Horse.Row + "/65 • Энергия " + session.Energy +
                "\nПрыгайте буквой Г на золотые метки. Метки станут монетами для Аукциона.";
            prediction.text = session.OpenPrediction.HasValue ? "Прогноз Глаза: " + Direction(session.OpenPrediction.Value) :
                "Глаз уверен на " + session.MimicConfidencePercent + "%";
            if (hints) prediction.text += " • Карта Клинка открывает прогнозы этого забега";
            for (int r = 0; r < 8; r++)
            for (int c = 0; c < 5; c++)
            {
                int row = session.Horse.Row + r;
                cells[r, c].text = r == 0 && c == session.Horse.Col ? "D20" : session.GetRow(row).HasMark(c) ? "◆" : "·";
                cells[r, c].color = r == 0 && c == session.Horse.Col ? StoryUiStyle.MintAccent : StoryUiStyle.PrimaryAccent;
            }
            for (int i = 0; i < moves.Length; i++)
            {
                bool legal = false;
                foreach (var move in session.GetLegalMoves()) if ((int)move.Dir == i) legal = true;
                moves[i].interactable = legal;
            }
        }

        static string Direction(JumpDir dir) => dir switch
        {
            JumpDir.WideLeft => "←2 ↑1", JumpDir.LongLeft => "←1 ↑2",
            JumpDir.LongRight => "→1 ↑2", _ => "→2 ↑1"
        };

        void Build()
        {
            if (canvas != null) return;
            RectTransform frame = MechanicsUi.Frame(transform, "StoryBoard", out canvas);
            status = MechanicsUi.Label(frame, "", .03f, .85f, .94f, .12f, 20);
            prediction = MechanicsUi.Label(frame, "", .03f, .76f, .94f, .08f, 18);
            for (int r = 0; r < 8; r++)
            for (int c = 0; c < 5; c++)
            {
                Image cell = StoryUiStyle.CreatePanel(frame, "Tile", (c + r) % 2 == 0 ? StoryUiStyle.ButtonBg : StoryUiStyle.CardInnerBg);
                StoryUiStyle.SetAnchors(cell.rectTransform, .25f + c * .10f, .20f + r * .064f, .345f + c * .10f, .26f + r * .064f);
                cells[r, c] = MechanicsUi.Label(cell.transform, "", 0, 0, 1, 1, 22);
                cells[r, c].alignment = TextAnchor.MiddleCenter;
            }
            for (int i = 0; i < 4; i++)
            {
                JumpDir direction = (JumpDir)i;
                moves[i] = MechanicsUi.Button(frame, Direction(direction), .04f + i * .235f, .08f, .215f, .10f, () => Move(direction));
            }
            MechanicsUi.Button(frame, "Вернуться с уликами", .76f, .65f, .21f, .09f, () => session?.Quit());
        }
    }
}
