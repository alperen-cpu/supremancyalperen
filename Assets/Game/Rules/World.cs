using System;
using System.Collections.Generic;

namespace Game.Rules
{
    public enum Relation { Peace, Alliance, War }

    public enum CommandResult { Ok, Invalid, SameCountry, AlreadySo, AllianceInTheWay, WarInTheWay, NotAtWar, NotYours, Busy, MaxLevel, NeedsBuilding, TooExpensive, AtPeace, NoPath, TooFar, NoCoast, NeedsResearch, AllianceFull, OathInTheWay, NoConnection, NoFuel, Guarded, Resting, NotGrown, SiteTaken, TradeFull, PartnerFull, ArmyFull }

    /// <summary>
    /// The whole match: clock, owners, diplomacy, economy and armies. Knows nothing about Unity, so a server can run the same code.
    /// Everything changes only through commands and <see cref="Advance"/>.
    /// </summary>
    public sealed partial class World
    {
        public const double Hour = 3600, Day = 24 * Hour;
        /// <summary>Game time until a captured province fully belongs to its new owner.</summary>
        public const double IntegrationTime = Day;

        enum Job { Integration, Construction, Training, Arrival, Meeting, Round, Lapse, Fall, Flight, End, Nothing, Barrage, Sail, General, Research, Wave, Hold, Project }

        struct Scheduled
        {
            public double at;
            public Job job;
            public int province, stamp, otherStamp;
            public Army army, other;
            public Battle battle;
            public Flight flight;
        }

        readonly int[] owner, core, stamp;
        readonly double[] capturedAt;
        readonly Relation[,] relations;
        readonly List<Scheduled> queue = new List<Scheduled>();

        public event Action<int, int, Relation> RelationChanged;
        /// <summary>Province, previous owner, new owner.</summary>
        public event Action<int, int, int> ProvinceCaptured;
        public event Action<int> ProvinceIntegrated;

        /// <param name="seed">Decides which generals the countries may choose from.</param>
        public World(int countryCount, ProvinceSpec[] provinces, IReadOnlyList<SeaLane> lanes = null, int seed = 0, Plan plan = null)
        {
            CountryCount = countryCount;
            this.seed = seed;
            Plan = plan;
            int n = provinces.Length;
            owner = new int[n];
            core = new int[n];
            stamp = new int[n];
            capturedAt = new double[n];
            for (int i = 0; i < n; i++)
            {
                if (provinces[i].owner < 0 || provinces[i].owner >= countryCount) throw new ArgumentOutOfRangeException(nameof(provinces));
                owner[i] = core[i] = provinces[i].owner;
            }
            relations = new Relation[countryCount, countryCount];
            fallen = new bool[countryCount];
            calmUntil = new double[countryCount];
            InitTally();
            InitResearch();
            InitWorks();
            InitRevolt();
            InitProjects();
            InitGuard();
            InitEconomy(provinces);
            InitSea(lanes);
            InitFleets(lanes);
            InitAir();
            InitArmies();
            Schedule(new Scheduled { at = EndsAt, job = Job.End });
            Schedule(new Scheduled { at = Hour, job = Job.Barrage });
            InitPlan();
        }

        public int CountryCount { get; }
        public int ProvinceCount => owner.Length;
        /// <summary>Game seconds since the match started.</summary>
        public double Time { get; private set; }

        public int OwnerOf(int province) => owner[province];
        /// <summary>The country the province still feels part of; differs from the owner while occupied.</summary>
        public int CoreOf(int province) => core[province];
        public bool IsOccupied(int province) => owner[province] != core[province];
        public double IntegrationOf(int province) =>
            IsOccupied(province) ? Math.Min(1, (Time - capturedAt[province]) / IntegrationTime) : 1;

        public Relation RelationOf(int a, int b) => relations[a, b];

        /// <summary>What a free match is won with: every province is one, every finished great work <see cref="Balance.ProjectPoints"/>.</summary>
        public int PointsOf(int country) => CountProvinces(country) + (HasProjects ? Balance.ProjectPoints * CountBuilt(country) : 0);

        public int CountProvinces(int country)
        {
            int count = 0;
            foreach (int o in owner) if (o == country) count++;
            return count;
        }

        /// <summary>Changes a relation without asking anybody. Countries use the commands of World.Diplomacy.</summary>
        internal CommandResult SetRelation(int a, int b, Relation next)
        {
            if (!ValidPair(a, b)) return CommandResult.Invalid;
            if (a == b) return CommandResult.SameCountry;
            var now = relations[a, b];
            if (now == next) return CommandResult.AlreadySo;
            if (now == Relation.Alliance && next == Relation.War) return CommandResult.AllianceInTheWay;
            if (now == Relation.War && next == Relation.Alliance) return CommandResult.WarInTheWay;
            if (rehearsing) return CommandResult.Ok;
            relations[a, b] = relations[b, a] = next;
            DropOffers(o => o.from == a && o.to == b || o.from == b && o.to == a);
            if (next == Relation.War) DropBids(o => o.from == a && o.to == b || o.from == b && o.to == a);
            ArmiesFollowRelations();
            WatchHarbours();
            WatchTrade(a);
            UpdateIncome();
            RelationChanged?.Invoke(a, b, next);
            return CommandResult.Ok;
        }

        /// <summary>Only armies take land, so this is not a command.</summary>
        internal CommandResult Capture(int province, int by)
        {
            if (province < 0 || province >= owner.Length || by < 0 || by >= CountryCount) return CommandResult.Invalid;
            int from = owner[province];
            if (from == by) return CommandResult.AlreadySo;
            if (relations[from, by] != Relation.War) return CommandResult.NotAtWar;
            HandOver(province, by);
            Judge(province, from, by);
            return CommandResult.Ok;
        }

        void HandOver(int province, int by)
        {
            int from = owner[province];
            owner[province] = by;
            capturedAt[province] = Time;
            stamp[province]++;
            ForgetUnrest(province);
            LoseProvince(province, from);
            LoseProject(province, from);
            WatchHarbours();
            WatchTrade();
            UpdateIncome();
            if (IsOccupied(province)) Schedule(new Scheduled { at = Time + IntegrationTime, province = province, stamp = stamp[province] });
            NoteTaking(province, from, by);
            ProvinceCaptured?.Invoke(province, from, by);
        }

        /// <summary>Moves the clock and runs everything due on the way, in order. One long step equals many short ones.</summary>
        public void Advance(double seconds)
        {
            if (!(seconds >= 0)) throw new ArgumentOutOfRangeException(nameof(seconds));
            double end = Time + seconds;
            while (Winner < 0 && queue.Count > 0 && queue[0].at <= end)
            {
                var next = queue[0];
                queue.RemoveAt(0);
                Earn(next.at - Time);
                Time = next.at;
                Run(next);
            }
            if (Winner >= 0) return;
            Earn(end - Time);
            Time = end;
        }

        void Run(Scheduled job)
        {
            int p = job.province;
            if (job.job == Job.Nothing) return;
            if (job.job == Job.Arrival)
            {
                if (job.stamp == job.army.stamp) Arrive(job.army);
            }
            else if (job.job == Job.Meeting)
            {
                if (job.stamp == job.army.stamp && job.otherStamp == job.other.stamp) Fight(job.army, job.other);
            }
            else if (job.job == Job.Round)
            {
                if (!job.battle.over) Round(job.battle);
            }
            else if (job.job == Job.Flight)
            {
                // Planes called back have another moment to land.
                if (job.flight.alive && job.at == job.flight.end) Land(job.flight);
            }
            else if (job.job == Job.Barrage)
            {
                Repair();
                Seethe();
                Barrage();
                if (Winner < 0) HuntFreighters();
                if (Winner < 0) Guard();
            }
            else if (job.job == Job.Sail)
            {
                if (job.stamp == job.army.stamp) DropAnchor(job.army);
            }
            else if (job.job == Job.General)
            {
                if (job.stamp == generals[p].stamp) Report(generals[p]);
            }
            else if (job.job == Job.Research) FinishResearch(p);
            else if (job.job == Job.Project)
            {
                // Bombs may have held it up, or its city is gone.
                if (works[p].Active && job.at == works[p].end) FinishProject(p);
            }
            else if (job.job == Job.Lapse)
            {
                DropOffers(o => o.until <= Time);
                DropBids(b => b.until <= Time);
            }
            else if (job.job == Job.Fall) Fall(p, job.otherStamp);
            else if (job.job == Job.End)
            {
                if (!Endless) Win(Verdict());
            }
            else if (job.job == Job.Wave) Wave();
            else if (job.job == Job.Hold)
            {
                if (HoldLeft(p) == 0) Win(p);
            }
            else if (job.job == Job.Construction)
            {
                if (job.stamp == constructionStamp[p]) FinishConstruction(p);
            }
            else if (job.job == Job.Training)
            {
                if (job.stamp == trainingStamp[p]) FinishTraining(p);
            }
            else if (job.stamp == stamp[p])
            {
                core[p] = owner[p];
                UpdateIncome();
                ProvinceIntegrated?.Invoke(p);
            }
        }

        void Schedule(Scheduled item)
        {
            int i = queue.Count;
            while (i > 0 && queue[i - 1].at > item.at) i--;
            queue.Insert(i, item);
        }
    }
}
