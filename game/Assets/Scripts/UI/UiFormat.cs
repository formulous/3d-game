namespace Game.UI
{
    public static class UiFormat
    {
        public static string Weight(float weight, float limit)
        {
            return $"{weight:0.##} / {limit:0.#}kg";
        }
    }
}
