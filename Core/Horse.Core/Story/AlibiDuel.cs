using System;
using System.Collections.Generic;

namespace Horse.Core
{
    public sealed class AlibiClaim
    {
        public string Id = "";
        public string Text = "";
        public string AlibiTag = "";
    }

    public enum AlibiAnswer { Contradiction, WrongCard, Pressure, AlreadyAnswered, UnavailableCard }

    /// <summary>3–5 claims answered with shared testimony. Every three mistakes raises pressure.</summary>
    public sealed class AlibiDuel
    {
        public const string BrokenFlag = "AlibiBroken";
        const string AnsweredPrefix = "alibi_answered_";
        const string MistakesPrefix = "alibi_mistakes_bit_";
        readonly StoryState state;
        readonly AlibiClaim[] claims;
        public int Mistakes { get; private set; }
        public int PressureBursts => Mistakes / 3;
        public IReadOnlyList<AlibiClaim> Claims => Array.AsReadOnly(claims);

        public AlibiDuel(StoryState state, IReadOnlyList<AlibiClaim> claims)
        {
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            if (claims == null || claims.Count < 3 || claims.Count > 5) throw new ArgumentException("Need 3–5 claims", nameof(claims));
            this.claims = new AlibiClaim[claims.Count];
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < claims.Count; i++)
            {
                var claim = claims[i];
                if (claim == null || string.IsNullOrWhiteSpace(claim.Id) || string.IsNullOrWhiteSpace(claim.Text) ||
                    string.IsNullOrWhiteSpace(claim.AlibiTag) || !ids.Add(claim.Id))
                    throw new ArgumentException("Invalid or duplicate claim", nameof(claims));
                this.claims[i] = new AlibiClaim { Id = claim.Id, Text = claim.Text, AlibiTag = claim.AlibiTag };
            }
            // Do not grant the flag for an unrelated contradiction elsewhere in the story.
            for (int bit = 0; bit < 31; bit++)
                if (state.HasFlag(MistakesPrefix + bit)) Mistakes |= 1 << bit;
        }

        public bool IsAnswered(int index) => state.HasFlag(AnsweredPrefix + GetClaim(index).Id);

        public AlibiAnswer Answer(int index, string cardId)
        {
            AlibiClaim claim = GetClaim(index);
            if (IsAnswered(index)) return AlibiAnswer.AlreadyAnswered;
            TestimonyCard card = state.GetTestimony(cardId);
            if (card == null || !card.SharedWithParty) return AlibiAnswer.UnavailableCard;
            bool correct = string.Equals(card.ContradictsTag, claim.AlibiTag, StringComparison.Ordinal);
            if (correct)
            {
                state.RecordAlibi(new AlibiRecord { Id = claim.Id, Claim = claim.Text, AlibiTag = claim.AlibiTag });
                // CompareAlibi returns false for an already recorded pair; that is still a correct answer.
                state.CompareAlibi(claim.Id, card.Id, "Показание «" + card.Title + "» опровергает: " + claim.Text);
                state.SetFlag(AnsweredPrefix + claim.Id);
                state.SetFlag(BrokenFlag);
                state.SetFlag(StoryState.AlibiContradictionFlag);
                return AlibiAnswer.Contradiction;
            }
            if (Mistakes < int.MaxValue) Mistakes++;
            for (int bit = 0; bit < 31; bit++) state.SetFlag(MistakesPrefix + bit, (Mistakes & (1 << bit)) != 0);
            if (Mistakes % 3 != 0) return AlibiAnswer.WrongCard;
            foreach (HeroDefinition hero in HeroCatalog.All) AuctionRewards.AddMadness(state, hero.Class, 10);
            state.AddEyeAlert(10);
            return AlibiAnswer.Pressure;
        }

        AlibiClaim GetClaim(int index)
        {
            if (index < 0 || index >= claims.Length) throw new ArgumentOutOfRangeException(nameof(index));
            return claims[index];
        }
    }
}
