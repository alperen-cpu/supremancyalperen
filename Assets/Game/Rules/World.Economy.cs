using System;

namespace Game.Rules
{
    /// <summary>Work in progress in a province. <see cref="end"/> is 0 when idle.</summary>
    public struct Order
    {
        public int what;
        public double start, end;
        public bool Active => end > 0;
    }

    public sealed partial class World
    {
        ProvinceSpec[] specs;
        internal double[,] stock, income;
        internal int[,] levels;
        int[] troops, warships;
        double[] fuel;
        Order[] construction, training;
        int[] constructionStamp, trainingStamp;

        /// <summary>Buildings, units or orders of this province changed.</summary>
        public event Action<int> ProvinceChanged;
        public event Action<int, Building> BuildingFinished;
        public event Action<int, Unit> UnitFinished;

        void InitEconomy(ProvinceSpec[] source)
        {
            specs = source;
            int n = source.Length;
            stock = new double[CountryCount, Balance.ResourceCount];
            income = new double[CountryCount, Balance.ResourceCount];
            levels = new int[n, Balance.BuildingCount];
            troops = new int[CountryCount];
            warships = new int[CountryCount];
            fuel = new double[CountryCount];
            construction = new Order[n];
            training = new Order[n];
            constructionStamp = new int[n];
            trainingStamp = new int[n];
            for (int c = 0; c < CountryCount; c++)
                for (int r = 0; r < Balance.ResourceCount; r++) stock[c, r] = Balance.Start((Resource)r);
            UpdateIncome();
        }

        public double StockOf(int country, Resource r) => stock[country, (int)r];
        /// <summary>What comes in per game hour, after the upkeep of the troops and the fuel. Oil can be negative.</summary>
        public double IncomeOf(int country, Resource r) => income[country, (int)r] - (r == Resource.Money ? UpkeepOf(country) : r == Resource.Oil ? FuelOf(country) : 0);

        /// <summary>Money the troops of a country cost per game hour; at most everything it earns.</summary>
        public double UpkeepOf(int country) => Upkeep(country, TroopsOf(country), WarshipsOf(country));

        double Upkeep(int country, int troops, int warships) =>
            Math.Min(income[country, (int)Resource.Money], (Balance.Upkeep * troops + (Balance.WarshipUpkeep - Balance.Upkeep) * warships) * Thrift(country));

        /// <summary>Oil everything of a country that is on the move burns per game hour.</summary>
        public double FuelOf(int country)
        {
            double sum = 0;
            foreach (var a in armies) if (a.Owner == country) sum += FuelOf(a);
            foreach (var f in fleets) if (f.Owner == country) sum += FuelOf(f);
            foreach (var f in flights) if (f.Owner == country) sum += FuelOf(f);
            return sum;
        }

        /// <summary>Oil per game hour; nobody burns any while standing or fighting.</summary>
        static double FuelOf(Army a) =>
            a.IsFleet ? a.UnderWay ? a.Size * Balance.FuelOf(Unit.Warship) : 0 : a.OnRoad && a.Battle == null ? a.CountOf(Unit.Tank) * Balance.FuelOf(Unit.Tank) : 0;
        static double FuelOf(Flight f) => f.Phase == FlightPhase.Rearming ? 0 : f.Count * Balance.FuelOf(Unit.Plane);

        /// <summary>Whether there is oil for so many units to set out: enough for their first hour.</summary>
        bool Fuelled(int country, Unit u, int count) => stock[country, (int)Resource.Oil] >= count * Balance.FuelOf(u);

        public int WarshipsOf(int country)
        {
            int sum = 0;
            foreach (var f in fleets) if (f.Owner == country) sum += f.Size;
            return sum;
        }

        /// <summary>All units of a country, planes and ships included.</summary>
        public int TroopsOf(int country)
        {
            int sum = WarshipsOf(country);
            foreach (var a in armies) if (a.Owner == country) sum += a.Size;
            for (int p = 0; p < owner.Length; p++) if (owner[p] == country) sum += PlanesOf(p);
            foreach (var f in flights) if (f.Owner == country && f.Phase != FlightPhase.Rearming) sum += f.Count;
            return sum;
        }

        static bool OnLand(Unit u) => u != Unit.Plane && u != Unit.Warship;

        /// <summary>Land units of a country, those in training included.</summary>
        public int ArmySizeOf(int country)
        {
            int sum = 0;
            foreach (var a in armies) if (a.Owner == country) sum += a.Size;
            for (int p = 0; p < owner.Length; p++) if (owner[p] == country && training[p].Active && OnLand((Unit)training[p].what)) sum++;
            return sum;
        }

        /// <summary>Scenarios bring armies and waves of their own and are balanced with them, so only a free match has a limit.</summary>
        public bool ArmiesAreLimited => Plan == null;

        /// <summary>Land units a country can keep in a free match. Whoever has more, say after losing cities, keeps them but trains no new ones.</summary>
        public int ArmyLimitOf(int country)
        {
            int cities = 0, industry = 0;
            for (int p = 0; p < owner.Length; p++)
            {
                if (owner[p] != country) continue;
                cities++;
                industry += levels[p, (int)Building.Industry];
            }
            return Balance.ArmyLimit(cities, industry);
        }

        public int LevelOf(int province, Building b) => levels[province, (int)b];
        /// <summary>Units of the province's owner that are stationed there.</summary>
        public int UnitsOf(int province, Unit u)
        {
            if (u == Unit.Plane) return PlanesOf(province);
            int sum = 0;
            if (u == Unit.Warship)
            {
                foreach (var f in fleets) if (f.From == province && InHarbour(f)) sum += f.Size;
                return sum;
            }
            foreach (var a in armies)
                if (!a.OnRoad && a.From == province && a.Owner == owner[province]) sum += a.CountOf(u);
            return sum;
        }

        public Order ConstructionOf(int province) => construction[province];
        public Order TrainingOf(int province) => training[province];
        public bool IsCapital(int province) => specs[province].capital;
        public Resource SpecialtyOf(int province) => specs[province].specialty;

        public double YieldOf(int province, Resource r)
        {
            var s = specs[province];
            double amount = (r == Resource.Money ? s.money : 0) + (r == s.specialty ? s.specialtyAmount * (1 - damage[province]) : 0);
            return (blockader[province] >= 0 ? Balance.BlockadeYield : 1) * ((r == Resource.Money && IsOil(province) ? Balance.OilMoney : 0) + amount * (r == Resource.Money ? Boom(owner[province]) : 1) * (1 + Balance.IndustryBonus * levels[province, (int)Building.Industry]) * (IsOccupied(province) ? Balance.OccupiedYield : 1) * Times(owner[province], Tech.Industry));
        }

        public bool CanAfford(int country, Cost cost)
        {
            for (int r = 0; r < Balance.ResourceCount; r++)
                if (stock[country, r] + 1e-6 < cost.Of((Resource)r)) return false;
            return true;
        }

        /// <summary>Whether something can be built here right now.</summary>
        public bool MayImprove(int country, int province)
        {
            for (int b = 0; b < Balance.BuildingCount; b++)
                if (Try(Command.Build(country, province, (Building)b)) == CommandResult.Ok) return true;
            return false;
        }

        public CommandResult Build(int country, int province, Building b)
        {
            if (!Valid(country, province)) return CommandResult.Invalid;
            if (owner[province] != country) return CommandResult.NotYours;
            if (b == Building.Shipyard && !HasHarbour(province)) return CommandResult.NoCoast;
            int level = levels[province, (int)b];
            if (level >= Balance.MaxLevel) return CommandResult.MaxLevel;
            if (construction[province].Active) return CommandResult.Busy;
            var cost = CostOf(country, b, level + 1);
            if (!CanAfford(country, cost)) return CommandResult.TooExpensive;
            if (rehearsing) return CommandResult.Ok;
            Pay(country, cost);
            construction[province] = Begin((int)b, cost.hours, Job.Construction, province, ++constructionStamp[province]);
            ProvinceChanged?.Invoke(province);
            return CommandResult.Ok;
        }

        public CommandResult Train(int country, int province, Unit u)
        {
            if (!Valid(country, province)) return CommandResult.Invalid;
            if (owner[province] != country) return CommandResult.NotYours;
            int level = levels[province, (int)Balance.TrainedIn(u)];
            if (level == 0) return CommandResult.NeedsBuilding;
            if (training[province].Active) return CommandResult.Busy;
            if (ArmiesAreLimited && OnLand(u) && ArmySizeOf(country) >= ArmyLimitOf(country)) return CommandResult.ArmyFull;
            var cost = CostOf(country, u, level);
            if (!CanAfford(country, cost)) return CommandResult.TooExpensive;
            if (rehearsing) return CommandResult.Ok;
            Pay(country, cost);
            training[province] = Begin((int)u, cost.hours, Job.Training, province, ++trainingStamp[province]);
            ProvinceChanged?.Invoke(province);
            return CommandResult.Ok;
        }

        bool Valid(int country, int province) => Winner < 0 && country >= 0 && country < CountryCount && province >= 0 && province < owner.Length;

        void Pay(int country, Cost cost)
        {
            for (int r = 0; r < Balance.ResourceCount; r++) stock[country, r] = Math.Max(0, stock[country, r] - cost.Of((Resource)r));
        }

        Order Begin(int what, double hours, Job job, int province, int jobStamp)
        {
            var order = new Order { what = what, start = Time, end = Time + hours * Hour };
            Schedule(new Scheduled { at = order.end, job = job, province = province, stamp = jobStamp });
            return order;
        }

        void FinishConstruction(int province)
        {
            var b = (Building)construction[province].what;
            levels[province, (int)b]++;
            construction[province] = default;
            UpdateIncome();
            CountBuilt(owner[province], b);
            BuildingFinished?.Invoke(province, b);
            ProvinceChanged?.Invoke(province);
        }

        void FinishTraining(int province)
        {
            var u = (Unit)training[province].what;
            if (u == Unit.Plane) AddPlanes(province, 1, Balance.HitPoints(u));
            else if (u == Unit.Warship) Launch(province);
            else
            {
                var army = Reinforce(province, u, 1);
                if (army.Battle == null) Enter(army);
            }
            training[province] = default;
            CountMade(owner[province], u);
            UnitFinished?.Invoke(province, u);
            ProvinceChanged?.Invoke(province);
        }

        /// <summary>Orders are lost with the province, planes get away if they can; finished buildings stay.</summary>
        void LoseProvince(int province, int loser)
        {
            constructionStamp[province]++;
            trainingStamp[province]++;
            construction[province] = training[province] = default;
            LoseBase(province, loser);
        }

        void Earn(double seconds)
        {
            if (seconds <= 0) return;
            // Runs at every step of the clock, so all troops are counted in one go; the same sum as TroopsOf.
            Array.Clear(troops, 0, troops.Length);
            Array.Clear(warships, 0, warships.Length);
            Array.Clear(fuel, 0, fuel.Length);
            foreach (var f in fleets)
            {
                warships[f.Owner] += f.Size;
                fuel[f.Owner] += FuelOf(f);
            }
            foreach (var a in armies)
            {
                troops[a.Owner] += a.Size;
                fuel[a.Owner] += FuelOf(a);
            }
            for (int p = 0; p < owner.Length; p++) troops[owner[p]] += PlanesOf(p);
            foreach (var f in flights)
                if (f.Phase != FlightPhase.Rearming)
                {
                    troops[f.Owner] += f.Count;
                    fuel[f.Owner] += FuelOf(f);
                }
            const int money = (int)Resource.Money, oil = (int)Resource.Oil;
            for (int c = 0; c < CountryCount; c++)
                for (int r = 0; r < Balance.ResourceCount; r++)
                {
                    stock[c, r] += (income[c, r] - (r == money ? Upkeep(c, troops[c] + warships[c], warships[c]) : r == oil ? fuel[c] : 0)) * seconds / Hour;
                    if (r == oil && stock[c, r] < 0) stock[c, r] = 0;
                }
        }

        void UpdateIncome()
        {
            Array.Clear(income, 0, income.Length);
            for (int p = 0; p < owner.Length; p++)
                for (int r = 0; r < Balance.ResourceCount; r++) income[owner[p], r] += YieldOf(p, (Resource)r);
            EarnTrade();
        }
    }
}
