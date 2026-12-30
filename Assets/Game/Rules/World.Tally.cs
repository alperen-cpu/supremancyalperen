using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>Counts what every country makes until somebody has won, for <see cref="MatchReport"/>. Nothing in the match depends on it.</summary>
    public sealed partial class World
    {
        /// <summary>False for matches begun before anything was counted.</summary>
        internal bool Counted { get; private set; } = true;
        int[,] made, built;
        /// <summary>Troops of every country at the end of each game day, one day after the other.</summary>
        readonly List<int> troopDays = new List<int>();

        internal int MadeBy(int country, Unit u) => made[country, (int)u];
        internal int BuiltBy(int country, Building b) => built[country, (int)b];
        internal int DaysCounted => troopDays.Count / CountryCount;
        internal int TroopsAfter(int day, int country) => troopDays[day * CountryCount + country];

        void InitTally()
        {
            made = new int[CountryCount, Balance.UnitCount];
            built = new int[CountryCount, Balance.BuildingCount];
        }

        void CountMade(int country, Unit u)
        {
            if (Writing) made[country, (int)u]++;
        }

        void CountBuilt(int country, Building b)
        {
            if (Writing) built[country, (int)b]++;
        }

        /// <summary>Called every hour.</summary>
        void CountTroops()
        {
            if (!Writing || (int)Math.Round(Time / Hour) % 24 != 0) return;
            for (int c = 0; c < CountryCount; c++) troopDays.Add(TroopsOf(c));
        }

        void SyncTally(Archive s)
        {
            if (s.Version < 13)
            {
                Counted = false;
                return;
            }
            Counted = s.Flag(Counted);
            s.All(made);
            s.All(built);
            s.List(troopDays, s.Int);
        }
    }
}
