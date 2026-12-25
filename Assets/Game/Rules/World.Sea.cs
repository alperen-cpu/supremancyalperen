using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>A way by ship between two coastal provinces, from one centre to the other.</summary>
    public sealed class SeaLane
    {
        /// <summary>Provinces at the ends; <see cref="points"/> run from a to b.</summary>
        public readonly int a, b;
        /// <summary>x, y pairs in kilometres.</summary>
        public readonly double[] points;
        public readonly double length;

        public SeaLane(int a, int b, double[] points)
        {
            this.a = a;
            this.b = b;
            this.points = points;
            for (int i = 2; i < points.Length; i += 2) length += Step(i);
        }

        double Step(int i)
        {
            double x = points[i] - points[i - 2], y = points[i + 1] - points[i - 1];
            return Math.Sqrt(x * x + y * y);
        }

        /// <summary>The place a share of the way along from a to b.</summary>
        public (double x, double y) At(double share)
        {
            double left = share * length;
            for (int i = 2; i < points.Length; i += 2)
            {
                double step = Step(i);
                if (left > step && i < points.Length - 2)
                {
                    left -= step;
                    continue;
                }
                double t = step > 0 ? Math.Min(1, left / step) : 0;
                return (points[i - 2] + (points[i] - points[i - 2]) * t, points[i - 1] + (points[i + 1] - points[i - 1]) * t);
            }
            return (points[0], points[1]);
        }
    }

    /// <summary>Armies board transports by themselves wherever a sea lane leads. Warships are in World.Fleets.</summary>
    public sealed partial class World
    {
        /// <summary>A port that can be reached by ship.</summary>
        public readonly struct Port
        {
            public readonly int province;
            public readonly double km;
            public Port(int province, double km) { this.province = province; this.km = km; }
        }

        SeaLane[,] lanes;
        Port[][] ports;

        void InitSea(IReadOnlyList<SeaLane> source)
        {
            int n = owner.Length;
            lanes = new SeaLane[n, n];
            var lists = new List<Port>[n];
            for (int i = 0; i < n; i++) lists[i] = new List<Port>();
            if (source != null)
                foreach (var lane in source)
                {
                    // Neighbours walk.
                    if (Array.IndexOf(Neighbors(lane.a), lane.b) >= 0) continue;
                    lanes[lane.a, lane.b] = lanes[lane.b, lane.a] = lane;
                    lists[lane.a].Add(new Port(lane.b, lane.length));
                    lists[lane.b].Add(new Port(lane.a, lane.length));
                }
            ports = Array.ConvertAll(lists, l =>
            {
                l.Sort((x, y) => x.km != y.km ? x.km.CompareTo(y.km) : x.province.CompareTo(y.province));
                return l.ToArray();
            });
        }

        /// <summary>Ports within reach by ship, the nearest first.</summary>
        public IReadOnlyList<Port> PortsOf(int province) => ports[province];
        /// <summary>The lane between two provinces, or null where one walks.</summary>
        public SeaLane LaneOf(int a, int b) => lanes[a, b];
        public bool AtSea(Army a) => a.OnRoad && lanes[a.From, a.To] != null;
        /// <summary>Game seconds until the ships leave; 0 when they have.</summary>
        public double BoardingLeft(Army a) => AtSea(a) && a.Battle == null ? Math.Max(0, a.start - Time) : 0;

        /// <summary>Whether its ships have left the harbour.</summary>
        public bool Afloat(Army a) => AtSea(a) && (a.Battle != null ? a.held > 0 : Time >= a.start);

        /// <summary>Kilometres of one leg, by land or by sea.</summary>
        double Length(int a, int b) => lanes[a, b]?.length ?? Distance(a, b);
        double PaceOf(Army a) => AtSea(a) ? Balance.ShipSpeed : SpeedOf(a);

        /// <summary>Game hours for one leg, boarding included.</summary>
        double LegHours(Army army, int a, int b, double speed) =>
            lanes[a, b] == null ? Distance(a, b) / speed : Boarding(army) + lanes[a, b].length / Balance.ShipSpeed;

        /// <summary>Where it is right now, in kilometres.</summary>
        public (double x, double y) PointOf(Army a)
        {
            if (a.IsFleet)
            {
                var left = CourseLeft(a);
                return (left[0], left[1]);
            }
            double t = ProgressOf(a);
            var lane = lanes[a.From, a.To];
            if (lane != null) return lane.At(lane.a == a.From ? t : 1 - t);
            ProvinceSpec p = specs[a.From], q = specs[a.To];
            return (p.x + (q.x - p.x) * t, p.y + (q.y - p.y) * t);
        }
    }
}
