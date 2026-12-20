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
        public string Section;
        public string Title;
        public string Current;
        public string[] Changes;
        public string Unlocks;
        public int Price;
        public ShopEntryState State;
        public string Reason;
        public string Icon;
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
        string Title { get; }
        int Money { get; }
        float BagWeight { get; }
        float BagLimit { get; }
        int BagValue { get; }
        IReadOnlyList<ShopEntry> GetEntries();
        ShopResult SellAll();
        ShopResult Purchase(string id);
    }
}
