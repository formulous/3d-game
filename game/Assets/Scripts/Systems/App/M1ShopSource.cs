using System.Collections.Generic;
using Game.Gameplay;
using Game.Systems;
using Game.UI;

namespace Game.App
{
    public sealed class M1ShopSource : IShopSource
    {
        readonly M1Game game;

        public M1ShopSource(M1Game game)
        {
            this.game = game;
        }

        public string Title => "마을 상점";
        public int Money => game.Progress.Money;
        public float BagWeight => game.Bag.Weight;
        public float BagLimit => game.Bag.Capacity;
        public int BagValue => game.Bag.SellValue;

        public IReadOnlyList<ShopEntry> GetEntries()
        {
            var entries = new List<ShopEntry>();
            foreach (var offer in game.GetOffers())
            {
                var maxed = offer.state == OfferState.Maxed;
                var owned = offer.tier - 1;
                string current;
                if (maxed) current = offer.maxTier > 0 ? $"최대 {offer.maxTier}단계" : "최대 단계";
                else if (owned <= 0) current = "미보유";
                else current = offer.maxTier > 0 ? $"현재 {owned} / {offer.maxTier}단계" : $"현재 {owned}단계";
                entries.Add(new ShopEntry
                {
                    Id = offer.id,
                    Section = offer.kind == OfferKind.Bag ? "가방" : "도구",
                    Title = maxed ? offer.name : offer.label,
                    Current = current,
                    Changes = offer.changes,
                    Unlocks = offer.unlocks != null && offer.unlocks.Length > 0 ? "새로: " + string.Join(" · ", offer.unlocks) : null,
                    Price = offer.price,
                    State = Map(offer.state),
                    Reason = offer.reason
                });
            }
            return entries;
        }

        public ShopResult SellAll()
        {
            var earned = game.SellAll();
            return earned > 0 ? ShopResult.Ok($"{earned:N0} 벌었음") : ShopResult.Fail("팔 광석이 없음");
        }

        public ShopResult Purchase(string id)
        {
            string label = id;
            foreach (var offer in game.GetOffers())
            {
                if (offer.id == id) label = offer.label;
            }
            switch (game.TryPurchase(id))
            {
                case PurchaseResult.Success:
                    PlayClock.Mark(label);
                    return ShopResult.Ok($"{label} 구매함");
                case PurchaseResult.NotEnoughMoney:
                    return ShopResult.Fail("돈 부족");
                case PurchaseResult.Locked:
                    return ShopResult.Fail("해금 조건 미달");
                case PurchaseResult.Maxed:
                    return ShopResult.Fail("이미 최대 단계");
                default:
                    return ShopResult.Fail("살 수 없음");
            }
        }

        static ShopEntryState Map(OfferState state)
        {
            switch (state)
            {
                case OfferState.Available:
                    return ShopEntryState.Available;
                case OfferState.NotEnoughMoney:
                    return ShopEntryState.NotEnoughMoney;
                case OfferState.Locked:
                    return ShopEntryState.Locked;
                default:
                    return ShopEntryState.Maxed;
            }
        }
    }
}
