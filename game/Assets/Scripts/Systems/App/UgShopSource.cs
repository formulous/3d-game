using System.Collections.Generic;
using Game.Gameplay;
using Game.UI;
using UnityEngine;

namespace Game.App
{
    public sealed class UgShopSource : IShopSource
    {
        readonly UgGame game;

        public UgShopSource(UgGame game)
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
                var maxed = offer.state == OfferState.Maxed;
                var owned = offer.tier - 1;
                string current;
                if (maxed) current = offer.maxTier > 0 ? $"최대 {offer.maxTier}단계" : "최대 단계";
                else if (owned <= 0) current = "미보유";
                else current = offer.maxTier > 0 ? $"현재 {owned} / {offer.maxTier}단계" : $"현재 {owned}단계";
                entries.Add(new ShopEntry
                {
                    Id = offer.id,
                    Section = !string.IsNullOrEmpty(offer.section) ? offer.section : offer.kind == OfferKind.Bag ? "가방" : "도구",
                    Title = maxed ? offer.name : offer.label,
                    Current = current,
                    Changes = offer.changes,
                    Unlocks = offer.unlocks != null && offer.unlocks.Length > 0 ? "새로: " + string.Join(" · ", offer.unlocks) : null,
                    Price = offer.price,
                    State = Map(offer.state),
                    Reason = offer.reason,
                    Icon = IconFor(offer)
                });
            }
            return entries;
        }

        public const int IconTiers = 5;

        public static string IconFor(UpgradeOffer offer)
        {
            if (offer == null || string.IsNullOrEmpty(offer.id)) return null;
            if (offer.kind == OfferKind.Bag) return "gear_bag";
            if (offer.id.StartsWith(Progression.GearOfferPrefix))
            {
                var gear = offer.id.Substring(Progression.GearOfferPrefix.Length);
                return UiSkin.Icon("gear_" + gear) != null ? "gear_" + gear : gear;
            }
            if (offer.id.StartsWith(Progression.ToolOfferPrefix))
            {
                var family = offer.id.Substring(Progression.ToolOfferPrefix.Length);
                var tier = offer.state == OfferState.Maxed ? offer.maxTier : offer.tier;
                return $"tool_{family}_{Mathf.Clamp(tier, 1, IconTiers)}";
            }
            return null;
        }

        public static string LastPurchaseIcon { get; private set; }
        public static int LastPurchaseFrame { get; private set; } = -1;

        public ShopResult SellAll()
        {
            var earned = game.SellAll();
            return earned > 0 ? ShopResult.Ok($"{earned:N0} 벌었음") : ShopResult.Fail("팔 것이 없음");
        }

        public ShopResult Purchase(string id)
        {
            string label = id;
            string icon = null;
            foreach (var offer in game.GetOffers())
            {
                if (offer.id != id) continue;
                label = offer.label;
                icon = IconFor(offer);
            }
            switch (game.TryPurchase(id))
            {
                case PurchaseResult.Success:
                    LastPurchaseIcon = icon;
                    LastPurchaseFrame = Time.frameCount;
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
