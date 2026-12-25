using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>Where a computer country puts its artillery: within range of the enemy, never at the front of an attack.</summary>
    internal sealed partial class Bot
    {
        static bool OnlyGuns(Army a) => a.CountOf(Unit.Artillery) == a.Size;

        /// <summary>Whether guns in some safe province would have several enemies to fire at.</summary>
        bool GunsHavePrey()
        {
            foreach (int p in mine)
            {
                if (Threat(p) > 0) continue;
                double prey = 0;
                foreach (var a in world.Armies)
                    if (world.AtWar(Country, a.Owner) && !a.OnRoad && world.AirDistance(p, a) <= world.ShellRangeOf(Country)) prey += HitPoints(a);
                if (prey >= 5 * Balance.HitPoints(Unit.Infantry)) return true;
            }
            return false;
        }

        void PlaceGuns()
        {
            var batteries = new List<Army>();
            foreach (var a in world.Armies) if (a.Owner == Country && a.Battle == null && !a.OnRoad && a.CountOf(Unit.Artillery) > 0) batteries.Add(a);
            if (batteries.Count == 0) return;
            var worth = new Dictionary<int, double>();
            foreach (int p in mine)
            {
                double prey = 0;
                foreach (var a in world.Armies)
                    if (world.AtWar(Country, a.Owner) && world.AirDistance(p, a) <= world.ShellRangeOf(Country)) prey += HitPoints(a);
                worth[p] = Math.Min(prey, 400) / 400 + 100 / (100 + Front(p));
            }
            var threats = Threats();
            var shields = new double[world.ProvinceCount];
            foreach (var guns in batteries)
            {
                // Counted anew for every battery: the one before may have left.
                Array.Clear(shields, 0, shields.Length);
                foreach (var a in world.Armies) if (a != guns && a.Owner == Country && !a.OnRoad) shields[a.From] += Power(a);
                shields[guns.From] += Power(guns) - guns.CountOf(Unit.Artillery) * world.HealthOf(guns);
                double Score(int p) => threats[p] > 1.2 * shields[p] ? 0 : worth[p];
                int best = -1;
                // Moving has to be worth the hours in which they cannot fire.
                double most = worth.ContainsKey(guns.From) ? 1.25 * Score(guns.From) : 0;
                foreach (int p in mine)
                {
                    // The way there only lowers the score, and finding it is slow in a big country.
                    double score = Score(p);
                    if (p == guns.From || score <= most) continue;
                    double least = .99 * world.Distance(guns.From, p) / Math.Max(Pace, Balance.ShipSpeed);
                    if (least > 24 || score / (1 + least / 12) <= most) continue;
                    double hours = Hours(guns, p);
                    if (hours > 24) continue;
                    score /= 1 + hours / 12;
                    if (score <= most) continue;
                    most = score;
                    best = p;
                }
                if (best < 0) continue;
                var part = new int[Balance.UnitCount];
                part[(int)Unit.Artillery] = guns.CountOf(Unit.Artillery);
                Send(guns, best, part);
            }
        }
    }
}
