using System;
using System.Collections.Generic;

namespace Game.Rules
{
    public enum Difficulty { Easy, Normal, Hard }
    public enum Character { Aggressive, Balanced, Defensive }

    /// <summary>
    /// How well computer countries think. They never get extra resources, and see no more than a player would but how strong the armies of people are.
    /// </summary>
    internal sealed class Skill
    {
        /// <summary>Game hours between two looks at the situation.</summary>
        public double hours;
        /// <summary>Buildings and units ordered per look.</summary>
        public int orders;
        /// <summary>Share of its strength an attack must be expected to keep.</summary>
        public double margin;
        /// <summary>How far off its guess of enemy strength can be.</summary>
        public double misjudge;
        /// <summary>Sends small parties to empty provinces, counts nearby enemies and walks out of lost battles.</summary>
        public bool sharp, retreats;

        static readonly Skill[] all =
        {
            new Skill { hours = 5, orders = 2, margin = .05, misjudge = .45 },
            new Skill { hours = 2, orders = 4, margin = .2, misjudge = .2, retreats = true },
            new Skill { hours = 1, orders = 12, margin = .3, misjudge = 0, retreats = true, sharp = true }
        };

        public static Skill Of(Difficulty d) => all[(int)d];
    }

    /// <summary>Saved as a number: never change the order.</summary>
    internal enum Mind { Plays, Sleeps, StandsIn }

    /// <summary>Plays every country no person plays, and moves the match clock so that they think at fixed game times.</summary>
    public sealed class Bots
    {
        readonly World world;
        readonly List<Bot> bots = new List<Bot>();

        /// <param name="playable">Countries that may win; the others only defend themselves.</param>
        /// <param name="human">Whether a person plays the country.</param>
        public Bots(World world, IReadOnlyList<bool> playable, Func<int, bool> human, Difficulty difficulty, int seed) : this(world, playable, human, human, difficulty, seed) { }

        /// <param name="without">Countries that get no computer at all.</param>
        Bots(World world, IReadOnlyList<bool> playable, Func<int, bool> human, Func<int, bool> without, Difficulty difficulty, int seed)
        {
            this.world = world;
            var random = new Random(seed);
            for (int c = 0; c < playable.Count; c++)
            {
                int own = random.Next();
                if (!without(c)) bots.Add(new Bot(world, c, playable, human, Skill.Of(difficulty), own));
            }
            world.OfferMade += offer => bots.Find(b => b.Country == offer.to)?.Hear();
            world.BidMade += bid => bots.Find(b => b.Country == bid.to)?.Hear(bid);
            world.ProvinceCaptured += (_, from, to) => { foreach (var b in bots) b.Note(from, to); };
            world.AirStruck += (flight, target, lost) => { foreach (var b in bots) b.Note(flight, target, lost); };
            world.WorksStruck += (flight, province, lost) => { foreach (var b in bots) b.Note(flight, province, lost); };
            world.CountryRose += (country, _) => bots.Find(b => b.Country == country)?.Rise();
            world.ProjectStarted += (country, what, _) => { if (what == Project.Space) foreach (var b in bots) b.HearOfRocket(country); };
            world.RelationChanged += (a, b, next) => { foreach (var x in bots) x.Note(a, b, next); };
        }

        /// <summary>For a match among people: their countries have a computer too, which sleeps until it has to stand in.</summary>
        public static Bots Among(World world, IReadOnlyList<bool> playable, Func<int, bool> human, Difficulty difficulty, int seed)
        {
            var all = new Bots(world, playable, human, _ => false, difficulty, seed);
            foreach (var b in all.bots) if (human(b.Country)) b.Mind = Mind.Sleeps;
            return all;
        }

        /// <summary>The person has been away for long: keeps the country going without starting or ending anything big.</summary>
        internal void StandIn(int country) => bots.Find(b => b.Country == country)?.TakeOver();

        /// <summary>The person is back.</summary>
        internal void Sleep(int country)
        {
            var bot = bots.Find(b => b.Country == country);
            if (bot != null) bot.Mind = Mind.Sleeps;
        }

        /// <summary>Whether a computer looks after the country of a person.</summary>
        public bool StandsIn(int country) => bots.Exists(b => b.Country == country && b.Mind == Mind.StandsIn);

        internal void Sync(Archive s)
        {
            foreach (var b in bots) b.Sync(s);
        }

        /// <summary>Use instead of <see cref="World.Advance"/>.</summary>
        public void Advance(double seconds)
        {
            double end = world.Time + seconds;
            while (true)
            {
                Bot next = null;
                foreach (var b in bots)
                    if (!world.HasFallen(b.Country) && (next == null || b.Next < next.Next)) next = b;
                if (next == null || next.Next > end) break;
                world.Advance(Math.Max(0, next.Next - world.Time));
                if (world.Winner >= 0) return;
                next.Wake();
            }
            world.Advance(Math.Max(0, end - world.Time));
        }
    }
}
