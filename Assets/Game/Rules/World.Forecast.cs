using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>Go meets nobody; Risky may be lost, or costs more than half of the army.</summary>
    public enum Outlook { Go, Win, Risky, Lose }

    /// <summary>What an order would lead to if nobody else moved. Enemy forts are secret, so it holds a best and a worst case.</summary>
    public sealed class Forecast
    {
        public Outlook Outlook { get; internal set; }
        /// <summary>Provinces on the way, the target last.</summary>
        public IReadOnlyList<int> Route { get; internal set; }
        /// <summary>Game seconds of marching.</summary>
        public double Seconds { get; internal set; }
        public int Sent { get; internal set; }
        /// <summary>Oil its tanks burn on the way.</summary>
        public double Fuel { get; internal set; }
        /// <summary>Sizes of the enemy forces in its way, in order.</summary>
        public readonly List<int> Foes = new List<int>();
        /// <summary>The country it has to fight last, or -1.</summary>
        public int Enemy { get; internal set; } = -1;
        /// <summary>Units left after all battles.</summary>
        public int Best { get; internal set; }
        public int Worst { get; internal set; }
        /// <summary>The general who goes along, or null.</summary>
        public General General { get; internal set; }
        /// <summary>An own army waiting at the target, or null.</summary>
        public Army Joins { get; internal set; }
        /// <summary>Known enemy units elsewhere that could be at the target before the army, and how it would end if all of them came. Only when asked for.</summary>
        public int Late { get; internal set; }
        public Outlook LateOutlook { get; internal set; }
    }

    /// <summary>What a raid would lead to. Planes that guard the target are secret and not reckoned with.</summary>
    public sealed class RaidForecast
    {
        public double Seconds { get; internal set; }
        public int Sent { get; internal set; }
        /// <summary>Planes that get past the known air defence.</summary>
        public int Left { get; internal set; }
        /// <summary>Units the target keeps.</summary>
        public int Best { get; internal set; }
        public int Worst { get; internal set; }
    }

    /// <summary>Looks ahead with the same sums the battles use. Nothing here changes the match.</summary>
    public sealed partial class World
    {
        const int MostRounds = 500;

        /// <summary>What <see cref="Move"/> would answer and lead to.</summary>
        /// <param name="late">Also reckons with enemies who could come to help in time.</param>
        public CommandResult Foresee(int country, Army army, int target, int[] send, out Forecast forecast, bool late = false)
        {
            forecast = null;
            var can = CanMove(country, army, target, send, out _, out var route);
            if (can != CommandResult.Ok) return can;
            var f = forecast = new Forecast { Route = route };
            var mine = Copy(army, 0);
            if (send != null && !GeneralGoes(army, send)) mine.General = null;
            if (mine.General != null) f.General = army.General;
            if (send != null)
                for (int u = 0; u < send.Length; u++)
                {
                    if (mine.count[u] > 0) mine.hp[u] *= (double)send[u] / mine.count[u];
                    mine.count[u] = send[u];
                }
            f.Sent = mine.Size;
            if (army.Battle != null) Hit(mine, FireOn(army.Battle, army));

            double hours = 0, speed = mine.Size > 0 ? SpeedOf(mine) : SpeedOf(army);
            var arrivals = new double[route.Count];
            for (int i = 0; i < route.Count; i++)
            {
                if (i > 0 || !army.OnRoad) hours += LegHours(mine, i > 0 ? route[i - 1] : army.From, route[i], speed);
                else hours += route[0] == army.To ? LegLeft(army) : ProgressOf(army) * Length(army.From, army.To) / PaceOf(army);
                arrivals[i] = hours;
            }
            f.Seconds = hours * Hour;
            f.Fuel = hours * mine.count[(int)Unit.Tank] * Balance.FuelOf(Unit.Tank);
            var helpers = late ? Helpers(country, target, hours, route) : null;
            var again = helpers?.Count > 0 ? Copy(mine, 0) : null;
            f.Best = Fight(Copy(mine, 0), route, arrivals, 0, f);
            f.Worst = f.Foes.Count == 0 ? f.Best : Fight(mine, route, arrivals, Balance.MaxLevel, null);
            f.Outlook = f.Best == 0 ? Outlook.Lose : f.Foes.Count == 0 ? Outlook.Go : f.Worst * 2 >= f.Sent ? Outlook.Win : Outlook.Risky;
            f.LateOutlook = f.Outlook;
            if (again != null)
            {
                foreach (var a in helpers) f.Late += a.Size;
                int left = Fight(again, route, arrivals, 0, null, helpers);
                f.LateOutlook = left == 0 ? Outlook.Lose : left * 2 >= f.Sent ? Outlook.Win : Outlook.Risky;
            }
            if (f.Foes.Count == 0) f.Joins = armies.Find(a => a != army && a.Owner == country && !a.OnRoad && a.From == target);
            return CommandResult.Ok;
        }

        /// <summary>Copies of the known enemies who can be at the target within some hours and do not stand on the way there anyhow.</summary>
        List<Army> Helpers(int country, int target, double hours, List<int> route)
        {
            var found = new List<Army>();
            if (owner[target] == country || relations[owner[target], country] == Relation.Alliance) return found;
            // Armies of one country and one speed share the way, so it is looked for once.
            var ways = new Dictionary<(int, double), double[]>();
            foreach (var a in armies)
            {
                if (a.IsFleet || a.Battle != null || !AtWar(country, a.Owner) || !Sees(country, a) || !a.OnRoad && route.Contains(a.From)) continue;
                double speed = SpeedOf(a);
                if (!ways.TryGetValue((a.Owner, speed), out var way)) ways[(a.Owner, speed)] = way = HoursTo(target, a, speed, hours);
                double need = a.OnRoad ? way[a.To] + LegLeft(a) : way[a.From];
                if (need < hours) found.Add(Copy(a, 0));
            }
            return found;
        }

        /// <summary>Hours from every province to the target for an army like this one; those beyond the limit are left out.</summary>
        double[] HoursTo(int target, Army like, double speed, double limit)
        {
            var cost = new double[owner.Length];
            var done = new bool[owner.Length];
            Array.Fill(cost, double.MaxValue);
            cost[target] = 0;
            void Try(int next, int at)
            {
                if (!done[next] && CanEnter(like.Owner, next)) cost[next] = Math.Min(cost[next], cost[at] + LegHours(like, next, at, speed));
            }
            while (true)
            {
                int at = -1;
                for (int i = 0; i < cost.Length; i++)
                    if (!done[i] && cost[i] < limit && (at < 0 || cost[i] < cost[at])) at = i;
                if (at < 0) return cost;
                done[at] = true;
                foreach (int next in Neighbors(at)) Try(next, at);
                foreach (var port in ports[at]) Try(port.province, at);
            }
        }

        /// <summary>
        /// A first conquest for a beginner: the army that wins most surely over a neighbour, and the soonest among equals.
        /// Reckons as if war had been declared; false when every attack is a gamble.
        /// </summary>
        /// <param name="may">Countries that may be attacked.</param>
        public bool EasyTarget(int country, Func<int, bool> may, out Army army, out int target, out Forecast forecast)
        {
            army = null;
            target = -1;
            forecast = null;
            foreach (var a in armies)
            {
                if (a.Owner != country || a.OnRoad || a.Battle != null) continue;
                for (int p = 0; p < owner.Length; p++)
                {
                    int foe = owner[p];
                    if (foe == country || relations[country, foe] == Relation.Alliance || !may(foe)) continue;
                    var before = relations[country, foe];
                    relations[country, foe] = relations[foe, country] = Relation.War;
                    var can = Foresee(country, a, p, null, out var f);
                    relations[country, foe] = relations[foe, country] = before;
                    if (can != CommandResult.Ok || f.Outlook != Outlook.Win && (f.Outlook != Outlook.Go || a.Size < 2) || f.Foes.Count > 1) continue;
                    if (forecast != null && (f.Seconds > forecast.Seconds || f.Seconds == forecast.Seconds && f.Worst <= forecast.Worst)) continue;
                    army = a;
                    target = p;
                    forecast = f;
                }
            }
            return army != null;
        }

        /// <summary>Fights everyone on the way and returns the units left.</summary>
        /// <param name="fort">Level assumed for forts that are not the player's own.</param>
        /// <param name="helpers">Enemies who wait at the end of the way besides those who stand there now.</param>
        int Fight(Army mine, List<int> route, double[] arrivals, int fort, Forecast note, List<Army> helpers = null)
        {
            for (int i = 0; i < route.Count; i++)
            {
                int at = route[i], size = 0;
                var battle = new Battle { Province = at };
                foreach (var a in armies)
                    if (!a.OnRoad && a.From == at && AtWar(a.Owner, mine.Owner))
                    {
                        battle.armies.Add(Copy(a, arrivals[i]));
                        size += a.Size;
                        if (note != null) note.Enemy = a.Owner;
                    }
                if (helpers != null && i == route.Count - 1)
                    foreach (var a in helpers)
                    {
                        battle.armies.Add(a);
                        size += a.Size;
                    }
                if (size == 0) continue;
                note?.Foes.Add(size);
                if (mine.Size == 0) continue;
                int enemies = battle.armies.Count;
                foreach (var a in armies)
                    if (!a.OnRoad && a.From == at && !AtWar(a.Owner, mine.Owner) && battle.armies.FindIndex(0, enemies, b => AtWar(a.Owner, b.Owner)) >= 0)
                        battle.armies.Add(Copy(a, arrivals[i]));
                mine.From = mine.To = at;
                battle.armies.Add(mine);
                int level = owner[at] == mine.Owner ? -1 : fort;
                bool won = false;
                for (int round = 0; round < MostRounds && mine.Size > 0 && !won; round++)
                {
                    Volley(battle, level);
                    battle.armies.RemoveAll(a => a.Size == 0);
                    won = !battle.armies.Exists(a => AtWar(a.Owner, mine.Owner));
                }
                if (won) continue;
                Array.Clear(mine.count, 0, mine.count.Length);
                Array.Clear(mine.hp, 0, mine.hp.Length);
            }
            return mine.Size;
        }

        /// <summary>A copy to reckon with, rested for some more hours if it rests now.</summary>
        Army Copy(Army a, double hours)
        {
            var copy = new Army(-1, a.Owner, a.From) { Origin = a.Origin, since = Time, General = a.General?.Copy(), wins = a.wins };
            bool resting = hours > 0 && !a.OnRoad && a.Battle == null && owner[a.From] == a.Owner;
            for (int u = 0; u < Balance.UnitCount; u++)
            {
                double full = a.count[u] * Balance.HitPoints((Unit)u);
                copy.count[u] = a.count[u];
                copy.hp[u] = resting ? Math.Min(full, HitPoints(a, u) + full * Healing(a) * hours) : HitPoints(a, u);
            }
            return copy;
        }

        /// <summary>What <see cref="Strike"/> would answer and lead to.</summary>
        public CommandResult ForeseeRaid(int country, int from, Army target, int count, out RaidForecast forecast)
        {
            forecast = null;
            var can = CanStrike(country, from, target, count);
            if (can != CommandResult.Ok) return can;
            double hours = AirDistance(from, target) / Balance.Speed(Unit.Plane);
            int left = LeftAfter(from, count, FlakOver(target, country));
            int After(int fort)
            {
                // Its place decides about the cover, so the damage is reckoned on the army itself.
                var copy = Copy(target, 0);
                if (left > 0) Hit(copy, BombsOn(country, target, left, owner[target.From] == country ? -1 : fort));
                return copy.Size;
            }
            forecast = new RaidForecast { Seconds = hours * Hour, Sent = count, Left = left, Best = After(0), Worst = After(Balance.MaxLevel) };
            return CommandResult.Ok;
        }

        /// <summary>Planes of a base that get past so much air defence.</summary>
        int LeftAfter(int from, int count, double flak)
        {
            if (flak <= 0) return count;
            double size = Balance.HitPoints(Unit.Plane), full = planes[from] * size;
            double hp = Math.Min(full, planeHp[from] + full * Balance.HealPerHour * (Time - planeSince[from]) / Hour) * count / planes[from];
            return Math.Min(count, (int)Math.Ceiling(Math.Max(0, hp - flak) / size - 1e-9));
        }

        /// <summary>What <see cref="Transfer"/> would answer, and the game seconds of flight.</summary>
        public CommandResult ForeseeTransfer(int country, int from, int to, int count, out double seconds)
        {
            var can = CanTransfer(country, from, to, count);
            seconds = can == CommandResult.Ok ? AirDistance(from, to) / Balance.Speed(Unit.Plane) * Hour : 0;
            return can;
        }
    }
}
