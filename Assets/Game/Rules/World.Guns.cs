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
            double nearest = ShellRangeOf(guns.Owner);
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

        /// <summary>Damage they do to a raid of this country before it drops its bombs.</summary>
        internal double FlakOver(Army target, int raider)
        {
            int count = AirDefenceOver(target, raider);
            // They share the better sights of whoever has them.
            double each = FlakOf(target.Owner);
            if (!target.OnRoad)
                foreach (var a in armies)
                    if (!a.OnRoad && a.From == target.From && a.CountOf(Unit.AirDefence) > 0 && relations[a.Owner, target.Owner] == Relation.Alliance && AtWar(a.Owner, raider))
                        each = Math.Max(each, FlakOf(a.Owner));
            return count * Balance.Massed(count) * each;
        }

        /// <summary>All guns fire at the same moment, so nobody gains from the order of the list.</summary>
        void Barrage()
        {
            Schedule(new Scheduled { at = Time + Hour, job = Job.Barrage });
            NoteArmies();
            CountTroops();
            var shots = new List<(Army guns, Army target, double[] damage)>();
            foreach (var guns in armies)
            {
                var target = ShellTarget(guns);
                if (target != null) Aim(guns, target, Unit.Artillery, Balance.Shell);
            }
            foreach (var fleet in fleets)
            {
                var target = FleetTarget(fleet);
                if (target != null) Aim(fleet, target, Unit.Warship, u => u == Unit.Warship ? Balance.ShipToShip : Balance.ShipToTroops * (Afloat(target) ? 1 : Balance.CoastFire));
            }
            void Aim(Army from, Army target, Unit gun, Func<Unit, double> harm)
            {
                int count = from.CountOf(gun);
                Rest(target);
                double total = 0;
                foreach (double h in target.hp) total += h;
                double fire = count * Balance.Massed(count) * CoverOf(target) * (1 + TalentOf(from, GeneralKind.Barut)) * Force(from.Owner, gun) * Drill(from);
                var damage = new double[Balance.UnitCount];
                for (int u = 0; u < damage.Length; u++) damage[u] = fire * harm((Unit)u) * target.hp[u] / total;
                shots.Add((from, target, damage));
            }
            foreach (var (guns, target, damage) in shots)
            {
                if (!target.alive) continue;
                int size = target.Size;
                Hit(target, damage);
                Credit(guns, size - target.Size);
                if (target.IsFleet) Score(guns.Owner, false, size - target.Size);
                Shelled?.Invoke(guns, target);
                if (target.Size > 0) continue;
                var battle = target.Battle;
                Destroy(target);
                if (battle != null) Settle(battle);
            }
        }
    }
}
