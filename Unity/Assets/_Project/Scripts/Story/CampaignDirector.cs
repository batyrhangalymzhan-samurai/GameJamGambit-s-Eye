using System;
using System.Collections;
using System.IO;
using Horse.Core;
using Horse.Gameplay.Auction;
using Horse.Gameplay.Alibi;
using Horse.Gameplay.Gambit;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Horse.Gameplay.Story
{
    public sealed class CampaignDirector : MonoBehaviour
    {
        public StoryState State { get; private set; }
        public AuctionBidHistory BidHistory { get; private set; }
        [SerializeField] TextAsset auctionCatalog, alibiCatalog, testimonyCatalog;

        StoryChapter chapter;
        string auctionJson, alibiJson;
        StoryNodeScreen story;
        HeroSelectScreen captain;
        AuctionScreen auction;
        AlibiScreen alibi;
        StoryRunScreen run;
        AlgorithmDossierScreen dossier;
        string savePath;
        string pendingNext;
        Action afterCutscene;
        bool busy, readOnlySave;
        readonly bool[] previouslyCaptured = new bool[HeroCatalog.Count];

        void Start()
        {
            savePath = Path.Combine(Application.persistentDataPath, "gambit-campaign.json");
            State = new StoryState(); BidHistory = new AuctionBidHistory();
            if (File.Exists(savePath))
            {
                try { StoryMechanicsJson.Load(File.ReadAllText(savePath), out var state, out var history); State = state; BidHistory = history; }
                catch (Exception error) { Debug.LogError("Campaign save could not be read: " + error.Message); readOnlySave = true; }
            }
            chapter = StoryCatalogLoader.LoadChapter("campaign_route");
            auctionJson = LoadData("Auction", "chapter_ii_lots", auctionCatalog);
            alibiJson = LoadData("Alibi", "final_claims", alibiCatalog);
            StoryMechanicsJson.BindTrialTestimony(chapter, State, LoadData("Story", "testimony", testimonyCatalog));
            foreach (HeroDefinition hero in HeroCatalog.All) previouslyCaptured[(int)hero.Class] = State.IsCapturedByEye(hero.Class);
            story = gameObject.AddComponent<StoryNodeScreen>();
            captain = gameObject.AddComponent<HeroSelectScreen>();
            auction = gameObject.AddComponent<AuctionScreen>();
            alibi = gameObject.AddComponent<AlibiScreen>();
            run = gameObject.AddComponent<StoryRunScreen>();
            dossier = gameObject.AddComponent<AlgorithmDossierScreen>();
            story.OnNodeEntered += Entered;
            story.OnChoiceResolved += resolution =>
            {
                ApplyWard();
                if (!string.IsNullOrEmpty(resolution.NextNodeId)) State.CurrentNodeId = resolution.NextNodeId;
                Save();
            };
            story.OnEndingReached += ShowEnding;
            auction.StateChanged += Save;
            alibi.StateChanged += Save;
            auction.Closed += _ => Resume();
            alibi.Closed += _ => Resume();
            run.Finished += RunFinished;
            dossier.OnContinueRequested += () => { dossier.Hide(); Resume(); };
            captain.OnCaptainConfirmed += _ => { captain.Hide(); Save(); StartCoroutine(PlayCutscene("Cutscene_Prologue", BeginStory)); };
            GambitCutscene.CutsceneFinished += CutsceneFinished;
            if (State.HasChosenCaptain) BeginStory(); else captain.Show(State);
        }

        void BeginStory() => OpenNode(null);

        void OpenNode(string nodeId)
        {
            foreach (StoryNode node in chapter.Nodes)
                if (State.HasFlag("campaign_entered_" + node.Id)) node.OnEnter.Clear();
            story.OpenChapter(chapter, State, nodeId);
        }

        void Entered(StoryNodeView view)
        {
            ApplyWard();
            State.SetFlag("campaign_entered_" + view.Node.Id);
            Save();
            // Defer until StoryNodeScreen.ShowNode finishes its own rendering.
            if (view.Node.Kind == StoryNodeKind.Auction || view.Node.Kind == StoryNodeKind.Alibi ||
                view.Node.Kind == StoryNodeKind.Run || view.Node.Id == "heart_vision")
                StartCoroutine(OpenMechanic(view));
        }

        IEnumerator OpenMechanic(StoryNodeView view)
        {
            if (busy) yield break;
            busy = true;
            yield return null;
            story.Hide();
            pendingNext = view.Node.NextNodeId;
            if (view.Node.Kind == StoryNodeKind.Auction)
                auction.Open(new AuctionScreenContext(State, BidHistory, auctionJson));
            else if (view.Node.Kind == StoryNodeKind.Alibi)
                alibi.Open(new AlibiScreenContext(State, alibiJson));
            else if (view.Node.Kind == StoryNodeKind.Run)
            { run.Open(State); Save(); }
            else yield return PlayCutscene("Cutscene_Heart", Resume);
        }

        public void RecordRun(RunSummary summary)
        {
            if (summary == null) throw new ArgumentNullException(nameof(summary));
            State.RecordRun(summary);
            State.AddCoins(summary.Hits);
            ApplyWard();
            Save();
        }

        void RunFinished(RunSummary summary)
        {
            RecordRun(summary);
            State.CurrentNodeId = pendingNext;
            Save();
            dossier.Show(summary, State, "Галерея предсказаний");
        }

        void ApplyWard()
        {
            // StoryRunner uses the original StoryState API; reconcile capture once after its effects.
            foreach (HeroDefinition hero in HeroCatalog.All)
            {
                if (!previouslyCaptured[(int)hero.Class] && State.IsCapturedByEye(hero.Class) && State.HasFlag(AuctionRewards.ProtectionFlag))
                {
                    State.LiberateHero(hero.Class, 99);
                    State.SetFlag(AuctionRewards.ProtectionFlag, false);
                }
                previouslyCaptured[(int)hero.Class] = State.IsCapturedByEye(hero.Class);
            }
        }

        void Resume()
        {
            busy = false;
            string next = pendingNext;
            pendingNext = null;
            if (!string.IsNullOrEmpty(next)) State.CurrentNodeId = next;
            Save();
            if (!string.IsNullOrEmpty(next)) OpenNode(next);
        }

        IEnumerator PlayCutscene(string scene, Action completed)
        {
            afterCutscene = completed;
            // The story scene remains active. GambitCutscene suppresses its default expedition jump
            // when its own additive scene is not active, using its existing public event contract.
#if UNITY_EDITOR
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                    "Assets/_Project/Scenes/" + scene + ".unity", new LoadSceneParameters(LoadSceneMode.Additive));
                yield break;
            }
#endif
            yield return SceneManager.LoadSceneAsync(scene, LoadSceneMode.Additive);
        }

        void CutsceneFinished(GambitCutscene.Chapter finished)
        {
            string scene = finished == GambitCutscene.Chapter.Prologue ? "Cutscene_Prologue" : "Cutscene_Heart";
            Action completed = afterCutscene;
            if (completed == null) return;
            afterCutscene = null;
            StartCoroutine(UnloadCutscene(scene, completed));
        }

        IEnumerator UnloadCutscene(string scene, Action completed)
        {
            yield return SceneManager.UnloadSceneAsync(scene);
            completed();
        }

        void ShowEnding(EndingEvaluation ending)
        {
            Save();
            RectTransform frame = MechanicsUi.Frame(transform, "Ending", out Canvas canvas);
            MechanicsUi.Label(frame, ending.TitleRu, .07f, .72f, .86f, .18f, 36);
            MechanicsUi.Label(frame, ending.SummaryRu, .07f, .28f, .86f, .40f, 24);
            MechanicsUi.Button(frame, "Вернуться к выбору", .07f, .10f, .86f, .12f, () =>
            { Destroy(canvas.gameObject); OpenNode("final_choice"); });
        }

        static string LoadData(string folder, string id, TextAsset authored)
        {
            string path = Path.Combine(Application.streamingAssetsPath, folder, id + ".json");
            if (File.Exists(path)) return File.ReadAllText(path);
            TextAsset asset = authored != null ? authored : Resources.Load<TextAsset>(folder + "/" + id);
            if (asset == null) throw new FileNotFoundException(folder + "/" + id);
            return asset.text;
        }

        public void Save()
        {
            if (readOnlySave || State == null || string.IsNullOrEmpty(savePath)) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(savePath));
                string temporary = savePath + ".tmp";
                File.WriteAllText(temporary, StoryMechanicsJson.Save(State, BidHistory));
                if (File.Exists(savePath)) File.Replace(temporary, savePath, null); else File.Move(temporary, savePath);
            }
            catch (Exception error) { Debug.LogError("Campaign save failed: " + error.Message); }
        }

        void OnApplicationPause(bool paused) { if (paused) Save(); }
        void OnApplicationQuit() => Save();
        void OnDestroy() { GambitCutscene.CutsceneFinished -= CutsceneFinished; }
    }
}
