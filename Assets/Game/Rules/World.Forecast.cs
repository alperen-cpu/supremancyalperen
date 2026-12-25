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
        public CommandResult Foresee(int country, Army army, int target, int[] send, out Forecast forecast)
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
            f.Best = Fight(Copy(mine, 0), route, arrivals, 0, f);
            f.Worst = f.Foes.Count == 0 ? f.Best : Fight(mine, route, arrivals, Balance.MaxLevel, null);
            f.Outlook = f.Best == 0 ? Outlook.Lose : f.Foes.Count == 0 ? Outlook.Go : f.Worst * 2 >= f.Sent ? Outlook.Win : Outlook.Risky;
            if (f.Foes.Count == 0) f.Joins = armies.Find(a => a != army && a.Owner == country && !a.OnRoad && a.From == target);
            return CommandResult.Ok;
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
        int Fight(Army mine, List<int> route, double[] arrivals, int fort, Forecast note)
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
            var copy = new Army(-1, a.Owner, a.From) { Origin = a.Origin, since = Time, General = a.General?.Copy() };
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
            double hours = AirDistance(from, target) / Balance.Speed(Unit.Plane), size = Balance.HitPoints(Unit.Plane);
            double full = planes[from] * size, hp = Math.Min(full, planeHp[from] + full * Balance.HealPerHour * (Time - planeSince[from]) / Hour) * count / planes[from];
            double flak = FlakOver(target, country);
            int left = count;
            if (flak > 0) left = Math.Min(count, (int)Math.Ceiling(Math.Max(0, hp - flak) / size - 1e-9));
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

        /// <summary>What <see cref="Transfer"/> would answer, and the game seconds of flight.</summary>
        public CommandResult ForeseeTransfer(int country, int from, int to, int count, out double seconds)
        {
            var can = CanTransfer(country, from, to, count);
            seconds = can == CommandResult.Ok ? AirDistance(from, to) / Balance.Speed(Unit.Plane) * Hour : 0;
            return can;
        }
    }
}
