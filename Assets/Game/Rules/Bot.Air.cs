using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>What a computer country does with its planes.</summary>
    internal sealed partial class Bot
    {
        /// <summary>When it last lost planes over a province.</summary>
        readonly Dictionary<int, double> flak = new Dictionary<int, double>();

        public void Note(Flight flight, Army target, int lost)
        {
            if (flight.Owner == Country && lost > 0 && !target.OnRoad) flak[target.From] = world.Time;
        }

        /// <summary>Every base strikes the army, or the works of a city, where it helps most.</summary>
        void Raid()
        {
            if (foes.Count == 0) return;
            var planned = new Dictionary<Army, double>();
            var wrecked = new Dictionary<int, double>();
            foreach (var f in world.Flights)
                if (f.Owner == Country && f.Phase == FlightPhase.Out)
                    if (f.Target != null) Add(f.Target, f.Count);
                    else AddWorks(f.Works, f.Count);
            void AddWorks(int p, int count) => wrecked[p] = (wrecked.TryGetValue(p, out double sum) ? sum : 0) + count * Balance.WreckPerPlane;
            void Add(Army a, int count) => planned[a] = (planned.TryGetValue(a, out double sum) ? sum : 0) + count * Harm(a);

            foreach (int p in mine)
            {
                int ready = world.PlanesReady(p);
                if (ready == 0 || !skill.retreats && random.Next(2) == 0) continue;
                Army best = null;
                bool busy = false;
                double bestScore = 0;
                foreach (var a in world.Forces)
                {
                    if (!world.AtWar(Country, a.Owner) || !world.Sees(Country, a) || world.AirDistance(p, a) > world.AirRangeOf(Country)) continue;
                    busy = true;
                    double left = HitPoints(a) - (planned.TryGetValue(a, out double done) ? done : 0);
                    if (left <= 0) continue;
                    bool guarded = !a.OnRoad && !a.IsFleet && flak.TryGetValue(a.From, out double seen) && world.Time - seen < World.Day;
                    if (guarded && skill.sharp && ready < 5) continue;
                    double cover = skill.sharp || skill.retreats ? world.FlakOver(a, Country) : 0;
                    double down = Math.Min(ready, cover / Balance.HitPoints(Unit.Plane));
                    // A plane is worth about four infantry.
                    double score = Math.Min(left, (ready - down) * Harm(a)) * (guarded ? .5 : 1) - down * 4 * Balance.HitPoints(Unit.Infantry);
                    if (a.IsFleet) score *= ClosesMine(a) ? 2.2 : 1.6; // dearer than troops of the same size
                    else if (world.OwnerOf(a.Target) == Country || world.OwnerOf(a.To) == Country) score *= 1.6;
                    if (a.Battle != null) score *= 1.4;
                    if (score <= bestScore) continue;
                    bestScore = score;
                    best = a;
                }
                int works = WorksToWreck(p, ready, bestScore, wrecked);
                if (works >= 0)
                {
                    busy = true;
                    if (world.Wreck(Country, p, works, ready) == CommandResult.Ok) AddWorks(works, ready);
                }
                else if (best != null && world.Strike(Country, p, best, ready) == CommandResult.Ok) Add(best, ready);
                if (!busy) Advance(p, ready);
            }
        }

        /// <summary>Planes with nobody in reach move to a safe base closer to the enemy.</summary>
        void Advance(int from, int count)
        {
            int next = -1;
            // Not worth the hour on the ground for less.
            double nearest = Front(from) - 150;
            foreach (int p in mine)
            {
                if (p == from || world.LevelOf(p, Building.Airbase) == 0 || world.AirDistance(from, p) > world.AirRangeOf(Country) || Threat(p) > 0) continue;
                double km = Front(p);
                if (km >= nearest) continue;
                nearest = km;
                next = p;
            }
            if (next >= 0) world.Transfer(Country, from, next, count);
        }

        /// <summary>Kilometres by air to the closest enemy land.</summary>
        double Front(int province)
        {
            double least = Never;
            for (int p = 0; p < world.ProvinceCount; p++)
                if (world.AtWar(Country, world.OwnerOf(p))) least = Math.Min(least, world.AirDistance(province, p));
            return least;
        }

        double HitPoints(Army a) => new Force().Add(world, a).Total;

        /// <summary>Damage one plane does to it.</summary>
        double Harm(Army a)
        {
            double sum = 0, total = 0;
            for (int u = 0; u < Balance.UnitCount; u++)
            {
                double hp = a.CountOf((Unit)u) * Balance.HitPoints((Unit)u);
                total += hp;
                sum += hp * Balance.Fire(Unit.Plane, (Unit)u, true) / world.Toughness(a.Owner, (Unit)u);
            }
            return sum / Math.Max(1, total) * world.Force(Country, Unit.Plane) * (world.Afloat(a) ? Balance.SeaDamage : 1);
        }
    }
}
