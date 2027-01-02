using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>Land units of one country that move and fight together.</summary>
    public sealed class Army
    {
        internal readonly double[] hp = new double[Balance.UnitCount];
        internal readonly int[] count = new int[Balance.UnitCount];
        internal readonly List<int> path = new List<int>();
        /// <summary>Only for fleets: x, y pairs from where it set sail to its goal, or just the place it waits at.</summary>
        internal List<double> course;
        internal double start, end, held, since;
        internal int stamp;
        /// <summary>Where it last stood before it was sent out: a province, for fleets a place in kilometres.</summary>
        internal int left;
        internal double leftX, leftY;
        /// <summary>Its last line in the chronicle, or -1.</summary>
        internal int track = -1;
        internal bool alive = true, retiring, boards;
        /// <summary>Battles won, watered down by fresh troops.</summary>
        internal double wins;

        internal Army(int id, int owner, int province)
        {
            Id = id;
            Owner = owner;
            From = To = Origin = left = province;
        }

        public int Id { get; }
        public int Owner { get; }
        /// <summary>The province it stands in, or the one it left last.</summary>
        public int From { get; internal set; }
        /// <summary>The next province on its way; same as <see cref="From"/> while it stands.</summary>
        public int To { get; internal set; }
        /// <summary>Where it came from before <see cref="From"/>.</summary>
        public int Origin { get; internal set; }
        public Battle Battle { get; internal set; }
        /// <summary>Who leads it, or null.</summary>
        public General General { get; internal set; }
        /// <summary>Provinces still to visit after <see cref="To"/>.</summary>
        public IReadOnlyList<int> Path => path;
        /// <summary>Battles won, as far as they still count.</summary>
        public int Wins => (int)Math.Floor(wins + .5);
        /// <summary>From 0; see <see cref="Balance.WinsFor"/>.</summary>
        public int Rank => Balance.ArmyRank(Wins);
        public bool OnRoad => From != To;
        public bool Alive => alive;
        public bool IsFleet => course != null;
        /// <summary>A fleet on its way. Its <see cref="From"/> is the harbour closest to its goal.</summary>
        public bool UnderWay => course != null && course.Count > 2;
        public int Target => path.Count > 0 ? path[path.Count - 1] : To;
        public int CountOf(Unit u) => count[(int)u];
        public int Size
        {
            get
            {
                int sum = 0;
                foreach (int c in count) sum += c;
                return sum;
            }
        }
    }

    public sealed class Battle
    {
        internal readonly List<Army> armies = new List<Army>();
        internal bool over;
        /// <summary>Countries that lost an army in it.</summary>
        internal readonly List<int> fallen = new List<int>();
        /// <summary>Its place in the chronicle, or -1.</summary>
        internal int clash = -1;
        /// <summary>For <see cref="Lens"/>; 0 until somebody has seen it.</summary>
        internal int mark;

        /// <summary>-1 when it is fought on the road.</summary>
        public int Province { get; internal set; }
        /// <summary>The nearest province, for telling the player where it is.</summary>
        public int Near { get; internal set; }
        public double Started { get; internal set; }
        public double NextRound { get; internal set; }
        public IReadOnlyList<Army> Armies => armies;
    }

    public sealed partial class World
    {
        const double Tiny = 1e-6;

        readonly List<Army> armies = new List<Army>();
        readonly List<Battle> battles = new List<Battle>();
        int nextArmy;

        public event Action<Battle> BattleStarted;
        /// <summary>The country left standing, or -1 when nobody is.</summary>
        public event Action<Battle, int> BattleEnded;
        /// <summary>The first army is now part of the second.</summary>
        public event Action<Army, Army> ArmyMerged;
        public event Action<Army> ArmyDestroyed;

        public IReadOnlyList<Army> Armies => armies;
        public IReadOnlyList<Battle> Battles => battles;

        void InitArmies()
        {
            for (int p = 0; p < specs.Length; p++)
            {
                Reinforce(p, Unit.Infantry, specs[p].infantry);
                Reinforce(p, Unit.Tank, specs[p].tanks);
            }
        }

        // ---- What the player can see ----

        /// <summary>Kilometres between two province centres.</summary>
        public double Distance(int a, int b)
        {
            double x = specs[a].x - specs[b].x, y = specs[a].y - specs[b].y;
            return Math.Max(1, Math.Sqrt(x * x + y * y));
        }

        /// <summary>How far along <see cref="Army.From"/> to <see cref="Army.To"/> it is, 0 to 1.</summary>
        public double ProgressOf(Army a) =>
            !a.OnRoad ? 0 : a.Battle != null ? a.held : Math.Max(0, Math.Min(1, (Time - a.start) / (a.end - a.start)));

        /// <summary>Game seconds until it reaches its target if nothing stops it.</summary>
        public double TimeLeft(Army a)
        {
            if (a.IsFleet) return a.UnderWay ? Math.Max(0, a.end - Time) : 0;
            double hours = LegLeft(a), speed = SpeedOf(a);
            int at = a.To;
            foreach (int next in a.path)
            {
                hours += LegHours(a, at, next, speed);
                at = next;
            }
            return hours * Hour;
        }

        /// <summary>Game hours until it reaches <see cref="Army.To"/>.</summary>
        public double LegLeft(Army a) =>
            !a.OnRoad ? 0 : a.Battle != null ? (1 - a.held) * Length(a.From, a.To) / PaceOf(a) : Math.Max(0, a.end - Time) / Hour;

        /// <summary>Kilometres per hour; the slowest unit sets the pace.</summary>
        public double SpeedOf(Army a)
        {
            double speed = double.MaxValue;
            for (int u = 0; u < Balance.UnitCount; u++)
                if (a.count[u] > 0) speed = Math.Min(speed, Balance.Speed((Unit)u));
            return speed * (1 + TalentOf(a, GeneralKind.Simsek));
        }

        /// <summary>Hit points left, 0 to 1.</summary>
        public double HealthOf(Army a)
        {
            double now = 0, full = 0;
            for (int u = 0; u < Balance.UnitCount; u++)
            {
                now += HitPoints(a, u);
                full += a.count[u] * Balance.HitPoints((Unit)u);
            }
            return full > 0 ? now / full : 0;
        }

        /// <summary>Whether it is the one storming the place. On the road everybody is.</summary>
        public bool IsAttacking(Army a) => a.OnRoad || AtWar(a.Owner, owner[a.From]);

        public bool AtWar(int a, int b) => a != b && relations[a, b] == Relation.War;

        /// <summary>A country is an open book to itself, its allies and those at war with it; to everyone else it stays in the dark, unless they have a satellite.</summary>
        public bool Knows(int viewer, int country) => viewer == country || relations[viewer, country] != Relation.Peace || Launched(viewer);

        /// <summary>Armies of known countries, and whoever is fighting one of those.</summary>
        public bool Sees(int viewer, Army a)
        {
            if (Knows(viewer, a.Owner)) return true;
            if (a.Battle != null)
                foreach (var b in a.Battle.armies)
                    if (Knows(viewer, b.Owner)) return true;
            return false;
        }

        // ---- Orders ----

        /// <summary>
        /// Sends an army, or part of a standing one, to a province. Leaving a battle costs one more round of enemy fire.
        /// </summary>
        /// <param name="send">How many of each unit go; null for all.</param>
        /// <param name="moved">The army that carries out the order.</param>
        public CommandResult Move(int country, Army army, int target, int[] send, out Army moved)
        {
            moved = army;
            var can = CanMove(country, army, target, send, out bool part, out var route);
            if (can != CommandResult.Ok) return can;
            if (rehearsing) return CommandResult.Ok;
            army.retiring = false;
            if (part) moved = army = Split(army, send);

            var battle = army.Battle;
            if (!army.OnRoad && (battle == null || !IsAttacking(army))) army.left = army.From;
            if (battle != null)
            {
                var fighters = Sizes(battle);
                int size = army.Size;
                Hit(army, FireOn(battle, army));
                Credit(fighters, army, size - army.Size);
                if (army.Size == 0)
                {
                    Destroy(army);
                    Settle(battle);
                    return CommandResult.Ok;
                }
                Leave(army);
            }
            Follow(army, route);
            if (battle != null) Settle(battle);
            return CommandResult.Ok;
        }

        CommandResult CanMove(int country, Army army, int target, int[] send, out bool part, out List<int> route)
        {
            part = false;
            route = null;
            if (army == null || !army.alive || army.IsFleet || !Valid(country, target)) return CommandResult.Invalid;
            if (army.Owner != country) return CommandResult.NotYours;
            if (!army.OnRoad && army.From == target) return CommandResult.AlreadySo;
            if (!CanEnter(country, target)) return CommandResult.AtPeace;
            if (send != null)
            {
                int sum = 0;
                for (int u = 0; u < Balance.UnitCount; u++)
                {
                    if (send[u] < 0 || send[u] > army.count[u]) return CommandResult.Invalid;
                    sum += send[u];
                    part |= send[u] < army.count[u];
                }
                if (sum == 0) return CommandResult.Invalid;
                if (part && (army.OnRoad || army.Battle != null)) return CommandResult.Busy;
            }
            route = Route(army, p => p == target, p => CanEnter(country, p));
            return route == null ? CommandResult.NoPath : CommandResult.Ok;
        }

        /// <summary>Own land, allied land, or land it is at war with.</summary>
        public bool CanEnter(int country, int province) => owner[province] == country || relations[owner[province], country] != Relation.Peace;

        void Follow(Army a, List<int> route)
        {
            a.path.Clear();
            a.path.AddRange(route);
            if (!a.OnRoad)
            {
                Proceed(a);
                return;
            }
            int first = route[0];
            a.path.RemoveAt(0);
            if (first == a.To) return;
            double done = ProgressOf(a);
            (a.From, a.To) = (a.To, a.From);
            a.held = 1 - done;
            Resume(a);
        }

        /// <summary>
        /// Quickest way to the nearest goal. By land or by sea; enemy land counts double, so armies prefer to stay among friends.
        /// For an army on the road the first entry is the end of the road it should head for.
        /// </summary>
        List<int> Route(Army a, Func<int, bool> goal, Func<int, bool> pass)
        {
            int n = owner.Length;
            double speed = SpeedOf(a);
            var cost = new double[n];
            var previous = new int[n];
            var done = new bool[n];
            for (int i = 0; i < n; i++)
            {
                cost[i] = double.MaxValue;
                previous[i] = -1;
            }
            if (a.OnRoad)
            {
                cost[a.From] = ProgressOf(a) * Length(a.From, a.To) / PaceOf(a);
                if (a.Battle == null && pass(a.To)) cost[a.To] = LegLeft(a);
            }
            else cost[a.From] = 0;
            // Whoever storms a province can only fall back, not slip past its defenders.
            bool pinned = !a.OnRoad && a.Battle != null && IsAttacking(a);
            void Try(int at, int next)
            {
                if (done[next] || !pass(next)) return;
                if (pinned && at == a.From && next != a.Origin && AtWar(a.Owner, owner[next])) return;
                double c = cost[at] + LegHours(a, at, next, speed) * (AtWar(a.Owner, owner[next]) ? 2 : 1);
                if (c >= cost[next]) return;
                cost[next] = c;
                previous[next] = at;
            }
            while (true)
            {
                int at = -1;
                for (int i = 0; i < n; i++)
                    if (!done[i] && cost[i] < double.MaxValue && (at < 0 || cost[i] < cost[at])) at = i;
                if (at < 0) return null;
                done[at] = true;
                if (goal(at) && (a.OnRoad || at != a.From))
                {
                    var route = new List<int>();
                    for (int i = at; i >= 0; i = previous[i]) route.Add(i);
                    route.Reverse();
                    if (!a.OnRoad) route.RemoveAt(0);
                    return route;
                }
                foreach (int next in Neighbors(at)) Try(at, next);
                foreach (var port in ports[at]) Try(at, port.province);
            }
        }

        // ---- Marching ----

        public IReadOnlyList<int> NeighborsOf(int province) => Neighbors(province);
        int[] Neighbors(int p) => specs[p].neighbors ?? Array.Empty<int>();

        void Proceed(Army a)
        {
            if (a.path.Count > 0)
            {
                int next = a.path[0];
                if (a.retiring || CanEnter(a.Owner, next))
                {
                    a.path.RemoveAt(0);
                    Rest(a);
                    a.To = next;
                    a.held = 0;
                    a.boards = AtSea(a);
                    Resume(a);
                    return;
                }
                a.path.Clear();
            }
            bool tried = a.retiring;
            a.retiring = false;
            if (!CanEnter(a.Owner, a.From) && !tried)
            {
                Retire(a);
                return;
            }
            foreach (var other in armies)
            {
                if (other == a || other.Owner != a.Owner || other.OnRoad || other.From != a.From || other.Battle != null) continue;
                Rest(a);
                Rest(other);
                other.wins = Mixed(other.wins, other.Size, a.wins, a.Size);
                for (int u = 0; u < Balance.UnitCount; u++)
                {
                    other.count[u] += a.count[u];
                    other.hp[u] += a.hp[u];
                }
                foreach (var f in flights) if (f.Target == a) f.Target = other;
                MergeGenerals(a, other);
                Remove(a);
                ArmyMerged?.Invoke(a, other);
                ProvinceChanged?.Invoke(other.From);
                return;
            }
            ProvinceChanged?.Invoke(a.From);
        }

        /// <summary>Leaves land it may no longer be in, for the nearest friendly province.</summary>
        void Retire(Army a)
        {
            var home = Route(a, p => owner[p] == a.Owner || relations[owner[p], a.Owner] == Relation.Alliance, _ => true);
            if (home == null) return;
            a.retiring = true;
            a.left = home[home.Count - 1];
            Follow(a, home);
        }

        /// <summary>Walks on from <see cref="Army.held"/>.</summary>
        void Resume(Army a)
        {
            SetPace(a);
            Schedule(new Scheduled { at = Math.Max(Time, a.end), job = Job.Arrival, army = a, stamp = ++a.stamp });
            FindMeetings(a);
        }

        /// <summary>Times the current road so that the army is at <see cref="Army.held"/> now.</summary>
        void SetPace(Army a)
        {
            double length = Length(a.From, a.To) / PaceOf(a) * Hour;
            a.start = Time - a.held * length + (a.boards ? Boarding(a) * Hour : 0);
            a.boards = false;
            a.end = a.start + length;
        }

        void Arrive(Army a)
        {
            a.Origin = a.From;
            a.From = a.To;
            a.stamp++;
            a.since = Time;
            Enter(a);
        }

        void Enter(Army a)
        {
            foreach (var other in armies)
                if (!other.OnRoad && other.From == a.From && AtWar(a.Owner, other.Owner))
                {
                    Fight(a, other);
                    return;
                }
            if (AtWar(a.Owner, owner[a.From])) Capture(a.From, a.Owner);
            Proceed(a);
        }

        /// <summary>Schedules the moments this army runs into enemies on the same road.</summary>
        void FindMeetings(Army a)
        {
            foreach (var b in armies)
            {
                if (b == a || !b.OnRoad || !AtWar(a.Owner, b.Owner)) continue;
                bool same = a.From == b.From && a.To == b.To;
                if (!same && (a.From != b.To || a.To != b.From)) continue;
                if (a.Battle != null && b.Battle != null) continue;
                double at = MeetingTime(a, b, same);
                if (at < Time) continue;
                Schedule(new Scheduled { at = at, job = Job.Meeting, army = a, stamp = a.stamp, other = b, otherStamp = b.stamp });
            }
        }

        /// <summary>When two armies on one road stand in the same place, or -1. Either may still be boarding.</summary>
        double MeetingTime(Army a, Army b, bool same)
        {
            double km = Length(a.From, a.To), from = Time, end = Math.Min(a.Battle == null ? a.end : double.MaxValue, b.Battle == null ? b.end : double.MaxValue);
            double Place(Army x, double t) => x.Battle != null ? x.held : Math.Max(0, Math.Min(1, (t - x.start) / (x.end - x.start)));
            double Gap(double t) => ((same ? Place(b, t) : 1 - Place(b, t)) - Place(a, t)) * km;
            double gap = Gap(from);
            if (Math.Abs(gap) < Tiny) return -1;
            // Between these moments both move evenly.
            double first = a.Battle == null ? a.start : 0, second = b.Battle == null ? b.start : 0;
            foreach (double stop in new[] { Math.Min(first, second), Math.Max(first, second), end })
            {
                double to = Math.Min(stop, end);
                if (to <= from) continue;
                double next = Gap(to);
                if (gap > 0 ? next <= Tiny : next >= -Tiny) return from + (to - from) * Math.Min(1, gap / (gap - next));
                from = to;
                gap = next;
            }
            return -1;
        }

        // ---- Fighting ----

        void Fight(Army a, Army b)
        {
            if (a.Battle != null && b.Battle != null) return;
            var battle = a.Battle ?? b.Battle;
            bool fresh = battle == null;
            if (fresh)
            {
                battle = new Battle { Province = a.OnRoad ? -1 : a.From, Near = ProgressOf(a) < .5 ? a.From : a.To, Started = Time, NextRound = Time + Hour };
                battles.Add(battle);
                NoteBattle(battle);
                Schedule(new Scheduled { at = battle.NextRound, job = Job.Round, battle = battle });
            }
            Join(a, battle);
            Join(b, battle);
            if (battle.Province >= 0)
                for (int i = 0; i < armies.Count; i++)
                {
                    var c = armies[i];
                    if (c.Battle == null && !c.OnRoad && c.From == battle.Province && HasFoe(c, battle)) Join(c, battle);
                }
            if (fresh) BattleStarted?.Invoke(battle);
        }

        void Join(Army a, Battle battle)
        {
            if (a.Battle != null) return;
            Rest(a);
            a.held = ProgressOf(a);
            a.Battle = battle;
            a.stamp++;
            battle.armies.Add(a);
            NoteJoin(battle, a);
            if (a.OnRoad) FindMeetings(a);
        }

        void Leave(Army a)
        {
            NoteLeave(a.Battle, a);
            a.Battle.armies.Remove(a);
            a.Battle = null;
            a.since = Time;
            if (a.OnRoad) SetPace(a);
        }

        bool HasFoe(Army a, Battle battle)
        {
            foreach (var b in battle.armies) if (AtWar(a.Owner, b.Owner)) return true;
            return false;
        }

        /// <summary>Share of the enemy's fire that hits: less behind a fort, more on a ship. Some generals lower it.</summary>
        /// <param name="fort">Level of the fort to reckon with; -1 for the one that stands there.</param>
        double CoverOf(Army a, int fort = -1) => 
            a.IsFleet ? 1 : Afloat(a) ? 1 + (Balance.SeaDamage - 1) * (1 - TalentOf(a, GeneralKind.Poyraz)) : IsAttacking(a) ? 1
            : (1 - Balance.FortCover * (fort < 0 ? levels[a.From, (int)Building.Fort] : fort)) * (1 - TalentOf(a, GeneralKind.Kaya));

        /// <summary>Damage per unit kind that <paramref name="target"/> takes in one round.</summary>
        double[] FireOn(Battle battle, Army target, int fort = -1)
        {
            var damage = new double[Balance.UnitCount];
            bool storming = IsAttacking(target);
            int crowd = 0;
            foreach (var friend in battle.armies)
                if (IsAttacking(friend) == storming && !AtWar(friend.Owner, target.Owner)) crowd += friend.Size;
            double cover = CoverOf(target, fort) * Balance.Pressed(crowd);
            foreach (var from in battle.armies)
            {
                if (!AtWar(from.Owner, target.Owner)) continue;
                double total = 0;
                foreach (var foe in battle.armies)
                    if (AtWar(from.Owner, foe.Owner))
                        foreach (double h in foe.hp) total += h;
                bool attacking = IsAttacking(from);
                int side = 0;
                foreach (var friend in battle.armies)
                    if (IsAttacking(friend) == attacking && !AtWar(friend.Owner, from.Owner)) side += friend.Size;
                double massed = Balance.Massed(side), tanks = 1 + TalentOf(from, GeneralKind.Celik), guns = 1 + TalentOf(from, GeneralKind.Barut);
                var force = new double[damage.Length];
                for (int s = 0; s < force.Length; s++) force[s] = from.count[s] * Force(from.Owner, (Unit)s) * (s == (int)Unit.Tank ? tanks : s == (int)Unit.Artillery ? guns : 1) * Drill(from);
                for (int u = 0; u < damage.Length; u++)
                {
                    if (target.hp[u] <= 0) continue;
                    double fire = 0;
                    for (int s = 0; s < damage.Length; s++) fire += force[s] * Balance.Fire((Unit)s, (Unit)u, attacking);
                    damage[u] += fire * massed * target.hp[u] / total * cover;
                }
            }
            return damage;
        }

        void Hit(Army a, double[] damage)
        {
            for (int u = 0; u < damage.Length; u++)
            {
                if (a.count[u] == 0) continue;
                a.hp[u] = Math.Max(0, a.hp[u] - damage[u] / Toughness(a.Owner, (Unit)u));
                a.count[u] = Math.Min(a.count[u], (int)Math.Ceiling(a.hp[u] / Balance.HitPoints((Unit)u) - 1e-9));
                if (a.count[u] == 0) a.hp[u] = 0;
            }
        }

        static List<(Army army, int size)> Sizes(Battle battle) => battle.armies.ConvertAll(a => (a, a.Size));

        /// <summary>Everybody fires once, at the same moment.</summary>
        /// <param name="fort">Like <see cref="CoverOf"/>.</param>
        void Volley(Battle battle, int fort = -1)
        {
            var fighters = Sizes(battle);
            var damage = battle.armies.ConvertAll(a => FireOn(battle, a, fort));
            for (int i = 0; i < damage.Count; i++) Hit(fighters[i].army, damage[i]);
            foreach (var (a, size) in fighters) Credit(fighters, a, size - a.Size);
        }

        void Round(Battle battle)
        {
            Volley(battle);
            foreach (var a in battle.armies.ToArray()) if (a.Size == 0) Destroy(a);
            Settle(battle);
            if (battle.over) return;
            battle.NextRound = Time + Hour;
            Schedule(new Scheduled { at = battle.NextRound, job = Job.Round, battle = battle });
        }

        /// <summary>Lets go everyone with no enemy left in this battle.</summary>
        void Settle(Battle battle)
        {
            if (battle.over) return;
            var free = battle.armies.FindAll(a => !HasFoe(a, battle));
            foreach (var a in free)
            {
                Leave(a);
                Honour(a, battle);
            }
            if (battle.armies.Count == 0)
            {
                battle.over = true;
                battles.Remove(battle);
            }
            free.Sort((x, y) => x.Size != y.Size ? y.Size.CompareTo(x.Size) : x.Id.CompareTo(y.Id));
            if (battle.over)
            {
                int winner = free.Count > 0 ? free[0].Owner : -1;
                NoteEnd(battle, winner);
                BattleEnded?.Invoke(battle, winner);
            }
            foreach (var a in free)
            {
                if (!a.alive || a.Battle != null) continue;
                if (a.OnRoad) Resume(a); else Enter(a);
            }
        }

        /// <summary>War opens fire where enemies already meet; peace sends guests home.</summary>
        void ArmiesFollowRelations()
        {
            foreach (var battle in battles.ToArray()) Settle(battle);
            foreach (var a in armies.ToArray())
            {
                if (!a.alive || a.Battle != null) continue;
                if (!a.OnRoad)
                {
                    if (a.path.Count == 0 && owner[a.From] != a.Owner) Enter(a);
                    continue;
                }
                if (!a.retiring && !CanEnter(a.Owner, a.To)) Retire(a);
                FindMeetings(a);
            }
        }

        // ---- Bookkeeping ----

        double HitPoints(Army a, int u)
        {
            double full = a.count[u] * Balance.HitPoints((Unit)u);
            bool resting = a.IsFleet ? InHarbour(a) : !a.OnRoad && a.Battle == null && owner[a.From] == a.Owner && rebels[a.From] <= 0;
            return resting ? Math.Min(full, a.hp[u] + full * Healing(a) * (Time - a.since) / Hour) : a.hp[u];
        }

        /// <summary>Books the healing so far. Call before anything about the army changes.</summary>
        void Rest(Army a)
        {
            for (int u = 0; u < Balance.UnitCount; u++) a.hp[u] = HitPoints(a, u);
            a.since = Time;
        }

        Army Split(Army from, int[] send)
        {
            Rest(from);
            var part = new Army(nextArmy++, from.Owner, from.From) { Origin = from.Origin, since = Time, wins = from.wins };
            for (int u = 0; u < send.Length; u++)
            {
                if (send[u] == 0) continue;
                double share = from.hp[u] * send[u] / from.count[u];
                part.count[u] = send[u];
                part.hp[u] = share;
                from.count[u] -= send[u];
                from.hp[u] = from.count[u] == 0 ? 0 : from.hp[u] - share;
            }
            if (from.General != null && part.Size >= from.Size)
            {
                part.General = from.General;
                part.General.Army = part;
                from.General = null;
            }
            armies.Add(part);
            return part;
        }

        internal Army Reinforce(int province, Unit u, int amount)
        {
            if (amount <= 0) return null;
            var army = armies.Find(a => !a.OnRoad && a.From == province && a.Owner == owner[province]);
            if (army == null)
            {
                army = new Army(nextArmy++, owner[province], province) { since = Time };
                armies.Add(army);
            }
            Rest(army);
            army.wins = Mixed(army.wins, army.Size, 0, amount);
            army.count[(int)u] += amount;
            army.hp[(int)u] += amount * Balance.HitPoints(u);
            return army;
        }

        void Destroy(Army a)
        {
            a.Battle?.fallen.Add(a.Owner);
            Remove(a);
            LoseGeneral(a);
            ArmyDestroyed?.Invoke(a);
        }

        void Remove(Army a)
        {
            a.Battle?.armies.Remove(a);
            a.Battle = null;
            a.alive = false;
            a.stamp++;
            if (!a.IsFleet) armies.Remove(a);
            else if (fleets.Remove(a)) WatchHarbours();
        }
    }
}
