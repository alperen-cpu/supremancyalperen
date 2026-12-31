using System;
using System.Collections.Generic;
using System.IO;

namespace Game.Rules
{
    /// <summary>Pieces a view of a match is made of. Travels as a number.</summary>
    internal enum Part : byte { Match, Province, Country, Force, Battle, Flight, General, Stock, Happenings }

    /// <summary>
    /// The match as one player sees it. A mirror decides nothing: it lets the clock run and shows what the server says
    /// through a <see cref="Lens"/>. Everything it was not told stays empty.
    /// </summary>
    public sealed partial class World
    {
        // ---- On the server ----

        int marks;
        /// <summary>A number for things that have none, given when somebody first sees them.</summary>
        internal int Mark(ref int mark) => mark > 0 ? mark : mark = ++marks;
        internal static long KeyOf(Part part, int id) => (long)part << 32 | (uint)id;

        /// <summary>Hears everything that happens, before anybody else.</summary>
        internal Action<Happening> Witnessed
        {
            set
            {
                void Tell(Happened what, int a = 0, int b = 0, int c = 0, object who = null, Army other = null, double until = 0) =>
                    value(new Happening { what = what, a = a, b = b, c = c, who = who, other = other, until = until });
                RelationChanged += (a, b, next) => Tell(Happened.Relation, a, b, (int)next);
                ProvinceCaptured += (p, from, to) => Tell(Happened.Captured, p, from, to);
                ProvinceIntegrated += p => Tell(Happened.Integrated, p);
                ProvinceChanged += p => Tell(Happened.Changed, p);
                BuildingFinished += (p, b) => Tell(Happened.Built, p, (int)b);
                UnitFinished += (p, u) => Tell(Happened.Trained, p, (int)u);
                BattleStarted += b => Tell(Happened.BattleStarted, who: b);
                BattleEnded += (b, winner) => Tell(Happened.BattleEnded, winner, who: b);
                ArmyMerged += (gone, into) => Tell(Happened.Merged, who: gone, other: into);
                ArmyDestroyed += a => Tell(Happened.Destroyed, who: a);
                FlightStarted += f => Tell(Happened.TookOff, who: f);
                AirStruck += (f, target, lost) => Tell(Happened.Struck, lost, who: f, other: target);
                Shelled += (guns, target) => Tell(Happened.Shelled, who: guns, other: target);
                GeneralChosen += g => Tell(Happened.Chosen, who: g);
                GeneralMoved += g => Tell(Happened.Moved, who: g);
                GeneralPromoted += g => Tell(Happened.Promoted, who: g);
                GeneralWounded += g => Tell(Happened.Wounded, who: g);
                ResearchStarted += (c, t) => Tell(Happened.Studying, c, (int)t);
                ResearchFinished += (c, t) => Tell(Happened.Learned, c, (int)t);
                OfferMade += o => Tell(Happened.Offered, o.from, o.to, (int)o.wants, until: o.until);
                OfferAnswered += (o, yes) => Tell(Happened.Answered, o.from, o.to, (int)o.wants * 2 + (yes ? 1 : 0), until: o.until);
                CountryFell += c => Tell(Happened.Fell, c);
                MatchWon += c => Tell(Happened.Won, c);
                WaveCame += n => Tell(Happened.Wave, n);
                OilHeld += (c, held) => Tell(Happened.Oil, c, held ? 1 : 0);
                WorksStruck += (f, p, lost) => Tell(Happened.Wrecked, p, lost, who: f);
                BlockadeChanged += (p, by) => Tell(Happened.Blockade, p, by);
                RevoltStarted += p => Tell(Happened.Revolt, p);
                RevoltEnded += (p, won) => Tell(Happened.Calmed, p, won ? 1 : 0);
                CountryRose += (c, p) => Tell(Happened.Rose, c, p);
                Incited += (p, by) => Tell(Happened.Incited, p, by);
                AgentCaught += (p, by) => Tell(Happened.Caught, p, by);
                ProjectStarted += (c, k, p) => Tell(Happened.Began, c, (int)k, p);
                ProjectFinished += (c, k, p) => Tell(Happened.Finished, c, (int)k, p);
                ProjectLost += (c, k, p) => Tell(Happened.Razed, c, (int)k, p);
                BidMade += b => Tell(Happened.Asked, b.from, b.to, b.city, until: b.until);
                BidAnswered += (b, yes) => Tell(Happened.Replied, b.from, b.to, b.city * 2 + (yes ? 1 : 0), until: b.until);
                TradeOpened += t => Tell(Happened.Opened, t.A, t.B);
                TradeChanged += (t, by) => Tell(Happened.Raided, t.A, t.B, by);
                TradeEnded += (t, by) => Tell(Happened.Ended, t.A, t.B, by, until: t.From * 1000 + t.To);
                ArmyPromoted += a => Tell(Happened.Ranked, who: a);
                Scored += (c, planes, n) => Tell(Happened.Scored, c, planes ? 1 : 0, n);
                PlanesFled += (c, from, to, away, lost) => Tell(Happened.Fled, from, to, c, until: away * 1000 + lost);
            }
        }

        // ---- Both ways: what is written here is read there ----

        internal void ShowMatch(Archive s, int viewer)
        {
            Winner = s.Int(Winner);
            Champion = s.Int(Champion);
            seed = s.Int(seed);
            Waves = s.Int(Waves);
            var mine = s.Loading ? new List<Offer>() : offers.FindAll(o => o.from == viewer || o.to == viewer);
            s.List(mine, o => new Offer(s.Int(o.from), s.Int(o.to), (Relation)s.Int((int)o.wants), s.Number(o.until)));
            if (s.Loading)
            {
                offers.Clear();
                offers.AddRange(mine);
            }
            ShowTrade(s, viewer);
            // The whole story, armies in the dark included, is only for afterwards.
            if (s.Flag(Winner >= 0)) SyncChronicle(s);
        }

        /// <param name="open">The country it belongs to is known, and with it how its works, its harbour and its people fare.</param>
        internal void ShowProvince(Archive s, int p, bool own, bool open)
        {
            owner[p] = s.Int(owner[p]);
            core[p] = s.Int(core[p]);
            capturedAt[p] = s.Number(capturedAt[p]);
            open = s.Flag(open);
            damage[p] = open ? s.Number(damage[p]) : s.Loading ? 0 : damage[p];
            blockader[p] = open ? s.Int(blockader[p]) : s.Loading ? -1 : blockader[p];
            unrest[p] = open ? s.Number(unrest[p]) : s.Loading ? 0 : unrest[p];
            settled[p] = open ? s.Number(settled[p]) : s.Loading ? 0 : settled[p];
            rebels[p] = open ? s.Number(rebels[p]) : s.Loading ? 0 : rebels[p];
            roseAt[p] = open ? s.Number(roseAt[p]) : s.Loading ? 0 : roseAt[p];
            inciter[p] = open ? s.Int(inciter[p]) : s.Loading ? -1 : inciter[p];
            inciteEnds[p] = open ? s.Number(inciteEnds[p]) : s.Loading ? 0 : inciteEnds[p];
            own = s.Flag(own);
            for (int b = 0; b < Balance.BuildingCount; b++) levels[p, b] = own ? s.Int(levels[p, b]) : s.Loading ? 0 : levels[p, b];
            if (own)
            {
                construction[p] = Show(s, construction[p]);
                training[p] = Show(s, training[p]);
                planes[p] = s.Int(planes[p]);
                planeHp[p] = s.Number(planeHp[p]);
                planeSince[p] = s.Number(planeSince[p]);
            }
            else if (s.Loading)
            {
                construction[p] = training[p] = default;
                planes[p] = 0;
                planeHp[p] = 0;
            }
        }

        static Order Show(Archive s, Order o) => new Order { what = s.Int(o.what), start = s.Number(o.start), end = s.Number(o.end) };

        internal void ShowCountry(Archive s, int c, bool own, bool open)
        {
            fallen[c] = s.Flag(fallen[c]);
            reborn[c] = s.Flag(reborn[c]);
            holding[c] = s.Number(holding[c]);
            for (int other = 0; other < CountryCount; other++) relations[c, other] = (Relation)s.Int((int)relations[c, other]);
            if (s.Flag(open)) known[c] = s.Int(known[c]);
            else if (s.Loading) known[c] = 0;
            ShowProjects(s, c, own || open);
            if (!s.Flag(own)) return;
            calmUntil[c] = s.Number(calmUntil[c]);
            studies[c] = Show(s, studies[c]);
            downed[c] = s.Int(downed[c]);
            awaited[c] = s.Int(awaited[c]);
        }

        internal Army ShowForce(Archive s, Army a)
        {
            int id = s.Int(a?.Id ?? 0), country = s.Int(a?.Owner ?? 0);
            bool fresh = s.Loading && !seenForces.TryGetValue(id, out a);
            if (fresh) seenForces[id] = a = new Army(id, country, 0);
            a.From = s.Int(a.From);
            a.To = s.Int(a.To);
            a.Origin = s.Int(a.Origin);
            for (int u = 0; u < Balance.UnitCount; u++) a.count[u] = s.Int(a.count[u]);
            for (int u = 0; u < Balance.UnitCount; u++) a.hp[u] = s.Number(a.hp[u]);
            s.List(a.path, s.Int);
            a.start = s.Number(a.start);
            a.end = s.Number(a.end);
            a.held = s.Number(a.held);
            a.since = s.Number(a.since);
            a.boards = s.Flag(a.boards);
            a.wins = s.Number(a.wins);
            // Where it set out is not told, only noticed; the server knows better.
            if (s.Loading && (fresh || !a.OnRoad && a.Battle == null)) a.left = a.From;
            if (!s.Flag(a.IsFleet)) return a;
            a.course ??= new List<double>();
            s.List(a.course, s.Number);
            if (s.Loading && (fresh || !a.UnderWay)) (a.leftX, a.leftY) = (a.course[0], a.course[1]);
            return a;
        }

        internal Battle ShowBattle(Archive s, Battle b)
        {
            int id = s.Int(b?.mark ?? 0);
            if (s.Loading && !seenBattles.TryGetValue(id, out b)) seenBattles[id] = b = new Battle { mark = id };
            b.Province = s.Int(b.Province);
            b.Near = s.Int(b.Near);
            b.Started = s.Number(b.Started);
            b.NextRound = s.Number(b.NextRound);
            s.List(b.armies, a => ShowPlace(s, a));
            return b;
        }

        internal Flight ShowFlight(Archive s, Flight f)
        {
            int id = s.Int(f?.mark ?? 0), country = s.Int(f?.Owner ?? 0), home = s.Int(f?.Base ?? 0);
            if (s.Loading && !seenFlights.TryGetValue(id, out f)) seenFlights[id] = f = new Flight(country, home, null) { mark = id };
            f.Base = home;
            // Nobody, somebody still there, or somebody who is gone by now.
            int target = s.Int(f.Target == null ? 0 : f.Target.alive ? 1 : 2);
            if (target == 0) f.Target = null;
            else if (target == 1) f.Target = ShowPlace(s, f.Target);
            else
            {
                int foe = s.Int(f.Target?.Owner ?? 0);
                f.Target ??= new Army(-1, foe, home) { alive = false };
            }
            f.Count = s.Int(f.Count);
            f.Phase = (FlightPhase)s.Int((int)f.Phase);
            f.X = s.Number(f.X);
            f.Y = s.Number(f.Y);
            f.hp = s.Number(f.hp);
            f.start = s.Number(f.start);
            f.end = s.Number(f.end);
            f.Met = s.Int(f.Met);
            f.Downed = s.Int(f.Downed);
            f.LostToPlanes = s.Int(f.LostToPlanes);
            f.Works = s.Int(f.Works);
            f.Guards = s.Flag(f.Guards);
            return f;
        }

        internal General ShowGeneral(Archive s, General g, bool own)
        {
            int id = s.Int(g?.mark ?? 0), kind = s.Int((int)(g?.Kind ?? 0)), country = s.Int(g?.Owner ?? 0);
            if (s.Loading && !seenGenerals.TryGetValue(id, out g)) seenGenerals[id] = g = new General((GeneralKind)kind, country) { mark = id };
            g.Kills = s.Number(g.Kills);
            g.Army = s.Flag(g.Army != null) ? ShowPlace(s, g.Army) : null;
            if (!s.Flag(own)) return g;
            g.until = s.Number(g.until);
            g.Goal = s.Flag(g.Goal != null) ? ShowPlace(s, g.Goal) : null;
            return g;
        }

        Army ShowPlace(Archive s, Army a)
        {
            int id = s.Int(a?.Id ?? 0);
            if (!s.Loading) return a;
            return seenForces.TryGetValue(id, out var there) ? there : throw new InvalidDataException("Bilinmeyen ordu " + id);
        }

        // ---- In the game ----

        /// <summary>Everything ever shown and not yet taken away, by its number.</summary>
        Dictionary<int, Army> seenForces;
        Dictionary<int, Battle> seenBattles;
        Dictionary<int, Flight> seenFlights;
        Dictionary<int, General> seenGenerals;

        /// <summary>The country whose view it is.</summary>
        int viewed = -1;

        /// <summary>Shows what a server sees instead of deciding anything itself.</summary>
        public bool IsMirror => seenForces != null;

        /// <summary>Makes a new world an empty mirror.</summary>
        internal void BecomeMirror()
        {
            seenForces = new Dictionary<int, Army>();
            seenBattles = new Dictionary<int, Battle>();
            seenFlights = new Dictionary<int, Flight>();
            seenGenerals = new Dictionary<int, General>();
            queue.Clear();
            armies.Clear();
            fleets.Clear();
            Array.Clear(stock, 0, stock.Length);
            Array.Clear(levels, 0, levels.Length);
            Array.Clear(planes, 0, planes.Length);
        }

        /// <summary>The moment of the match a view shows.</summary>
        public static double MomentOf(byte[] view) => BitConverter.ToDouble(view, 0);

        /// <summary>Lets a mirror's clock run: armies walk on, income comes in, but nothing is decided.</summary>
        public void Follow(double to)
        {
            if (!IsMirror) throw new InvalidOperationException();
            if (Winner >= 0 || to <= Time) return;
            Earn(to - Time);
            // What others earn is not known here, only guessed from their land.
            for (int c = 0; c < CountryCount; c++) if (c != viewed) for (int r = 0; r < Balance.ResourceCount; r++) stock[c, r] = 0;
            Time = to;
        }

        /// <summary>Takes over what the server says, then tells the screens what happened.</summary>
        public void Show(byte[] view)
        {
            if (!IsMirror) throw new InvalidOperationException();
            using var reader = new BinaryReader(new MemoryStream(view));
            var s = new Archive(reader, Snapshot.Version);
            Time = reader.ReadDouble();
            bool whole = reader.ReadBoolean();
            if (whole && reader.ReadInt32() != Fingerprint) throw new InvalidDataException("Başka bir harita");
            var shown = new HashSet<long>();
            bool offersMoved = false;
            bidsMoved = false;
            Part part;
            while ((part = (Part)reader.ReadByte()) != Part.Happenings)
            {
                int id = reader.ReadInt32();
                shown.Add(KeyOf(part, id));
                switch (part)
                {
                    case Part.Match:
                        var before = offers.ToArray();
                        ShowMatch(s, 0);
                        offersMoved = before.Length != offers.Count || !Array.TrueForAll(before, offers.Contains);
                        break;
                    case Part.Province: ShowProvince(s, id, false, false); break;
                    case Part.Country: ShowCountry(s, id, false, false); break;
                    case Part.Force: ShowForce(s, null); break;
                    case Part.Battle: ShowBattle(s, null); break;
                    case Part.Flight: ShowFlight(s, null); break;
                    case Part.General: ShowGeneral(s, null, false); break;
                    case Part.Stock: viewed = id; for (int r = 0; r < Balance.ResourceCount; r++) stock[id, r] = reader.ReadDouble(); break;
                    default: throw new InvalidDataException();
                }
            }
            var events = new Happening[reader.ReadInt32()];
            for (int i = 0; i < events.Length; i++)
                events[i] = new Happening
                {
                    what = (Happened)reader.ReadByte(), a = reader.ReadInt32(), b = reader.ReadInt32(), c = reader.ReadInt32(), until = reader.ReadDouble(),
                    who = Seen(reader.ReadInt64()), other = (Army)Seen(reader.ReadInt64())
                };
            for (int i = reader.ReadInt32(); i > 0; i--) Vanish(reader.ReadInt64());
            // After a gap everything is said again, and what is not mentioned is gone.
            if (whole)
            {
                foreach (int id in new List<int>(seenForces.Keys)) if (!shown.Contains(KeyOf(Part.Force, id))) Vanish(KeyOf(Part.Force, id));
                foreach (int id in new List<int>(seenBattles.Keys)) if (!shown.Contains(KeyOf(Part.Battle, id))) Vanish(KeyOf(Part.Battle, id));
                foreach (int id in new List<int>(seenFlights.Keys)) if (!shown.Contains(KeyOf(Part.Flight, id))) Vanish(KeyOf(Part.Flight, id));
                foreach (int id in new List<int>(seenGenerals.Keys)) if (!shown.Contains(KeyOf(Part.General, id))) Vanish(KeyOf(Part.General, id));
            }
            Tidy();
            foreach (var e in events) Tell(e);
            if (offersMoved) OffersChanged?.Invoke();
            if (bidsMoved) BidsChanged?.Invoke();
        }

        object Seen(long key)
        {
            if (key < 0) return null;
            int id = (int)(uint)key;
            return (Part)(key >> 32) switch
            {
                Part.Force => seenForces.TryGetValue(id, out var a) ? a : null,
                Part.Battle => seenBattles.TryGetValue(id, out var b) ? b : null,
                Part.Flight => seenFlights.TryGetValue(id, out var f) ? f : null,
                Part.General => seenGenerals.TryGetValue(id, out var g) ? g : (object)null,
                _ => null
            };
        }

        void Vanish(long key)
        {
            int id = (int)(uint)key;
            switch (Seen(key))
            {
                case Army a: a.alive = false; seenForces.Remove(id); break;
                case Battle b: b.over = true; b.armies.Clear(); seenBattles.Remove(id); break;
                case Flight f: f.alive = false; seenFlights.Remove(id); break;
                case General g: seenGenerals.Remove(id); break;
            }
        }

        /// <summary>Lists and links that follow from what has been shown.</summary>
        void Tidy()
        {
            void Refill<T>(List<T> list, Dictionary<int, T> from, Predicate<T> which)
            {
                // Those that stay keep their place: screens hold on to the order.
                var old = new HashSet<T>(list);
                list.RemoveAll(x => !which(x));
                foreach (var x in from.Values) if (which(x) && !old.Contains(x)) list.Add(x);
            }
            Refill(armies, seenForces, a => a.alive && !a.IsFleet);
            Refill(fleets, seenForces, a => a.alive && a.IsFleet);
            Refill(battles, seenBattles, b => !b.over);
            Refill(flights, seenFlights, f => f.alive);
            Refill(generals, seenGenerals, g => seenGenerals.TryGetValue(g.mark, out var there) && there == g);
            foreach (var a in seenForces.Values)
            {
                a.Battle = null;
                a.General = null;
            }
            foreach (var b in battles) foreach (var a in b.armies) a.Battle = b;
            foreach (var g in generals) if (g.Army != null) g.Army.General = g;
            UpdateIncome();
        }

        void Tell(Happening e)
        {
            switch (e.what)
            {
                case Happened.Relation: RelationChanged?.Invoke(e.a, e.b, (Relation)e.c); break;
                case Happened.Captured: ProvinceCaptured?.Invoke(e.a, e.b, e.c); break;
                case Happened.Integrated: ProvinceIntegrated?.Invoke(e.a); break;
                case Happened.Changed: ProvinceChanged?.Invoke(e.a); break;
                case Happened.Built: BuildingFinished?.Invoke(e.a, (Building)e.b); break;
                case Happened.Trained: UnitFinished?.Invoke(e.a, (Unit)e.b); break;
                case Happened.BattleStarted when e.who is Battle b: if (!b.over) BattleStarted?.Invoke(b); break;
                case Happened.BattleEnded when e.who is Battle b: BattleEnded?.Invoke(b, e.a); break;
                case Happened.Merged when e.who is Army a && e.other != null: ArmyMerged?.Invoke(a, e.other); break;
                case Happened.Destroyed when e.who is Army a: ArmyDestroyed?.Invoke(a); break;
                case Happened.TookOff when e.who is Flight f: FlightStarted?.Invoke(f); break;
                case Happened.Struck when e.who is Flight f && e.other != null: AirStruck?.Invoke(f, e.other, e.a); break;
                case Happened.Shelled when e.who is Army a && e.other != null: Shelled?.Invoke(a, e.other); break;
                case Happened.Chosen when e.who is General g: GeneralChosen?.Invoke(g); break;
                case Happened.Moved when e.who is General g: GeneralMoved?.Invoke(g); break;
                case Happened.Promoted when e.who is General g: GeneralPromoted?.Invoke(g); break;
                case Happened.Wounded when e.who is General g: GeneralWounded?.Invoke(g); break;
                case Happened.Studying: ResearchStarted?.Invoke(e.a, (Tech)e.b); break;
                case Happened.Learned: ResearchFinished?.Invoke(e.a, (Tech)e.b); break;
                case Happened.Offered: OfferMade?.Invoke(new Offer(e.a, e.b, (Relation)e.c, e.until)); break;
                case Happened.Answered: OfferAnswered?.Invoke(new Offer(e.a, e.b, (Relation)(e.c / 2), e.until), e.c % 2 != 0); break;
                case Happened.Fell: CountryFell?.Invoke(e.a); break;
                case Happened.Won: MatchWon?.Invoke(e.a); break;
                case Happened.Wave: WaveCame?.Invoke(e.a); break;
                case Happened.Oil: OilHeld?.Invoke(e.a, e.b != 0); break;
                case Happened.Wrecked when e.who is Flight f: WorksStruck?.Invoke(f, e.a, e.b); break;
                case Happened.Blockade: BlockadeChanged?.Invoke(e.a, e.b); break;
                case Happened.Revolt: RevoltStarted?.Invoke(e.a); break;
                case Happened.Calmed: RevoltEnded?.Invoke(e.a, e.b != 0); break;
                case Happened.Rose: CountryRose?.Invoke(e.a, e.b); break;
                case Happened.Incited: Incited?.Invoke(e.a, e.b); break;
                case Happened.Caught: AgentCaught?.Invoke(e.a, e.b); break;
                case Happened.Began: ProjectStarted?.Invoke(e.a, (Project)e.b, e.c); break;
                case Happened.Finished: ProjectFinished?.Invoke(e.a, (Project)e.b, e.c); break;
                case Happened.Razed: ProjectLost?.Invoke(e.a, (Project)e.b, e.c); break;
                case Happened.Asked: BidMade?.Invoke(new Bid(e.a, e.b, e.c, e.until)); break;
                case Happened.Replied: BidAnswered?.Invoke(new Bid(e.a, e.b, e.c / 2, e.until), e.c % 2 != 0); break;
                case Happened.Opened when TradeOf(e.a, e.b) is { } t: TradeOpened?.Invoke(t); break;
                case Happened.Raided when TradeOf(e.a, e.b) is { } t: TradeChanged?.Invoke(t, e.c); break;
                case Happened.Ended: TradeEnded?.Invoke(new TradeRoute { A = e.a, B = e.b, From = (int)e.until / 1000, To = (int)e.until % 1000 }, e.c); break;
                case Happened.Ranked when e.who is Army a: ArmyPromoted?.Invoke(a); break;
                case Happened.Scored: Scored?.Invoke(e.a, e.b != 0, e.c); break;
                case Happened.Fled: PlanesFled?.Invoke(e.c, e.a, e.b, (int)e.until / 1000, (int)e.until % 1000); break;
            }
        }
    }
}
