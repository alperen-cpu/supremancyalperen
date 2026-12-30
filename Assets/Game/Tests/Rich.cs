using Game.Rules;

namespace Game.Tests
{
    static class Rich
    {
        /// <summary>Gives every country plenty, for tests about anything but the economy.</summary>
        public static World Endowed(this World w)
        {
            for (int c = 0; c < w.CountryCount; c++)
                for (int r = 0; r < Balance.ResourceCount; r++) w.stock[c, r] += 100000;
            return w;
        }
    }
}
