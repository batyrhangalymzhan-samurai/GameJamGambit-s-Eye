using System;
using System.Collections.Generic;

namespace Horse.Core
{
    /// <summary>Additive v1 contracts for role 5. Existing Story/*.json schema stays unchanged.</summary>
    public static class StoryMechanicsJson
    {
        public static List<AuctionLot> ReadLots(string json)
        {
            var root = Root(json);
            var entries = JsonReader.Arr(root, "lots");
            if (entries == null || entries.Count != 3) throw new FormatException("Auction requires exactly three lots");
            var result = new List<AuctionLot>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (object entry in entries)
            {
                var obj = entry as Dictionary<string, object> ?? throw new FormatException("Invalid lot");
                string id = Required(obj, "id");
                if (!ids.Add(id)) throw new FormatException("Duplicate lot id: " + id);
                if (!Enum.TryParse(JsonReader.Str(obj, "reward"), false, out AuctionReward reward) ||
                    !Enum.IsDefined(typeof(AuctionReward), reward)) throw new FormatException("Invalid reward");
                var lot = new AuctionLot { Id = id, Title = Required(obj, "title"), Description = JsonReader.Str(obj, "description"),
                    MinimumBid = JsonReader.Int(obj, "minimumBid", 1), Reward = reward };
                if (lot.MinimumBid < 1 || lot.MinimumBid == int.MaxValue) throw new FormatException("Invalid minimumBid");
                if (reward == AuctionReward.Testimony)
                {
                    var card = JsonReader.Obj(obj, "card") ?? throw new FormatException("Missing testimony card");
                    if (!HeroCatalog.TryParse(Required(card, "hero"), out HeroClass hero)) throw new FormatException("Invalid hero");
                    lot.Card = new TestimonyCard { Id = Required(card, "id"), Hero = hero, Title = Required(card, "title"),
                        Claim = Required(card, "claim"), AlibiTag = JsonReader.Str(card, "alibiTag"),
                        ContradictsTag = Required(card, "contradictsTag"), SharedWithParty = true };
                }
                result.Add(lot);
            }
            return result;
        }

        public static List<AlibiClaim> ReadClaims(string json)
        {
            var root = Root(json);
            var entries = JsonReader.Arr(root, "claims");
            if (entries == null || entries.Count < 3 || entries.Count > 5) throw new FormatException("Need 3–5 alibi claims");
            var result = new List<AlibiClaim>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (object entry in entries)
            {
                var obj = entry as Dictionary<string, object> ?? throw new FormatException("Invalid claim");
                string id = Required(obj, "id");
                if (!ids.Add(id)) throw new FormatException("Duplicate claim id: " + id);
                result.Add(new AlibiClaim { Id = id, Text = Required(obj, "text"), AlibiTag = Required(obj, "alibiTag") });
            }
            return result;
        }

        public static string Save(StoryState state, AuctionBidHistory history)
        {
            if (state == null || history == null) throw new ArgumentNullException();
            var writer = new JsonWriter(false);
            writer.BeginObject().Name("formatVersion").Value(1).Name("story").Value(state.ToJson(false)).Name("bids").BeginArray();
            foreach (int bid in history.Bids) writer.Value(bid);
            return writer.EndArray().EndObject().ToString();
        }

        public static void Load(string json, out StoryState state, out AuctionBidHistory history)
        {
            var root = Root(json);
            var loaded = new AuctionBidHistory();
            var bids = JsonReader.Arr(root, "bids") ?? throw new FormatException("Missing bid history");
            if (bids.Count > AuctionBidHistory.Capacity) throw new FormatException("Bid history too large");
            foreach (object bid in bids)
            {
                if (!(bid is long value) || value < 1 || value >= int.MaxValue) throw new FormatException("Invalid saved bid");
                loaded.Observe((int)value);
            }
            state = StoryState.FromJson(Required(root, "story"));
            history = loaded;
        }

        static Dictionary<string, object> Root(string json)
        {
            var root = JsonReader.Parse(json) as Dictionary<string, object> ?? throw new FormatException("Expected JSON object");
            if (JsonReader.Int(root, "formatVersion", 1) != 1) throw new FormatException("Unsupported mechanics formatVersion");
            return root;
        }
        static string Required(Dictionary<string, object> obj, string key)
        {
            string value = JsonReader.Str(obj, key);
            if (string.IsNullOrWhiteSpace(value)) throw new FormatException("Missing " + key);
            return value;
        }
    }
}
