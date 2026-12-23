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
        double[,] stock, income;
        int[,] levels;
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
            construction = new Order[n];
            training = new Order[n];
            constructionStamp = new int[n];
            trainingStamp = new int[n];
            for (int c = 0; c < CountryCount; c++)
                for (int r = 0; r < Balance.ResourceCount; r++) stock[c, r] = Balance.Start((Resource)r);
            UpdateIncome();
        }

        public double StockOf(int country, Resource r) => stock[country, (int)r];
        /// <summary>Per game hour.</summary>
        public double IncomeOf(int country, Resource r) => income[country, (int)r];
        public int LevelOf(int province, Building b) => levels[province, (int)b];
        /// <summary>Units of the province's owner that are stationed there.</summary>
        public int UnitsOf(int province, Unit u)
        {
            if (u == Unit.Plane) return PlanesOf(province);
            int sum = 0;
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
            double amount = (r == Resource.Money ? s.money : 0) + (r == s.specialty ? s.specialtyAmount : 0);
            return amount * (1 + Balance.IndustryBonus * levels[province, (int)Building.Industry]) * (IsOccupied(province) ? Balance.OccupiedYield : 1);
        }

        public bool CanAfford(int country, Cost cost)
        {
            for (int r = 0; r < Balance.ResourceCount; r++)
                if (stock[country, r] + 1e-6 < cost.Of((Resource)r)) return false;
            return true;
        }

        public CommandResult Build(int country, int province, Building b)
        {
            if (!Valid(country, province)) return CommandResult.Invalid;
            if (owner[province] != country) return CommandResult.NotYours;
            int level = levels[province, (int)b];
            if (level >= Balance.MaxLevel) return CommandResult.MaxLevel;
            if (construction[province].Active) return CommandResult.Busy;
            var cost = Balance.Of(b, level + 1);
            if (!CanAfford(country, cost)) return CommandResult.TooExpensive;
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
            var cost = Balance.Of(u, level);
            if (!CanAfford(country, cost)) return CommandResult.TooExpensive;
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
            BuildingFinished?.Invoke(province, b);
            ProvinceChanged?.Invoke(province);
        }

        void FinishTraining(int province)
        {
            var u = (Unit)training[province].what;
            if (u == Unit.Plane) AddPlanes(province, 1, Balance.HitPoints(u));
            else
            {
                var army = Reinforce(province, u, 1);
                if (army.Battle == null) Enter(army);
            }
            training[province] = default;
            UnitFinished?.Invoke(province, u);
            ProvinceChanged?.Invoke(province);
        }

        /// <summary>Orders and parked planes are lost with the province; finished buildings stay.</summary>
        void LoseProvince(int province)
        {
            constructionStamp[province]++;
            trainingStamp[province]++;
            construction[province] = training[province] = default;
            LoseBase(province);
        }

        void Earn(double seconds)
        {
            if (seconds <= 0) return;
            for (int c = 0; c < CountryCount; c++)
                for (int r = 0; r < Balance.ResourceCount; r++) stock[c, r] += income[c, r] * seconds / Hour;
        }

        void UpdateIncome()
        {
            Array.Clear(income, 0, income.Length);
            for (int p = 0; p < owner.Length; p++)
                for (int r = 0; r < Balance.ResourceCount; r++) income[owner[p], r] += YieldOf(p, (Resource)r);
        }
    }
}
