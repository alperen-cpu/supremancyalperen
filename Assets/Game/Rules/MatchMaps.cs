using System;

namespace Game.Rules
{
    /// <summary>
    /// Every map there has been. New matches are played on the newest one, a running match stays on the map it began on.
    /// Countries and provinces are only ever added at the end, so that their numbers mean the same on all of them.
    /// </summary>
    public sealed class MatchMaps
    {
        /// <summary>1: Europe and the Middle East. 2: with North Africa.</summary>
        public const int Newest = 2;

        readonly Lazy<MatchMap>[] maps = new Lazy<MatchMap>[Newest];

        /// <param name="load">Makes the map with this number, once it is needed.</param>
        public MatchMaps(Func<int, MatchMap> load)
        {
            for (int i = 0; i < Newest; i++)
            {
                int number = i + 1;
                maps[i] = new Lazy<MatchMap>(() => load(number));
            }
        }

        /// <summary>What comes after the names of the files of a map.</summary>
        public static string Ending(int number) => number == Newest ? "" : "-" + number;

        public MatchMap New => this[Newest];
        public MatchMap this[int number] => maps[number - 1].Value;

        /// <summary>Number of the map a checked save was played on, or 0.</summary>
        public int Of(byte[] save, Scenario scenario = Scenario.Free)
        {
            for (int number = Newest; number > 0; number--) if (this[number].Fits(save, scenario)) return number;
            return 0;
        }
    }
}
