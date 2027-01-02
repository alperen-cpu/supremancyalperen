using System;
using System.Linq;
using System.Text;
using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    public class ReportTests
    {
        static readonly string[] Codes = { "A", "B", "C", "D", "E", "F", "G", "H", "I" };

        static MatchReport Tell(World w, int human = 0) =>
            MatchReport.Of(w, new MatchMap(BotTests.Playable, new double[9], new int[0], new int[0], new bool[0], new float[0], new float[0], new int[0][], new SeaLane[0], Codes, new string[0]), MatchMaps.Newest, c => c == human, Difficulty.Normal, ReportSource.Device, false, "0.1.0");

        static (World world, Bots bots) Played(int seed, double days)
        {
            var w = BotTests.New(seed);
            var bots = new Bots(w, BotTests.Playable, _ => false, Difficulty.Normal, seed);
            bots.Advance(days * World.Day);
            return (w, bots);
        }

        [Test]
        public void ItSaysWhatHappened()
        {
            var (w, _) = Played(2, 4.5);
            var r = Tell(w);
            Assert.IsTrue(r.IsSound());
            Assert.AreEqual(4, r.countries.Length);
            CollectionAssert.AreEqual(new[] { true, false, false, false }, r.countries.Select(c => c.human));
            foreach (var c in r.countries)
            {
                Assert.AreEqual(5, c.cities.Length);
                Assert.AreEqual(5, c.troops.Length);
                Assert.AreEqual(w.CountProvinces(c.country), c.cities[^1]);
                Assert.AreEqual(w.TroopsOf(c.country), c.troops[^1]);
            }
            Assert.Greater(r.countries.Sum(c => c.made.Sum()), 0);
            Assert.Greater(r.countries.Sum(c => c.built.Sum()), 0);
            Assert.Greater(r.countries.Sum(c => c.won), 0);
            Assert.Greater(r.countries.Max(c => c.storm), 0);
        }

        [Test]
        public void ItFollowsTheCitiesDayByDay()
        {
            var w = BotTests.New(3);
            var bots = new Bots(w, BotTests.Playable, _ => false, Difficulty.Normal, 3);
            var seen = new int[4];
            for (int d = 0; d < 4; d++)
            {
                bots.Advance(World.Day);
                seen[d] = w.CountProvinces(0);
            }
            bots.Advance(World.Hour);
            CollectionAssert.AreEqual(seen, Tell(w).countries[0].cities.Take(4));
        }

        [Test]
        public void CountingGoesOnAfterLoading()
        {
            var (w, bots) = Played(4, 2.3);
            var save = Snapshot.Save(w, bots, 0, Difficulty.Normal);
            var again = BotTests.New(4);
            var others = new Bots(again, BotTests.Playable, _ => false, Difficulty.Normal, 99);
            Snapshot.Load(save, again, others);
            bots.Advance(World.Day);
            others.Advance(World.Day);
            MatchReport a = Tell(w), b = Tell(again);
            for (int i = 0; i < a.countries.Length; i++)
            {
                CollectionAssert.AreEqual(a.countries[i].made, b.countries[i].made);
                CollectionAssert.AreEqual(a.countries[i].built, b.countries[i].built);
                CollectionAssert.AreEqual(a.countries[i].troops, b.countries[i].troops);
            }
        }

        [Test]
        public void ItTellsOfWarsWhileTheMatchGoesOn()
        {
            var w = BotTests.New(5);
            var bots = new Bots(w, BotTests.Playable, _ => false, Difficulty.Normal, 5);
            bots.Advance(2 * World.Hour);
            Assert.AreEqual(CommandResult.Ok, w.DeclareWar(0, 1));
            int troops = w.TroopsOf(0), foes = w.TroopsOf(1);
            bots.Advance(3 * World.Day);
            var save = Snapshot.Save(w, bots, 0, Difficulty.Normal);
            var again = BotTests.New(5);
            Snapshot.Load(save, again, new Bots(again, BotTests.Playable, _ => false, Difficulty.Normal, 99));
            var map = new MatchMap(BotTests.Playable, new double[9], new int[0], new int[0], new bool[0], new float[0], new float[0], new int[0][], new SeaLane[0], Codes, new string[0]);
            var r = MatchReport.Of(again, map, MatchMaps.Newest, _ => true, Difficulty.Normal, ReportSource.Device, false, "0.1.0", true);
            Assert.IsTrue(r.going);
            Assert.IsTrue(r.IsSound());
            Assert.AreEqual((2, 0, 1, troops, foes), (r.wars[0].hour, r.wars[0].by, r.wars[0].on, r.wars[0].troops, r.wars[0].foeTroops));
            Assert.IsNotEmpty(r.storms);
            foreach (var s in r.storms) Assert.Greater(s.troops, 0);
            r.over = true;
            Assert.IsFalse(r.IsSound());
        }

        [Test]
        public void AMatchGivenUpAtOnceSaysNothing() => Assert.IsNull(Tell(Played(1, .1).world));

        [Test]
        public void NonsenseIsNotSound()
        {
            var w = Played(1, 1.5).world;
            void Bad(Action<MatchReport> spoil)
            {
                var r = Tell(w);
                Assert.IsTrue(r.IsSound());
                spoil(r);
                Assert.IsFalse(r.IsSound());
            }
            Bad(r => r.app = "0.1 <b>");
            Bad(r => r.app = null);
            Bad(r => r.countries = null);
            Bad(r => r.countries[1] = null);
            Bad(r => r.countries[1].country = 0);
            Bad(r => r.countries[0].cities = new int[1000]);
            Bad(r => r.countries[0].made[0] = -1);
            Bad(r => r.scenario = 77);
            Bad(r => r.over = true);
            Bad(r => r.winner = 3);
            Bad(r => r.countries[1].victor = true);
        }
    }
}
