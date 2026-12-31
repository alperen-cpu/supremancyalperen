using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>Lorries or freighters that go back and forth between a city of one country and a city of another.</summary>
    public sealed class TradeRoute
    {
        public int Id { get; internal set; }
        /// <summary>The two countries: the one that asked, and the one that said yes.</summary>
        public int A { get; internal set; }
        public int B { get; internal set; }
        /// <summary>A city of <see cref="A"/> and one of <see cref="B"/>.</summary>
        public int From { get; internal set; }
        public int To { get; internal set; }
        public bool Sea { get; internal set; }
        /// <summary>Money both countries get per game hour while it is open.</summary>
        public double Gain { get; internal set; }
        /// <summary>Nothing comes through.</summary>
        public bool Shut { get; internal set; }
        /// <summary>Game time until which it stays shut because warships hit a freighter.</summary>
        public double ShutUntil { get; internal set; }
        /// <summary>How far along the way, from 0 to 1, a freighter was hit; 0 while it is closed for another reason.</summary>
        public double Cut { get; internal set; }
        /// <summary>By land the provinces it leads through, both ends included; empty by sea.</summary>
        internal readonly List<int> path = new List<int>();
        public IReadOnlyList<int> Path => path;
        internal List<double> course;

        public bool Of(int country) => A == country || B == country;
        public int Other(int country) => A == country ? B : A;
        public int CityOf(int country) => A == country ? From : To;
    }

    /// <summary>One country asks another to trade.</summary>
    public readonly struct Bid
    {
        public readonly int from, to;
        /// <summary>The city of the other country the route should lead to.</summary>
        public readonly int city;
        /// <summary>Game time at which it lapses unanswered.</summary>
        public readonly double until;

        public Bid(int from, int to, int city, double until) => (this.from, this.to, this.city, this.until) = (from, to, city, until);
    }

    /// <summary>
    /// Trade: two countries that are not at war open one route between two of their cities, and both earn from it. The longer the way and
    /// the better the industry at its ends, the more. War ends it, and enemies on the way close it.
    /// </summary>
    public sealed partial class World
    {
        readonly List<TradeRoute> trades = new List<TradeRoute>();
        readonly List<Bid> bids = new List<Bid>();
        int nextTrade = 1;
        /// <summary>Kilometres from the warship to the freighter it hits.</summary>
        const double Shot = 110;

        public IReadOnlyList<TradeRoute> Trades => trades;
        public IReadOnlyList<Bid> Bids => bids;

        public event Action<Bid> BidMade;
        public event Action<Bid, bool> BidAnswered;
        /// <summary>A bid came, was answered or lapsed.</summary>
        public event Action BidsChanged;
        public event Action<TradeRoute> TradeOpened;
        /// <summary>Route, and the country that ended it, or -1 when a city was lost.</summary>
        public event Action<TradeRoute, int> TradeEnded;
        /// <summary>Route, and the country whose warships hit a freighter, or -1 when it is only closed or open again.</summary>
        public event Action<TradeRoute, int> TradeChanged;

        /// <summary>Only a free match has it.</summary>
        public bool HasTrade => Plan == null;
        /// <summary>How many routes a country may have at once.</summary>
        public int TradeLimitOf(int country) => Balance.TradeRoutes + (HasBuilt(country, Project.Port) ? 1 : 0);

        public int CountTrades(int country)
        {
            int sum = 0;
            foreach (var t in trades) if (t.Of(country)) sum++;
            return sum;
        }

        /// <summary>The route between two countries, or null.</summary>
        public TradeRoute TradeOf(int a, int b)
        {
            foreach (var t in trades) if (t.Of(a) && t.Of(b)) return t;
            return null;
        }

        /// <summary>What a country gets from trade per game hour right now.</summary>
        public double TradeIncomeOf(int country)
        {
            double sum = 0;
            foreach (var t in trades) if (!t.Shut && t.Of(country)) sum += t.Gain;
            return sum;
        }

        /// <summary>x, y pairs of a route by sea from <see cref="TradeRoute.From"/> to <see cref="TradeRoute.To"/>.</summary>
        public IReadOnlyList<double> CourseOf(TradeRoute t) => t.course ??= Between(t.From, t.To);

        List<double> Between(int harbour, int other)
        {
            if (harbours[harbour] < 0 || harbours[other] < 0) return null;
            var (x, y) = HarbourOf(harbour);
            var (u, v) = HarbourOf(other);
            return Course(NearestWater(x, y), NearestWater(u, v));
        }

        static double LengthOf(List<double> course)
        {
            double km = 0;
            for (int i = 2; i < course.Count; i += 2) km += Far(course[i - 2], course[i - 1], course[i], course[i + 1]);
            return km;
        }

        double GainOf(double km, int from, int to) =>
            (Balance.TradeMoney + Balance.TradePerKm * Math.Min(km, Balance.TradeFar)) * (1 + Balance.TradeIndustry * (levels[from, (int)Building.Industry] + levels[to, (int)Building.Industry]));

        /// <summary>The route from the nearest own city to this one; nothing changes yet.</summary>
        public CommandResult PlanTrade(int country, int city, out TradeRoute route)
        {
            route = null;
            if (!HasTrade || !Valid(country, city) || fallen[country]) return CommandResult.Invalid;
            int other = owner[city];
            if (other == country) return CommandResult.SameCountry;
            if (AtWar(country, other)) return CommandResult.WarInTheWay;
            if (TradeOf(country, other) != null) return CommandResult.AlreadySo;
            if (CountTrades(country) >= TradeLimitOf(country)) return CommandResult.TradeFull;
            if (CountTrades(other) >= TradeLimitOf(other)) return CommandResult.PartnerFull;
            if (IsOccupied(city)) return CommandResult.NotYours;
            route = ByLand(country, city, out double land);
            var ship = BySea(country, city, out double sea);
            if (ship != null && sea < land) (route, land) = (ship, sea);
            if (route == null) return CommandResult.NoPath;
            route.Gain = GainOf(land, route.From, route.To);
            return CommandResult.Ok;
        }

        TradeRoute ByLand(int country, int city, out double km)
        {
            km = double.MaxValue;
            int n = owner.Length, other = owner[city];
            var cost = new double[n];
            var towards = new int[n];
            var done = new bool[n];
            for (int i = 0; i < n; i++) (cost[i], towards[i]) = (double.MaxValue, -1);
            cost[city] = 0;
            while (true)
            {
                int at = -1;
                for (int i = 0; i < n; i++) if (!done[i] && cost[i] <= Balance.TradeReach && (at < 0 || cost[i] < cost[at])) at = i;
                if (at < 0) return null;
                done[at] = true;
                if (owner[at] == country && !IsOccupied(at))
                {
                    km = cost[at];
                    var t = new TradeRoute { A = country, B = other, From = at, To = city };
                    for (int p = at; p >= 0; p = towards[p]) t.path.Add(p);
                    return t;
                }
                foreach (int next in Neighbors(at))
                {
                    if (AtWar(owner[next], country) || AtWar(owner[next], other)) continue;
                    double all = cost[at] + Distance(at, next);
                    if (all < cost[next]) (cost[next], towards[next]) = (all, at);
                }
            }
        }

        TradeRoute BySea(int country, int city, out double km)
        {
            km = double.MaxValue;
            if (harbours[city] < 0) return null;
            var (x, y) = HarbourOf(city);
            // The way by water is long to reckon, so only the harbours that look nearest are tried.
            var near = new List<(double km, int province)>();
            for (int p = 0; p < owner.Length; p++)
            {
                if (owner[p] != country || harbours[p] < 0 || IsOccupied(p)) continue;
                var (u, v) = HarbourOf(p);
                near.Add((Far(x, y, u, v), p));
            }
            near.Sort();
            TradeRoute best = null;
            for (int i = 0; i < near.Count && i < 3 && near[i].km < Math.Min(km, Balance.TradeReach); i++)
            {
                var course = Between(near[i].province, city);
                if (course == null) continue;
                double length = LengthOf(course);
                if (length >= km || length > Balance.TradeReach) continue;
                km = length;
                best = new TradeRoute { A = country, B = owner[city], From = near[i].province, To = city, Sea = true, course = course };
            }
            return best;
        }

        /// <summary>Asks the owner of a city to trade. If they asked already, that settles it.</summary>
        public CommandResult Trade(int country, int city)
        {
            var can = PlanTrade(country, city, out _);
            if (can != CommandResult.Ok) return can;
            int other = owner[city];
            if (bids.Exists(b => b.from == other && b.to == country)) return AnswerTrade(country, other, true);
            if (bids.Exists(b => b.from == country && b.to == other)) return CommandResult.Busy;
            if (rehearsing) return CommandResult.Ok;
            var bid = new Bid(country, other, city, Time + OfferTime);
            bids.Add(bid);
            Schedule(new Scheduled { at = bid.until, job = Job.Lapse });
            BidMade?.Invoke(bid);
            BidsChanged?.Invoke();
            return CommandResult.Ok;
        }

        public CommandResult AnswerTrade(int country, int from, bool accept)
        {
            int i = bids.FindIndex(b => b.from == from && b.to == country);
            if (i < 0 || Winner >= 0) return CommandResult.Invalid;
            var bid = bids[i];
            // The map may have changed since the question was asked.
            TradeRoute route = null;
            var can = !accept ? CommandResult.Ok : owner[bid.city] != country ? CommandResult.NotYours : PlanTrade(from, bid.city, out route);
            if (rehearsing) return can;
            bids.RemoveAt(i);
            accept &= can == CommandResult.Ok;
            if (accept)
            {
                route.Id = nextTrade++;
                trades.Add(route);
                WatchTrade();
                UpdateIncome();
            }
            BidAnswered?.Invoke(bid, accept);
            if (accept) TradeOpened?.Invoke(route);
            BidsChanged?.Invoke();
            return can;
        }

        /// <summary>Either side may end it at any time.</summary>
        public CommandResult EndTrade(int country, int other)
        {
            if (!ValidPair(country, other)) return CommandResult.Invalid;
            var t = TradeOf(country, other);
            if (t == null || country == other) return CommandResult.AlreadySo;
            if (rehearsing) return CommandResult.Ok;
            End(t, country);
            UpdateIncome();
            return CommandResult.Ok;
        }

        void End(TradeRoute t, int by)
        {
            trades.Remove(t);
            TradeEnded?.Invoke(t, by);
        }

        void DropBids(Predicate<Bid> which)
        {
            if (bids.RemoveAll(which) > 0) BidsChanged?.Invoke();
        }

        /// <summary>Call when owners, relations or blockades change, and every hour. The caller works out the income again.</summary>
        /// <param name="by">Who has just started a war, or -1.</param>
        void WatchTrade(int by = -1)
        {
            if (IsMirror) return;
            foreach (var t in trades.ToArray())
            {
                if (AtWar(t.A, t.B) || owner[t.From] != t.A || owner[t.To] != t.B) End(t, AtWar(t.A, t.B) ? by : -1);
                else
                {
                    bool shut = t.ShutUntil > Time + 1e-3 || (t.Sea ? blockader[t.From] >= 0 || blockader[t.To] >= 0 : t.path.Exists(p => AtWar(owner[p], t.A) || AtWar(owner[p], t.B)));
                    if (shut == t.Shut) continue;
                    t.Shut = shut;
                    t.Cut = 0;
                    TradeChanged?.Invoke(t, -1);
                }
            }
        }

        /// <summary>Every full hour: warships look for freighters of their enemies, unless a warship of the other side is near.</summary>
        void HuntFreighters()
        {
            if (trades.Count == 0) return;
            foreach (var t in trades)
            {
                if (!t.Sea || t.ShutUntil > Time + 1e-3) continue;
                foreach (var f in fleets)
                {
                    if (!AtWar(f.Owner, t.A) && !AtWar(f.Owner, t.B)) continue;
                    var (x, y) = PointOf(f);
                    if (Away(CourseOf(t), x, y, out double cut) > Balance.TradeRaid || Escorted(t, x, y)) continue;
                    t.ShutUntil = Time + Balance.TradePause * Hour;
                    t.Shut = true;
                    // The guns reach some way, towards the farther end.
                    double shot = Math.Min(.25, Shot / LengthOf(t.course));
                    t.Cut = cut < .5 ? cut + shot : cut - shot;
                    TradeChanged?.Invoke(t, f.Owner);
                    break;
                }
            }
            WatchTrade();
            UpdateIncome();
        }

        bool Escorted(TradeRoute t, double x, double y)
        {
            foreach (var f in fleets)
            {
                if (!t.Of(f.Owner)) continue;
                var (u, v) = PointOf(f);
                if (Far(x, y, u, v) <= Balance.TradeEscort) return true;
            }
            return false;
        }

        /// <param name="share">How far along the line it is nearest.</param>
        static double Away(IReadOnlyList<double> line, double x, double y, out double share)
        {
            double least = double.MaxValue, before = 0, there = 0;
            for (int i = 2; i < line.Count; i += 2)
            {
                double ax = line[i - 2], ay = line[i - 1], dx = line[i] - ax, dy = line[i + 1] - ay, full = dx * dx + dy * dy;
                double t = full > 0 ? Math.Max(0, Math.Min(1, ((x - ax) * dx + (y - ay) * dy) / full)) : 0;
                double km = Far(x, y, ax + dx * t, ay + dy * t);
                if (km < least) (least, there) = (km, before + Math.Sqrt(full) * t);
                before += Math.Sqrt(full);
            }
            share = before > 0 ? Math.Max(.01, there / before) : .5;
            return least;
        }

        double WayOf(TradeRoute t)
        {
            if (t.Sea) return LengthOf(t.course ??= Between(t.From, t.To));
            double km = 0;
            for (int i = 1; i < t.path.Count; i++) km += Distance(t.path[i - 1], t.path[i]);
            return km;
        }

        /// <summary>Part of the income of both countries.</summary>
        void EarnTrade()
        {
            foreach (var t in trades)
            {
                // A player's game does not know the industry of others; the server tells it the sum.
                if (!IsMirror) t.Gain = GainOf(WayOf(t), t.From, t.To);
                if (t.Shut) continue;
                income[t.A, (int)Resource.Money] += t.Gain;
                income[t.B, (int)Resource.Money] += t.Gain;
            }
        }

        // ---- Files and views ----

        static TradeRoute Sync(Archive s, TradeRoute t)
        {
            t ??= new TradeRoute();
            t.Id = s.Int(t.Id);
            t.A = s.Int(t.A);
            t.B = s.Int(t.B);
            t.From = s.Int(t.From);
            t.To = s.Int(t.To);
            t.Sea = s.Flag(t.Sea);
            t.Gain = s.Number(t.Gain);
            t.Shut = s.Flag(t.Shut);
            t.ShutUntil = s.Number(t.ShutUntil);
            t.Cut = s.Number(t.Cut);
            s.List(t.path, s.Int);
            return t;
        }

        static Bid Sync(Archive s, Bid b) => new Bid(s.Int(b.from), s.Int(b.to), s.Int(b.city), s.Number(b.until));

        void SyncTrade(Archive s)
        {
            nextTrade = s.Int(nextTrade);
            s.List(trades, t => Sync(s, t));
            s.List(bids, b => Sync(s, b));
        }

        /// <summary>Whether this player is shown the route: their own, and those of countries they fight.</summary>
        public bool ShowsTrade(int viewer, TradeRoute t) => t.Of(viewer) || AtWar(viewer, t.A) || AtWar(viewer, t.B);

        void ShowTrade(Archive s, int viewer)
        {
            var some = s.Loading ? new List<TradeRoute>() : trades.FindAll(t => ShowsTrade(viewer, t));
            s.List(some, t => Sync(s, t));
            var mine = s.Loading ? new List<Bid>() : bids.FindAll(b => b.from == viewer || b.to == viewer);
            s.List(mine, b => Sync(s, b));
            if (!s.Loading) return;
            bidsMoved |= mine.Count != bids.Count || !mine.TrueForAll(bids.Contains);
            bids.Clear();
            bids.AddRange(mine);
            trades.Clear();
            trades.AddRange(some);
        }

        /// <summary>Set while a view is read.</summary>
        bool bidsMoved;
    }
}
