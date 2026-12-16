namespace Game.Gameplay
{
    public enum HitResult
    {
        Bounce,
        Damage,
        Break
    }

    public static class MiningRules
    {
        public static bool CanBreak(int grade, int hardness)
        {
            return grade >= hardness;
        }

        public static HitResult Resolve(int grade, int hardness, float power, ref float durability)
        {
            if (!CanBreak(grade, hardness)) return HitResult.Bounce;
            durability -= power;
            if (durability <= 0.0001f)
            {
                durability = 0f;
                return HitResult.Break;
            }
            return HitResult.Damage;
        }
    }
}
