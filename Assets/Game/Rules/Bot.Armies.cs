using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>Where a computer country sends its armies.</summary>
    internal sealed partial class Bot
    {
        /// <summary>Troops added up for a forecast.</summary>
        sealed class Force
        {
            public readonly double[] hp = new double[Balance.UnitCount];
            /// <summary>The same hit points, each times how much harder the unit hits and how much more it stands thanks to generals and research.</summary>
            readonly double[] fierce = new double[Balance.UnitCount], tough = new double[Balance.UnitCount];
            double sheltered;

            public Force Add(World world, Army a)
            {
                double health = world.HealthOf(a);
                for (int u = 0; u < hp.Length; u++)
                {
                    double more = a.CountOf((Unit)u) * Balance.HitPoints((Unit)u) * health;
                    if (more <= 0) continue;
                    Put(world, a.Owner, u, more, u == (int)Unit.Tank ? 1 + World.TalentOf(a, GeneralKind.Celik) : 1);
                    sheltered += more * World.TalentOf(a, GeneralKind.Kaya);
                }
                return this;
            }

            /// <summary>Adds units of one kind by their hit points.</summary>
            public void Put(World world, int owner, int u, double more, double talent = 1)
            {
                hp[u] += more;
                fierce[u] += more * talent * world.Force(owner, (Unit)u);
                tough[u] += more * world.Toughness(owner, (Unit)u);
            }

            /// <summary>How much harder its units of this kind hit, and how much more they stand.</summary>
            public double Fierce(int u) => hp[u] > 0 ? fierce[u] / hp[u] : 1;
            public double Tough(int u) => hp[u] > 0 ? tough[u] / hp[u] : 1;
            /// <summary>Share of the fire that hits it while it defends.</summary>
            public double Cover => sheltered > 0 ? 1 - sheltered / Total : 1;

            public double Total
            {
                get
                {
                    double sum = 0;
                    foreach (double h in hp) sum += h;
                    return sum;
                }
            }
        }

        /// <summary>Marches longer than this many hours are not worth planning, and the pace it plans with.</summary>
        const double Horizon = 60, Pace = 60;

        readonly List<Army> free = new List<Army>();
        readonly Dictionary<int, double[]> reach = new Dictionary<int, double[]>();
        /// <summary>Extra hours of lanes looked at in this turn, by both ends.</summary>
        readonly Dictionary<(int from, int to), double> peril = new Dictionary<(int from, int to), double>();

        double Boarding => world.Has(Country, Tech.Landing) ? Balance.QuickBoardingHours : Balance.BoardingHours;

        double FortCover(int province) => 1 - Balance.FortCover * world.LevelOf(province, Building.Fort);

        /// <summary>
        /// Plays the battle out on paper. Above zero: the share of its strength the attacker keeps. Below zero: what the defender keeps.
        /// </summary>
        static double Forecast(Force attacker, Force defender, double cover)
        {
            double[] a = (double[])attacker.hp.Clone(), d = (double[])defender.hp.Clone();
            double fullA = attacker.Total, fullD = defender.Total, nowA = fullA, nowD = fullD;
            if (fullD <= 0) return 1;
            if (fullA <= 0) return -1;
            double[] fierceA = new double[a.Length], fierceD = new double[a.Length], toughA = new double[a.Length], toughD = new double[a.Length];
            for (int u = 0; u < a.Length; u++)
            {
                (fierceA[u], toughA[u]) = (attacker.Fierce(u), attacker.Tough(u));
                (fierceD[u], toughD[u]) = (defender.Fierce(u), defender.Tough(u));
            }
            cover *= defender.Cover;
            for (int round = 0; round < 72 && nowA > 1e-6 && nowD > 1e-6; round++)
            {
                var onD = Fire(a, d, nowD, true, cover, fierceA, toughD);
                var onA = Fire(d, a, nowA, false, 1, fierceD, toughA);
                nowA = Take(a, onA);
                nowD = Take(d, onD);
            }
            return nowD <= 1e-6 ? nowA / fullA : -nowD / fullD;
        }

        static double[] Fire(double[] from, double[] to, double total, bool attacking, double cover, double[] fierce, double[] tough)
        {
            var damage = new double[from.Length];
            double units = 0;
            for (int s = 0; s < from.Length; s++) units += Math.Ceiling(from[s] / Balance.HitPoints((Unit)s) - 1e-9);
            double massed = Balance.Massed(units);
            for (int u = 0; u < damage.Length; u++)
            {
                double fire = 0;
                for (int s = 0; s < damage.Length; s++) fire += Math.Ceiling(from[s] / Balance.HitPoints((Unit)s) - 1e-9) * Balance.Fire((Unit)s, (Unit)u, attacking) * fierce[s];
                damage[u] = fire * massed * to[u] / total * cover / tough[u];
            }
            return damage;
        }

        static double Take(double[] hp, double[] damage)
        {
            double left = 0;
            for (int u = 0; u < hp.Length; u++) left += hp[u] = Math.Max(0, hp[u] - damage[u]);
            return left;
        }

        // ---- Orders of the hour ----

        void Command()
        {
            reach.Clear();
            peril.Clear();
            Raid();
            free.Clear();
            foreach (var a in world.Armies) if (a.Owner == Country && a.Battle == null && !OnlyGuns(a)) free.Add(a);
            foreach (var b in new List<Battle>(world.Battles)) Lead(b);
            if (foes.Count > 0) Defend();
            if (foes.Count > 0 && !neutral) PlaceGuns();
            SendFleets();
            if (neutral) return;
            free.RemoveAll(a => world.HealthOf(a) < .5);
            if (foes.Count > 0) Attack();
            else if (target >= 0) Gather(Staging(p => world.OwnerOf(p) == target));
        }

        /// <summary>
        /// Game hours from every province to this one, walking and sailing only through its own and allied land.
        /// </summary>
        double[] Reach(int goal)
        {
            if (reach.TryGetValue(goal, out var hours)) return hours;
            int n = world.ProvinceCount;
            bool perils = false;
            foreach (var f in world.Fleets) perils |= world.AtWar(Country, f.Owner);
            hours = new double[n];
            var done = new bool[n];
            for (int i = 0; i < n; i++) hours[i] = Never;
            hours[goal] = 0;
            nearest.Clear();
            Push(0, goal);
            while (nearest.Count > 0)
            {
                int at = Pop();
                if (done[at]) continue;
                done[at] = true;
                foreach (int next in world.NeighborsOf(at)) Try(next, world.Distance(at, next) / Pace);
                foreach (var port in world.PortsOf(at))
                {
                    double leg = Boarding + port.km / Balance.ShipSpeed;
                    if (hours[at] + leg > Horizon) break;
                    if (done[port.province] || hours[at] + leg >= hours[port.province]) continue;
                    if (perils) leg += Peril(at, port.province);
                    Try(port.province, leg);
                }
                void Try(int next, double leg)
                {
                    double sum = hours[at] + leg;
                    if (done[next] || sum >= hours[next] || !Friendly(next)) return;
                    hours[next] = sum;
                    if (sum <= Horizon) Push(sum, next);
                }
            }
            return reach[goal] = hours;
        }

        /// <summary>Provinces the search has yet to look at, the nearest on top of the heap.</summary>
        readonly List<(double hours, int province)> nearest = new List<(double hours, int province)>();

        void Push(double hours, int province)
        {
            int i = nearest.Count;
            nearest.Add((hours, province));
            for (int up; i > 0 && nearest[up = (i - 1) / 2].hours > hours; i = up) nearest[i] = nearest[up];
            nearest[i] = (hours, province);
        }

        int Pop()
        {
            int top = nearest[0].province, last = nearest.Count - 1;
            var moved = nearest[last];
            nearest.RemoveAt(last);
            if (last == 0) return top;
            int i = 0;
            for (int next; (next = 2 * i + 1) < last; i = next)
            {
                if (next + 1 < last && nearest[next + 1].hours < nearest[next].hours) next++;
                if (nearest[next].hours >= moved.hours) break;
                nearest[i] = nearest[next];
            }
            nearest[i] = moved;
            return top;
        }

        bool Friendly(int province) => world.OwnerOf(province) == Country || world.RelationOf(world.OwnerOf(province), Country) == Relation.Alliance;

        /// <summary>Rough game hours to get there; endless when there is no way.</summary>
        double Hours(Army a, int to)
        {
            double rest = a.To == to ? 0 : Reach(to)[a.To];
            return rest == Never ? Never : rest + world.LegLeft(a);
        }

        bool Send(Army a, int to, int[] part = null)
        {
            if (part == null && (a.OnRoad ? a.Target == to : a.From == to)) return true;
            return world.Move(Country, a, to, part, out _) == CommandResult.Ok;
        }

        /// <summary>The army leaves, except for a guard in the capital and the guns, which go their own ways.</summary>
        void March(Army a, int to)
        {
            if (!a.OnRoad && a.From != to && world.OwnerOf(a.From) == Country)
            {
                int guard = world.IsCapital(a.From) ? Math.Min(Total ? 12 : By(1, 2, 4), a.CountOf(Unit.Infantry)) : 0, stay = guard + a.CountOf(Unit.Artillery);
                if (stay == a.Size) return;
                if (stay > 0)
                {
                    Send(a, to, new[] { a.CountOf(Unit.Infantry) - guard, a.CountOf(Unit.Tank), 0, 0, a.CountOf(Unit.AirDefence), 0 });
                    return;
                }
            }
            Send(a, to);
        }

        /// <summary>Helps a battle that can be won and leaves one that cannot.</summary>
        void Lead(Battle battle)
        {
            Force us = new Force(), them = new Force();
            var own = new List<Army>();
            foreach (var a in battle.Armies)
            {
                if (a.Owner == Country) own.Add(a);
                if (world.AtWar(a.Owner, Country)) them.Add(world, a);
                else if (a.Owner == Country || world.RelationOf(Country, a.Owner) == Relation.Alliance) us.Add(world, a);
            }
            if (own.Count == 0) return;
            bool storming = world.IsAttacking(own[0]);
            int place = battle.Province;
            double Result() => storming ? Forecast(us, them, 1) : -Forecast(them, us, place >= 0 ? FortCover(place) : 1);
            if (Result() > 0) return;

            if (place >= 0)
            {
                var help = new List<Army>();
                foreach (var a in ByArrival(place, 8))
                {
                    help.Add(a);
                    us.Add(world, a);
                    if (Result() <= 0) continue;
                    foreach (var h in help)
                    {
                        March(h, place);
                        free.Remove(h);
                    }
                    return;
                }
            }
            if (!skill.retreats || !storming && place >= 0 && (world.IsCapital(place) || neutral || Result() > -.5)) return;
            foreach (var a in own)
            {
                int way = -1;
                var ways = new List<int>(a.OnRoad ? new[] { a.From, a.To } : world.NeighborsOf(a.From));
                if (!a.OnRoad && a.Origin != a.From) ways.Add(a.Origin);
                foreach (int n in ways)
                    if (world.OwnerOf(n) == Country && Threat(n) == 0 && (way < 0 || n == a.Origin)) way = n;
                if (way >= 0) Send(a, way);
            }
        }

        List<Army> ByArrival(int place, double within)
        {
            var list = new List<(double hours, Army army)>();
            foreach (var a in free)
            {
                double h = Hours(a, place);
                if (h <= within) list.Add((h, a));
            }
            list.Sort((x, y) => x.hours != y.hours ? x.hours.CompareTo(y.hours) : x.army.Id.CompareTo(y.army.Id));
            return list.ConvertAll(x => x.army);
        }

        /// <summary>Brings enough troops to provinces the enemy is marching on, the capital first.</summary>
        void Defend()
        {
            var threatened = mine.FindAll(p => Threat(p) > 0);
            threatened.Sort((a, b) => Worth(a) != Worth(b) ? Worth(b).CompareTo(Worth(a)) : a.CompareTo(b));
            foreach (int p in threatened)
            {
                var attackers = new Force();
                double arrival = Never;
                foreach (var a in world.Armies)
                    if (a.Battle == null && world.AtWar(Country, a.Owner) && (a.To == p || a.Target == p))
                    {
                        attackers.Add(world, a);
                        arrival = Math.Min(arrival, world.TimeLeft(a) / World.Hour);
                    }
                if (attackers.Total <= 0) continue;
                var defenders = new Force();
                var chosen = new List<Army>();
                foreach (var a in ByArrival(p, arrival + 3))
                {
                    chosen.Add(a);
                    if (Forecast(attackers, defenders.Add(world, a), FortCover(p)) > 0) continue;
                    foreach (var c in chosen)
                    {
                        Send(c, p);
                        free.Remove(c);
                    }
                    break;
                }
            }
        }

        double Worth(int province) =>
            1 + (world.IsCapital(province) ? 3 : 0) + (world.CoreOf(province) == Country ? 1 : 0) + world.LevelOf(province, Building.Factory) + world.YieldOf(province, Resource.Money) / 200
            + (world.IsOil(province) ? 5 : 0) + (world.IsStronghold(province) || Total && world.IsCapital(province) ? 4 : 0);

        /// <summary>Enemies an attack on the province would meet.</summary>
        Force Defenders(int province)
        {
            var force = new Force();
            foreach (var a in world.Armies)
            {
                if (!world.AtWar(Country, a.Owner)) continue;
                bool there = !a.OnRoad && a.From == province || a.To == province || a.Target == province;
                if (there) force.Add(world, a);
                else if (skill.sharp && !a.OnRoad && a.Battle == null && a.Size > 2 && Touch(a.From, province))
                    for (int u = 0; u < force.hp.Length; u++) force.Put(world, a.Owner, u, .5 * a.CountOf((Unit)u) * Balance.HitPoints((Unit)u));
            }
            return force;
        }

        bool Touch(int a, int b)
        {
            foreach (int n in world.NeighborsOf(a)) if (n == b) return true;
            return false;
        }

        void Attack()
        {
            var goals = new List<(double score, int province, Force force)>();
            for (int p = 0; p < world.ProvinceCount; p++)
            {
                if (!world.AtWar(Country, world.OwnerOf(p))) continue;
                double hours = Never;
                foreach (var a in free) hours = Math.Min(hours, Hours(a, p));
                if (hours > 24) continue;
                var force = Defenders(p);
                for (int u = 0; u < force.hp.Length; u++) force.hp[u] = Misjudged(force.hp[u]);
                goals.Add((Worth(p) / (1 + force.Total / 60) / (1 + hours / 6), p, force));
            }
            goals.Sort((x, y) => x.score != y.score ? y.score.CompareTo(x.score) : x.province.CompareTo(y.province));
            foreach (var (_, goal, force) in goals)
            {
                if (free.Count == 0) return;
                if (force.Total <= 0 && skill.sharp && Detach(goal)) continue;
                var near = ByArrival(goal, 24);
                if (skill.retreats && near.Count > 0 && Part(near[0], goal, force)) continue;
                Force us = new Force();
                var chosen = new List<Army>();
                bool enough = false;
                foreach (var a in near)
                {
                    chosen.Add(a);
                    enough = Forecast(us.Add(world, a), force, 1) >= skill.margin;
                    if (enough) break;
                }
                if (!enough) continue;
                Launch(goal, force, chosen);
                foreach (var a in chosen) free.Remove(a);
            }
            // Too weak everywhere: draw together near the enemy and wait for more.
            if (free.Count > 1) Gather(Staging(p => world.AtWar(Country, world.OwnerOf(p))));
        }

        /// <summary>A big army sends only as much as the goal takes; the rest stays free for another one.</summary>
        bool Part(Army a, int goal, Force force)
        {
            if (a.OnRoad || a.Size < 8 || force.Total <= 0) return false;
            for (int k = 2; k <= 4; k++)
            {
                int[] part = { a.CountOf(Unit.Infantry) * k / 6, a.CountOf(Unit.Tank) * k / 6, 0, 0, a.CountOf(Unit.AirDefence) * k / 6, 0 };
                var us = new Force();
                for (int u = 0; u < part.Length; u++) us.Put(world, Country, u, part[u] * Balance.HitPoints((Unit)u) * world.HealthOf(a));
                if (Forecast(us, force, 1) >= Math.Max(.5, skill.margin)) return Send(a, goal, part);
            }
            return false;
        }

        /// <summary>A small party is enough for an empty province.</summary>
        bool Detach(int goal)
        {
            foreach (var a in ByArrival(goal, 12))
            {
                if (a.OnRoad || a.Size < 6) continue;
                int tanks = Math.Min(1, a.CountOf(Unit.Tank)), infantry = Math.Min(2 - 2 * tanks, a.CountOf(Unit.Infantry));
                return tanks + infantry > 0 && Send(a, goal, new[] { infantry, tanks, 0, 0, 0, 0 });
            }
            return false;
        }

        /// <summary>Attacks at once when those next to the goal are enough, otherwise they meet next to it first.</summary>
        void Launch(int goal, Force force, List<Army> chosen)
        {
            int staging = -1;
            double most = -1;
            void Consider(int n, double leg)
            {
                if (world.OwnerOf(n) != Country || Threat(n) > 0) return;
                double here = 0;
                foreach (var a in chosen) here += Power(a) / (1 + leg + Hours(a, n));
                if (here <= most) return;
                most = here;
                staging = n;
            }
            foreach (int n in world.NeighborsOf(goal)) Consider(n, world.Distance(n, goal) / Pace);
            foreach (var port in world.PortsOf(goal))
                if (port.km <= 1.5 * NearSea) Consider(port.province, Boarding + port.km / Balance.ShipSpeed);
            var ready = new Force();
            foreach (var a in chosen)
                if (staging < 0 || a.Target == goal || !a.OnRoad && a.From == staging) ready.Add(world, a);
            bool go = chosen.Count == 1 || Forecast(ready, force, 1) >= skill.margin;
            foreach (var a in chosen)
            {
                if (go && (staging < 0 || chosen.Count == 1 || a.Target == goal || !a.OnRoad && a.From == staging)) March(a, goal);
                else if (staging >= 0) March(a, staging);
            }
        }

        /// <summary>The own province next to such land that most free troops can reach soonest.</summary>
        int Staging(Func<int, bool> beside)
        {
            int best = -1;
            double most = 0;
            foreach (int p in mine)
            {
                if (!Beside(p, beside) || Threat(p) > 0) continue;
                double sum = 0;
                foreach (var a in free)
                {
                    double h = Hours(a, p);
                    if (h < Never) sum += Power(a) / (4 + h);
                }
                if (sum <= most) continue;
                most = sum;
                best = p;
            }
            return best;
        }

        void Gather(int place)
        {
            if (place < 0) return;
            foreach (var a in free.ToArray())
                if (Hours(a, place) < Never) March(a, place);
        }

        /// <summary>Share of its strength standing in the one province where most of it is.</summary>
        double Gathered()
        {
            double most = 0;
            foreach (var a in world.Armies)
                if (a.Owner == Country && !a.OnRoad) most = Math.Max(most, Power(a));
            return most / Math.Max(1, power);
        }
    }
}
