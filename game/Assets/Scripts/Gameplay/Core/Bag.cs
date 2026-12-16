using System;
using System.Collections.Generic;

namespace Game.Gameplay
{
    public sealed class Bag
    {
        const float Epsilon = 0.0001f;

        readonly Dictionary<string, int> counts = new Dictionary<string, int>();

        public event Action Changed;

        public float Capacity { get; private set; }
        public float Weight { get; private set; }
        public int SellValue { get; private set; }
        public float Fill01 => Capacity <= 0f ? 0f : Math.Min(1f, Weight / Capacity);
        public IReadOnlyDictionary<string, int> Counts => counts;

        public Bag(float capacity = 0f)
        {
            Capacity = capacity;
        }

        public int CountOf(string mineralId)
        {
            return counts.TryGetValue(mineralId, out var n) ? n : 0;
        }

        public bool CanAdd(MineralDef mineral, float reserved = 0f)
        {
            return Weight + reserved + mineral.weight <= Capacity + Epsilon;
        }

        public bool TryAdd(MineralDef mineral)
        {
            if (!CanAdd(mineral)) return false;
            counts[mineral.id] = CountOf(mineral.id) + 1;
            Weight += mineral.weight;
            SellValue += mineral.value;
            Changed?.Invoke();
            return true;
        }

        public int SellAll()
        {
            int earned = SellValue;
            if (counts.Count == 0 && earned == 0) return 0;
            counts.Clear();
            Weight = 0f;
            SellValue = 0;
            Changed?.Invoke();
            return earned;
        }

        public void Restore(MineralDef mineral, int count)
        {
            if (mineral == null || count <= 0) return;
            counts[mineral.id] = CountOf(mineral.id) + count;
            Weight += mineral.weight * count;
            SellValue += mineral.value * count;
            Changed?.Invoke();
        }

        public void SetCapacity(float capacity)
        {
            Capacity = capacity;
            Changed?.Invoke();
        }
    }
}
