using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>
    /// Conquered cities a large country leaves without troops grow restless and rise. If the rebels beat the garrison the city goes
    /// back to its people, and a country that was wiped out is on the map again. Only in free matches.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>0 calm to 1 rising; hours it has been kept calm; hit points of the rebels; when they rose.</summary>
        double[] unrest, settled, rebels, roseAt;
        /// <summary>Countries that have come back once; there is no second time.</summary>
        bool[] reborn;

        /// <summary>Rebels are in the streets of this province.</summary>
        public event Action<int> RevoltStarted;
        /// <summary>The rebels are beaten (false), or the city is theirs (true) and changes hands right after.</summary>
        public event Action<int, bool> RevoltEnded;
        /// <summary>A country that had been wiped out is back, and in which province.</summary>
        public event Action<int, int> CountryRose;

        void InitRevolt()
        {
            unrest = new double[owner.Length];
            settled = new double[owner.Length];
            rebels = new double[owner.Length];
            roseAt = new double[owner.Length];
            reborn = new bool[CountryCount];
            InitAgents();
        }

        public double UnrestOf(int province) => unrest[province];
        public bool InRevolt(int province) => rebels[province] > 0;
        public int RebelsOf(int province) => (int)Math.Ceiling(rebels[province] / Balance.HitPoints(Unit.Infantry) - 1e-9);
        /// <summary>Hours of calm are enough: these people have accepted their new country.</summary>
        public bool IsSettled(int province) => settled[province] >= Balance.SettleHours;
        /// <summary>The people celebrate: their country is back and has held their city for less than a day.</summary>
        public bool Rejoices(int province) => reborn[owner[province]] && specs[province].owner == owner[province] && capturedAt[province] > 0 && Time - capturedAt[province] < Day;
        /// <summary>Whether the country has already come back once.</summary>
        public bool WasReborn(int country) => reborn[country];

        /// <summary>Game seconds in which rebels without anybody to fight take the city, or -1.</summary>
        public double TakeoverLeft(int province) => InRevolt(province) ? Math.Max(0, roseAt[province] + Balance.RevoltHours * Hour - Time) : -1;

        /// <summary>Foreign land whose people still have a country to go back to, or one that may return.</summary>
        bool Foreign(int province)
        {
            int home = specs[province].owner, by = owner[province];
            return Plan == null && home != by && relations[home, by] != Relation.Alliance && !(fallen[home] && reborn[home]);
        }

        /// <summary>How much of a revolt gathers per game hour while nobody guards the city; 0 where nobody would rise.</summary>
        public double PressureOf(int province) => Foreign(province) && settled[province] < Balance.SettleHours ? Pressure(province, CountProvinces(owner[province])) : 0;

        double Pressure(int province, int size)
        {
            int by = owner[province];
            double large = Math.Min(1, (size - Balance.CalmSize) / (double)(Balance.RestlessSize - Balance.CalmSize));
            if (large <= 0) return 0;
            double km = double.MaxValue;
            for (int p = 0; p < owner.Length; p++) if (specs[p].capital && specs[p].owner == by && owner[p] == by) km = Distance(p, province);
            double far = Balance.NearUnrest + (1 - Balance.NearUnrest) * Math.Min(1, km / Balance.FarAway);
            return large * far * (IncomeOf(by, Resource.Money) <= 0 ? Balance.BrokeUnrest : 1) / Balance.UnrestHours;
        }

        /// <summary>Units that keep the city calm: those of the owner and its allies.</summary>
        public int GarrisonOf(int province)
        {
            int sum = 0;
            foreach (var a in armies) if (Garrisons(a, province)) sum += a.Size;
            return sum;
        }

        bool Garrisons(Army a, int province) => !a.OnRoad && a.From == province && (a.Owner == owner[province] || relations[a.Owner, owner[province]] == Relation.Alliance);

        /// <summary>What a game hour changes at the unrest of a city.</summary>
        double UnrestPerHour(int province, double pressure, int garrison) =>
            pressure <= 0 || garrison >= Balance.CalmGarrison ? -1 / Balance.CalmHours : pressure * (1 - garrison / (double)Balance.CalmGarrison);

        /// <summary>Every full hour: tempers, and the fighting in the streets.</summary>
        void Seethe()
        {
            if (Plan != null) return;
            var size = new int[CountryCount];
            var risings = new int[CountryCount];
            for (int p = 0; p < owner.Length; p++)
            {
                size[owner[p]]++;
                if (rebels[p] > 0) risings[owner[p]]++;
            }
            for (int p = 0; p < owner.Length && Winner < 0; p++)
            {
                if (!Foreign(p))
                {
                    if (rebels[p] > 0) Quell(p, false);
                    unrest[p] = 0;
                    EndIncitement(p);
                    continue;
                }
                // Whoever fights for the city outside keeps everybody indoors.
                if (battles.Exists(b => b.Province == p)) continue;
                if (rebels[p] > 0)
                {
                    Riot(p);
                    continue;
                }
                bool loyal = settled[p] >= Balance.SettleHours;
                if (loyal && unrest[p] <= 0)
                {
                    EndIncitement(p);
                    continue;
                }
                int garrison = GarrisonOf(p);
                double before = unrest[p], pressure = loyal ? 0 : Pressure(p, size[owner[p]]), stirred = Stirred(p, garrison);
                if (pressure > 0) pressure += stirred;
                double pace = UnrestPerHour(p, pressure, garrison);
                unrest[p] = Math.Max(0, Math.Min(1, before + pace));
                if (pace < 0) settled[p]++;
                if (before < Balance.Restless != unrest[p] < Balance.Restless) ProvinceChanged?.Invoke(p);
                if (unrest[p] < 1 - 1e-9 || risings[owner[p]] >= Balance.MostRevolts) continue;
                risings[owner[p]]++;
                foreach (var a in armies) if (Garrisons(a, p)) Rest(a);
                rebels[p] = Balance.Rebels(size[owner[p]]) * Balance.HitPoints(Unit.Infantry);
                roseAt[p] = Time;
                EndIncitement(p);
                RevoltStarted?.Invoke(p);
                ProvinceChanged?.Invoke(p);
            }
        }

        /// <summary>One hour of fighting between the rebels and the garrison.</summary>
        void Riot(int province)
        {
            var guards = armies.FindAll(a => Garrisons(a, province) && a.Battle == null);
            if (guards.Count == 0)
            {
                if (Time >= roseAt[province] + Balance.RevoltHours * Hour - 1e-6) Free(province);
                return;
            }
            double onRebels = 0, total = 0, onTroops = RebelsOf(province);
            int units = 0;
            foreach (var a in guards)
            {
                units += a.Size;
                foreach (double h in a.hp) total += h;
                for (int u = 0; u < Balance.UnitCount; u++) onRebels += a.count[u] * Force(a.Owner, (Unit)u) * Balance.Fire((Unit)u, Unit.Infantry, false);
            }
            foreach (var a in guards)
            {
                var damage = new double[Balance.UnitCount];
                for (int u = 0; u < damage.Length; u++) if (a.hp[u] > 0) damage[u] = onTroops * Balance.Fire(Unit.Infantry, (Unit)u, true) * a.hp[u] / total * CoverOf(a);
                Hit(a, damage);
            }
            rebels[province] = Math.Max(0, rebels[province] - onRebels * Balance.Massed(units));
            foreach (var a in guards) if (a.Size == 0) Destroy(a);
            if (RebelsOf(province) == 0) Quell(province, false);
            ProvinceChanged?.Invoke(province);
        }

        /// <summary>The streets are empty again.</summary>
        void Quell(int province, bool won)
        {
            rebels[province] = 0;
            unrest[province] = won ? 0 : Balance.Restless / 2;
            // Nobody rested while there was shooting.
            foreach (var a in armies) if (!a.OnRoad && a.From == province) a.since = Time;
            RevoltEnded?.Invoke(province, won);
        }

        /// <summary>The city goes back to its people.</summary>
        void Free(int province)
        {
            int by = owner[province], home = specs[province].owner, left = RebelsOf(province);
            double hp = rebels[province];
            bool back = fallen[home];
            Quell(province, true);
            if (back)
            {
                fallen[home] = false;
                reborn[home] = true;
                calmUntil[home] = 0;
                for (int r = 0; r < Balance.ResourceCount; r++) stock[home, r] = Balance.RebornShare * Balance.Start((Resource)r);
                (left, hp) = (Balance.RebornTroops, Balance.RebornTroops * Balance.HitPoints(Unit.Infantry));
                SetRelation(home, by, Relation.War);
                // Word gets around among those who still live under others.
                for (int p = 0; p < owner.Length; p++)
                {
                    if (p == province || specs[p].owner != home || owner[p] == home) continue;
                    settled[p] = 0;
                    unrest[p] = Math.Min(.95, unrest[p] + Balance.RebornUnrest);
                }
            }
            core[province] = home;
            HandOver(province, home);
            var army = Reinforce(province, Unit.Infantry, left);
            army.hp[(int)Unit.Infantry] += hp - left * Balance.HitPoints(Unit.Infantry);
            if (back) CountryRose?.Invoke(home, province);
            ArmiesFollowRelations();
            Judge(province, by, home);
        }

        /// <summary>A new owner starts with a clean sheet.</summary>
        void ForgetUnrest(int province)
        {
            if (rebels[province] > 0) foreach (var a in armies) if (!a.OnRoad && a.From == province) a.since = Time;
            unrest[province] = settled[province] = rebels[province] = 0;
            EndIncitement(province);
        }

        void SyncRevolt(Archive s)
        {
            s.All(unrest);
            s.All(settled);
            s.All(rebels);
            s.All(roseAt);
            s.All(reborn);
        }
    }
}
