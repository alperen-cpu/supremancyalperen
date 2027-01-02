using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    public class EconomyTests
    {
        // Ülke 0: 3 eyalet, ülke 1: 5 eyalet (oynanabilir), ülke 2: tarafsız
        static World New()
        {
            var owners = new[] { 0, 0, 0, 1, 1, 1, 1, 1, 2 };
            var kinds = new[] { Resource.Steel, Resource.Oil, Resource.Manpower, Resource.Steel, Resource.Steel, Resource.Oil, Resource.Manpower, Resource.Manpower, Resource.Oil };
            return new World(3, Balance.Distribute(owners, kinds, new[] { true, true, false }));
        }

        [Test]
        public void TheArmyHasALimit()
        {
            var specs = new[] { new ProvinceSpec { owner = 0, money = 200, neighbors = new[] { 1 }, infantry = Balance.ArmyLimit(1, 0) - 1 }, new ProvinceSpec { owner = 1, x = 300, neighbors = new[] { 0 } } };
            var w = new World(2, specs).Endowed();
            foreach (var b in new[] { Building.Barracks, Building.Airbase })
            {
                Assert.AreEqual(CommandResult.Ok, w.Build(0, 0, b));
                w.Advance(World.Day);
            }
            Assert.AreEqual(CommandResult.Ok, w.Train(0, 0, Unit.Infantry));
            Assert.AreEqual(w.ArmyLimitOf(0), w.ArmySizeOf(0), "one in training counts");
            w.Advance(World.Day);
            Assert.AreEqual(CommandResult.ArmyFull, w.Train(0, 0, Unit.Infantry));
            Assert.AreEqual(CommandResult.Ok, w.Train(0, 0, Unit.Plane), "planes do not count");
            w.Advance(World.Day);
            Assert.AreEqual(CommandResult.Ok, w.Build(0, 0, Building.Industry));
            w.Advance(World.Day);
            Assert.AreEqual(CommandResult.Ok, w.Train(0, 0, Unit.Infantry), "industry feeds more");
        }

        [Test]
        public void PlayableCountriesStartEqual()
        {
            var w = New();
            for (int r = 0; r < Balance.ResourceCount; r++)
            {
                Assert.AreEqual(w.IncomeOf(0, (Resource)r), w.IncomeOf(1, (Resource)r), 1e-9);
                Assert.AreEqual(w.StockOf(0, (Resource)r), w.StockOf(1, (Resource)r));
            }
            Assert.AreEqual(500, w.IncomeOf(0, Resource.Money), 1e-9);
        }

        [Test]
        public void TroopsCostMoneyButNeverMoreThanTheIncome()
        {
            World With(int infantry) => new World(1, new[] { new ProvinceSpec { owner = 0, money = 100, neighbors = new int[0], infantry = infantry } });
            var small = With(5);
            Assert.AreEqual(100 - 5 * Balance.Upkeep, small.IncomeOf(0, Resource.Money), 1e-9);
            small.Advance(World.Hour * 3);
            Assert.AreEqual(Balance.Start(Resource.Money) + 3 * (100 - 5 * Balance.Upkeep), small.StockOf(0, Resource.Money), 1e-6);
            var big = With(50);
            big.Advance(World.Day);
            Assert.AreEqual(Balance.Start(Resource.Money), big.StockOf(0, Resource.Money), 1e-6);
        }

        [Test]
        public void SharesScaleTheIncomeOfACountry()
        {
            var owners = new[] { 0, 0, 1 };
            var kinds = new[] { Resource.Steel, Resource.Oil, Resource.Steel };
            var w = new World(2, Balance.Distribute(owners, kinds, new[] { true, true }, new[] { 1.3, .75 }));
            Assert.AreEqual(650, w.IncomeOf(0, Resource.Money), 1e-9);
            Assert.AreEqual(195, w.IncomeOf(0, Resource.Steel), 1e-9);
            Assert.AreEqual(375, w.IncomeOf(1, Resource.Money), 1e-9);
        }

        [Test]
        public void MayImproveTellsWhereSomethingCanBeBuiltNow()
        {
            var w = New();
            Assert.IsTrue(w.MayImprove(0, 0));
            Assert.IsFalse(w.MayImprove(0, 3), "a city of someone else");
            double before = w.StockOf(0, Resource.Money);
            w.MayImprove(0, 1);
            Assert.AreEqual(before, w.StockOf(0, Resource.Money), "asking costs nothing");
            for (int b = 0; b < Balance.BuildingCount; b++)
                if (w.Build(0, 0, (Building)b) == CommandResult.Ok) break;
            Assert.IsTrue(w.ConstructionOf(0).Active);
            Assert.IsFalse(w.MayImprove(0, 0), "one site at a time");
        }

        [Test]
        public void IncomeArrivesWithTime()
        {
            var w = New();
            w.Advance(World.Hour * 2);
            Assert.AreEqual(11000, w.StockOf(0, Resource.Money), 1e-6);
            Assert.AreEqual(2200, w.StockOf(0, Resource.Oil), 1e-6);
        }

        [Test]
        public void BuildingCostsAndFinishes()
        {
            var w = New();
            Assert.AreEqual(CommandResult.Ok, w.Build(0, 0, Building.Barracks));
            Assert.AreEqual(9000, w.StockOf(0, Resource.Money), 1e-6);
            Assert.AreEqual(CommandResult.Busy, w.Build(0, 0, Building.Fort));
            w.Advance(World.Hour * 3.9);
            Assert.AreEqual(0, w.LevelOf(0, Building.Barracks));
            w.Advance(World.Hour * .1 + 1);
            Assert.AreEqual(1, w.LevelOf(0, Building.Barracks));
            Assert.IsFalse(w.ConstructionOf(0).Active);
        }

        [Test]
        public void IndustryRaisesIncomeFromTheMomentItIsDone()
        {
            var w = New();
            double before = w.IncomeOf(0, Resource.Money), yield = w.YieldOf(0, Resource.Money);
            w.Build(0, 0, Building.Industry);
            w.Advance(World.Hour * 10);
            Assert.AreEqual(before + yield * Balance.IndustryBonus, w.IncomeOf(0, Resource.Money), 1e-6);
            Assert.AreEqual(10000 - 1500 + before * 10 + yield * Balance.IndustryBonus * 2, w.StockOf(0, Resource.Money), 1e-6);
        }

        [Test]
        public void UnitsNeedTheirBuilding()
        {
            var w = New();
            Assert.AreEqual(CommandResult.NeedsBuilding, w.Train(0, 0, Unit.Infantry));
            w.Build(0, 0, Building.Barracks);
            w.Advance(World.Hour * 4);
            Assert.AreEqual(CommandResult.Ok, w.Train(0, 0, Unit.Infantry));
            Assert.AreEqual(CommandResult.NeedsBuilding, w.Train(0, 0, Unit.Tank));
            Assert.AreEqual(CommandResult.Busy, w.Train(0, 0, Unit.Infantry));
            w.Advance(World.Hour * 2);
            Assert.AreEqual(1, w.UnitsOf(0, Unit.Infantry));
        }

        [Test]
        public void CannotOverspendOrUseForeignLand()
        {
            var w = New();
            Assert.AreEqual(CommandResult.NotYours, w.Build(0, 3, Building.Fort));
            Assert.AreEqual(CommandResult.Ok, w.Build(0, 0, Building.Airbase));
            Assert.AreEqual(CommandResult.Ok, w.Build(0, 1, Building.Barracks));
            Assert.AreEqual(CommandResult.Ok, w.Build(0, 2, Building.Industry));
            Assert.AreEqual(0, w.StockOf(0, Resource.Steel), 1e-6);
            w.Advance(World.Hour);
            Assert.AreEqual(CommandResult.Busy, w.Build(0, 0, Building.Fort));
            w = New();
            w.Build(0, 0, Building.Airbase);
            w.Build(0, 1, Building.Barracks);
            w.Build(0, 2, Building.Factory);
            Assert.IsFalse(w.CanAfford(0, Balance.Of(Building.Fort, 1)));
            for (int r = 0; r < Balance.ResourceCount; r++) Assert.GreaterOrEqual(w.StockOf(0, (Resource)r), 0);
        }

        [Test]
        public void LevelsStopAtTheMaximum()
        {
            var w = New();
            for (int i = 0; i < Balance.MaxLevel; i++)
            {
                w.Advance(World.Day * 3);
                Assert.AreEqual(CommandResult.Ok, w.Build(0, 0, Building.Fort));
            }
            w.Advance(World.Day * 3);
            Assert.AreEqual(CommandResult.MaxLevel, w.Build(0, 0, Building.Fort));
        }

        [Test]
        public void CaptureHalvesYieldAndCancelsOrders()
        {
            var w = New();
            double yield = w.YieldOf(3, Resource.Money), income = w.IncomeOf(0, Resource.Money);
            w.Build(1, 3, Building.Industry);
            w.SetRelation(0, 1, Relation.War);
            w.Capture(3, 0);
            Assert.AreEqual(income + yield / 2, w.IncomeOf(0, Resource.Money), 1e-9);
            Assert.IsFalse(w.ConstructionOf(3).Active);
            w.Advance(World.IntegrationTime);
            Assert.AreEqual(0, w.LevelOf(3, Building.Industry));
            Assert.AreEqual(income + yield, w.IncomeOf(0, Resource.Money), 1e-9);
        }

        [Test]
        public void ManyShortStepsEqualOneLongStep()
        {
            World a = New(), b = New();
            foreach (var w in new[] { a, b }) { w.Build(0, 0, Building.Industry); w.Build(0, 1, Building.Barracks); }
            a.Advance(World.Day);
            for (int i = 0; i < 86400 / 7; i++) b.Advance(7);
            b.Advance(World.Day - b.Time);
            for (int r = 0; r < Balance.ResourceCount; r++)
                Assert.AreEqual(a.StockOf(0, (Resource)r), b.StockOf(0, (Resource)r), 1e-4);
        }
    }
}
