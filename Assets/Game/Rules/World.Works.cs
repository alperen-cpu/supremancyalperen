using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>
    /// War against the economy: planes wreck the refinery or steelworks of a city, warships close its harbour.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>Share of its steel or oil a city does not give, 0 to <see cref="Balance.MostWreck"/>.</summary>
        double[] damage;
        /// <summary>The country whose warships close the harbour, or -1. Follows from where the fleets lie.</summary>
        int[] blockader;

        /// <summary>Flight, province whose works it hit, own planes lost to interceptors and air defence.</summary>
        public event Action<Flight, int, int> WorksStruck;
        /// <summary>Province, and the country whose warships now close its harbour, or -1 when it is open again.</summary>
        public event Action<int, int> BlockadeChanged;

        void InitWorks()
        {
            damage = new double[owner.Length];
            blockader = new int[owner.Length];
            for (int p = 0; p < blockader.Length; p++) blockader[p] = -1;
        }

        /// <summary>Whether the city lives on something planes can wreck.</summary>
        public bool HasWorks(int province) => specs[province].specialty is Resource.Oil or Resource.Steel && specs[province].specialtyAmount > 0;
        /// <summary>Whether planes can hurt the city besides its army: its works, or a great work that is being built there.</summary>
        public bool IsTarget(int province) => HasWorks(province) || IsSite(province);
        public double DamageOf(int province) => damage[province];
        /// <summary>Game seconds until everything is repaired, if nobody strikes again.</summary>
        public double RepairLeft(int province) => damage[province] <= 0 ? 0 : Math.Max(0, (Math.Ceiling(damage[province] / Balance.RepairPerHour - 1e-9) - Time / Hour % 1) * Hour);
        public int BlockaderOf(int province) => blockader[province];

        /// <summary>What the works give before industry and damage; known to everybody.</summary>
        internal double WorksOf(int province) => HasWorks(province) ? specs[province].specialtyAmount * (IsOccupied(province) ? Balance.OccupiedYield : 1) : 0;
        internal double MoneyOf(int province) => specs[province].money * (IsOccupied(province) ? Balance.OccupiedYield : 1);

        // ---- Planes ----

        /// <summary>Sends planes against the works of a city instead of its army.</summary>
        public CommandResult Wreck(int country, int from, int province, int count)
        {
            var can = CanWreck(country, from, province, count);
            if (can != CommandResult.Ok) return can;
            if (rehearsing) return CommandResult.Ok;
            var f = TakeOff(from, new Flight(country, from, null) { Works = province, X = specs[province].x, Y = specs[province].y }, count);
            Fly(f, FlightPhase.Out, AirDistance(from, province) / Balance.Speed(Unit.Plane));
            FlightStarted?.Invoke(f);
            ProvinceChanged?.Invoke(from);
            return CommandResult.Ok;
        }

        CommandResult CanWreck(int country, int from, int province, int count)
        {
            if (!Valid(country, from) || !Valid(country, province) || !IsTarget(province) || count < 1) return CommandResult.Invalid;
            if (owner[from] != country) return CommandResult.NotYours;
            if (!AtWar(country, owner[province])) return CommandResult.AtPeace;
            if (count > planes[from]) return CommandResult.Busy;
            return AirDistance(from, province) > AirRangeOf(country) ? CommandResult.TooFar : Fuelled(country, Unit.Plane, count) ? CommandResult.Ok : CommandResult.NoFuel;
        }

        /// <summary>The raid is there: guards first, then the bombs of whoever is left.</summary>
        void BombWorks(Flight f)
        {
            int p = f.Works, sent = f.Count;
            Intercept(f, p);
            Shoot(f, FlakAt(p, f.Owner));
            if (f.Count > 0)
            {
                HoldUp(p, f.Count);
                if (HasWorks(p)) damage[p] = Wrecked(p, f.Count);
                UpdateIncome();
            }
            downed[f.Owner] += sent - f.Count;
            Score(owner[p], true, sent - f.Count);
            WorksStruck?.Invoke(f, p, sent - f.Count);
            ProvinceChanged?.Invoke(p);
        }

        double Wrecked(int province, int planes) => Math.Max(damage[province], Math.Min(Balance.MostWreck, damage[province] + planes * Balance.WreckPerPlane));

        /// <summary>Air defence units that guard the works against this country: those of the owner and of allies that stand there.</summary>
        public int AirDefenceAt(int province, int raider)
        {
            int sum = 0;
            foreach (var a in armies) if (Guards(a, province, raider)) sum += a.CountOf(Unit.AirDefence);
            return sum;
        }

        internal double FlakAt(int province, int raider)
        {
            int count = AirDefenceAt(province, raider);
            double each = 0;
            foreach (var a in armies) if (Guards(a, province, raider)) each = Math.Max(each, FlakOf(a.Owner));
            return count * Balance.Massed(count) * each;
        }

        bool Guards(Army a, int province, int raider) =>
            !a.OnRoad && a.From == province && a.CountOf(Unit.AirDefence) > 0 && AtWar(a.Owner, raider) && (a.Owner == owner[province] || relations[a.Owner, owner[province]] == Relation.Alliance);

        /// <summary>What <see cref="Wreck"/> would answer and lead to.</summary>
        public CommandResult ForeseeWreck(int country, int from, int province, int count, out WreckForecast forecast)
        {
            forecast = null;
            var can = CanWreck(country, from, province, count);
            if (can != CommandResult.Ok) return can;
            int left = LeftAfter(from, count, FlakAt(province, country));
            double before = YieldOf(province, SpecialtyOf(province)), now = damage[province];
            if (HasWorks(province)) damage[province] = Wrecked(province, left);
            forecast = new WreckForecast { Seconds = AirDistance(from, province) / Balance.Speed(Unit.Plane) * Hour, Sent = count, Left = left, Before = before, After = YieldOf(province, SpecialtyOf(province)), Damage = damage[province], Delay = Delay(province, left) };
            damage[province] = now;
            return CommandResult.Ok;
        }

        /// <summary>Every full hour the works are repaired a little.</summary>
        void Repair()
        {
            bool any = false;
            for (int p = 0; p < damage.Length; p++)
            {
                if (damage[p] <= 0) continue;
                damage[p] = damage[p] - Balance.RepairPerHour < 1e-9 ? 0 : damage[p] - Balance.RepairPerHour;
                any = true;
                if (damage[p] == 0) ProvinceChanged?.Invoke(p);
            }
            if (any) UpdateIncome();
        }

        // ---- Ships ----

        /// <summary>Whether this fleet lies where it closes the harbour of an enemy.</summary>
        bool Closes(Army fleet, int province)
        {
            if (fleet.UnderWay || !fleet.alive || harbours[province] < 0 || !AtWar(fleet.Owner, owner[province])) return false;
            var (x, y) = HarbourOf(province);
            return Far(x, y, fleet.course[0], fleet.course[1]) <= Balance.BlockadeRange;
        }

        /// <summary>Whether this fleet closes any harbour.</summary>
        public bool Blockades(Army fleet)
        {
            if (fleet.IsFleet) for (int p = 0; p < owner.Length; p++) if (Closes(fleet, p)) return true;
            return false;
        }

        /// <summary>Call whenever a fleet stops, leaves or sinks, and when owners or relations change.</summary>
        void WatchHarbours(bool quiet = false)
        {
            if (IsMirror) return;
            List<int> changed = null;
            for (int p = 0; p < owner.Length; p++)
            {
                int by = -1, first = int.MaxValue;
                if (harbours[p] >= 0)
                    foreach (var f in fleets)
                        if (f.Id < first && Closes(f, p)) (first, by) = (f.Id, f.Owner);
                if (by == blockader[p]) continue;
                blockader[p] = by;
                (changed ??= new List<int>()).Add(p);
            }
            if (changed == null || quiet) return;
            WatchTrade();
            UpdateIncome();
            foreach (int p in changed)
            {
                BlockadeChanged?.Invoke(p, blockader[p]);
                ProvinceChanged?.Invoke(p);
            }
        }
    }

    /// <summary>What a raid on a refinery or steelworks would lead to. Planes that guard it are secret and not reckoned with.</summary>
    public sealed class WreckForecast
    {
        public double Seconds { get; internal set; }
        public int Sent { get; internal set; }
        /// <summary>Planes that get past the known air defence.</summary>
        public int Left { get; internal set; }
        /// <summary>What the city gives per game hour before and after.</summary>
        public double Before { get; internal set; }
        public double After { get; internal set; }
        public double Damage { get; internal set; }
        /// <summary>Game seconds by which it holds up the great work there.</summary>
        public double Delay { get; internal set; }
    }
}
