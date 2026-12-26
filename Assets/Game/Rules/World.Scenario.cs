using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>Teams, oil cities, waves of attackers and lost capitals: everything only some matches have.</summary>
    public sealed partial class World
    {
        /// <summary>What is special about this match, or null for a free one.</summary>
        public Plan Plan { get; }
        public Scenario Scenario => Plan?.Scenario ?? Scenario.Free;

        /// <summary>When each country got hold of enough oil cities, or -1.</summary>
        double[] holding;

        /// <summary>Fresh troops have come for the attackers; how many times so far.</summary>
        public event Action<int> WaveCame;
        /// <summary>A country has got hold of enough oil cities (true) or lost them again.</summary>
        public event Action<int, bool> OilHeld;

        public int Waves { get; private set; }

        /// <summary>Which countries may win, take part in alliances and think for themselves. Null: as on the map.</summary>
        internal IReadOnlyList<bool> Active => Plan?.Active;

        void InitPlan()
        {
            holding = new double[CountryCount];
            for (int c = 0; c < CountryCount; c++) holding[c] = -1;
            if (Plan == null) return;
            for (int a = 0; a < CountryCount; a++)
            {
                bool there = false;
                for (int p = 0; p < owner.Length; p++) there |= owner[p] == a && !Plan.Closed[p];
                // Countries of closed land are out from the start: nobody can deal with them or enter.
                fallen[a] = !there;
                for (int b = 0; b < CountryCount; b++)
                    if (a != b && Fixed(a, b)) relations[a, b] = Plan.Team[a] == Plan.Team[b] ? Relation.Alliance : Relation.War;
                    else if (a != b && Plan.Total && Plan.Active[a] && Plan.Active[b]) relations[a, b] = Relation.War;
            }
            if (Plan.Total)
                for (int p = 0; p < owner.Length; p++)
                {
                    if (!specs[p].capital || !Plan.Active[owner[p]]) continue;
                    levels[p, (int)Building.Barracks] = levels[p, (int)Building.Factory] = levels[p, (int)Building.Airbase] = 1;
                    levels[p, (int)Building.Fort] = Balance.GreatWarFort;
                    AddPlanes(p, Balance.GreatWarPlanes, Balance.GreatWarPlanes * Balance.HitPoints(Unit.Plane));
                }
            if (Plan.Waves) Schedule(new Scheduled { at = Balance.FirstWave, job = Job.Wave });
        }

        /// <summary>The two are on the same or on opposite teams, and that never changes.</summary>
        public bool Fixed(int a, int b) => Plan != null && Plan.Team[a] >= 0 && Plan.Team[b] >= 0;

        public bool IsClosed(int province) => Plan != null && Plan.Closed[province];

        public bool SameTeam(int a, int b) => a == b || Fixed(a, b) && Plan.Team[a] == Plan.Team[b];

        /// <summary>The match is over and the country or its team has won it.</summary>
        public bool HasWon(int country) => Winner >= 0 && SameTeam(country, Winner);

        /// <summary>Provinces of a country, or of its whole team.</summary>
        public int CountTeam(int country)
        {
            int count = 0;
            foreach (int o in owner) if (SameTeam(o, country)) count++;
            return count;
        }

        // ---- Oil ----

        public int OilOf(int country)
        {
            int count = 0;
            if (Plan != null) foreach (int p in Plan.Oil) if (owner[p] == country) count++;
            return count;
        }

        public bool IsOil(int province) => Plan != null && Array.IndexOf(Plan.Oil, province) >= 0;

        /// <summary>Game seconds until the country wins by its oil cities, or -1 while it has too few.</summary>
        public double HoldLeft(int country) => holding[country] < 0 ? -1 : Math.Max(0, holding[country] + Balance.OilHold - Time);

        void CountOil(int country)
        {
            bool enough = OilOf(country) >= Balance.OilGoal;
            if (enough == holding[country] >= 0) return;
            holding[country] = enough ? Time : -1;
            if (enough) Schedule(new Scheduled { at = Time + Balance.OilHold, job = Job.Hold, province = country });
            OilHeld?.Invoke(country, enough);
        }

        // ---- Waves ----

        /// <summary>Game seconds until the next attack, or -1.</summary>
        public double WaveLeft
        {
            get
            {
                double at = Balance.FirstWave + Waves * Day;
                return Plan == null || !Plan.Waves || at >= Plan.Length ? -1 : Math.Max(0, at - Time);
            }
        }

        /// <summary>Capitals of the defenders that still stand.</summary>
        public int CapitalsLeft
        {
            get
            {
                int count = 0;
                for (int p = 0; p < owner.Length; p++) if (IsStronghold(p) && Plan.Team[owner[p]] == 0) count++;
                return count;
            }
        }

        /// <summary>A capital the defenders have to keep.</summary>
        public bool IsStronghold(int province) => Plan != null && Plan.Waves && specs[province].capital && Plan.Team[specs[province].owner] == 0;

        void Wave()
        {
            Waves++;
            // Whoever goes for the same capital shares the troops, so that no defender gets more than the others.
            var plans = new List<(int from, int goal)>();
            for (int c = 0; c < CountryCount; c++)
                if (Plan.Team[c] == 1 && !fallen[c] && Front(c) is { from: >= 0 } front) plans.Add(front);
            foreach (var (from, goal) in plans)
            {
                int rivals = 0, place = 0;
                foreach (var other in plans)
                {
                    if (other.goal != goal) continue;
                    if (other.from == from) place = rivals;
                    rivals++;
                }
                Reinforce(from, Unit.Infantry, (Balance.WaveInfantry(Waves) + place) / rivals);
                Reinforce(from, Unit.Tank, (Balance.WaveTanks(Waves) + place) / rivals);
                ProvinceChanged?.Invoke(from);
            }
            WaveCame?.Invoke(Waves);
            if (WaveLeft >= 0) Schedule(new Scheduled { at = Balance.FirstWave + Waves * Day, job = Job.Wave });
        }

        /// <summary>The own province closest to a capital that still stands, and that capital.</summary>
        (int from, int goal) Front(int country)
        {
            var best = (from: -1, goal: -1);
            double least = double.MaxValue;
            for (int goal = 0; goal < owner.Length; goal++)
            {
                if (!IsStronghold(goal) || Plan.Team[owner[goal]] != 0) continue;
                for (int p = 0; p < owner.Length; p++)
                {
                    if (owner[p] != country || battles.Exists(b => b.Province == p)) continue;
                    double far = Distance(p, goal);
                    if (far < least) (least, best) = (far, (p, goal));
                }
            }
            return best;
        }

        // ---- The end ----

        /// <summary>After a province changed hands in a scenario.</summary>
        void JudgePlan(int province, int loser, int taker)
        {
            if (Plan.Oil.Length > 0)
            {
                CountOil(loser);
                CountOil(taker);
            }
            bool lostCapital = Plan.Total && specs[province].capital && specs[province].owner == loser;
            if (Plan.Goal > 0 && CountTeam(taker) >= Plan.Goal) Win(Leader(c => SameTeam(c, taker)));
            else if (Plan.Waves && CapitalsLeft == 0) Win(Leader(c => Plan.Team[c] == 1));
            else if (lostCapital || CountProvinces(loser) == 0) Schedule(new Scheduled { at = Time, job = Job.Fall, province = loser, otherStamp = taker });
        }

        /// <summary>The land of a country without a capital goes to whoever took it.</summary>
        void Inherit(int country, int by)
        {
            for (int p = 0; p < owner.Length; p++) if (owner[p] == country) HandOver(p, by);
        }

        /// <summary>One side has nobody left to fight.</summary>
        void JudgeSurvivors()
        {
            int first = Leader(_ => true);
            for (int c = 0; c < CountryCount; c++) if (Plan.Active[c] && !fallen[c] && !SameTeam(c, first)) return;
            Win(first);
        }

        /// <summary>Who has won when the time is up.</summary>
        int Verdict()
        {
            if (Plan == null) return Largest();
            if (Plan.Waves)
            {
                bool held = CapitalsLeft >= Balance.StrongholdsNeeded;
                return Leader(c => Plan.Team[c] == (held ? 0 : 1));
            }
            int best = Leader(_ => true);
            for (int c = 0; c < CountryCount; c++)
            {
                if (!Plan.Active[c] || fallen[c]) continue;
                if (Plan.Goal > 0 ? CountTeam(c) > CountTeam(best) : OilOf(c) > OilOf(best)) best = c;
            }
            return Leader(c => SameTeam(c, best));
        }

        /// <summary>The largest such country that is still in the match, or that once was when none is.</summary>
        int Leader(Func<int, bool> such)
        {
            int best = -1;
            for (int c = 0; c < CountryCount; c++)
                if (Plan.Active[c] && such(c) && (best < 0 || Larger(c, best))) best = c;
            return best;
        }

        void SyncPlan(Archive s)
        {
            if (Plan == null) return;
            s.All(holding);
            Waves = s.Int(Waves);
        }
    }
}
