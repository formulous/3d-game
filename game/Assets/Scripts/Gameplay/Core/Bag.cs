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
        public float SellValueExact { get; private set; }
        public int SellValue => (int)Math.Floor(SellValueExact + Epsilon);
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
            SellValueExact += mineral.Value;
            Changed?.Invoke();
            return true;
        }

        public int SellAll()
        {
            return (int)Math.Floor(SellAllExact() + Epsilon);
        }

        public float SellAllExact()
        {
            float earned = SellValueExact;
            if (counts.Count == 0 && earned <= 0f) return 0f;
            counts.Clear();
            Weight = 0f;
            SellValueExact = 0f;
            Changed?.Invoke();
            return earned;
        }

        public void Restore(MineralDef mineral, int count)
        {
            if (mineral == null || count <= 0) return;
            counts[mineral.id] = CountOf(mineral.id) + count;
            Weight += mineral.weight * count;
            SellValueExact += mineral.Value * count;
            Changed?.Invoke();
        }

        public void SetCapacity(float capacity)
        {
            Capacity = capacity;
            Changed?.Invoke();
        }
    }
}
