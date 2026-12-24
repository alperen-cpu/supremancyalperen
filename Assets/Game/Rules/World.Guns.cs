using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>Artillery and warships that fire from afar every hour, and air defence that meets raids. Both work without orders.</summary>
    public sealed partial class World
    {
        /// <summary>Guns and the army they hit. Raised before a destroyed army disappears.</summary>
        public event Action<Army, Army> Shelled;

        /// <summary>The enemy its guns fire at this hour, or null. They only fire while they stand and nobody fights them.</summary>
        public Army ShellTarget(Army guns)
        {
            if (guns.OnRoad || guns.Battle != null || guns.CountOf(Unit.Artillery) == 0) return null;
            Army best = null;
            double nearest = Balance.ShellRange;
            foreach (var a in armies)
            {
                if (!AtWar(guns.Owner, a.Owner)) continue;
                double km = AirDistance(guns.From, a);
                if (km > nearest || best != null && km == nearest) continue;
                nearest = km;
                best = a;
            }
            return best;
        }

        /// <summary>Air defence units that fire when planes of this country strike the army.</summary>
        public int AirDefenceOver(Army target, int raider)
        {
            if (target.IsFleet || Afloat(target)) return 0;
            int sum = target.CountOf(Unit.AirDefence);
            if (target.OnRoad) return sum;
            foreach (var a in armies)
                if (a != target && !a.OnRoad && a.From == target.From && AtWar(a.Owner, raider) && (a.Owner == target.Owner || relations[a.Owner, target.Owner] == Relation.Alliance))
                    sum += a.CountOf(Unit.AirDefence);
            return sum;
        }

        /// <summary>All guns fire at the same moment, so nobody gains from the order of the list.</summary>
        void Barrage()
        {
            Schedule(new Scheduled { at = Time + Hour, job = Job.Barrage });
            var shots = new List<(Army guns, Army target, double[] damage)>();
            foreach (var guns in armies)
            {
                var target = ShellTarget(guns);
                if (target != null) Aim(guns, target, guns.CountOf(Unit.Artillery), Balance.Shell);
            }
            foreach (var fleet in fleets)
            {
                var target = FleetTarget(fleet);
                if (target != null) Aim(fleet, target, fleet.Size, u => u == Unit.Warship ? Balance.ShipToShip : Balance.ShipToTroops * (Afloat(target) ? 1 : Balance.CoastFire));
            }
            void Aim(Army from, Army target, int count, Func<Unit, double> harm)
            {
                Rest(target);
                double total = 0;
                foreach (double h in target.hp) total += h;
                double fire = count * Balance.Massed(count) * CoverOf(target);
                var damage = new double[Balance.UnitCount];
                for (int u = 0; u < damage.Length; u++) damage[u] = fire * harm((Unit)u) * target.hp[u] / total;
                shots.Add((from, target, damage));
            }
            foreach (var (guns, target, damage) in shots)
            {
                if (!target.alive) continue;
                Hit(target, damage);
                Shelled?.Invoke(guns, target);
                if (target.Size > 0) continue;
                var battle = target.Battle;
                Destroy(target);
                if (battle != null) Settle(battle);
            }
        }
    }
}
