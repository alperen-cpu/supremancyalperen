using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>
    /// A match among people, run in equal ticks. The server and every phone run the same ticks with the same orders and so
    /// hold the same match; only orders travel, not armies. <see cref="Digest"/> tells whether they still agree.
    /// </summary>
    public sealed class Match
    {
        /// <summary>Seed of the bots while loading: whatever they are made with is replaced by what the save holds.</summary>
        const int Any = 1;

        public World World { get; }
        public Bots Bots { get; }
        public bool Quick { get; }
        public Difficulty Difficulty { get; }
        public Scenario Scenario => World.Scenario;
        /// <summary>
        /// Ticks run so far. A win stops the clock in the middle of a tick; that tick counts, or nobody would be told to run it.
        /// </summary>
        public long Tick => World.Winner < 0 ? (long)Math.Round(World.Time / Step) : (long)Math.Ceiling(World.Time / Step - 1e-6) + (wonAtOnce ? 1 : 0);
        /// <summary>The match was won before the clock moved in its last tick.</summary>
        bool wonAtOnce, over;

        /// <summary>Game seconds in a tick, and in a real second.</summary>
        public double Step => StepOf(Quick);
        public double Rate => RateOf(Quick);
        public static double StepOf(bool quick) => quick ? 10 : 1;
        public static double RateOf(bool quick) => quick ? Balance.QuickRate : Balance.ClockRate;

        Match(World world, Bots bots, bool quick, Difficulty difficulty) => (World, Bots, Quick, Difficulty) = (world, bots, quick, difficulty);

        public static Match New(MatchMap map, Func<int, bool> human, bool quick, Difficulty difficulty, int seed, Scenario scenario = Scenario.Free)
        {
            var world = map.NewWorld(seed, scenario, difficulty);
            world.Friends = true;
            return new Match(world, Bots.Among(world, world.Active ?? map.playable, human, difficulty, seed), quick, difficulty);
        }

        /// <summary>Null when the bytes are damaged or belong to another map or version.</summary>
        public static Match Load(MatchMap map, byte[] save, bool quick, Scenario scenario = Scenario.Free)
        {
            if (!Snapshot.Check(save, out _, out var difficulty)) return null;
            var world = map.NewWorld(Any, scenario, difficulty);
            if (!Snapshot.Fits(save, world)) return null;
            world.Friends = true;
            var bots = Bots.Among(world, world.Active ?? map.playable, _ => false, difficulty, Any);
            Snapshot.Load(save, world, bots);
            return new Match(world, bots, quick, difficulty);
        }

        public byte[] Save() => Snapshot.Save(World, Bots, 0, Difficulty);

        /// <summary>Carries out an order between two ticks.</summary>
        public CommandResult Do(Command c)
        {
            if (c == null) return CommandResult.Invalid;
            if (!c.FromServer) return World.Do(c);
            if (c.country < 0 || c.country >= World.CountryCount || World.Winner >= 0) return CommandResult.Invalid;
            if (c.Kind == CommandKind.StandIn) Bots.StandIn(c.country); else Bots.Sleep(c.country);
            return CommandResult.Ok;
        }

        /// <summary>Runs one tick. The match stands still once somebody has won.</summary>
        public void Run()
        {
            if (over) return;
            long before = Tick;
            Bots.Advance(Step);
            over = World.Winner >= 0;
            wonAtOnce = over && Tick == before;
        }

        /// <summary>
        /// A short number for the state of the match. Rounded, because processors may differ in the last digit of a sum
        /// without the match being another one.
        /// </summary>
        public int Digest() => World.Digest();
    }

    public sealed partial class World
    {
        internal int Digest()
        {
            uint sum = 2166136261;
            void Add(double value) => sum = (sum ^ (uint)(long)Math.Floor(value)) * 16777619;
            // Shifted by an odd amount: round numbers are common and would fall on the edge.
            void Rough(double value) => Add(value + .3719);
            Rough(Time);
            Add(Winner);
            for (int p = 0; p < owner.Length; p++)
            {
                Add(owner[p]);
                Add(planes[p]);
                for (int b = 0; b < Balance.BuildingCount; b++) Add(levels[p, b]);
            }
            for (int c = 0; c < CountryCount; c++)
            {
                Add(known[c]);
                for (int r = 0; r < Balance.ResourceCount; r++) Rough(stock[c, r]);
                for (int o = 0; o < c; o++) Add((int)relations[c, o]);
            }
            foreach (var a in Forces)
            {
                Add(a.Id);
                Add(a.Owner);
                Add(a.From);
                Add(a.To);
                for (int u = 0; u < Balance.UnitCount; u++)
                {
                    Add(a.count[u]);
                    Rough(a.hp[u]);
                }
            }
            return (int)sum;
        }
    }
}
