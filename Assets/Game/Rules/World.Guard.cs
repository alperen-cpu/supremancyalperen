using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>
    /// Planes defend their own country without orders, like artillery: every full hour they strike whoever is on its land or on the
    /// way there, but only as many as it takes and never into heavy air defence. From a base about to fall they move to a safer one.
    /// </summary>
    public sealed partial class World
    {
        /// <summary>Country and army it called its planes back from; they do not go for that army by themselves again.</summary>
        readonly List<(int country, int army)> spared = new List<(int country, int army)>();
        /// <summary>Planes each country has lost and not asked for again, and those it still waits for.</summary>
        int[] downed, awaited;
        /// <summary>Set while planes take off without an order.</summary>
        bool guarding;

        /// <summary>Country, the lost or threatened base, the base they fly to or -1, planes that got away and planes lost on the ground.</summary>
        public event Action<int, int, int, int, int> PlanesFled;

        void InitGuard() => (downed, awaited) = (new int[CountryCount], new int[CountryCount]);

        /// <summary>Planes lost since it last asked for new ones.</summary>
        public int PlanesLost(int country) => downed[country];
        /// <summary>New planes that begin as soon as an airbase is free and there is money.</summary>
        public int PlanesAwaited(int country) => awaited[country];

        /// <summary>Orders a new plane for every one that was lost; airbases build them one after the other.</summary>
        public CommandResult Renew(int country)
        {
            if (country < 0 || country >= CountryCount || fallen[country]) return CommandResult.Invalid;
            if (downed[country] == 0) return CommandResult.AlreadySo;
            if (rehearsing) return CommandResult.Ok;
            awaited[country] += downed[country];
            downed[country] = 0;
            Replace(country);
            return CommandResult.Ok;
        }

        void Replace(int country)
        {
            for (int p = 0; p < owner.Length && awaited[country] > 0; p++)
                if (owner[p] == country && levels[p, (int)Building.Airbase] > 0 && Train(country, p, Unit.Plane) == CommandResult.Ok) awaited[country]--;
        }

        /// <summary>After the guns have fired, so that planes meet what these have left.</summary>
        void Guard()
        {
            spared.RemoveAll(s => ForceOf(s.army) == null);
            List<int> bases = null;
            for (int c = 0; c < CountryCount; c++)
            {
                if (fallen[c])
                {
                    downed[c] = awaited[c] = 0;
                    continue;
                }
                if (awaited[c] > 0) Replace(c);
                bases ??= new List<int>();
                bases.Clear();
                for (int p = 0; p < owner.Length; p++) if (owner[p] == c && PlanesOf(p) > 0) bases.Add(p);
                if (bases.Count == 0 || !AtWarAtAll(c)) continue;
                Defend(c, bases);
                foreach (int p in bases)
                    if (PlanesOf(p) > 0 && Falls(c, p, Balance.FleeRounds, Balance.FleeHours, true) && Refuge(c, p, specs[p].x, specs[p].y) is >= 0 and var next)
                        Evacuate(c, p, next, 0);
            }
        }

        bool AtWarAtAll(int country)
        {
            for (int o = 0; o < CountryCount; o++) if (AtWar(country, o)) return true;
            return false;
        }

        // ---- Striking ----

        void Defend(int country, List<int> bases)
        {
            var intruders = new List<(Army army, bool urgent, double left)>();
            var judged = new Dictionary<int, bool>();
            foreach (var a in armies)
            {
                if (!AtWar(country, a.Owner) || !Intrudes(country, a) || !Sees(country, a)) continue;
                int city = a.OnRoad && owner[a.To] != country ? a.Target : a.To;
                if (!judged.TryGetValue(city, out bool urgent)) judged[city] = urgent = owner[city] == country && Falls(country, city, Balance.RescueRounds, Balance.RescueHours, false);
                intruders.Add((a, urgent, a.OnRoad ? TimeLeft(a) : 0));
            }
            intruders.Sort((x, y) => x.urgent != y.urgent ? y.urgent.CompareTo(x.urgent) : x.left != y.left ? x.left.CompareTo(y.left) : x.army.Id.CompareTo(y.army.Id));
            foreach (var (a, urgent, _) in intruders)
            {
                if (!urgent && stock[country, (int)Resource.Oil] < Balance.GuardOil || spared.Contains((country, a.Id))) continue;
                double flak = FlakOver(a, country);
                if (flak > 0 && !urgent && UnderFire(country, a)) continue;
                double need = PlanesFor(country, a);
                if (need <= 0) continue;
                var near = bases.FindAll(p => planes[p] > 0 && AirDistance(p, a) <= AirRangeOf(country));
                near.Sort((x, y) => AirDistance(x, a) != AirDistance(y, a) ? AirDistance(x, a).CompareTo(AirDistance(y, a)) : x.CompareTo(y));
                foreach (int p in near)
                {
                    if (need <= 0) break;
                    RestPlanes(p);
                    if (!urgent && planeHp[p] < Balance.GuardHealth * planes[p] * Balance.HitPoints(Unit.Plane)) continue;
                    int may = planes[p] - (urgent ? 0 : planes[p] / Balance.GuardReserve), count = Math.Min(may, (int)Math.Ceiling(need - 1e-9));
                    // Those shot down on the way are sent along, or all there are: many share the fire.
                    if (flak > 0) count = Math.Min(may, count + count - LeftAfter(p, count, flak));
                    if (count > 0 && TooMany(p, count, flak)) count = may;
                    if (count < 1 || TooMany(p, count, flak)) continue;
                    int left = LeftAfter(p, count, flak);
                    guarding = true;
                    bool off = Strike(country, p, a, count) == CommandResult.Ok;
                    guarding = false;
                    if (off) need -= left;
                }
            }
        }

        /// <summary>Whether planes of this base stay down until the guns have dealt with the air defence of an army that comes.</summary>
        public bool GuardWaits(int province)
        {
            int country = owner[province];
            if (planes[province] == 0) return false;
            foreach (var a in armies)
                if (AtWar(country, a.Owner) && a.CountOf(Unit.AirDefence) > 0 && Intrudes(country, a) && Sees(country, a) && AirDistance(province, a) <= AirRangeOf(country) && UnderFire(country, a)) return true;
            return false;
        }

        /// <summary>Planes of this base that are out to defend the country by themselves.</summary>
        public int GuardsOut(int province)
        {
            int sum = 0;
            foreach (var f in flights) if (f.Guards && f.Base == province && f.Phase == FlightPhase.Out) sum += f.Count;
            return sum;
        }

        bool TooMany(int from, int count, double flak) => (count - LeftAfter(from, count, flak)) * Balance.GuardLoss > count;

        /// <summary>An army on land of this country, or on its way there.</summary>
        bool Intrudes(int country, Army a) => a.OnRoad ? owner[a.To] == country || owner[a.Target] == country : owner[a.From] == country;

        /// <summary>Own or allied guns are firing at it.</summary>
        bool UnderFire(int country, Army a)
        {
            foreach (var guns in armies)
                if ((guns.Owner == country || relations[guns.Owner, country] == Relation.Alliance) && guns.CountOf(Unit.Artillery) > 0 && ShellTarget(guns) == a) return true;
            return false;
        }

        /// <summary>Planes it takes to destroy an army, besides those already on their way to it.</summary>
        double PlanesFor(int country, Army a)
        {
            double left = 0, harm = 0;
            var one = BombsOn(country, a, 1);
            for (int u = 0; u < one.Length; u++)
            {
                left += HitPoints(a, u);
                harm += one[u] / Toughness(a.Owner, (Unit)u);
            }
            if (harm <= 0) return 0;
            double need = left / harm;
            foreach (var f in flights) if (f.Owner == country && f.Target == a && f.Phase == FlightPhase.Out) need -= f.Count;
            return need;
        }

        // ---- Getting away ----

        /// <summary>Whether the city would be lost within so many rounds of battle, with the enemies who are there or come within some hours.</summary>
        /// <param name="bombs">Reckons with the own planes on their way to them.</param>
        bool Falls(int country, int province, int rounds, double hours, bool bombs)
        {
            if (InRevolt(province) && GarrisonOf(province) == 0 && TakeoverLeft(province) <= hours * Hour) return true;
            var battle = new Battle { Province = province };
            int foes = 0;
            foreach (var a in armies)
            {
                if (!AtWar(country, a.Owner) || !Sees(country, a)) continue;
                if (a.OnRoad ? a.To != province || a.Battle != null || a.end - Time > hours * Hour : a.From != province) continue;
                var copy = Copy(a, 0);
                copy.From = copy.To = province;
                if (bombs)
                {
                    int raid = 0;
                    foreach (var f in flights) if (f.Owner == country && f.Target == a && f.Phase == FlightPhase.Out) raid += f.Count;
                    if (raid > 0) Hit(copy, BombsOn(country, copy, raid));
                }
                if (copy.Size == 0) continue;
                battle.armies.Add(copy);
                foes++;
            }
            if (foes == 0) return false;
            foreach (var a in armies)
                if (!a.OnRoad && a.From == province && !AtWar(country, a.Owner) && battle.armies.FindIndex(0, foes, b => AtWar(a.Owner, b.Owner)) >= 0) battle.armies.Add(Copy(a, 0));
            bool Held() => battle.armies.Exists(a => a.Owner == country || !AtWar(country, a.Owner));
            for (int i = 0; i < rounds && Held(); i++)
            {
                Volley(battle);
                battle.armies.RemoveAll(a => a.Size == 0);
                if (!battle.armies.Exists(a => AtWar(country, a.Owner))) return false;
            }
            return !Held();
        }

        /// <summary>The best other base in reach of planes at this place, or -1: far from the enemy, close to many own cities, not about to fall itself.</summary>
        int Refuge(int country, int except, double x, double y)
        {
            int best = -1;
            double most = double.MinValue, range = AirRangeOf(country);
            for (int p = 0; p < owner.Length; p++)
            {
                if (p == except || owner[p] != country || levels[p, (int)Building.Airbase] == 0) continue;
                double way = Kilometres(p, x, y);
                if (way > range) continue;
                int guarded = 0;
                double foe = Balance.SafeDistance;
                for (int q = 0; q < owner.Length; q++)
                    if (owner[q] == country) guarded += AirDistance(p, q) <= range ? 1 : 0;
                    else if (AtWar(country, owner[q])) foe = Math.Min(foe, AirDistance(p, q));
                bool threatened = InRevolt(p);
                foreach (var a in armies)
                    if (AtWar(country, a.Owner) && Sees(country, a))
                    {
                        foe = Math.Min(foe, AirDistance(p, a));
                        threatened |= a.To == p || a.Target == p;
                    }
                double score = foe + 15 * Math.Min(10, guarded) - .15 * way - (threatened ? 10000 : 0);
                if (score <= most) continue;
                most = score;
                best = p;
            }
            return best;
        }

        /// <summary>Everything that can fly leaves the base, damaged and unarmed planes too; so many stay behind and are lost.</summary>
        void Evacuate(int country, int from, int next, int lost)
        {
            int away = 0, left = lost;
            foreach (var f in flights.ToArray())
            {
                if (f.Base != from || f.Owner != country || f.Phase != FlightPhase.Rearming) continue;
                int gone = Math.Min(left, f.Count);
                left -= gone;
                f.hp *= (f.Count - gone) / (double)f.Count;
                f.Count -= gone;
                if (f.Count == 0) Lose(f);
                else Leave(f);
            }
            int parked = planes[from] - Math.Min(left, planes[from]);
            if (parked > 0) Leave(TakeOff(from, new Flight(country, next, null), parked));
            planes[from] = 0;
            planeHp[from] = 0;
            PlanesFled?.Invoke(country, from, next, away, lost);
            ProvinceChanged?.Invoke(from);

            void Leave(Flight f)
            {
                away += f.Count;
                f.Base = next;
                f.Target = null;
                f.Works = -1;
                (f.X, f.Y) = (specs[from].x, specs[from].y);
                Fly(f, FlightPhase.Back, AirDistance(from, next) / Balance.Speed(Unit.Plane));
                FlightStarted?.Invoke(f);
            }
        }

        /// <summary>The base has been taken before its planes could leave: some of those on the ground are lost. Those in the air look for another one.</summary>
        void LoseBase(int province, int loser)
        {
            foreach (var f in flights.ToArray())
            {
                if (f.Base != province || f.Phase == FlightPhase.Rearming) continue;
                int next = Refuge(f.Owner, province, f.X, f.Y);
                if (next < 0) Lose(f); else f.Base = next;
            }
            int there = PlanesOf(province);
            if (there == 0) return;
            int refuge = fallen[loser] ? -1 : Refuge(loser, province, specs[province].x, specs[province].y);
            int lost = refuge < 0 ? there : (there + 1) / Balance.SurpriseLoss;
            downed[loser] += lost;
            if (refuge >= 0)
            {
                Evacuate(loser, province, refuge, lost);
                return;
            }
            planes[province] = 0;
            planeHp[province] = 0;
            foreach (var f in flights.ToArray()) if (f.Base == province) Lose(f);
            if (!fallen[loser]) PlanesFled?.Invoke(loser, province, -1, 0, lost);
        }

        void SyncGuard(Archive s)
        {
            s.List(spared, x => (s.Int(x.country), s.Int(x.army)));
            s.All(downed);
            s.All(awaited);
        }
    }
}
