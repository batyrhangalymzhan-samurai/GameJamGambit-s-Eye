using System;
using System.Collections.Generic;

namespace Horse.Core
{
    public enum AuctionReward { RunHint, CaptureProtection, Testimony }

    public sealed class AuctionLot
    {
        public string Id = "";
        public string Title = "";
        public string Description = "";
        public int MinimumBid = 1;
        public AuctionReward Reward;
        public TestimonyCard Card;
    }

    public readonly struct BidPrediction
    {
        public readonly int Amount, ConfidencePercent, Samples;
        public BidPrediction(int amount, int confidence, int samples)
        { Amount = amount; ConfidencePercent = confidence; Samples = samples; }
    }

    /// <summary>Frequency/bigram predictor. Predict is read-only; observe only after a valid bid.</summary>
    public sealed class AuctionBidHistory
    {
        public const int Capacity = 128;
        readonly List<int> bids = new List<int>();
        public IReadOnlyList<int> Bids => bids.AsReadOnly();

        public void Observe(int amount)
        {
            if (amount < 1 || amount == int.MaxValue) throw new ArgumentOutOfRangeException(nameof(amount));
            if (bids.Count == Capacity) bids.RemoveAt(0);
            bids.Add(amount);
        }

        public BidPrediction Predict(int minimum, int maximum)
        {
            if (minimum < 1 || maximum < minimum) throw new ArgumentOutOfRangeException(nameof(maximum));
            var counts = new SortedDictionary<int, int>();
            if (bids.Count > 1)
                for (int i = 1; i < bids.Count; i++)
                    if (bids[i - 1] == bids[bids.Count - 1]) Count(counts, bids[i], minimum, maximum);
            // Two matching contexts before trusting a bigram; otherwise back off to frequencies.
            int samples = Sum(counts);
            if (samples < 2)
            {
                counts.Clear();
                foreach (int bid in bids) Count(counts, bid, minimum, maximum);
                samples = Sum(counts);
            }
            int best = minimum, highest = 0;
            foreach (var pair in counts)
                if (pair.Value > highest) { best = pair.Key; highest = pair.Value; }
            return new BidPrediction(best, samples == 0 ? 0 : highest * 100 / samples, samples);
        }

        static void Count(SortedDictionary<int, int> counts, int bid, int min, int max)
        {
            if (bid < min || bid > max) return;
            counts.TryGetValue(bid, out int count);
            counts[bid] = count + 1;
        }
        static int Sum(SortedDictionary<int, int> counts)
        { int sum = 0; foreach (int count in counts.Values) sum += count; return sum; }
    }

    public sealed class AuctionBidResult
    {
        public bool Won;
        public int PlayerBid, EyeBid;
        public BidPrediction Prediction;
    }

    /// <summary>One sealed bid per lot; the Eye's prediction is committed before player input.</summary>
    public sealed class AuctionRound
    {
        readonly StoryState state;
        readonly AuctionBidHistory history;
        readonly string id, title, description;
        readonly int minimum, maximum;
        readonly AuctionReward reward;
        readonly TestimonyCard card;
        public BidPrediction Prediction { get; }
        public bool IsResolved { get; private set; }
        public const string ClosedPrefix = "auction_closed_";

        public AuctionRound(StoryState state, AuctionBidHistory history, AuctionLot lot)
        {
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            this.history = history ?? throw new ArgumentNullException(nameof(history));
            if (lot == null || string.IsNullOrWhiteSpace(lot.Id) || lot.MinimumBid < 1 || lot.MinimumBid == int.MaxValue)
                throw new ArgumentException("Invalid auction lot", nameof(lot));
            if (!Enum.IsDefined(typeof(AuctionReward), lot.Reward) ||
                (lot.Reward == AuctionReward.Testimony && (lot.Card == null || string.IsNullOrWhiteSpace(lot.Card.Id) ||
                 !Enum.IsDefined(typeof(HeroClass), lot.Card.Hero))))
                throw new ArgumentException("Invalid auction reward", nameof(lot));
            id = lot.Id; title = lot.Title; description = lot.Description;
            minimum = lot.MinimumBid; maximum = Math.Min(state.Coins, int.MaxValue - 1);
            reward = lot.Reward; card = lot.Card?.Clone();
            IsResolved = state.HasFlag(ClosedPrefix + id) || state.HasWonLot(id);
            Prediction = maximum >= minimum ? history.Predict(minimum, maximum) : new BidPrediction(minimum, 0, 0);
        }

        public AuctionBidResult Bid(int amount)
        {
            if (IsResolved) throw new InvalidOperationException("Lot already resolved");
            if (amount < minimum || amount > maximum || amount > state.Coins)
                throw new ArgumentOutOfRangeException(nameof(amount), "Bid must be affordable and meet the minimum");
            bool won = amount != Prediction.Amount;
            // Losing bids cost no coins. No reward, history, or closure changes on invalid input.
            if (won && !state.WinAuctionLot(id, title, amount)) throw new InvalidOperationException("Insufficient coins");
            if (won)
            {
                switch (reward)
                {
                    case AuctionReward.RunHint:
                        state.SetFlag(AuctionRewards.RunHintFlag);
                        state.AddClue(new StoryClue { Id = id + "_route", Title = title, Description = description });
                        break;
                    case AuctionReward.CaptureProtection: state.SetFlag(AuctionRewards.ProtectionFlag); break;
                    case AuctionReward.Testimony: state.AddTestimony(card); break;
                }
            }
            history.Observe(amount);
            Close();
            return new AuctionBidResult { Won = won, PlayerBid = amount,
                EyeBid = won ? 0 : amount + 1, Prediction = Prediction };
        }

        public void Pass()
        {
            if (IsResolved) return;
            Close();
        }
        void Close() { state.SetFlag(ClosedPrefix + id); IsResolved = true; }
    }

    public static class AuctionRewards
    {
        public const string RunHintFlag = "auction_next_run_hint";
        public const string ProtectionFlag = "auction_capture_protection";

        public static bool ConsumeRunHint(StoryState state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            bool result = state.HasFlag(RunHintFlag);
            state.SetFlag(RunHintFlag, false);
            return result;
        }

        /// <summary>Applies class passives, then spends one ward when it prevents a new capture.</summary>
        public static int AddMadness(StoryState state, HeroClass hero, int delta)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            bool wasCaptured = state.IsCapturedByEye(hero);
            int result = state.AddMadness(hero, delta);
            if (!wasCaptured && state.IsCapturedByEye(hero) && state.HasFlag(ProtectionFlag))
            {
                state.SetFlag(ProtectionFlag, false);
                state.LiberateHero(hero, 99);
                result = 99;
            }
            return result;
        }
    }
}
