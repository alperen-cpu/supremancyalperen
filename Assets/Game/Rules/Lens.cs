using System;
using System.Collections.Generic;
using System.IO;

namespace Game.Rules
{
    /// <summary>Something that happened in the match and that screens want to hear of, kept until it has been told.</summary>
    internal struct Happening
    {
        public Happened what;
        public int a, b, c;
        public double until;
        /// <summary>An army, battle, flight or general, and the army on the other side.</summary>
        public object who;
        public Army other;
    }

    /// <summary>Travels as a number: add new ones at the end.</summary>
    internal enum Happened
    {
        Relation, Captured, Integrated, Changed, Built, Trained, BattleStarted, BattleEnded, Merged, Destroyed, TookOff, Struck, Shelled,
        Chosen, Moved, Promoted, Wounded, Studying, Learned, Offered, Answered, Fell, Won, Wave, Oil,
        Wrecked, Blockade, Revolt, Calmed, Rose, Incited, Caught, Fled, Began, Finished, Razed, Asked, Replied, Opened, Ended, Raided, Ranked, Scored
    }

    /// <summary>Writes down what happens in a match, once for everybody who watches it.</summary>
    public sealed class Witness
    {
        internal readonly List<Happening> seen = new List<Happening>();
        public World World { get; }

        public Witness(World world)
        {
            World = world;
            world.Witnessed = seen.Add;
        }

        /// <summary>Everybody has been told.</summary>
        public void Clear() => seen.Clear();
    }

    /// <summary>
    /// One player's view of a match. The server looks through it and sends only what this player may know, and of that only
    /// what has changed; what stays in the dark never leaves the server, so no changed game can show it.
    /// </summary>
    public sealed class Lens
    {
        readonly World world;
        readonly int viewer;
        readonly Dictionary<long, byte[]> told = new Dictionary<long, byte[]>();
        readonly MemoryStream block = new MemoryStream();
        readonly BinaryWriter blockWriter;
        readonly double[] stock = new double[Balance.ResourceCount], income = new double[Balance.ResourceCount];
        double toldAt = -1;

        public Lens(World world, int viewer)
        {
            this.world = world;
            this.viewer = viewer;
            blockWriter = new BinaryWriter(block);
        }

        /// <summary>What has changed for this player since the last time; the first time everything.</summary>
        public byte[] Look(Witness witness = null)
        {
            bool whole = toldAt < 0;
            var stream = new MemoryStream();
            var writer = new BinaryWriter(stream);
            writer.Write(world.Time);
            writer.Write(whole);
            if (whole) writer.Write(world.Fingerprint);
            var here = new HashSet<long>();
            var events = Heard(witness, out var extra);

            void Put(Part part, int id, Action<Archive> show)
            {
                block.SetLength(0);
                show(new Archive(blockWriter, Snapshot.Version));
                blockWriter.Flush();
                long key = World.KeyOf(part, id);
                here.Add(key);
                var now = new ReadOnlySpan<byte>(block.GetBuffer(), 0, (int)block.Length);
                if (told.TryGetValue(key, out var before) && now.SequenceEqual(before)) return;
                told[key] = now.ToArray();
                writer.Write((byte)part);
                writer.Write(id);
                writer.Write(now);
            }

            Put(Part.Match, 0, s => world.ShowMatch(s, viewer));
            for (int p = 0; p < world.ProvinceCount; p++) { int id = p; Put(Part.Province, id, s => world.ShowProvince(s, id, world.OwnerOf(id) == viewer, world.Knows(viewer, world.OwnerOf(id)))); }
            for (int c = 0; c < world.CountryCount; c++) { int id = c; Put(Part.Country, id, s => world.ShowCountry(s, id, id == viewer, world.Knows(viewer, id))); }
            foreach (var f in world.Flights) if (Sees(f) && f.Target != null && f.Target.alive) extra.Add(f.Target);
            foreach (var a in world.Forces) if (world.Sees(viewer, a) || extra.Contains(a)) Put(Part.Force, a.Id, s => world.ShowForce(s, a));
            foreach (var b in world.Battles) if (Sees(b)) Put(Part.Battle, world.Mark(ref b.mark), s => world.ShowBattle(s, b));
            foreach (var f in world.Flights) if (Sees(f)) Put(Part.Flight, world.Mark(ref f.mark), s => world.ShowFlight(s, f));
            foreach (var g in world.Generals) if (Sees(g)) Put(Part.General, world.Mark(ref g.mark), s => world.ShowGeneral(s, g, g.Owner == viewer));
            if (StockMoved(whole))
            {
                writer.Write((byte)Part.Stock);
                writer.Write(viewer);
                foreach (double r in stock) writer.Write(r);
            }

            // What happened may still name what is gone now.
            writer.Write((byte)Part.Happenings);
            events.RemoveAll(e => !Known(e.who, here) || !Known(e.other, here));
            writer.Write(events.Count);
            foreach (var e in events)
            {
                writer.Write((byte)e.what);
                writer.Write(e.a);
                writer.Write(e.b);
                writer.Write(e.c);
                writer.Write(e.until);
                writer.Write(e.who == null ? -1 : KeyOf(e.who));
                writer.Write(e.other == null ? -1 : KeyOf(e.other));
            }
            var gone = new List<long>();
            foreach (long key in told.Keys) if (!here.Contains(key)) gone.Add(key);
            writer.Write(gone.Count);
            foreach (long key in gone)
            {
                writer.Write(key);
                told.Remove(key);
            }
            writer.Flush();
            toldAt = world.Time;
            return stream.ToArray();
        }

        bool Known(object what, HashSet<long> here) => what == null || KeyOf(what) is var key && (here.Contains(key) || told.ContainsKey(key));

        long KeyOf(object what) => what switch
        {
            Army a => World.KeyOf(Part.Force, a.Id),
            Battle b => World.KeyOf(Part.Battle, world.Mark(ref b.mark)),
            Flight f => World.KeyOf(Part.Flight, world.Mark(ref f.mark)),
            General g => World.KeyOf(Part.General, world.Mark(ref g.mark)),
            _ => throw new ArgumentException()
        };

        // ---- What this player may know: the same as the screens show ----

        bool Sees(Battle b)
        {
            foreach (var a in b.armies) if (world.Sees(viewer, a)) return true;
            return false;
        }

        bool Sees(Flight f) => world.Knows(viewer, f.Owner) || f.Target?.Owner == viewer || f.Works >= 0 && world.OwnerOf(f.Works) == viewer;

        /// <summary>The generals of others are seen with the army they lead.</summary>
        bool Sees(General g) => g.Owner == viewer || g.Army != null && world.Sees(viewer, g.Army);

        List<Happening> Heard(Witness witness, out HashSet<Army> extra)
        {
            var events = new List<Happening>();
            extra = new HashSet<Army>();
            if (witness == null) return events;
            var changed = new HashSet<int>();
            foreach (var e in witness.seen)
            {
                bool may = e.what switch
                {
                    Happened.Changed => (world.OwnerOf(e.a) == viewer || Stands(e.a)) && changed.Add(e.a),
                    Happened.Built or Happened.Trained => world.OwnerOf(e.a) == viewer,
                    Happened.Blockade or Happened.Revolt => world.Knows(viewer, world.OwnerOf(e.a)),
                    Happened.TookOff or Happened.Struck or Happened.Wrecked => Sees((Flight)e.who),
                    Happened.Shelled => world.Knows(viewer, ((Army)e.who).Owner) || e.other.Owner == viewer,
                    Happened.Incited or Happened.Caught => e.b == viewer || world.Knows(viewer, world.OwnerOf(e.a)),
                    Happened.Began or Happened.Finished or Happened.Razed => world.KnowsProject(viewer, e.a, (Project)e.b),
                    Happened.Fled => world.Knows(viewer, e.c),
                    Happened.Studying or Happened.Learned or Happened.Scored => e.a == viewer,
                    Happened.Asked or Happened.Replied => e.a == viewer || e.b == viewer,
                    Happened.Opened or Happened.Ended or Happened.Raided => e.a == viewer || e.b == viewer || world.AtWar(viewer, e.a) || world.AtWar(viewer, e.b),
                    Happened.Offered or Happened.Answered => e.a == viewer || e.b == viewer,
                    _ => true // The others are public, or name something this player must have been shown.
                };
                if (!may) continue;
                events.Add(e);
                // Shots by friends at somebody this player does not see still land somewhere.
                if (e.what == Happened.Shelled || e.what == Happened.Struck)
                {
                    if (e.who is Army guns && guns.alive) extra.Add(guns);
                    if (e.other.alive) extra.Add(e.other);
                }
            }
            return events;
        }

        /// <summary>Somebody this player sees stands there.</summary>
        bool Stands(int province)
        {
            foreach (var a in world.Forces) if (a.From == province && world.Sees(viewer, a)) return true;
            return false;
        }

        /// <summary>The game counts its own income; it is only told when it would be wrong.</summary>
        bool StockMoved(bool whole)
        {
            bool moved = whole;
            for (int r = 0; r < stock.Length; r++)
            {
                double now = world.StockOf(viewer, (Resource)r);
                stock[r] += income[r] * (world.Time - toldAt) / World.Hour;
                moved |= Math.Abs(stock[r] - now) > .5;
                income[r] = world.IncomeOf(viewer, (Resource)r);
            }
            if (moved) for (int r = 0; r < stock.Length; r++) stock[r] = world.StockOf(viewer, (Resource)r);
            return moved;
        }
    }
}
