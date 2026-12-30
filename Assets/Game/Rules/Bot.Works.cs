using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>How a computer country hurts the economy of its enemies and guards its own.</summary>
    internal sealed partial class Bot
    {
        /// <summary>Air defence units it wants over works that have been struck.</summary>
        const int WorksGuard = 2;
        /// <summary>Steel, oil or money worth as much as one hit point of an army.</summary>
        const double Price = 7;

        static bool OnlyFlak(Army a) => a.CountOf(Unit.AirDefence) == a.Size;

        /// <summary>Planes were lost over the works of a city.</summary>
        public void Note(Flight flight, int province, int lost)
        {
            if (flight.Owner == Country && lost > 0) flak[province] = world.Time;
        }

        /// <summary>Works in reach that are worth more than <paramref name="least"/>, or -1.</summary>
        /// <param name="coming">Damage by planes already on their way.</param>
        int WorksToWreck(int from, int planes, double least, Dictionary<int, double> coming)
        {
            int best = -1;
            for (int p = 0; p < world.ProvinceCount; p++)
            {
                bool site = world.IsSite(p) && world.KnowsProject(Country, world.OwnerOf(p), (Project)world.ProjectIn(p));
                if (!world.HasWorks(p) && !site || !world.AtWar(Country, world.OwnerOf(p)) || world.AirDistance(from, p) > world.AirRangeOf(Country) || SoonMine(p)) continue;
                bool guarded = flak.TryGetValue(p, out double seen) && world.Time - seen < World.Day;
                if (guarded && skill.sharp && planes < 5) continue;
                double down = skill.sharp || skill.retreats ? Math.Min(planes, world.FlakAt(p, Country) / Balance.HitPoints(Unit.Plane)) : 0;
                double now = Math.Min(Balance.MostWreck, world.DamageOf(p) + (coming.TryGetValue(p, out double more) ? more : 0));
                double then = Math.Min(Balance.MostWreck, now + (planes - down) * Balance.WreckPerPlane);
                // The deeper the damage the longer it lasts: the city loses the triangle under its repair.
                double lost = world.WorksOf(p) * (then * then - now * now) / (2 * Balance.RepairPerHour);
                // An hour of a rocket that does not fly is worth a battle.
                if (site) lost += (planes - down) * Price * (Launches(world.OwnerOf(p)) ? 60 : 15);
                double score = lost / Price * (guarded ? .5 : 1) - down * 4 * Balance.HitPoints(Unit.Infantry);
                if (score <= least) continue;
                least = score;
                best = p;
            }
            return best;
        }

        /// <summary>Nobody wrecks what they are about to take.</summary>
        bool SoonMine(int province)
        {
            foreach (var a in world.Armies) if (a.Owner == Country && (a.Target == province || a.From == province)) return true;
            return false;
        }

        /// <summary>Own works that have been struck and may be struck again.</summary>
        int WorksHit()
        {
            int sum = 0;
            foreach (int p in mine) if (world.DamageOf(p) > 0) sum++;
            return sum;
        }

        /// <summary>Air defence that stands over struck works, or is on its way there, stays until they are repaired.</summary>
        bool GuardsWorks(Army a) => OnlyFlak(a) && world.OwnerOf(a.Target) == Country && world.DamageOf(a.Target) > 0;

        /// <summary>Sends air defence to struck works that have none.</summary>
        void GuardWorks()
        {
            foreach (int p in mine)
            {
                if (world.DamageOf(p) <= 0 || Threat(p) > 0) continue;
                int there = 0;
                foreach (var a in world.Armies) if (a.Owner == Country && a.Target == p) there += a.CountOf(Unit.AirDefence);
                if (there >= WorksGuard) continue;
                Army from = null;
                double least = 24;
                foreach (var a in free)
                {
                    if (a.OnRoad || a.From == p || a.CountOf(Unit.AirDefence) == 0 || world.OwnerOf(a.From) == Country && world.DamageOf(a.From) > 0) continue;
                    double hours = Hours(a, p);
                    if (hours >= least) continue;
                    least = hours;
                    from = a;
                }
                if (from == null) continue;
                var part = new int[Balance.UnitCount];
                part[(int)Unit.AirDefence] = Math.Min(WorksGuard - there, from.CountOf(Unit.AirDefence));
                Send(from, p, part);
            }
            free.RemoveAll(a => !a.Alive || GuardsWorks(a));
        }

        /// <summary>The enemy harbour most worth closing with this fleet, if better than <paramref name="least"/>; -1 for none.</summary>
        int HarbourToClose(Army fleet, double own, ref double least)
        {
            int best = -1;
            var (x, y) = world.PointOf(fleet);
            for (int p = 0; p < world.ProvinceCount; p++)
            {
                if (!world.HasHarbour(p) || !world.AtWar(Country, world.OwnerOf(p)) || SoonMine(p)) continue;
                var (u, v) = world.HarbourOf(p);
                double km = Math.Sqrt((x - u) * (x - u) + (y - v) * (y - v));
                // One fleet is enough for a harbour.
                if (km > Hunt || world.BlockaderOf(p) >= 0 && km > Balance.BlockadeRange) continue;
                double danger = 0;
                foreach (var f in world.Fleets)
                {
                    if (!world.AtWar(Country, f.Owner)) continue;
                    var (a, b) = world.PointOf(f);
                    if (Math.Sqrt((a - u) * (a - u) + (b - v) * (b - v)) < 1.5 * world.FleetRangeOf(f.Owner)) danger += Ships(f);
                }
                if (skill.retreats && danger > 1.1 * own) continue;
                double score = 24 * (1 - Balance.BlockadeYield) * (world.MoneyOf(p) + world.WorksOf(p)) / Price / (1 + km / 300);
                // Once there it stays: a harbour closed for an hour hurts nobody.
                if (km <= Balance.BlockadeRange) score *= 3;
                if (score <= least) continue;
                least = score;
                best = p;
            }
            return best;
        }

        /// <summary>Whether this fleet closes one of its own harbours.</summary>
        bool ClosesMine(Army fleet)
        {
            foreach (int p in mine)
            {
                if (world.BlockaderOf(p) != fleet.Owner) continue;
                var (x, y) = world.HarbourOf(p);
                var (u, v) = world.PointOf(fleet);
                if (Math.Sqrt((x - u) * (x - u) + (y - v) * (y - v)) <= Balance.BlockadeRange) return true;
            }
            return false;
        }
    }
}
