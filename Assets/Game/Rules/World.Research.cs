using System;
using System.Collections.Generic;

namespace Game.Rules
{
    public enum Branch { Land, Air, Sea, Economy }

    /// <summary>Four steps of each branch, in order. Saved as bits: never change the order.</summary>
    public enum Tech { Vests, Shells, Barrels, Elite, Radar, Tanks, Bombs, Ground, Landing, Hulls, SeaGuns, Navy, Industry, Builders, Thrift, Series }

    /// <summary>
    /// Research: one step at a time, each opens the next of its branch. It brings no new units, what there is becomes better.
    /// Everything it changes is asked for here, country by country.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>A bit for every finished step.</summary>
        int[] known;
        Order[] studies;

        /// <summary>Country and step.</summary>
        public event Action<int, Tech> ResearchStarted;
        public event Action<int, Tech> ResearchFinished;

        void InitResearch()
        {
            known = new int[CountryCount];
            studies = new Order[CountryCount];
        }

        public bool Has(int country, Tech t) => (known[country] >> (int)t & 1) != 0;

        public int ResearchCount(int country)
        {
            int sum = 0;
            foreach (Tech t in Balance.Techs) if (Has(country, t)) sum++;
            return sum;
        }

        /// <summary>What is being researched; <see cref="Order.what"/> is the <see cref="Tech"/>.</summary>
        public Order ResearchOf(int country) => studies[country];

        /// <summary>Not known yet, and the step before it is.</summary>
        public bool IsOpen(int country, Tech t) => !Has(country, t) && (Balance.StepOf(t) == 0 || Has(country, t - 1));

        public CommandResult CanResearch(int country, Tech t)
        {
            if (Winner >= 0 || country < 0 || country >= CountryCount || fallen[country]) return CommandResult.Invalid;
            if (Has(country, t)) return CommandResult.AlreadySo;
            if (!IsOpen(country, t)) return CommandResult.NeedsResearch;
            if (studies[country].Active) return CommandResult.Busy;
            return CanAfford(country, Balance.Of(t)) ? CommandResult.Ok : CommandResult.TooExpensive;
        }

        public CommandResult Research(int country, Tech t)
        {
            var can = CanResearch(country, t);
            if (can != CommandResult.Ok) return can;
            if (rehearsing) return CommandResult.Ok;
            var cost = Balance.Of(t);
            Pay(country, cost);
            studies[country] = Begin((int)t, cost.hours, Job.Research, country, 0);
            ResearchStarted?.Invoke(country, t);
            return CommandResult.Ok;
        }

        void FinishResearch(int country)
        {
            var t = (Tech)studies[country].what;
            studies[country] = default;
            if (fallen[country]) return;
            Learn(country, t);
            ResearchFinished?.Invoke(country, t);
        }

        internal void Learn(int country, Tech t)
        {
            known[country] |= 1 << (int)t;
            UpdateIncome();
        }

        // ---- What it changes ----

        double Times(int country, Tech t) => Has(country, t) ? 1 + Balance.Gain(t) : 1;

        /// <summary>How much harder units of a country hit.</summary>
        internal double Force(int country, Unit u) =>
            u == Unit.Warship ? Times(country, Tech.Navy)
            : u == Unit.Plane ? Times(country, Tech.Bombs)
            : Times(country, Tech.Elite) * (u == Unit.Tank ? Times(country, Tech.Shells) : 1);

        /// <summary>How much more it takes to destroy units of a country.</summary>
        internal double Toughness(int country, Unit u) => u == Unit.Infantry ? Times(country, Tech.Vests) : u == Unit.Warship ? Times(country, Tech.Hulls) : 1;

        internal double FlakOf(int country) => Balance.FlakFire * Times(country, Tech.Radar);

        /// <summary>Kilometres artillery, planes and warships reach.</summary>
        public double ShellRangeOf(int country) => Has(country, Tech.Barrels) ? Balance.LongShellRange : Balance.ShellRange;
        public double AirRangeOf(int country) => Has(country, Tech.Tanks) ? Balance.LongAirRange : Balance.AirRange;
        public double FleetRangeOf(int country) => Has(country, Tech.SeaGuns) ? Balance.LongFleetRange : Balance.FleetRange;

        public double RearmHoursOf(int country) => Has(country, Tech.Ground) ? Balance.QuickRearmHours : Balance.RearmHours;

        /// <summary>Money one unit costs per game hour.</summary>
        public double UpkeepOf(int country, Unit u) => Balance.UpkeepOf(u) * Thrift(country);
        double Thrift(int country) => Has(country, Tech.Thrift) ? 1 - Balance.Gain(Tech.Thrift) : 1;

        /// <summary>What a level of a building or a unit costs this country, with the hours it takes there.</summary>
        public Cost CostOf(int country, Building b, int level)
        {
            var cost = Balance.Of(b, level);
            return Has(country, Tech.Builders) ? cost.In(cost.hours * (1 - Balance.Gain(Tech.Builders))) : cost;
        }

        public Cost CostOf(int country, Unit u, int level)
        {
            var cost = Balance.Of(u, level);
            return Has(country, Tech.Series) ? cost.In(cost.hours * (1 - Balance.Gain(Tech.Series))) : cost;
        }
    }
}
