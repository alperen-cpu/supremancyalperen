using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    public class AirTests
    {
        // Üsler 0'da ve 1'de; ülke 0: 0,2  ülke 1: 1,3. 0-1 arası 480 km, 3 menzil dışında
        static World New(int planes, int enemyPlanes, int infantry, int tanks = 0)
        {
            var specs = new ProvinceSpec[4];
            for (int i = 0; i < 4; i++) specs[i] = new ProvinceSpec { owner = i % 2, money = 200, x = new[] { 0, 480, -240, 880 }[i], neighbors = i == 0 ? new[] { 1, 2 } : i == 1 ? new[] { 0, 3 } : new[] { i - 2 } };
            specs[1].infantry = infantry;
            specs[1].tanks = tanks;
            specs[3].infantry = 1;
            var w = new World(2, specs).Endowed();
            Fill(w, 0, planes);
            Fill(w, 1, enemyPlanes);
            w.DeclareWar(0, 1);
            return w;
        }

        static void Fill(World w, int province, int count)
        {
            if (count == 0) return;
            Assert.AreEqual(CommandResult.Ok, w.Build(province, province, Building.Airbase));
            w.Advance(World.Hour * 12);
            for (int i = 0; i < count; i++)
            {
                Assert.AreEqual(CommandResult.Ok, w.Train(province, province, Unit.Plane));
                w.Advance(World.Hour * 8);
            }
        }

        static Army At(World w, int province) { foreach (var a in w.Armies) if (!a.OnRoad && a.From == province) return a; return null; }

        [Test]
        public void StrikeOnceReturnAndRearm()
        {
            var w = New(2, 0, 5);
            var a = At(w, 1);
            Assert.AreEqual(CommandResult.Ok, w.Strike(0, 0, a, 2));
            Assert.AreEqual(0, w.PlanesReady(0));
            Assert.AreEqual(1, w.HealthOf(a));
            w.Advance(World.Hour * .8 + 1);
            Assert.AreEqual(1 - 12 / 100d, w.HealthOf(a), 1e-4);
            w.Advance(World.Hour);
            Assert.AreEqual(FlightPhase.Rearming, w.Flights[0].Phase);
            Assert.AreEqual(2, w.UnitsOf(0, Unit.Plane));
            Assert.AreEqual(CommandResult.Busy, w.Strike(0, 0, a, 1));
            w.Advance(World.Hour);
            Assert.AreEqual(2, w.PlanesReady(0));
            Assert.AreEqual(0, w.Flights.Count);
        }

        [Test]
        public void RangePeaceAndOwnershipLimitStrikes()
        {
            var w = New(1, 0, 1);
            Assert.AreEqual(CommandResult.TooFar, w.Strike(0, 0, At(w, 3), 1));
            Assert.AreEqual(CommandResult.NotYours, w.Strike(1, 0, At(w, 1), 1));
            w.SetRelation(0, 1, Relation.Peace);
            Assert.AreEqual(CommandResult.AtPeace, w.Strike(0, 0, At(w, 1), 1));
        }

        [Test]
        public void PlanesKillButDoNotConquer()
        {
            var w = New(4, 0, 1);
            w.Strike(0, 0, At(w, 1), 4);
            w.Advance(World.Hour * 1.5);
            Assert.IsNull(At(w, 1));
            Assert.AreEqual(1, w.OwnerOf(1));
        }

        [Test]
        public void InterceptorsFightFirst()
        {
            var w = New(2, 3, 5);
            int lost = -1;
            w.AirStruck += (_, __, n) => lost = n;
            w.Strike(0, 0, At(w, 1), 2);
            w.Advance(World.Hour * .8 + 1);
            // 3 savunan 30 hasar verir: 50 candan 20 kalır, bir uçak düşer
            Assert.AreEqual(1, lost);
            // Haritadaki it dalaşı bunlara bakar
            var f = w.Flights[0];
            Assert.AreEqual((3, 0, 1), (f.Met, f.Downed, f.LostToPlanes));
            Assert.AreEqual(1 - 6 / 100d, w.HealthOf(At(w, 1)), 1e-4);
            Assert.AreEqual(3, w.PlanesReady(1));
        }

        [Test]
        public void ParkedPlanesFallWithTheBase()
        {
            var w = New(2, 0, 1);
            w.Strike(0, 0, At(w, 1), 1);
            w.Capture(0, 1);
            Assert.AreEqual(0, w.PlanesReady(0));
            Assert.AreEqual(0, w.Flights.Count);
        }

        [Test]
        public void ShipsSufferTwiceButNotInHarbour()
        {
            var specs = new ProvinceSpec[3];
            for (int i = 0; i < 3; i++) specs[i] = new ProvinceSpec { owner = i == 0 ? 0 : 1, money = 200, x = i * 300, neighbors = new int[0] };
            specs[1].infantry = 5;
            var w = new World(2, specs, new[] { new SeaLane(1, 2, new double[] { 300, 0, 600, 0 }) }).Endowed();
            Fill(w, 0, 2);
            w.DeclareWar(0, 1);
            var a = At(w, 1);
            w.Move(1, a, 2, null, out _);
            w.Strike(0, 0, a, 1);
            w.Advance(World.Hour);
            Assert.AreEqual(1 - 6 / 100d, w.HealthOf(a), 1e-3);
            w.Advance(World.Hour * 1.5);
            w.Strike(0, 0, a, 1);
            w.Advance(World.Hour * 1);
            Assert.AreEqual(1 - 18 / 100d, w.HealthOf(a), 1e-2);
        }

        static World Bases(double apart)
        {
            var specs = new ProvinceSpec[3];
            for (int i = 0; i < 3; i++) specs[i] = new ProvinceSpec { owner = i / 2, money = 500, x = i == 1 ? apart : -i * 200, neighbors = new int[0] };
            var w = new World(2, specs).Endowed();
            Assert.AreEqual(CommandResult.Ok, w.Build(0, 0, Building.Airbase));
            w.Advance(World.Hour * 12);
            for (int i = 0; i < 2; i++) { w.Train(0, 0, Unit.Plane); w.Advance(World.Hour * 8); }
            return w;
        }

        [Test]
        public void PlanesMoveToAnotherBaseAndRearm()
        {
            var w = Bases(450);
            Assert.AreEqual(CommandResult.NeedsBuilding, w.Transfer(0, 0, 1, 2));
            Assert.AreEqual(CommandResult.NotYours, w.Transfer(0, 0, 2, 1));
            w.Advance(World.Hour * 12);
            Assert.AreEqual(CommandResult.Ok, w.Build(0, 1, Building.Airbase));
            w.Advance(World.Hour * 12);
            Assert.AreEqual(CommandResult.Busy, w.Transfer(0, 0, 1, 3));
            Assert.AreEqual(CommandResult.Ok, w.Transfer(0, 0, 1, 1));
            Assert.AreEqual(1, w.PlanesReady(0));
            w.Advance(World.Hour + 1);
            Assert.AreEqual(1, w.UnitsOf(1, Unit.Plane));
            Assert.AreEqual(0, w.PlanesReady(1));
            w.Advance(World.Hour);
            Assert.AreEqual(1, w.PlanesReady(1));
            Assert.AreEqual(0, w.Flights.Count);
        }

        [Test]
        public void MovingPlanesNeedRangeAndTurnBackWhenTheBaseFalls()
        {
            var far = Bases(550);
            far.Advance(World.Hour * 12);
            far.Build(0, 1, Building.Airbase);
            far.Advance(World.Hour * 12);
            Assert.AreEqual(CommandResult.TooFar, far.Transfer(0, 0, 1, 1));

            var w = Bases(450);
            w.Advance(World.Hour * 12);
            w.Build(0, 1, Building.Airbase);
            w.Advance(World.Hour * 12);
            w.Transfer(0, 0, 1, 2);
            w.DeclareWar(0, 1);
            w.Capture(1, 1);
            Assert.AreEqual(0, w.Flights[0].Base);
            w.Advance(World.Hour * 3);
            Assert.AreEqual(2, w.PlanesReady(0));
        }

        [Test]
        public void PeaceCallsTheRaidOff()
        {
            var w = New(1, 0, 1);
            w.Strike(0, 0, At(w, 1), 1);
            w.SetRelation(0, 1, Relation.Peace);
            w.Advance(World.Hour * 4);
            Assert.AreEqual(1, w.HealthOf(At(w, 1)));
            Assert.AreEqual(1, w.PlanesReady(0));
        }
    }
}
