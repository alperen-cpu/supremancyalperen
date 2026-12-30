using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>What a computer country builds and trains.</summary>
    internal sealed partial class Bot
    {
        /// <summary>Money is being put aside for a plane.</summary>
        bool saving;

        void Spend()
        {
            bool war = foes.Count > 0 || target >= 0;
            for (int i = 0; i < skill.orders; i++)
            {
                bool unitsFirst = war || world.Time > 14 * World.Hour && random.Next(2) == 0;
                saving = false;
                bool done = Grow() ?? Airfield() ?? Dock() ?? (unitsFirst ? Train() || !saving && Build(war) : Build(war) || Train());
                if (!done) return;
            }
        }

        bool Train()
        {
            int infantry = 0, tanks = 0, planes = 0, guns = 0, flak = 0, raiders = 0, ships = world.WarshipsOf(Country);
            foreach (int p in mine) planes += world.UnitsOf(p, Unit.Plane);
            foreach (var f in world.Flights) if (f.Owner == Country && f.Phase != FlightPhase.Rearming) planes += f.Count;
            foreach (var a in world.Armies)
                if (a.Owner == Country)
                {
                    infantry += a.CountOf(Unit.Infantry);
                    tanks += a.CountOf(Unit.Tank);
                    guns += a.CountOf(Unit.Artillery);
                    flak += a.CountOf(Unit.AirDefence);
                }
            var order = new List<Unit> { tanks <= infantry ? Unit.Tank : Unit.Infantry, tanks <= infantry ? Unit.Infantry : Unit.Tank };
            for (int p = 0; p < world.ProvinceCount; p++) if (world.AtWar(Country, world.OwnerOf(p))) raiders += world.UnitsOf(p, Unit.Plane);
            if (!neutral && (foes.Count > 0 || target >= 0) && guns < (infantry + tanks) / 7 && GunsHavePrey()) order.Insert(0, Unit.Artillery);
            if (flak < Math.Min(Math.Max(raiders / 3d, WorksGuard * WorksHit()), (infantry + tanks) / 8d)) order.Insert(0, Unit.AirDefence);
            if (planes < (infantry + tanks) / 5) order.Insert(0, Unit.Plane);
            if (!neutral && ships < Math.Min(6, (infantry + tanks) / (world.Has(Country, Tech.Hulls) ? 8 : 12)) && SeaFoe()) order.Insert(0, Unit.Warship);
            foreach (var u in order)
            {
                int best = -1;
                foreach (int p in mine)
                {
                    int level = world.LevelOf(p, Balance.TrainedIn(u));
                    if (level == 0 || world.TrainingOf(p).Active || Threat(p) > 0 && !world.IsCapital(p)) continue;
                    if (best < 0 || level > world.LevelOf(best, Balance.TrainedIn(u))) best = p;
                }
                if (best < 0) continue;
                var result = Spares(world.CostOf(Country, u, world.LevelOf(best, Balance.TrainedIn(u)))) ? world.Train(Country, best, u) : CommandResult.TooExpensive;
                if (result == CommandResult.Ok) return true;
                // Planes and ships are dear: put money aside for one unless the capital is in danger. Whoever lacks oil or steel buys something else.
                if (result == CommandResult.TooExpensive && OnlyMoneyLacks(world.CostOf(Country, u, 1)) && (u == Unit.Plane && planes < (infantry + tanks) / 8 || u == Unit.Warship && ships < 2) && Calm())
                {
                    saving = true;
                    return false;
                }
            }
            return false;
        }

        bool OnlyMoneyLacks(Cost cost) => world.CanAfford(Country, new Cost(0, cost.steel, cost.oil, cost.manpower, 0));

        /// <summary>A grown country at war also wants an airbase, though troops could always use the money.</summary>
        bool? Airfield()
        {
            if (neutral || mine.Count <= 7 || foes.Count == 0 || world.TroopsOf(Country) < 25 || !Calm()) return null;
            return Raise(Building.Airbase, 1 + mine.Count / 14, 1, false);
        }

        /// <summary>One shipyard when an enemy could come by sea.</summary>
        bool? Dock()
        {
            if (neutral || mine.Count <= 7 || foes.Count == 0 || world.TroopsOf(Country) < 25 || !Calm() || !SeaFoe()) return null;
            return Raise(Building.Shipyard, 1, 1, false);
        }

        /// <summary>Whether the country can afford to wait with other orders.</summary>
        bool Calm()
        {
            foreach (int p in mine) if (world.IsCapital(p) && Threat(p) > 0) return false;
            return true;
        }

        /// <summary>Places the most wanted building. Waits for it rather than buying something less useful.</summary>
        bool Build(bool war)
        {
            if (neutral) return Raise(Building.Barracks, 1, 1, false) ?? Raise(Building.Fort, 2, 1, true) ?? false;
            int n = mine.Count, more = 1 + n / 8;
            return Raise(Building.Barracks, 1, 1, false)
                ?? Raise(Building.Industry, 5, 1, false)
                ?? Raise(Building.Factory, 1, 1, false)
                ?? Raise(Building.Barracks, more, 1, false)
                ?? Raise(Building.Factory, more, 1, false)
                ?? (n > 7 ? Raise(Building.Airbase, 1 + n / 14, 1, false) : null)
                ?? (war ? Raise(Building.Fort, By(1, 2, 4), 1, true) : null)
                ?? Raise(Building.Industry, n, 1, false)
                ?? Raise(Building.Fort, By(1, 3, 6), 1, true)
                ?? (Character == Character.Defensive ? Ripen() : null)
                ?? Raise(Building.Factory, 1 + n / 8, 2, false)
                ?? Raise(Building.Barracks, 1 + n / 8, 2, false)
                ?? Raise(Building.Industry, n, 2, false)
                ?? Raise(Building.Fort, By(1, 3, 6), 2, true)
                ?? Raise(Building.Industry, n, 3, false)
                ?? false;
        }

        /// <summary>
        /// Works towards having <paramref name="wanted"/> provinces with the building at that level.
        /// Null when there are enough, false when it cannot pay yet.
        /// </summary>
        bool? Raise(Building b, int wanted, int level, bool front)
        {
            int have = 0, best = -1;
            double bestScore = double.MinValue;
            foreach (int p in mine)
            {
                bool coming = world.ConstructionOf(p).Active && world.ConstructionOf(p).what == (int)b;
                int now = world.LevelOf(p, b) + (coming ? 1 : 0);
                if (now >= level)
                {
                    have++;
                    continue;
                }
                if (b == Building.Shipyard && !world.HasHarbour(p)) continue;
                if (world.ConstructionOf(p).Active || world.IsOccupied(p) || !front && Threat(p) > 0) continue;
                double score = front
                    ? Exposure(p) + (world.IsCapital(p) ? 1.5 : 0)
                    : b == Building.Airbase ? Exposure(p) + (world.IsCapital(p) ? .5 : 0)
                    : b == Building.Industry ? world.YieldOf(p, Resource.Money) + world.YieldOf(p, world.SpecialtyOf(p)) : (world.IsCapital(p) ? 10 : 0) + world.NeighborsOf(p).Count + 5 * now;
                if (front && score <= 0 || score <= bestScore) continue;
                bestScore = score;
                best = p;
            }
            if (have >= wanted || best < 0) return null;
            return Spares(world.CostOf(Country, b, world.LevelOf(best, b) + 1)) && world.Build(Country, best, b) == CommandResult.Ok;
        }

        /// <summary>How open a province lies to countries that could attack it.</summary>
        double Exposure(int province)
        {
            double sum = 0;
            foreach (int n in world.NeighborsOf(province))
            {
                int c = world.OwnerOf(n);
                if (c == Country) continue;
                sum += world.AtWar(Country, c) ? 3 : world.RelationOf(Country, c) == Relation.Alliance ? 0 : playable[c] ? 1 : neutral ? .5 : 0;
            }
            return sum;
        }

        /// <summary><see cref="Threat"/> of every province.</summary>
        double[] Threats()
        {
            var all = new double[world.ProvinceCount];
            foreach (var a in world.Armies)
            {
                if (!world.AtWar(Country, a.Owner)) continue;
                double power = Power(a);
                all[a.To] += power;
                if (a.Target != a.To) all[a.Target] += power;
            }
            return all;
        }

        /// <summary>Strength of the enemies in the province or on their way to it.</summary>
        double Threat(int province)
        {
            double sum = 0;
            foreach (var a in world.Armies)
                if (world.AtWar(Country, a.Owner) && (a.To == province || a.Target == province)) sum += Power(a);
            return sum;
        }
    }
}
