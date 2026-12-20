using System;
using System.Collections.Generic;

namespace Game.Gameplay
{
    public enum OfferKind
    {
        Tool,
        Bag,
        Gear
    }

    public enum OfferState
    {
        Available,
        NotEnoughMoney,
        Locked,
        Maxed
    }

    public enum PurchaseResult
    {
        Success,
        NotEnoughMoney,
        Locked,
        Maxed,
        Unknown
    }

    public sealed class UpgradeOffer
    {
        public string id;
        public OfferKind kind;
        public string name;
        public int tier;
        public string label;
        public string detail;
        public int price;
        public OfferState state;
        public string reason = "";
        public string[] changes = new string[0];
        public string[] unlocks = new string[0];
        public int maxTier;
        public string section = "";
    }

    public sealed class Progression
    {
        public const string BagOfferId = "bag";
        public const string ToolOfferPrefix = "tool:";
        public const string GearOfferPrefix = "gear:";
        readonly List<string> gearIds = new List<string>();
        readonly Dictionary<string, int> gearOwned = new Dictionary<string, int>();
        public event Action GearChanged;
        public IReadOnlyList<string> GearIds => gearIds;

        readonly BalanceData data;
        readonly Bag bag;
        readonly List<string> families = new List<string>();
        readonly Dictionary<string, int> owned = new Dictionary<string, int>();

        public event Action MoneyChanged;
        public event Action ToolChanged;
        public event Action OffersChanged;

        public int Money { get; private set; }
        public int Earned { get; private set; }
        public Func<string, string> AreaLock;
        public float Change => 0f;
        public int BagTier { get; private set; }
        public IReadOnlyList<string> Families => families;

        public Progression(BalanceData data, Bag bag)
        {
            this.data = data;
            this.bag = bag;
            foreach (var tool in data.tools)
            {
                if (!families.Contains(tool.family))
                {
                    families.Add(tool.family);
                    owned[tool.family] = 0;
                }
            }
            foreach (var tool in data.tools)
            {
                if (tool.tier == 1 && tool.price == 0 && string.IsNullOrEmpty(tool.requiresFamily))
                {
                    owned[tool.family] = 1;
                }
            }
            BagTier = int.MaxValue;
            foreach (var def in data.bags)
            {
                if (def.tier < BagTier) BagTier = def.tier;
            }
            if (BagTier == int.MaxValue) BagTier = 0;
            ApplyBag();
        }

        public int OwnedTier(string family)
        {
            return owned.TryGetValue(family, out var tier) ? tier : 0;
        }

        public ToolDef FindTool(string family, int tier)
        {
            foreach (var tool in data.tools)
            {
                if (tool.family == family && tool.tier == tier) return tool;
            }
            return null;
        }

        public BagDef FindBag(int tier)
        {
            foreach (var def in data.bags)
            {
                if (def.tier == tier) return def;
            }
            return null;
        }

        public int MaxTier(string family)
        {
            int max = 0;
            foreach (var tool in data.tools)
            {
                if (tool.family == family && tool.tier > max) max = tool.tier;
            }
            return max;
        }

        public string FamilyName(string family)
        {
            foreach (var tool in data.tools)
            {
                if (tool.family == family) return tool.name;
            }
            return family;
        }

        public ToolDef CurrentTool
        {
            get
            {
                for (int i = families.Count - 1; i >= 0; i--)
                {
                    int tier = OwnedTier(families[i]);
                    if (tier > 0) return FindTool(families[i], tier);
                }
                return null;
            }
        }

        public void AddMoney(int amount)
        {
            if (amount == 0) return;
            Money += amount;
            MoneyChanged?.Invoke();
            OffersChanged?.Invoke();
        }

        public int Sell(Bag target)
        {
            int earned = target.SellAll();
            Earned += earned;
            AddMoney(earned);
            return earned;
        }

        public List<UpgradeOffer> GetOffers()
        {
            var offers = new List<UpgradeOffer>();
            foreach (var family in families)
            {
                offers.Add(ToolOffer(family));
            }
            if (data.bags.Length > 0) offers.Add(BagOffer());
            foreach (var id in GearList()) offers.Add(GearOffer(id));
            return offers;
        }

        public UpgradeOffer FindOffer(string id)
        {
            foreach (var offer in GetOffers())
            {
                if (offer.id == id) return offer;
            }
            return null;
        }

        public PurchaseResult TryPurchase(string id)
        {
            var offer = FindOffer(id);
            if (offer == null) return PurchaseResult.Unknown;
            switch (offer.state)
            {
                case OfferState.Maxed: return PurchaseResult.Maxed;
                case OfferState.Locked: return PurchaseResult.Locked;
                case OfferState.NotEnoughMoney: return PurchaseResult.NotEnoughMoney;
            }
            Money -= offer.price;
            if (offer.kind == OfferKind.Bag)
            {
                BagTier = offer.tier;
                ApplyBag();
            }
            else if (offer.kind == OfferKind.Gear)
            {
                gearOwned[id.Substring(GearOfferPrefix.Length)] = offer.tier;
                GearChanged?.Invoke();
            }
            else
            {
                owned[id.Substring(ToolOfferPrefix.Length)] = offer.tier;
                ToolChanged?.Invoke();
            }
            MoneyChanged?.Invoke();
            OffersChanged?.Invoke();
            return PurchaseResult.Success;
        }

        public void SetChange(float change)
        {
        }

        public void SetEarned(int amount)
        {
            Earned = Math.Max(0, amount);
        }

        string LockOf(string area)
        {
            return string.IsNullOrEmpty(area) || AreaLock == null ? null : AreaLock(area);
        }

        public void SetMoney(int amount)
        {
            Money = Math.Max(0, amount);
            MoneyChanged?.Invoke();
            OffersChanged?.Invoke();
        }

        public void SetToolTier(string family, int tier)
        {
            if (!owned.ContainsKey(family)) return;
            int max = 0;
            foreach (var tool in data.tools)
            {
                if (tool.family == family && tool.tier > max) max = tool.tier;
            }
            owned[family] = Math.Max(0, Math.Min(max, tier));
            ToolChanged?.Invoke();
            OffersChanged?.Invoke();
        }

        public void SetBagTier(int tier)
        {
            if (FindBag(tier) == null) return;
            BagTier = tier;
            ApplyBag();
            OffersChanged?.Invoke();
        }

        void ApplyBag()
        {
            var def = FindBag(BagTier);
            if (def != null) bag.SetCapacity(def.capacity);
        }

        UpgradeOffer ToolOffer(string family)
        {
            int have = OwnedTier(family);
            var next = FindTool(family, have + 1);
            var offer = new UpgradeOffer
            {
                id = ToolOfferPrefix + family,
                kind = OfferKind.Tool,
                name = FamilyName(family),
                maxTier = MaxTier(family),
                section = FamilySection(family)
            };
            if (next == null)
            {
                offer.tier = have;
                offer.label = offer.name + " " + have + "단계";
                offer.detail = "최대 단계";
                offer.state = OfferState.Maxed;
                return offer;
            }
            offer.tier = next.tier;
            offer.label = offer.name + " " + next.tier + "단계";
            offer.detail = "등급 " + next.grade + " · 초당 " + next.hitsPerSecond.ToString("0.#") + "회";
            if (next.maxTargets > 1) offer.detail += " · 한 번에 " + next.maxTargets + "덩어리";
            offer.price = next.price;
            offer.unlocks = next.unlocks ?? new string[0];
            var current = FindTool(family, have);
            var changes = new List<string>();
            if (current == null)
            {
                changes.Add("등급 " + next.grade);
                changes.Add("초당 " + next.hitsPerSecond.ToString("0.#") + "회");
                if (next.maxTargets > 1) changes.Add("한 번에 " + next.maxTargets + "덩어리");
            }
            else
            {
                if (next.grade != current.grade) changes.Add("등급 " + current.grade + " → " + next.grade);
                if (next.power != current.power) changes.Add("한 번 피해 " + current.power.ToString("0.#") + " → " + next.power.ToString("0.#"));
                if (next.hitsPerSecond != current.hitsPerSecond) changes.Add("초당 " + current.hitsPerSecond.ToString("0.#") + " → " + next.hitsPerSecond.ToString("0.#") + "회");
                if (next.maxTargets != current.maxTargets) changes.Add("한 번에 " + current.maxTargets + " → " + next.maxTargets + "덩어리");
            }
            offer.changes = changes.ToArray();
            if (!string.IsNullOrEmpty(next.requiresFamily) && OwnedTier(next.requiresFamily) < next.requiresTier)
            {
                offer.state = OfferState.Locked;
                offer.reason = FamilyName(next.requiresFamily) + " " + next.requiresTier + "단계 필요";
            }
            else if (LockOf(next.area) != null)
            {
                offer.state = OfferState.Locked;
                offer.reason = LockOf(next.area);
            }
            else
            {
                offer.state = Money >= next.price ? OfferState.Available : OfferState.NotEnoughMoney;
            }
            return offer;
        }

        List<string> GearList()
        {
            if (gearIds.Count == 0 && data.gears != null)
            {
                foreach (var gear in data.gears)
                {
                    if (!gearIds.Contains(gear.id)) gearIds.Add(gear.id);
                }
            }
            return gearIds;
        }

        public int GearTier(string id)
        {
            return gearOwned.TryGetValue(id, out int tier) ? tier : 0;
        }

        public GearDef FindGear(string id, int tier)
        {
            if (data.gears == null) return null;
            foreach (var gear in data.gears)
            {
                if (gear.id == id && gear.tier == tier) return gear;
            }
            return null;
        }

        public float GearValue(string id, float fallback)
        {
            var gear = FindGear(id, GearTier(id));
            return gear != null ? gear.value : fallback;
        }

        public void SetGearTier(string id, int tier)
        {
            GearList();
            if (tier > 0 && FindGear(id, tier) == null) return;
            gearOwned[id] = tier;
            GearChanged?.Invoke();
            OffersChanged?.Invoke();
        }

        UpgradeOffer GearOffer(string id)
        {
            int have = GearTier(id);
            var next = FindGear(id, have + 1);
            var first = FindGear(id, 1);
            int max = 0;
            foreach (var gear in data.gears)
            {
                if (gear.id == id && gear.tier > max) max = gear.tier;
            }
            var offer = new UpgradeOffer { id = GearOfferPrefix + id, kind = OfferKind.Gear, name = first != null ? first.name : id, maxTier = max, section = "보조" };
            if (next == null)
            {
                offer.tier = have;
                offer.label = max > 1 ? offer.name + " " + have + "단계" : offer.name;
                offer.detail = max > 1 ? "최대 단계" : "보유 중";
                offer.state = OfferState.Maxed;
                return offer;
            }
            offer.tier = next.tier;
            offer.label = max > 1 ? offer.name + " " + next.tier + "단계" : offer.name;
            offer.detail = next.detail ?? "";
            offer.price = next.price;
            offer.changes = string.IsNullOrEmpty(next.detail) ? new string[0] : new[] { next.detail };
            string locked = LockOf(next.area);
            if (locked != null)
            {
                offer.state = OfferState.Locked;
                offer.reason = locked;
            }
            else
            {
                offer.state = Money >= next.price ? OfferState.Available : OfferState.NotEnoughMoney;
            }
            return offer;
        }

        public string FamilySection(string family)
        {
            foreach (var tool in data.tools)
            {
                if (tool.family == family && !string.IsNullOrEmpty(tool.section)) return tool.section;
            }
            return FamilyName(family);
        }

        UpgradeOffer BagOffer()
        {
            var next = FindBag(BagTier + 1);
            var offer = new UpgradeOffer
            {
                id = BagOfferId,
                kind = OfferKind.Bag,
                name = "가방",
                maxTier = data.bags.Length,
                section = "보조"
            };
            if (next == null)
            {
                offer.tier = BagTier;
                offer.label = "가방 " + BagTier + "단계";
                offer.detail = "최대 단계";
                offer.state = OfferState.Maxed;
                return offer;
            }
            offer.tier = next.tier;
            offer.label = "가방 " + next.tier + "단계";
            offer.detail = "한도 " + next.capacity.ToString("0") + "kg";
            var currentBag = FindBag(BagTier);
            if (currentBag != null) offer.changes = new[] { "한도 " + currentBag.capacity.ToString("0") + " → " + next.capacity.ToString("0") + "kg" };
            offer.price = next.price;
            offer.state = Money >= next.price ? OfferState.Available : OfferState.NotEnoughMoney;
            if (LockOf(next.area) != null)
            {
                offer.state = OfferState.Locked;
                offer.reason = LockOf(next.area);
            }
            return offer;
        }
    }
}
