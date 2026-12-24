using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    public class FleetTests
    {
        // 0 ve 1 karşılıklı iki kıyı, aralarında 600 km deniz; 2 ve 3 bunların arkasındaki iç eyaletler. Limanlar 50. ve 550. km'de
        static World New(int infantry = 0, int enemies = 0)
        {
            var specs = new ProvinceSpec[4];
            for (int i = 0; i < 4; i++) specs[i] = new ProvinceSpec { owner = i % 2, money = 9000, specialty = i < 2 ? Resource.Steel : Resource.Oil, specialtyAmount = 9000, x = new[] { 0, 600, -200, 800 }[i], neighbors = new[] { (i + 2) % 4 } };
            specs[0].infantry = infantry;
            specs[1].infantry = enemies;
            return new World(2, specs, new[] { new SeaLane(0, 1, new double[] { 0, 0, 50, 0, 300, 0, 550, 0, 600, 0 }) });
        }

        static void Ships(World w, int count, int province = 0)
        {
            if (w.LevelOf(province, Building.Shipyard) == 0) Assert.AreEqual(CommandResult.Ok, w.Build(w.OwnerOf(province), province, Building.Shipyard));
            w.Advance(12 * World.Hour);
            for (int i = 0; i < count; i++)
            {
                Assert.AreEqual(CommandResult.Ok, w.Train(w.OwnerOf(province), province, Unit.Warship));
                w.Advance(14 * World.Hour);
            }
        }

        [Test]
        public void ShipyardsNeedACoastAndShipsWaitInTheHarbour()
        {
            var w = New();
            Assert.AreEqual(CommandResult.NoCoast, w.Build(0, 2, Building.Shipyard));
            double before = w.IncomeOf(0, Resource.Money);
            Ships(w, 2);
            Assert.AreEqual(1, w.Fleets.Count);
            Assert.AreEqual(2, w.UnitsOf(0, Unit.Warship));
            Assert.AreEqual(0, w.Armies.Count);
            Assert.AreEqual((50d, 0d), w.PointOf(w.Fleets[0]));
            Assert.AreEqual(before - 48, w.IncomeOf(0, Resource.Money), 1e-6);
        }

        [Test]
        public void FleetsStopTurnAndSplitAnywhereAtSea()
        {
            var w = New();
            Ships(w, 3);
            var fleet = w.Fleets[0];
            Assert.AreEqual(CommandResult.Ok, w.Sail(0, fleet, 350, 80, 0, out _));
            Assert.AreEqual(5 * World.Hour, w.TimeLeft(fleet), 1e-6);
            w.Advance(2 * World.Hour);
            Assert.AreEqual(170, w.PointOf(fleet).x, 1e-6);
            Assert.AreEqual(CommandResult.Busy, w.Sail(0, fleet, 400, 0, 1, out _));
            Assert.AreEqual(CommandResult.Ok, w.Sail(0, fleet, 110, 0, 0, out _));
            w.Advance(World.Hour);
            Assert.IsFalse(fleet.UnderWay);
            Assert.AreEqual(110, w.PointOf(fleet).x, 1e-6);
            Assert.AreEqual(CommandResult.Ok, w.Sail(0, fleet, 170, 0, 1, out var one));
            Assert.AreEqual(2, fleet.Size);
            Assert.AreEqual(1, one.Size);
            w.Advance(World.Hour);
            Assert.AreEqual(CommandResult.Ok, w.Sail(0, fleet, 170, 0, 0, out _));
            w.Advance(World.Hour);
            Assert.AreEqual(1, w.Fleets.Count);
            Assert.AreEqual(3, w.Fleets[0].Size);
            Assert.AreEqual(CommandResult.Invalid, w.Move(0, w.Fleets[0], 2, null, out _));
        }

        [Test]
        public void FleetsShellTransportsHarderThanTroopsAshore()
        {
            var w = New(0, 10);
            Ships(w, 2);
            w.DeclareWar(0, 1);
            var fleet = w.Fleets[0];
            var foe = w.Armies[0];
            Assert.IsNull(w.FleetTarget(fleet));
            w.Sail(0, fleet, 460, 0, 0, out _);
            w.Advance(8 * World.Hour);
            double before = w.HealthOf(foe) * foe.Size;
            Assert.AreSame(foe, w.FleetTarget(fleet));
            double full = 0;
            w.Shelled += (from, target) => full++;
            w.Advance(World.Hour);
            Assert.AreEqual(1, full);
            Assert.Less(w.HealthOf(foe) * foe.Size, before);
            Assert.AreEqual(1, w.HealthOf(fleet));

            w = New(0, 10);
            Ships(w, 2);
            w.DeclareWar(0, 1);
            foe = w.Armies[0];
            Assert.AreEqual(CommandResult.Ok, w.Move(1, foe, 0, null, out _));
            w.Advance(2 * World.Hour + 1);
            Assert.IsNull(w.FleetTarget(w.Fleets[0]), "200 km'den uzak");
            int shots = 0;
            w.Shelled += (from, target) => shots++;
            while (shots < 3) w.Advance(600);
            // Ateş altındaki her saat 2 gemi x 10 x 2 = 40 can götürür
            Assert.AreEqual(200 - 3 * 40, w.HealthOf(foe) * foe.Size * 20, 1e-6);
        }

        [Test]
        public void ShipsFightShipsAndPlanesSinkThem()
        {
            var w = New();
            Ships(w, 2);
            Ships(w, 1, 1);
            w.DeclareWar(0, 1);
            Army mine = w.Fleets[0], foe = w.Fleets[1];
            w.Sail(0, mine, 450, 0, 0, out _);
            w.Advance(12 * World.Hour);
            Assert.IsFalse(foe.Alive);
            Assert.IsTrue(mine.Alive);
            Assert.AreEqual(1, w.Fleets.Count);

            Assert.AreEqual(CommandResult.Ok, w.Build(1, 1, Building.Airbase));
            w.Advance(12 * World.Hour);
            for (int i = 0; i < 3; i++) { Assert.AreEqual(CommandResult.Ok, w.Train(1, 1, Unit.Plane)); w.Advance(8 * World.Hour); }
            double before = w.HealthOf(mine) * mine.Size;
            Assert.AreEqual(CommandResult.Ok, w.Strike(1, 1, mine, 3));
            w.Advance(World.Hour);
            Assert.AreEqual(before - .3, w.HealthOf(mine) * mine.Size, 1e-6);
        }

        [Test]
        public void DamagedShipsAreRepairedOnlyInTheirOwnHarbour()
        {
            var w = New();
            Ships(w, 2);
            Ships(w, 1, 1);
            w.DeclareWar(0, 1);
            var mine = w.Fleets[0];
            w.Sail(0, mine, 450, 0, 0, out _);
            w.Advance(12 * World.Hour);
            double hurt = w.HealthOf(mine);
            Assert.Less(hurt, 1);
            w.Advance(5 * World.Hour);
            Assert.AreEqual(hurt, w.HealthOf(mine), 1e-9);
            w.Sail(0, mine, 50, 0, 0, out _);
            w.Advance(World.Day);
            Assert.IsTrue(w.InHarbour(mine));
            Assert.Greater(w.HealthOf(mine), hurt);
        }

        [Test]
        public void ASavedFleetSailsOn()
        {
            var w = New(0, 10);
            Ships(w, 2);
            w.DeclareWar(0, 1);
            w.Sail(0, w.Fleets[0], 460, 0, 0, out _);
            w.Advance(2.5 * World.Hour);
            var none = new[] { false, false };
            var save = Snapshot.Save(w, new Bots(w, none, _ => false, Difficulty.Normal, 1), 0, Difficulty.Normal);
            var next = New(0, 10);
            Snapshot.Load(save, next, new Bots(next, none, _ => false, Difficulty.Normal, 1));
            Assert.AreEqual(w.PointOf(w.Fleets[0]), next.PointOf(next.Fleets[0]));
            w.Advance(World.Day);
            next.Advance(World.Day);
            Assert.AreEqual(w.PointOf(w.Fleets[0]), next.PointOf(next.Fleets[0]));
            Assert.AreEqual(w.Armies.Count, next.Armies.Count);
            if (w.Armies.Count > 0) Assert.AreEqual(w.HealthOf(w.Armies[0]), next.HealthOf(next.Armies[0]));
        }
    }
}
