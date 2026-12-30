using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    public class FuelTests
    {
        // 0 ve 1 komşu, 600 km; 0 ile 1 arasında deniz de var. Ülke 0: 0,2  ülke 1: 1,3. Petrol geliri yok
        static World New(int tanks)
        {
            var specs = new ProvinceSpec[4];
            for (int i = 0; i < 4; i++) specs[i] = new ProvinceSpec { owner = i % 2, money = 9000, specialty = Resource.Steel, specialtyAmount = 9000, x = new[] { 0, 450, -900, 1200 }[i], neighbors = i == 0 ? new[] { 1, 2 } : i == 1 ? new[] { 0, 3 } : new[] { i - 2 } };
            specs[0].tanks = tanks;
            specs[0].infantry = 3;
            specs[1].infantry = 1;
            var w = new World(2, specs, new[] { new SeaLane(0, 1, new double[] { 0, 0, 50, 0, 400, 0, 450, 0 }) });
            w.SetRelation(0, 1, Relation.War);
            return w;
        }

        static double Oil(World w) => w.StockOf(0, Resource.Oil);
        static void Oil(World w, double amount) => w.stock[0, (int)Resource.Oil] = amount;

        [Test]
        public void TanksBurnOilOnlyOnTheMarch()
        {
            var w = New(4);
            double before = Oil(w);
            w.Advance(5 * World.Hour);
            Assert.AreEqual(before, Oil(w), 1e-6);
            Assert.AreEqual(CommandResult.Ok, w.Foresee(0, w.Armies[0], 2, null, out var f));
            // 900 km, piyade hızıyla 15 saat
            Assert.AreEqual(15 * 4 * Balance.FuelOf(Unit.Tank), f.Fuel, 1e-6);
            w.Move(0, w.Armies[0], 2, null, out _);
            Assert.AreEqual(4 * Balance.FuelOf(Unit.Tank), w.FuelOf(0));
            Assert.AreEqual(-4 * Balance.FuelOf(Unit.Tank), w.IncomeOf(0, Resource.Oil));
            w.Advance(20 * World.Hour);
            Assert.AreEqual(before - f.Fuel, Oil(w), 1e-6);
            Assert.AreEqual(0, w.FuelOf(0));
        }

        [Test]
        public void TanksGoOnWithoutOilAndTheStockNeverFallsBelowZero()
        {
            var w = New(4);
            Oil(w, 10);
            w.Move(0, w.Armies[0], 2, null, out var a);
            w.Advance(20 * World.Hour);
            Assert.AreEqual(0, Oil(w));
            Assert.AreEqual(2, a.From);
        }

        [Test]
        public void PlanesAndShipsStayWithoutOil()
        {
            var w = New(0);
            w.Build(0, 0, Building.Airbase);
            w.Advance(12 * World.Hour);
            w.Build(0, 0, Building.Shipyard);
            w.Advance(12 * World.Hour);
            Oil(w, 9000);
            Assert.AreEqual(CommandResult.Ok, w.Train(0, 0, Unit.Plane));
            w.Advance(8 * World.Hour);
            Assert.AreEqual(CommandResult.Ok, w.Train(0, 0, Unit.Warship));
            w.Advance(14 * World.Hour);
            var target = System.Linq.Enumerable.First(w.Armies, a => a.Owner == 1);
            var fleet = w.Fleets[0];
            Oil(w, 5);
            Assert.AreEqual(CommandResult.NoFuel, w.Strike(0, 0, target, 1));
            Assert.AreEqual(CommandResult.NoFuel, w.Sail(0, fleet, 300, 0, 0, out _));
            Oil(w, 500);
            Assert.AreEqual(CommandResult.Ok, w.Sail(0, fleet, 300, 0, 0, out _));
            Oil(w, 0);
            // At sea they can turn back.
            w.Advance(World.Hour);
            Assert.AreEqual(CommandResult.Ok, w.Sail(0, fleet, 50, 0, 0, out _));
            Oil(w, 500);
            Assert.AreEqual(CommandResult.Ok, w.Strike(0, 0, target, 1));
            Assert.AreEqual(Balance.FuelOf(Unit.Plane), w.FuelOf(0) - Balance.FuelOf(Unit.Warship));
        }
    }
}
