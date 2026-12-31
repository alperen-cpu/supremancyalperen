using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>Everything a match needs to go on later. What follows from the map or from other values is worked out again.</summary>
    public sealed partial class World
    {
        /// <summary>Changes when the map does; a match cannot go on with other provinces or sea lanes.</summary>
        internal int Fingerprint
        {
            get
            {
                uint sum = 2166136261;
                void Add(double value) => sum = (sum ^ (uint)(int)Math.Round(value)) * 16777619;
                Add(CountryCount);
                if (Plan != null) Add((int)Plan.Scenario);
                for (int p = 0; p < specs.Length; p++)
                {
                    Add(specs[p].owner);
                    Add(specs[p].x);
                    Add(specs[p].y);
                    foreach (int n in Neighbors(p)) Add(n);
                    foreach (var port in ports[p])
                    {
                        Add(port.province);
                        Add(port.km);
                    }
                }
                return (int)sum;
            }
        }

        internal void Sync(Archive s)
        {
            Time = s.Number(Time);
            Winner = s.Int(Winner);
            Champion = s.Version < 4 ? -1 : s.Int(Champion);
            s.All(owner);
            s.All(core);
            s.All(stamp);
            s.All(capturedAt);
            for (int a = 0; a < CountryCount; a++)
                for (int b = 0; b < CountryCount; b++) relations[a, b] = (Relation)s.Int((int)relations[a, b]);
            s.All(fallen);
            s.List(offers, o => new Offer(s.Int(o.from), s.Int(o.to), (Relation)s.Int((int)o.wants), s.Number(o.until)));

            s.All(stock);
            int buildings = s.Version < 3 ? 5 : Balance.BuildingCount;
            for (int p = 0; p < owner.Length; p++)
                for (int b = 0; b < buildings; b++) levels[p, b] = s.Int(levels[p, b]);
            Sync(s, construction);
            Sync(s, training);
            s.All(constructionStamp);
            s.All(trainingStamp);
            s.All(planes);
            s.All(planeHp);
            s.All(planeSince);

            nextArmy = s.Int(nextArmy);
            s.List(armies, a => Sync(s, a));
            if (s.Version >= 3) s.List(fleets, a =>
            {
                a = Sync(s, a);
                a.course ??= new List<double>();
                s.List(a.course, s.Number);
                return a;
            });
            if (s.Version >= 5)
            {
                seed = s.Int(seed);
                s.List(generals, g => Sync(s, g));
            }
            s.List(battles, b => Sync(s, b));
            s.List(flights, f => Sync(s, f));
            s.List(queue, j => Sync(s, j));
            SyncChronicle(s);
            if (s.Version >= 7)
            {
                s.All(known);
                Sync(s, studies);
            }
            if (s.Version >= 8)
            {
                Friends = s.Flag(Friends);
                s.All(calmUntil);
            }
            if (s.Version >= 9) SyncPlan(s);
            if (s.Version >= 11) s.All(damage);
            if (s.Version >= 12) SyncRevolt(s);
            if (s.Version >= 14)
            {
                SyncAgents(s);
                SyncGuard(s);
                SyncProjects(s);
            }
            if (s.Version >= 15) SyncTrade(s);
            SyncTally(s);
            foreach (var a in Forces) SyncLeft(s, a);
            if (s.Loading && s.Version < 2) Schedule(new Scheduled { at = (Math.Floor(Time / Hour) + 1) * Hour, job = Job.Barrage });
            if (!s.Loading) return;
            WatchHarbours(true);
            UpdateIncome();
        }

        static void Sync(Archive s, Order[] orders)
        {
            for (int i = 0; i < orders.Length; i++)
                orders[i] = new Order { what = s.Int(orders[i].what), start = s.Number(orders[i].start), end = s.Number(orders[i].end) };
        }

        /// <summary>Where it set out. Older files know only the last stop.</summary>
        static void SyncLeft(Archive s, Army a)
        {
            if (s.Version < 10)
            {
                a.left = a.From;
                if (a.IsFleet) (a.leftX, a.leftY) = (a.course[0], a.course[1]);
                return;
            }
            a.left = s.Int(a.left);
            if (a.IsFleet) (a.leftX, a.leftY) = (s.Number(a.leftX), s.Number(a.leftY));
        }

        static Army Sync(Archive s, Army a)
        {
            int id = s.Int(a?.Id ?? 0), country = s.Int(a?.Owner ?? 0);
            a ??= new Army(id, country, 0);
            a.From = s.Int(a.From);
            a.To = s.Int(a.To);
            a.Origin = s.Int(a.Origin);
            int kinds = s.Version < 2 ? 3 : s.Version < 3 ? 5 : Balance.UnitCount;
            for (int u = 0; u < kinds; u++) a.hp[u] = s.Number(a.hp[u]);
            for (int u = 0; u < kinds; u++) a.count[u] = s.Int(a.count[u]);
            s.List(a.path, s.Int);
            a.start = s.Number(a.start);
            a.end = s.Number(a.end);
            a.held = s.Number(a.held);
            a.since = s.Number(a.since);
            a.stamp = s.Int(a.stamp);
            a.retiring = s.Flag(a.retiring);
            a.boards = s.Flag(a.boards);
            if (s.Version >= 6) a.track = s.Int(a.track);
            if (s.Version >= 16) a.wins = s.Number(a.wins);
            return a;
        }

        Battle Sync(Archive s, Battle b)
        {
            b ??= new Battle();
            b.Province = s.Int(b.Province);
            b.Near = s.Int(b.Near);
            b.Started = s.Number(b.Started);
            b.NextRound = s.Number(b.NextRound);
            s.List(b.armies, a => Place(s, armies, a));
            if (s.Version >= 6) b.clash = s.Int(b.clash);
            if (s.Version >= 16) s.List(b.fallen, s.Int);
            if (s.Loading) foreach (var a in b.armies) a.Battle = b;
            return b;
        }

        Flight Sync(Archive s, Flight f)
        {
            int country = s.Int(f?.Owner ?? 0), home = s.Int(f?.Base ?? 0);
            f ??= new Flight(country, home, null);
            // The army it is after may have been destroyed on the way; only its owner still matters then.
            bool dead = s.Flag(f.Target != null && !f.Target.alive);
            if (dead)
            {
                int foe = s.Int(f.Target?.Owner ?? 0);
                f.Target ??= new Army(-1, foe, 0) { alive = false };
            }
            else f.Target = PlaceForce(s, f.Target);
            f.Count = s.Int(f.Count);
            f.Phase = (FlightPhase)s.Int((int)f.Phase);
            f.X = s.Number(f.X);
            f.Y = s.Number(f.Y);
            f.hp = s.Number(f.hp);
            f.start = s.Number(f.start);
            f.end = s.Number(f.end);
            if (s.Version >= 11) f.Works = s.Int(f.Works);
            if (s.Version >= 14) f.Guards = s.Flag(f.Guards);
            return f;
        }

        Scheduled Sync(Archive s, Scheduled j)
        {
            // Jobs overtaken by events stay as empty ones: income is added up from job to job and must round the same way.
            bool stale = j.army != null && (!j.army.alive || j.stamp != j.army.stamp)
                || j.other != null && (!j.other.alive || j.otherStamp != j.other.stamp)
                || j.battle != null && j.battle.over
                || j.flight != null && !j.flight.alive;
            if (stale) j = new Scheduled { at = j.at, job = Job.Nothing };
            return new Scheduled
            {
                at = s.Number(j.at),
                job = (Job)s.Int((int)j.job),
                province = s.Int(j.province),
                stamp = s.Int(j.stamp),
                otherStamp = s.Int(j.otherStamp),
                army = PlaceForce(s, j.army),
                other = Place(s, armies, j.other),
                battle = Place(s, battles, j.battle),
                flight = Place(s, flights, j.flight)
            };
        }

        /// <summary>An army like any other reference, or a fleet, counted down from -2.</summary>
        Army PlaceForce(Archive s, Army a)
        {
            int i = s.Int(a == null ? -1 : a.IsFleet ? -2 - fleets.IndexOf(a) : armies.IndexOf(a));
            return i == -1 ? null : i < 0 ? fleets[-2 - i] : armies[i];
        }

        /// <summary>A reference, kept as the place in its list; -1 stands for none.</summary>
        static T Place<T>(Archive s, List<T> list, T item) where T : class
        {
            int i = s.Int(item == null ? -1 : list.IndexOf(item));
            return i < 0 ? null : list[i];
        }
    }
}
