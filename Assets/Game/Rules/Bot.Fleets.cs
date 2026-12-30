using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>What a computer country does with warships: hunt transports, guard its coast, shell the enemy's.</summary>
    internal sealed partial class Bot
    {
        /// <summary>Kilometres within which a fleet looks for work.</summary>
        const double Hunt = 1200;

        double Ships(Army fleet) => fleet.CountOf(Unit.Warship) * world.HealthOf(fleet);

        /// <summary>Whether an enemy could come by ship, or is at sea already.</summary>
        bool SeaFoe()
        {
            foreach (int p in mine)
                foreach (var port in world.PortsOf(p))
                {
                    if (port.km > NearSea) break;
                    int c = world.OwnerOf(port.province);
                    if (playable[c] && world.AtWar(Country, c)) return true;
                }
            return false;
        }

        double Between(Army a, Army b)
        {
            var (x, y) = world.PointOf(a);
            var (u, v) = world.PointOf(b);
            return Math.Sqrt((x - u) * (x - u) + (y - v) * (y - v));
        }

        void SendFleets()
        {
            foreach (var fleet in new List<Army>(world.Fleets))
            {
                if (fleet.Owner != Country || !fleet.Alive) continue;
                double health = world.HealthOf(fleet), own = 0;
                foreach (var f in world.Fleets) if (f.Owner == Country && Between(f, fleet) < world.FleetRangeOf(Country)) own += Ships(f);
                // Once in the yard it stays until it is fit again.
                if (health < .4 || health < .9 && world.InHarbour(fleet))
                {
                    GoHome(fleet);
                    continue;
                }
                Army prey = null;
                double best = 0;
                foreach (var a in world.Forces)
                {
                    if (!world.AtWar(Country, a.Owner)) continue;
                    bool sea = a.IsFleet || world.AtSea(a);
                    if (!sea && (a.OnRoad || !world.HasHarbour(a.From))) continue;
                    double km = Between(fleet, a);
                    if (km > Hunt) continue;
                    double danger = 0;
                    foreach (var f in world.Fleets) if (world.AtWar(Country, f.Owner) && Between(f, a) < 1.5 * world.FleetRangeOf(f.Owner)) danger += Ships(f);
                    if (skill.retreats && danger > 1.1 * own) continue;
                    double score = Math.Min(HitPoints(a), 1500) * (a.IsFleet ? 1.5 : !sea ? a.Battle != null ? .4 : .15 : world.OwnerOf(a.Target) == Country ? 2.5 : 1) / (1 + km / 300);
                    if (a.IsFleet && ClosesMine(a)) score *= 2;
                    if (score <= best) continue;
                    best = score;
                    prey = a;
                }
                int harbour = HarbourToClose(fleet, own, ref best);
                if (harbour >= 0)
                {
                    var (x, y) = world.HarbourOf(harbour);
                    Steer(fleet, x, y);
                }
                else if (prey == null) GoHome(fleet);
                else if (prey.IsFleet || world.AtSea(prey))
                {
                    if (Between(fleet, prey) < .6 * world.FleetRangeOf(Country)) continue;
                    var (x, y) = world.PointOf(prey);
                    Steer(fleet, x, y);
                }
                else if (world.FleetTarget(fleet) != prey)
                {
                    var (x, y) = world.HarbourOf(prey.From);
                    Steer(fleet, x, y);
                }
            }
        }

        void GoHome(Army fleet)
        {
            int home = -1;
            double least = Never;
            var (x, y) = world.PointOf(fleet);
            foreach (int p in mine)
            {
                if (!world.HasHarbour(p) || Threat(p) > 0) continue;
                var (u, v) = world.HarbourOf(p);
                double km = Math.Sqrt((x - u) * (x - u) + (y - v) * (y - v));
                if (km >= least) continue;
                least = km;
                home = p;
            }
            if (home < 0) return;
            var (hx, hy) = world.HarbourOf(home);
            Steer(fleet, hx, hy);
        }

        /// <summary>Gives no new order for a goal that moved only a little.</summary>
        void Steer(Army fleet, double x, double y)
        {
            var course = fleet.course;
            double u = course[course.Count - 2] - x, v = course[course.Count - 1] - y;
            if (u * u + v * v > 50 * 50) world.Sail(Country, fleet, x, y, 0, out _);
        }

        /// <summary>Hours a voyage counts longer because enemy warships lie along the lane.</summary>
        double Peril(int from, int to)
        {
            if (peril.TryGetValue((from, to), out double sum)) return sum;
            var lane = world.LaneOf(from, to);
            foreach (var f in world.Fleets)
            {
                if (!world.AtWar(Country, f.Owner)) continue;
                var (x, y) = world.PointOf(f);
                for (int i = 0; i <= 4; i++)
                {
                    var (u, v) = lane.At(i / 4d);
                    if ((x - u) * (x - u) + (y - v) * (y - v) > world.FleetRangeOf(f.Owner) * world.FleetRangeOf(f.Owner)) continue;
                    sum += 4 * Ships(f);
                    break;
                }
            }
            return peril[(from, to)] = sum;
        }
    }
}
