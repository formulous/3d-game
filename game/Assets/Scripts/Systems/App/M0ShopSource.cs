using System.Collections.Generic;
using Game.Gameplay;
using Game.UI;

namespace Game.App
{
    public sealed class M0ShopSource : IShopSource
    {
        readonly M0Game game;

        public M0ShopSource(M0Game game)
        {
            this.game = game;
        }

        public string Title => "판매대";
        public int Money => game.Progress.Money;
        public float BagWeight => game.Bag.Weight;
        public float BagLimit => game.Bag.Capacity;
        public int BagValue => game.Bag.SellValue;

        public IReadOnlyList<ShopEntry> GetEntries()
        {
            var entries = new List<ShopEntry>();
            foreach (var offer in game.GetOffers())
            {
                entries.Add(new ShopEntry
                {
                    Id = offer.id,
                    Section = offer.kind == OfferKind.Bag ? "가방" : "도구",
                    Title = offer.state == OfferState.Maxed ? offer.name : offer.label,
                    Changes = string.IsNullOrEmpty(offer.detail) ? null : offer.detail.Split(new[] { " · " }, System.StringSplitOptions.RemoveEmptyEntries),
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
            switch (game.TryPurchase(id))
            {
                case PurchaseResult.Success:
                    return ShopResult.Ok("구매함");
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
