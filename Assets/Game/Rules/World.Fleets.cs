using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>
    /// Warships. A fleet is an army that never lands: it has its own list, sails anywhere along the net of sea lanes,
    /// may stop at sea, and fires by itself every hour whether it sails or waits. Only warships and planes can sink it.
    /// </summary>
    public sealed partial class World
    {
        readonly struct Spot
        {
            public readonly double x, y;
            /// <summary>Ends of the stretch of water it lies on.</summary>
            public readonly int a, b;
            public Spot(double x, double y, int a, int b) { this.x = x; this.y = y; this.a = a; this.b = b; }
        }

        readonly List<Army> fleets = new List<Army>();
        readonly List<(double x, double y)> water = new List<(double, double)>();
        readonly List<List<(int to, double km)>> stretches = new List<List<(int, double)>>();
        readonly List<(int a, int b)> edges = new List<(int, int)>();
        int[] harbours;

        public IReadOnlyList<Army> Fleets => fleets;
        /// <summary>Everything planes and guns may look at: armies, then fleets.</summary>
        public IEnumerable<Army> Forces
        {
            get
            {
                foreach (var a in armies) yield return a;
                foreach (var f in fleets) yield return f;
            }
        }

        /// <summary>The corners of the sea lanes, without the cities at their ends, make up the water ships sail.</summary>
        void InitFleets(IReadOnlyList<SeaLane> source)
        {
            harbours = new int[owner.Length];
            for (int p = 0; p < harbours.Length; p++) harbours[p] = -1;
            if (source == null) return;
            var known = new Dictionary<(double, double), int>();
            var joined = new HashSet<(int, int)>();
            int Node(double x, double y)
            {
                if (known.TryGetValue((x, y), out int i)) return i;
                known[(x, y)] = i = water.Count;
                water.Add((x, y));
                stretches.Add(new List<(int, double)>());
                return i;
            }
            foreach (var lane in source)
            {
                int n = lane.points.Length / 2, last = -1;
                for (int i = 1; i < n - 1; i++)
                {
                    int at = Node(lane.points[2 * i], lane.points[2 * i + 1]);
                    if (i == 1) harbours[lane.a] = at;
                    if (i == n - 2) harbours[lane.b] = at;
                    if (last >= 0 && last != at && joined.Add((Math.Min(last, at), Math.Max(last, at))))
                    {
                        double km = Far(water[last].x, water[last].y, water[at].x, water[at].y);
                        stretches[last].Add((at, km));
                        stretches[at].Add((last, km));
                        edges.Add((last, at));
                    }
                    last = at;
                }
            }
        }

        static double Far(double x, double y, double u, double v) => Math.Sqrt((x - u) * (x - u) + (y - v) * (y - v));

        public bool HasHarbour(int province) => harbours[province] >= 0;
        /// <summary>Where ships of a coastal province lie, in kilometres.</summary>
        public (double x, double y) HarbourOf(int province) => water[harbours[province]];

        int NearestHarbour(double x, double y)
        {
            int best = -1;
            double least = double.MaxValue;
            for (int p = 0; p < harbours.Length; p++)
            {
                if (harbours[p] < 0) continue;
                double km = Far(x, y, water[harbours[p]].x, water[harbours[p]].y);
                if (km >= least) continue;
                least = km;
                best = p;
            }
            return best;
        }

        /// <summary>Whether it waits in a harbour of its own country, where it is repaired.</summary>
        public bool InHarbour(Army fleet)
        {
            if (fleet.UnderWay || owner[fleet.From] != fleet.Owner) return false;
            var (x, y) = HarbourOf(fleet.From);
            return Far(x, y, fleet.course[0], fleet.course[1]) < 1;
        }

        /// <summary>x, y pairs from where the fleet is to where it is going.</summary>
        public List<double> CourseLeft(Army fleet)
        {
            var left = new List<double>();
            double sailed = SailedOf(fleet);
            var c = fleet.course;
            for (int i = 2; i < c.Count; i += 2)
            {
                double km = Far(c[i - 2], c[i - 1], c[i], c[i + 1]);
                if (sailed >= km && i < c.Count - 2)
                {
                    sailed -= km;
                    continue;
                }
                double t = km > 0 ? Math.Min(1, sailed / km) : 1;
                left.Add(c[i - 2] + (c[i] - c[i - 2]) * t);
                left.Add(c[i - 1] + (c[i + 1] - c[i - 1]) * t);
                for (; i < c.Count; i++) left.Add(c[i]);
                return left;
            }
            left.Add(c[0]);
            left.Add(c[1]);
            return left;
        }

        double SailedOf(Army fleet) => Math.Max(0, Time - fleet.start) / Hour * Balance.Speed(Unit.Warship);

        Spot NearestWater(double x, double y)
        {
            var best = new Spot(0, 0, -1, -1);
            double least = double.MaxValue;
            foreach (var (a, b) in edges)
            {
                var (ax, ay) = water[a];
                var (bx, by) = water[b];
                double dx = bx - ax, dy = by - ay, full = dx * dx + dy * dy;
                double t = full > 0 ? Math.Max(0, Math.Min(1, ((x - ax) * dx + (y - ay) * dy) / full)) : 0;
                double px = ax + dx * t, py = ay + dy * t, km = Far(x, y, px, py);
                if (km >= least) continue;
                least = km;
                best = new Spot(px, py, a, b);
            }
            return best;
        }

        /// <summary>Sends a fleet, or some ships of a waiting one, to the water closest to a point.</summary>
        /// <param name="count">Ships to send; 0 for all.</param>
        public CommandResult Sail(int country, Army fleet, double x, double y, int count, out Army moved)
        {
            moved = fleet;
            var can = PlanSail(country, fleet, x, y, count, out var course, out double seconds);
            if (can != CommandResult.Ok) return can;
            if (rehearsing) return CommandResult.Ok;
            bool part = count > 0 && count < fleet.Size;
            var (atX, atY) = PointOf(fleet);
            Rest(fleet);
            if (part)
            {
                double share = fleet.hp[(int)Unit.Warship] * count / fleet.Size;
                var some = new Army(nextArmy++, country, fleet.From) { course = new List<double> { atX, atY }, since = Time };
                some.count[(int)Unit.Warship] = count;
                some.hp[(int)Unit.Warship] = share;
                fleet.count[(int)Unit.Warship] -= count;
                fleet.hp[(int)Unit.Warship] -= share;
                fleets.Add(some);
                moved = fleet = some;
            }
            int left = fleet.From;
            if (!fleet.UnderWay) (fleet.leftX, fleet.leftY) = (atX, atY);
            fleet.course = course;
            fleet.start = Time;
            fleet.end = Time + seconds;
            fleet.From = fleet.To = fleet.Origin = NearestHarbour(course[course.Count - 2], course[course.Count - 1]);
            Schedule(new Scheduled { at = fleet.end, job = Job.Sail, army = fleet, stamp = ++fleet.stamp });
            WatchHarbours();
            ProvinceChanged?.Invoke(left);
            return CommandResult.Ok;
        }

        /// <summary>The way a fleet would take, as x, y pairs, and how long; nothing changes yet.</summary>
        public CommandResult PlanSail(int country, Army fleet, double x, double y, int count, out List<double> course, out double seconds)
        {
            course = null;
            seconds = 0;
            if (Winner >= 0 || fleet == null || !fleet.alive || !fleet.IsFleet || count < 0 || count > fleet.Size || edges.Count == 0) return CommandResult.Invalid;
            if (fleet.Owner != country) return CommandResult.NotYours;
            if (count > 0 && count < fleet.Size && fleet.UnderWay) return CommandResult.Busy;
            var goal = NearestWater(x, y);
            var (atX, atY) = PointOf(fleet);
            if (Far(atX, atY, goal.x, goal.y) < 1) return CommandResult.AlreadySo;
            course = Course(NearestWater(atX, atY), goal);
            if (course == null) return CommandResult.NoPath;
            double length = 0;
            for (int i = 2; i < course.Count; i += 2) length += Far(course[i - 2], course[i - 1], course[i], course[i + 1]);
            seconds = length / Balance.Speed(Unit.Warship) * Hour;
            // Ships at sea can always change their course.
            return fleet.UnderWay || Fuelled(country, Unit.Warship, count > 0 ? count : fleet.Size) ? CommandResult.Ok : CommandResult.NoFuel;
        }

        /// <summary>The shortest way over water, or null.</summary>
        List<double> Course(Spot from, Spot to)
        {
            var way = new List<double> { from.x, from.y };
            void Add(double x, double y)
            {
                if (Far(way[way.Count - 2], way[way.Count - 1], x, y) < 1e-6) return;
                way.Add(x);
                way.Add(y);
            }
            if (from.a == to.a && from.b == to.b)
            {
                Add(to.x, to.y);
                return way;
            }
            int n = water.Count;
            var cost = new double[n];
            var previous = new int[n];
            for (int i = 0; i < n; i++) cost[i] = double.MaxValue;
            var open = new SortedSet<(double km, int node)>();
            void Reach(int node, double km, int by)
            {
                if (km >= cost[node]) return;
                open.Remove((cost[node], node));
                cost[node] = km;
                previous[node] = by;
                open.Add((km, node));
            }
            double Gap(Spot s, int node) => Far(s.x, s.y, water[node].x, water[node].y);
            Reach(from.a, Gap(from, from.a), -1);
            Reach(from.b, Gap(from, from.b), -1);
            double best = double.MaxValue;
            int end = -1;
            while (open.Count > 0)
            {
                var (km, at) = open.Min;
                open.Remove((km, at));
                if (km >= best) break;
                if (at == to.a || at == to.b)
                {
                    double all = km + Gap(to, at);
                    if (all < best)
                    {
                        best = all;
                        end = at;
                    }
                }
                foreach (var (next, step) in stretches[at]) Reach(next, km + step, at);
            }
            if (end < 0) return null;
            var nodes = new List<int>();
            for (int i = end; i >= 0; i = previous[i]) nodes.Add(i);
            for (int i = nodes.Count - 1; i >= 0; i--) Add(water[nodes[i]].x, water[nodes[i]].y);
            Add(to.x, to.y);
            return way;
        }

        void DropAnchor(Army fleet)
        {
            var c = fleet.course;
            fleet.course = new List<double> { c[c.Count - 2], c[c.Count - 1] };
            fleet.since = Time;
            fleet.stamp++;
            Moor(fleet);
            WatchHarbours();
        }

        /// <summary>Fleets of one country waiting in the same place become one.</summary>
        void Moor(Army fleet)
        {
            foreach (var other in fleets)
            {
                if (other == fleet || other.Owner != fleet.Owner || other.UnderWay || Far(other.course[0], other.course[1], fleet.course[0], fleet.course[1]) > 1) continue;
                Rest(fleet);
                Rest(other);
                other.count[(int)Unit.Warship] += fleet.count[(int)Unit.Warship];
                other.hp[(int)Unit.Warship] += fleet.hp[(int)Unit.Warship];
                foreach (var f in flights) if (f.Target == fleet) f.Target = other;
                Remove(fleet);
                ArmyMerged?.Invoke(fleet, other);
                break;
            }
            ProvinceChanged?.Invoke(fleet.From);
        }

        void Launch(int province)
        {
            var (x, y) = HarbourOf(province);
            var fleet = new Army(nextArmy++, owner[province], province) { course = new List<double> { x, y }, since = Time };
            fleet.count[(int)Unit.Warship] = 1;
            fleet.hp[(int)Unit.Warship] = Balance.HitPoints(Unit.Warship);
            fleets.Add(fleet);
            Moor(fleet);
            WatchHarbours();
        }

        /// <summary>What a fleet fires at this hour, or null: the nearest enemy at sea, otherwise the nearest army on the coast.</summary>
        public Army FleetTarget(Army fleet)
        {
            var (x, y) = PointOf(fleet);
            Army best = null, ashore = null;
            double nearest = FleetRangeOf(fleet.Owner), coast = Balance.CoastRange;
            foreach (var a in Forces)
            {
                if (!AtWar(fleet.Owner, a.Owner)) continue;
                var (u, v) = PointOf(a);
                double km = Far(x, y, u, v);
                if (a.IsFleet || Afloat(a))
                {
                    if (km > nearest || best != null && km == nearest) continue;
                    nearest = km;
                    best = a;
                    continue;
                }
                // Troops of a coastal province are spread along its shore.
                if (!a.OnRoad && HasHarbour(a.From))
                {
                    var (hx, hy) = HarbourOf(a.From);
                    if (Far(hx, hy, u, v) <= 2 * Balance.CoastRange) km = Math.Min(km, Far(x, y, hx, hy));
                }
                if (km > coast || ashore != null && km == coast) continue;
                coast = km;
                ashore = a;
            }
            return best ?? ashore;
        }
    }
}
