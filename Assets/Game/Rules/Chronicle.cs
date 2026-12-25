using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>A province changed hands.</summary>
    public struct Taking
    {
        public double Time;
        public int Province, From, To;
    }

    /// <summary>What one country brought to a battle, and what it took home.</summary>
    public sealed class Party
    {
        public int Owner { get; internal set; }
        /// <summary>0 or 1: who fights together.</summary>
        public int Side { get; internal set; }
        public int Infantry { get; internal set; }
        public int Tanks { get; internal set; }
        /// <summary>Artillery and air defence.</summary>
        public int Guns { get; internal set; }
        public int Left { get; internal set; }
        public int Brought => Infantry + Tanks + Guns;
    }

    /// <summary>A battle from its first shot to its last.</summary>
    public sealed class Clash
    {
        public double Start { get; internal set; }
        /// <summary>-1 when it was still going on as the match ended.</summary>
        public double End { get; internal set; } = -1;
        public int Near { get; internal set; }
        public bool OnRoad { get; internal set; }
        public int Winner { get; internal set; } = -1;
        internal readonly List<Party> parties = new List<Party>();
        public IReadOnlyList<Party> Parties => parties;

        public int Size
        {
            get
            {
                int sum = 0;
                foreach (var p in parties) sum += p.Brought;
                return sum;
            }
        }
    }

    public enum Troop { Infantry, Tanks, Guns, Ship }

    /// <summary>One army staying or marching for some whole hours.</summary>
    public struct Track
    {
        internal ulong when, what;

        static int Part(ulong bits, int at, int size) => (int)(bits >> at & (1UL << size) - 1);

        /// <summary>Hours since the match began.</summary>
        public int Start => Part(when, 0, 16);
        public int End => Part(when, 16, 16);
        public int From => Part(when, 32, 16);
        public int To => Part(when, 48, 16);
        public int Owner => Part(what, 0, 8);
        public Troop Troop => (Troop)Part(what, 8, 7);
        public bool Fights => Part(what, 15, 1) > 0;
        public int Size => Part(what, 16, 16);
        /// <summary>Share of the road behind it, at the start and at the end.</summary>
        public double First => Part(what, 32, 8) / 255.0;
        public double Last => Part(what, 40, 8) / 255.0;

        internal Track(int start, int end, int from, int to, int owner, Troop look, bool fights, int size, double first, double last)
        {
            when = (ulong)start | (ulong)end << 16 | (ulong)from << 32 | (ulong)to << 48;
            what = (ulong)owner | (ulong)look << 8 | (fights ? 1UL << 15 : 0) | (ulong)Math.Min(size, 65535) << 16 | Share(first) << 32 | Share(last) << 40;
        }

        static ulong Share(double v) => (ulong)Math.Round(Math.Max(0, Math.Min(1, v)) * 255);
    }

    /// <summary>A general got another star.</summary>
    public struct Honour
    {
        public double Time;
        public GeneralKind Kind;
        public int Owner, Rank, Province;
    }

    /// <summary>What happened in a match until somebody won it, for telling it again at the end.</summary>
    public sealed class Chronicle
    {
        internal readonly List<Taking> takings = new List<Taking>();
        internal readonly List<(double time, int country)> falls = new List<(double, int)>();
        internal readonly List<Honour> honours = new List<Honour>();
        internal readonly List<Clash> clashes = new List<Clash>();
        internal readonly List<Track> tracks = new List<Track>();

        /// <summary>False for matches begun before there were chronicles.</summary>
        public bool Complete { get; internal set; } = true;
        public IReadOnlyList<Taking> Takings => takings;
        public IReadOnlyList<(double time, int country)> Falls => falls;
        public IReadOnlyList<Honour> Honours => honours;
        public IReadOnlyList<Clash> Clashes => clashes;
        public IReadOnlyList<Track> Tracks => tracks;
    }

    public sealed partial class World
    {
        /// <summary>Smaller armies leave no track unless they fight, and there is an end to the paper.</summary>
        const int SmallestTracked = 4, MostTracks = 20000;

        public Chronicle Chronicle { get; } = new Chronicle();
        bool Writing => Chronicle.Complete && Winner < 0 && !Endless;

        /// <summary>Who owned the province when the match began.</summary>
        public int FirstOwnerOf(int province) => specs[province].owner;

        void NoteTaking(int province, int from, int to)
        {
            if (Writing) Chronicle.takings.Add(new Taking { Time = Time, Province = province, From = from, To = to });
        }

        void NoteFall(int country)
        {
            if (Writing) Chronicle.falls.Add((Time, country));
        }

        void NoteHonour(General g)
        {
            if (Writing) Chronicle.honours.Add(new Honour { Time = Time, Kind = g.Kind, Owner = g.Owner, Rank = g.Rank, Province = g.Army.From });
        }

        void NoteBattle(Battle b)
        {
            if (!Writing) return;
            b.clash = Chronicle.clashes.Count;
            Chronicle.clashes.Add(new Clash { Start = Time, Near = b.Near, OnRoad = b.Province < 0 });
        }

        void NoteJoin(Battle b, Army a)
        {
            if (!Writing || b.clash < 0) return;
            var c = Chronicle.clashes[b.clash];
            var p = PartyOf(c, a.Owner);
            if (p == null)
            {
                // Whoever is at war with the first one stands on the other side.
                p = new Party { Owner = a.Owner, Side = c.parties.Count > 0 && AtWar(a.Owner, c.parties[0].Owner) ? 1 : 0 };
                c.parties.Add(p);
            }
            p.Infantry += a.CountOf(Unit.Infantry);
            p.Tanks += a.CountOf(Unit.Tank);
            p.Guns += a.CountOf(Unit.Artillery) + a.CountOf(Unit.AirDefence);
        }

        void NoteLeave(Battle b, Army a)
        {
            if (Writing && b.clash >= 0 && PartyOf(Chronicle.clashes[b.clash], a.Owner) is { } p) p.Left = Math.Min(p.Brought, p.Left + a.Size);
        }

        void NoteEnd(Battle b, int winner)
        {
            if (!Writing || b.clash < 0) return;
            Chronicle.clashes[b.clash].End = Time;
            Chronicle.clashes[b.clash].Winner = winner;
        }

        static Party PartyOf(Clash c, int country) => c.parties.Find(p => p.Owner == country);

        /// <summary>Every hour: where the armies are.</summary>
        void NoteArmies()
        {
            if (!Writing) return;
            int hour = (int)Math.Round(Time / Hour);
            var tracks = Chronicle.tracks;
            foreach (var a in armies)
            {
                bool fights = a.Battle != null;
                int size = a.Size;
                if (size < SmallestTracked && !fights || tracks.Count >= MostTracks)
                {
                    a.track = -1;
                    continue;
                }
                var look = Afloat(a) ? Troop.Ship : a.CountOf(Unit.Tank) >= Math.Max(1, size / 4) ? Troop.Tanks : a.CountOf(Unit.Artillery) > size / 3 ? Troop.Guns : Troop.Infantry;
                double at = a.OnRoad ? ProgressOf(a) : 0;
                if (a.track >= 0)
                {
                    var last = tracks[a.track];
                    if (last.From == a.From && last.To == a.To && last.Troop == look && last.Fights == fights)
                    {
                        tracks[a.track] = new Track(last.Start, hour, a.From, a.To, a.Owner, look, fights, size, last.First, at);
                        continue;
                    }
                    a.track = tracks.Count;
                    // It goes on where the last track ended.
                    tracks.Add(new Track(last.End, hour, a.From, a.To, a.Owner, look, fights, size, last.From == a.From && last.To == a.To ? last.Last : a.OnRoad && last.To == a.From ? 0 : at, at));
                    continue;
                }
                a.track = tracks.Count;
                tracks.Add(new Track(hour, hour, a.From, a.To, a.Owner, look, fights, size, at, at));
            }
        }

        void SyncChronicle(Archive s)
        {
            var c = Chronicle;
            if (s.Version < 6)
            {
                c.Complete = false;
                return;
            }
            c.Complete = s.Flag(c.Complete);
            s.List(c.takings, t => new Taking { Time = s.Number(t.Time), Province = s.Int(t.Province), From = s.Int(t.From), To = s.Int(t.To) });
            s.List(c.falls, f => (s.Number(f.time), s.Int(f.country)));
            s.List(c.honours, h => new Honour { Time = s.Number(h.Time), Kind = (GeneralKind)s.Int((int)h.Kind), Owner = s.Int(h.Owner), Rank = s.Int(h.Rank), Province = s.Int(h.Province) });
            s.List(c.clashes, k =>
            {
                k ??= new Clash();
                k.Start = s.Number(k.Start);
                k.End = s.Number(k.End);
                k.Near = s.Int(k.Near);
                k.OnRoad = s.Flag(k.OnRoad);
                k.Winner = s.Int(k.Winner);
                s.List(k.parties, p =>
                {
                    p ??= new Party();
                    p.Owner = s.Int(p.Owner);
                    p.Side = s.Int(p.Side);
                    p.Infantry = s.Int(p.Infantry);
                    p.Tanks = s.Int(p.Tanks);
                    p.Guns = s.Int(p.Guns);
                    p.Left = s.Int(p.Left);
                    return p;
                });
                return k;
            });
            s.List(c.tracks, t => new Track { when = s.Bits(t.when), what = s.Bits(t.what) });
        }
    }
}
