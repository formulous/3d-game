using System.Collections.Generic;

namespace Game.UI
{
    public enum ShopEntryState
    {
        Available,
        NotEnoughMoney,
        Locked,
        Maxed
    }

    public struct ShopEntry
    {
        public string Id;
        public string Title;
        public string Detail;
        public int Price;
        public ShopEntryState State;
        public string Reason;
    }

    public struct ShopResult
    {
        public bool Success;
        public string Message;

        public static ShopResult Ok(string message) => new ShopResult { Success = true, Message = message };
        public static ShopResult Fail(string message) => new ShopResult { Success = false, Message = message };
    }

    public interface IShopSource
    {
        int Money { get; }
        float BagWeight { get; }
        float BagLimit { get; }
        int BagValue { get; }
        bool CanRegenerate { get; }
        IReadOnlyList<ShopEntry> GetEntries();
        ShopResult SellAll();
        ShopResult Purchase(string id);
        ShopResult Regenerate();
    }
}
