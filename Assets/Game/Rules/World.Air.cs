using System;
using System.Collections.Generic;

namespace Game.Rules
{
    public enum FlightPhase { Out, Back, Rearming }

    /// <summary>
    /// Planes that left a base together: they strike one army once, fly home and rearm.
    /// Without a target they are moving to another base, which is like flying home to it.
    /// </summary>
    public sealed class Flight
    {
        internal double hp, start, end;
        internal int mark;
        internal bool alive = true;

        internal Flight(int owner, int home, Army target)
        {
            Owner = owner;
            Base = home;
            Target = target;
        }

        public int Owner { get; }
        public int Base { get; internal set; }
        /// <summary>Null when they only move to another base.</summary>
        public Army Target { get; internal set; }
        public int Count { get; internal set; }
        public FlightPhase Phase { get; internal set; }
        /// <summary>Where it strikes, struck or set out from for another base, in kilometres.</summary>
        public double X { get; internal set; }
        public double Y { get; internal set; }
        public bool Alive => alive;
        /// <summary>Planes that met it over its target, and how many of those it shot down; for whoever shows the strike, never saved.</summary>
        public int Met { get; internal set; }
        public int Downed { get; internal set; }
        /// <summary>How many of its own losses were to those planes; the rest fell to air defence.</summary>
        public int LostToPlanes { get; internal set; }
    }

    /// <summary>Planes. They hit armies within range of their base, cannot take land and fear other planes and air defence.</summary>
    public sealed partial class World
    {
        readonly List<Flight> flights = new List<Flight>();
        int[] planes;
        double[] planeHp, planeSince;

        public event Action<Flight> FlightStarted;
        /// <summary>Flight, army it hit, own planes lost to interceptors and air defence. Raised before a destroyed army disappears.</summary>
        public event Action<Flight, Army, int> AirStruck;

        public IReadOnlyList<Flight> Flights => flights;
        /// <summary>Planes that can take off now.</summary>
        public int PlanesReady(int province) => planes[province];

        void InitAir()
        {
            planes = new int[owner.Length];
            planeHp = new double[owner.Length];
            planeSince = new double[owner.Length];
        }

        int PlanesOf(int province)
        {
            int sum = planes[province];
            foreach (var f in flights) if (f.Base == province && f.Phase == FlightPhase.Rearming) sum += f.Count;
            return sum;
        }

        /// <summary>Game seconds until the next planes there are ready again; 0 when none are being rearmed.</summary>
        public double RearmLeft(int province)
        {
            double least = double.MaxValue;
            foreach (var f in flights) if (f.Base == province && f.Phase == FlightPhase.Rearming) least = Math.Min(least, f.end - Time);
            return least < double.MaxValue ? Math.Max(0, least) : 0;
        }

        public double AirDistance(int province, Army target)
        {
            var (x, y) = PointOf(target);
            return Kilometres(province, x, y);
        }

        public double AirDistance(int from, int to) => Kilometres(from, specs[to].x, specs[to].y);

        double Kilometres(int province, double x, double y)
        {
            double dx = specs[province].x - x, dy = specs[province].y - y;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>0 to 1 of the way out or back.</summary>
        public double ProgressOf(Flight f) => f.end > f.start ? Math.Max(0, Math.Min(1, (Time - f.start) / (f.end - f.start))) : 1;

        /// <summary>Sends planes against an army.</summary>
        public CommandResult Strike(int country, int from, Army target, int count)
        {
            var can = CanStrike(country, from, target, count);
            if (can != CommandResult.Ok) return can;
            if (rehearsing) return CommandResult.Ok;
            var f = TakeOff(from, new Flight(country, from, target), count);
            (f.X, f.Y) = PointOf(target);
            Fly(f, FlightPhase.Out, AirDistance(from, target) / Balance.Speed(Unit.Plane));
            FlightStarted?.Invoke(f);
            ProvinceChanged?.Invoke(from);
            return CommandResult.Ok;
        }

        CommandResult CanStrike(int country, int from, Army target, int count)
        {
            if (!Valid(country, from) || target == null || !target.alive || count < 1) return CommandResult.Invalid;
            if (owner[from] != country) return CommandResult.NotYours;
            if (!AtWar(country, target.Owner)) return CommandResult.AtPeace;
            if (count > planes[from]) return CommandResult.Busy;
            return AirDistance(from, target) > AirRangeOf(country) ? CommandResult.TooFar : CommandResult.Ok;
        }

        CommandResult CanTransfer(int country, int from, int to, int count)
        {
            if (!Valid(country, from) || !Valid(country, to) || from == to || count < 1) return CommandResult.Invalid;
            if (owner[from] != country || owner[to] != country) return CommandResult.NotYours;
            if (levels[to, (int)Building.Airbase] == 0) return CommandResult.NeedsBuilding;
            if (count > planes[from]) return CommandResult.Busy;
            return AirDistance(from, to) > AirRangeOf(country) ? CommandResult.TooFar : CommandResult.Ok;
        }

        /// <summary>Moves planes to another airbase of the same country; they rearm there before they can strike.</summary>
        public CommandResult Transfer(int country, int from, int to, int count)
        {
            var can = CanTransfer(country, from, to, count);
            if (can != CommandResult.Ok) return can;
            if (rehearsing) return CommandResult.Ok;
            var f = TakeOff(from, new Flight(country, to, null) { X = specs[from].x, Y = specs[from].y }, count);
            Fly(f, FlightPhase.Back, AirDistance(from, to) / Balance.Speed(Unit.Plane));
            FlightStarted?.Invoke(f);
            ProvinceChanged?.Invoke(from);
            return CommandResult.Ok;
        }

        /// <summary>Takes planes with their share of the damage off the ground.</summary>
        Flight TakeOff(int from, Flight f, int count)
        {
            RestPlanes(from);
            f.Count = count;
            f.hp = planeHp[from] * count / planes[from];
            planes[from] -= count;
            planeHp[from] = planes[from] == 0 ? 0 : planeHp[from] - f.hp;
            flights.Add(f);
            return f;
        }

        void Fly(Flight f, FlightPhase phase, double hours)
        {
            f.Phase = phase;
            f.start = Time;
            f.end = Time + hours * Hour;
            Schedule(new Scheduled { at = f.end, job = Job.Flight, flight = f });
        }

        void Land(Flight f)
        {
            if (f.Phase == FlightPhase.Out)
            {
                if (f.Target.alive)
                {
                    (f.X, f.Y) = PointOf(f.Target);
                    if (AtWar(f.Owner, f.Target.Owner)) Bomb(f);
                }
                if (f.Count == 0) Lose(f);
                else Fly(f, FlightPhase.Back, Kilometres(f.Base, f.X, f.Y) / Balance.Speed(Unit.Plane));
            }
            else if (f.Phase == FlightPhase.Back)
            {
                Fly(f, FlightPhase.Rearming, RearmHoursOf(f.Owner));
                ProvinceChanged?.Invoke(f.Base);
            }
            else
            {
                AddPlanes(f.Base, f.Count, f.hp);
                Lose(f);
                ProvinceChanged?.Invoke(f.Base);
            }
        }

        void Bomb(Flight f)
        {
            var target = f.Target;
            int sent = f.Count;
            if (!target.IsFleet && (!target.OnRoad || AtSea(target) && !Afloat(target)) && planes[target.From] > 0 && AtWar(owner[target.From], f.Owner))
            {
                // Planes based where the army stands meet the raid first.
                int p = target.From, before = f.Count, guards = planes[p];
                RestPlanes(p);
                double size = Balance.HitPoints(Unit.Plane);
                f.hp = Math.Max(0, f.hp - guards * Balance.Fire(Unit.Plane, Unit.Plane, false));
                planeHp[p] = Math.Max(0, planeHp[p] - before * Balance.Fire(Unit.Plane, Unit.Plane, true));
                f.Count = Math.Min(before, (int)Math.Ceiling(f.hp / size - 1e-9));
                planes[p] = Math.Min(guards, (int)Math.Ceiling(planeHp[p] / size - 1e-9));
                (f.Met, f.Downed, f.LostToPlanes) = (guards, guards - planes[p], before - f.Count);
                ProvinceChanged?.Invoke(p);
            }
            double flak = FlakOver(target, f.Owner);
            if (flak > 0)
            {
                f.hp = Math.Max(0, f.hp - flak);
                f.Count = Math.Min(f.Count, (int)Math.Ceiling(f.hp / Balance.HitPoints(Unit.Plane) - 1e-9));
            }
            if (f.Count > 0)
            {
                Rest(target);
                Hit(target, BombsOn(f.Owner, target, f.Count));
            }
            AirStruck?.Invoke(f, target, sent - f.Count);
            if (target.Size > 0) return;
            var battle = target.Battle;
            Destroy(target);
            if (battle != null) Settle(battle);
        }

        double[] BombsOn(int raider, Army target, int count, int fort = -1)
        {
            double total = 0;
            foreach (double h in target.hp) total += h;
            var damage = new double[Balance.UnitCount];
            double fire = count * Force(raider, Unit.Plane);
            for (int u = 0; u < damage.Length; u++) damage[u] = fire * Balance.Fire(Unit.Plane, (Unit)u, true) * target.hp[u] / total * CoverOf(target, fort);
            return damage;
        }

        void AddPlanes(int province, int count, double hp)
        {
            RestPlanes(province);
            planes[province] += count;
            planeHp[province] += hp;
        }

        /// <summary>Planes are repaired at their base like armies on their own land.</summary>
        void RestPlanes(int province)
        {
            double full = planes[province] * Balance.HitPoints(Unit.Plane);
            planeHp[province] = Math.Min(full, planeHp[province] + full * Balance.HealPerHour * (Time - planeSince[province]) / Hour);
            planeSince[province] = Time;
        }

        void Lose(Flight f)
        {
            f.alive = false;
            flights.Remove(f);
        }

        /// <summary>Planes on the ground are lost. Those in the air look for another base within range.</summary>
        void LoseBase(int province)
        {
            planes[province] = 0;
            planeHp[province] = 0;
            foreach (var f in flights.ToArray())
            {
                if (f.Base != province) continue;
                int next = -1;
                if (f.Phase != FlightPhase.Rearming)
                    for (int p = 0; p < owner.Length; p++)
                        if (owner[p] == f.Owner && levels[p, (int)Building.Airbase] > 0 && Kilometres(p, f.X, f.Y) <= AirRangeOf(f.Owner)
                            && (next < 0 || Kilometres(p, f.X, f.Y) < Kilometres(next, f.X, f.Y))) next = p;
                if (next < 0) Lose(f); else f.Base = next;
            }
        }
    }
}
