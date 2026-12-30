using System;
using System.IO;
using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Büyük projeler: sırayla ve ayrı şehirlerde, zafere puan sayılır, sonuncusu uydu getirir.</summary>
    public class ProjectTests
    {
        // Ülke 0: 0-5, ülke 1: 6. Yalnız 1 kıyıda. Ülke 0'ın bütün sanayisi son seviye
        static World New(int grown = 6, bool coast = true)
        {
            var specs = new ProvinceSpec[7];
            for (int i = 0; i < 7; i++)
                specs[i] = new ProvinceSpec { owner = i == 6 ? 1 : 0, money = 200, x = i * 150, neighbors = i == 0 ? new[] { 1 } : i == 6 ? new[] { 5 } : new[] { i - 1, i + 1 } };
            specs[6].infantry = 10;
            var w = new World(2, specs, coast ? new[] { new SeaLane(1, 6, new double[] { 150, 0, 150, 80, 900, 80, 900, 0 }) } : null).Endowed();
            for (int i = 0; i < grown; i++) w.levels[i, (int)Building.Industry] = Balance.MaxLevel;
            return w;
        }

        static Bots Brains(World w) => new Bots(w, new[] { true, true }, _ => true, Difficulty.Normal, 1);

        static void UpTo(World w, Project last)
        {
            for (int k = 0; k <= (int)last; k++)
            {
                Assert.AreEqual(CommandResult.Ok, w.StartProject(0, k));
                if (k < (int)last) w.Advance(Balance.Of((Project)k).hours * World.Hour + 1);
            }
        }

        [Test]
        public void OnlyAGrownCountryMayBegin()
        {
            var w = New(4);
            Assert.AreEqual(CommandResult.NotGrown, w.StartProject(0, 0));
            w.levels[4, (int)Building.Industry] = Balance.MaxLevel;
            Assert.AreEqual(CommandResult.NeedsBuilding, w.StartProject(0, 5));
            Assert.AreEqual(CommandResult.NotYours, w.StartProject(0, 6));
            Assert.AreEqual(CommandResult.Ok, w.Try(Command.Project(0, 0)));
            Assert.AreEqual(-1, w.SiteOf(0, Project.Reactor));
            Assert.AreEqual(CommandResult.Ok, w.Do(Command.Project(0, 0)));
            Assert.AreEqual(CommandResult.Busy, w.StartProject(0, 1));
        }

        [Test]
        public void OneAfterTheOtherEachInAnotherCity()
        {
            var w = New();
            double before = w.IncomeOf(0, Resource.Money);
            Assert.AreEqual(CommandResult.Ok, w.StartProject(0, 0));
            Assert.AreEqual(before, w.IncomeOf(0, Resource.Money), 1e-6);
            w.Advance(Balance.Of(Project.Reactor).hours * World.Hour + 1);
            Assert.IsTrue(w.HasBuilt(0, Project.Reactor));
            Assert.Greater(w.IncomeOf(0, Resource.Money), before * 1.1);
            Assert.AreEqual(CommandResult.SiteTaken, w.StartProject(0, 0));
            Assert.AreEqual(CommandResult.NoCoast, w.StartProject(0, 2));
            Assert.AreEqual(CommandResult.Ok, w.StartProject(0, 1));
        }

        [Test]
        public void TheRocketBringsASatelliteAndPointsButNoVictory()
        {
            var w = New();
            UpTo(w, Project.Space);
            Assert.AreEqual(48 * World.Hour, w.LaunchLeft(0), 1);
            w.Advance(47 * World.Hour);
            Assert.IsFalse(w.Knows(0, 1));
            Assert.AreEqual(6 + 2 * Balance.ProjectPoints, w.PointsOf(0));
            w.Advance(2 * World.Hour);
            Assert.AreEqual(-1, w.Winner);
            Assert.IsTrue(w.Launched(0));
            Assert.AreEqual(6 + 3 * Balance.ProjectPoints, w.PointsOf(0));
            Assert.IsTrue(w.Knows(0, 1));
            Assert.IsFalse(w.Knows(1, 0));
            foreach (var a in w.Armies) Assert.IsTrue(w.Sees(0, a));
            // Yer istasyonu düşünce uydu da puanı da gider
            w.SetRelation(0, 1, Relation.War);
            w.Capture(2, 1);
            Assert.IsFalse(w.Launched(0));
            Assert.AreEqual(5 + 2 * Balance.ProjectPoints, w.PointsOf(0));
        }

        /// <summary>0: eyaletlerin çoğu ama 25'ten azı kendinin, üç projeyle 40 eder.</summary>
        static World Large(int own, int others)
        {
            var specs = new ProvinceSpec[own + others];
            for (int i = 0; i < specs.Length; i++)
                specs[i] = new ProvinceSpec { owner = i < own ? 0 : 1, money = 200, x = i * 150, neighbors = i == 0 ? new[] { 1 } : i == specs.Length - 1 ? new[] { i - 1 } : new[] { i - 1, i + 1 } };
            var w = new World(2, specs, new[] { new SeaLane(1, own, new double[] { 150, 0, 150, 80, own * 150, 80, own * 150, 0 }) }).Endowed();
            for (int i = 0; i < 6; i++) w.levels[i, (int)Building.Industry] = Balance.MaxLevel;
            return w;
        }

        [TestCase(25, 0)]
        [TestCase(24, -1)]
        public void PointsWin(int own, int winner)
        {
            var w = Large(own, 3);
            UpTo(w, Project.Space);
            w.Advance(49 * World.Hour);
            Assert.IsTrue(w.Launched(0));
            Assert.AreEqual(winner, w.Winner);
        }

        [Test]
        public void WhenTimeIsUpPointsCountNotLand()
        {
            var w = Large(8, 12);
            UpTo(w, Project.Port);
            w.Advance(Balance.MatchLength);
            Assert.AreEqual(18, w.PointsOf(0));
            Assert.AreEqual(12, w.PointsOf(1));
            Assert.AreEqual(0, w.Winner);
        }

        [Test]
        public void AFinishedWorkIsKnownToEverybody()
        {
            var w = New();
            UpTo(w, Project.Port);
            Assert.IsTrue(w.KnowsProject(1, 0, Project.Reactor));
            Assert.IsFalse(w.KnowsProject(1, 0, Project.Port));
        }

        [Test]
        public void TheWorkIsLostWithItsCity()
        {
            var w = New();
            UpTo(w, Project.Space);
            var lost = Project.Reactor;
            w.ProjectLost += (_, k, _) => lost = k;
            w.SetRelation(0, 1, Relation.War);
            w.Capture(2, 1);
            Assert.AreEqual(Project.Space, lost);
            Assert.AreEqual(-1, w.LaunchLeft(0));
            w.Advance(60 * World.Hour);
            Assert.IsFalse(w.Launched(0));
            Assert.AreEqual((int)Project.Space, w.NextProject(0));
        }

        [Test]
        public void BombsHoldItUpButNotForEver()
        {
            var w = New();
            UpTo(w, Project.Space);
            w.levels[6, (int)Building.Airbase] = 1;
            w.planes[6] = 200;
            w.planeHp[6] = 200 * Balance.HitPoints(Unit.Plane);
            w.SetRelation(0, 1, Relation.War);
            double before = w.LaunchLeft(0);
            // 600 km uzakta, menzil 500
            Assert.AreEqual(CommandResult.TooFar, w.Wreck(1, 6, 2, 10));
            w.sites[0, (int)Project.Space] = 4;
            Assert.AreEqual(CommandResult.Ok, w.Wreck(1, 6, 4, 10));
            w.Advance(World.Hour);
            Assert.AreEqual(before + 4 * World.Hour, w.LaunchLeft(0), 1);
            Assert.AreEqual(CommandResult.Ok, w.Wreck(1, 6, 4, 150));
            w.Advance(World.Hour);
            Assert.AreEqual(before + 46 * World.Hour, w.LaunchLeft(0), 1);
            w.Advance(before + 40 * World.Hour);
            Assert.IsFalse(w.Launched(0));
            w.Advance(8 * World.Hour);
            Assert.IsTrue(w.Launched(0));
        }

        [Test]
        public void SavedAndLoadedItGoesOn()
        {
            var w = New();
            UpTo(w, Project.Space);
            w.Advance(10 * World.Hour);
            var data = Snapshot.Save(w, Brains(w), 0, Difficulty.Normal);
            var again = New();
            Snapshot.Load(data, again, Brains(again));
            Assert.AreEqual(w.LaunchLeft(0), again.LaunchLeft(0), 1e-6);
            Assert.IsTrue(again.HasBuilt(0, Project.Port));
            Assert.AreEqual(w.IncomeOf(0, Resource.Money), again.IncomeOf(0, Resource.Money), 1e-6);
            again.Advance(39 * World.Hour);
            Assert.IsTrue(again.Launched(0));
        }

        [Test]
        public void StrangersHearOnlyOfTheRocket()
        {
            var w = New();
            Assert.IsFalse(w.KnowsProject(1, 0, Project.Reactor));
            Assert.IsTrue(w.KnowsProject(1, 0, Project.Space));
            Assert.IsTrue(w.KnowsProject(0, 0, Project.Reactor));
        }
    }
}
