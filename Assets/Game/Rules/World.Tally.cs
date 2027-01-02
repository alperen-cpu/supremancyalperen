using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>Somebody declared war: who on whom, and what both had at that moment.</summary>
    [Serializable]
    public struct WarNote
    {
        public int hour, by, on;
        public int troops, foeTroops, cities, foeCities;
        /// <summary>Levels of industry of the country attacked, added up.</summary>
        public int foeIndustry;
    }

    /// <summary>Counts what every country makes until somebody has won, for <see cref="MatchReport"/>. Nothing in the match depends on it.</summary>
    public sealed partial class World
    {
        /// <summary>False for matches begun before anything was counted.</summary>
        internal bool Counted { get; private set; } = true;
        int[,] made, built;
        /// <summary>Troops of every country at the end of each game day, one day after the other.</summary>
        readonly List<int> troopDays = new List<int>();

        readonly List<WarNote> warNotes = new List<WarNote>();
        internal IReadOnlyList<WarNote> WarNotes => warNotes;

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

        void CountWar(int by, int on)
        {
            if (!Writing) return;
            int industry = 0;
            for (int p = 0; p < owner.Length; p++) if (owner[p] == on) industry += levels[p, (int)Building.Industry];
            warNotes.Add(new WarNote
            {
                hour = (int)(Time / Hour), by = by, on = on, troops = TroopsOf(by), foeTroops = TroopsOf(on),
                cities = CountProvinces(by), foeCities = CountProvinces(on), foeIndustry = industry
            });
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
            if (s.Version >= 17) s.List(warNotes, n => new WarNote
            {
                hour = s.Int(n.hour), by = s.Int(n.by), on = s.Int(n.on), troops = s.Int(n.troops), foeTroops = s.Int(n.foeTroops),
                cities = s.Int(n.cities), foeCities = s.Int(n.foeCities), foeIndustry = s.Int(n.foeIndustry)
            });
        }
    }
}
