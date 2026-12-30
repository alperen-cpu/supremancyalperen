using System.Collections.Generic;
using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    public class ResearchTests
    {
        // Ülke 0: 0,2  ülke 1: 1,3. Komşu merkezler arası 300 km
        static World New(int infantry = 0, int tanks = 0, double money = 5000)
        {
            var specs = new ProvinceSpec[4];
            for (int i = 0; i < 4; i++) specs[i] = new ProvinceSpec { owner = i % 2, money = money, specialty = Resource.Steel, specialtyAmount = 5000, x = 300 * (i == 2 ? -1 : i), neighbors = i == 0 ? new[] { 1, 2 } : i == 1 ? new[] { 0, 3 } : new[] { i - 2 }, capital = i < 2 };
            specs[0].infantry = specs[1].infantry = infantry;
            specs[0].tanks = specs[1].tanks = tanks;
            return new World(2, specs);
        }

        static Army Of(World w, int country) { foreach (var a in w.Armies) if (a.Owner == country) return a; return null; }

        [Test]
        public void OneStepAtATimeAndEachOpensTheNext()
        {
            var w = New();
            var done = new List<Tech>();
            w.ResearchFinished += (c, t) => done.Add(t);
            Assert.AreEqual(CommandResult.NeedsResearch, w.Research(0, Tech.Shells));
            double money = w.StockOf(0, Resource.Money);
            Assert.AreEqual(CommandResult.Ok, w.Research(0, Tech.Vests));
            Assert.AreEqual(money - Balance.Of(Tech.Vests).money, w.StockOf(0, Resource.Money), 1e-6);
            Assert.AreEqual(CommandResult.Busy, w.Research(0, Tech.Radar));
            Assert.IsFalse(w.Has(0, Tech.Vests));
            w.Advance(World.Hour * Balance.Of(Tech.Vests).hours);
            CollectionAssert.AreEqual(new[] { Tech.Vests }, done);
            Assert.IsTrue(w.Has(0, Tech.Vests));
            Assert.IsFalse(w.Has(1, Tech.Vests));
            Assert.AreEqual(1, w.ResearchCount(0));
            Assert.AreEqual(CommandResult.AlreadySo, w.Research(0, Tech.Vests));
            Assert.AreEqual(CommandResult.Ok, w.Research(0, Tech.Shells));
        }

        [Test]
        public void NeedsMoney()
        {
            var w = New(money: 0);
            Assert.AreEqual(CommandResult.Ok, w.Build(0, 0, Building.Factory));
            Assert.AreEqual(CommandResult.Ok, w.Build(0, 2, Building.Fort));
            w.Learn(0, Tech.Vests);
            w.Learn(0, Tech.Shells);
            Assert.AreEqual(CommandResult.TooExpensive, w.Research(0, Tech.Barrels));
            Assert.IsFalse(w.ResearchOf(0).Active);
        }

        [Test]
        public void EveryStepHasItsPlaceAndPrice()
        {
            Assert.AreEqual(Balance.BranchCount * Balance.StepCount, Balance.Techs.Length);
            foreach (var t in Balance.Techs)
            {
                Assert.AreEqual(t, Balance.TechOf(Balance.BranchOf(t), Balance.StepOf(t)));
                if (Balance.StepOf(t) > 0) Assert.Greater(Balance.Of(t).money, Balance.Of(t - 1).money);
            }
        }

        [Test]
        public void VestsAndShellsDecideAnEvenBattle()
        {
            int Left(params Tech[] known)
            {
                var w = New(10, 4);
                foreach (var t in known) w.Learn(0, t);
                w.DeclareWar(0, 1);
                Assert.AreEqual(CommandResult.Ok, w.Foresee(0, Of(w, 0), 1, null, out var forecast));
                w.Move(0, Of(w, 0), 1, null, out _);
                w.Advance(World.Day);
                Assert.AreEqual(forecast.Best, Of(w, 0)?.Size ?? 0, "Tahmin");
                return (Of(w, 0)?.Size ?? 0) - (Of(w, 1)?.Size ?? 0);
            }
            int plain = Left(), vests = Left(Tech.Vests), shells = Left(Tech.Vests, Tech.Shells), elite = Left(Tech.Vests, Tech.Shells, Tech.Barrels, Tech.Elite);
            Assert.Greater(vests, plain);
            Assert.Greater(shells, vests);
            Assert.Greater(elite, shells);
        }

        [Test]
        public void ReachesFarther()
        {
            var w = New(5);
            Assert.AreEqual(CommandResult.Ok, w.Build(0, 0, Building.Factory));
            w.Advance(World.Hour * 10);
            Assert.AreEqual(CommandResult.Ok, w.Train(0, 0, Unit.Artillery));
            w.Advance(World.Hour * 6);
            w.DeclareWar(0, 1);
            Assert.IsNull(w.ShellTarget(Of(w, 0)));
            w.Learn(0, Tech.Barrels);
            Assert.AreSame(Of(w, 1), w.ShellTarget(Of(w, 0)));
            Assert.AreEqual(Balance.AirRange, w.AirRangeOf(0));
            w.Learn(0, Tech.Tanks);
            w.Learn(0, Tech.SeaGuns);
            Assert.AreEqual(Balance.LongAirRange, w.AirRangeOf(0));
            Assert.AreEqual(Balance.LongFleetRange, w.FleetRangeOf(0));
            Assert.AreEqual(Balance.FleetRange, w.FleetRangeOf(1));
        }

        [Test]
        public void EconomyStepsChangeIncomeUpkeepAndTime()
        {
            var w = New(10, 0, 500);
            double gross = w.IncomeOf(0, Resource.Money) + w.UpkeepOf(0), upkeep = w.UpkeepOf(0);
            w.Learn(0, Tech.Industry);
            Assert.AreEqual(gross * 1.1, w.IncomeOf(0, Resource.Money) + w.UpkeepOf(0), 1e-6);
            w.Learn(0, Tech.Thrift);
            Assert.AreEqual(upkeep * .75, w.UpkeepOf(0), 1e-6);
            Assert.AreEqual(Balance.Upkeep * .75, w.UpkeepOf(0, Unit.Tank), 1e-9);
            w.Learn(0, Tech.Builders);
            w.Learn(0, Tech.Series);
            Assert.AreEqual(CommandResult.Ok, w.Build(0, 0, Building.Barracks));
            Assert.AreEqual(3 * World.Hour, w.ConstructionOf(0).end - w.ConstructionOf(0).start, 1e-6);
            w.Advance(3 * World.Hour);
            Assert.AreEqual(1, w.LevelOf(0, Building.Barracks));
            Assert.AreEqual(CommandResult.Ok, w.Train(0, 0, Unit.Infantry));
            Assert.AreEqual(1.5 * World.Hour, w.TrainingOf(0).end - w.TrainingOf(0).start, 1e-6);
        }

        [Test]
        public void RadarAndBombsChangeARaid()
        {
            (int planes, double health) Raid(params Tech[] known)
            {
                var w = New(8).Endowed();
                Assert.AreEqual(CommandResult.Ok, w.Build(0, 0, Building.Airbase));
                Assert.AreEqual(CommandResult.Ok, w.Build(1, 1, Building.Barracks));
                w.Advance(World.Hour * 12);
                Assert.AreEqual(CommandResult.Ok, w.Train(1, 1, Unit.AirDefence));
                for (int i = 0; i < 4; i++)
                {
                    Assert.AreEqual(CommandResult.Ok, w.Train(0, 0, Unit.Plane));
                    w.Advance(World.Hour * 8);
                    if (i == 0) Assert.AreEqual(CommandResult.Ok, w.Train(1, 1, Unit.AirDefence));
                }
                foreach (var t in known) w.Learn(t == Tech.Radar ? 1 : 0, t);
                w.DeclareWar(0, 1);
                int lost = 0;
                w.AirStruck += (f, a, n) => lost = n;
                Assert.AreEqual(CommandResult.Ok, w.ForeseeRaid(0, 0, Of(w, 1), 4, out var forecast));
                Assert.AreEqual(CommandResult.Ok, w.Strike(0, 0, Of(w, 1), 4));
                w.Advance(World.Hour);
                Assert.AreEqual(forecast.Left, 4 - lost, "Tahmin");
                return (4 - lost, w.HealthOf(Of(w, 1)) * Of(w, 1).Size);
            }
            var plain = Raid();
            Assert.Less(Raid(Tech.Radar).planes, plain.planes);
            Assert.Less(Raid(Tech.Bombs).health, plain.health);
        }

        [Test]
        public void GoesOnAfterLoading()
        {
            var playable = new[] { true, true };
            World Make(out Bots bots)
            {
                var w = New(5);
                bots = new Bots(w, playable, c => c == 0, Difficulty.Normal, 1);
                return w;
            }
            var a = Make(out var x);
            a.Learn(0, Tech.Radar);
            a.Research(0, Tech.Vests);
            x.Advance(10 * World.Hour);
            var data = Snapshot.Save(a, x, 0, Difficulty.Normal);
            var b = Make(out var y);
            Snapshot.Load(data, b, y);
            CollectionAssert.AreEqual(data, Snapshot.Save(b, y, 0, Difficulty.Normal));
            Assert.IsTrue(b.Has(0, Tech.Radar));
            Assert.IsTrue(b.ResearchOf(0).Active);
            x.Advance(2 * World.Day);
            y.Advance(2 * World.Day);
            Assert.IsTrue(b.Has(0, Tech.Vests));
            Assert.Greater(b.ResearchCount(1), 0, "Bot da araştırır");
            CollectionAssert.AreEqual(Snapshot.Save(a, x, 0, Difficulty.Normal), Snapshot.Save(b, y, 0, Difficulty.Normal));
        }
    }
}
