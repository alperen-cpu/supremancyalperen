using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    public class SeaTests
    {
        // 0 ve 1 karada komşu (300 km); 1 - 2 arası 500 km deniz; 2 ve 3 komşu. Ülke 0: 0,1  ülke 1: 2  ülke 2: 3
        static World New(int infantry = 0, int enemies = 0)
        {
            var specs = new ProvinceSpec[4];
            for (int i = 0; i < 4; i++) specs[i] = new ProvinceSpec { owner = i < 2 ? 0 : i - 1, x = i < 2 ? i * 300 : 600 + (i - 2) * 300, neighbors = new[] { i ^ 1 } };
            specs[1].infantry = infantry;
            specs[2].infantry = enemies;
            return new World(3, specs, new[] { new SeaLane(1, 2, new double[] { 300, 0, 300, 100, 600, 100, 600, 0 }) });
        }

        static Army Of(World w, int country) { foreach (var a in w.Armies) if (a.Owner == country) return a; return null; }

        [Test]
        public void CrossingTakesBoardingAndDistance()
        {
            var w = New(2);
            w.DeclareWar(0, 1);
            var a = Of(w, 0);
            Assert.AreEqual(CommandResult.Ok, w.Move(0, a, 2, null, out _));
            Assert.IsTrue(w.AtSea(a));
            Assert.AreEqual(12 * World.Hour, w.TimeLeft(a), 1e-6);
            w.Advance(World.Hour);
            Assert.AreEqual(World.Hour, w.BoardingLeft(a), 1e-6);
            Assert.AreEqual((300d, 0d), w.PointOf(a));
            w.Advance(World.Hour * 6);
            Assert.AreEqual(450, w.PointOf(a).x, 1e-6);
            Assert.AreEqual(100, w.PointOf(a).y, 1e-6);
            w.Advance(World.Hour * 5 + 1);
            Assert.AreEqual(0, w.OwnerOf(2));
        }

        [Test]
        public void TurningBackNeedsNoBoarding()
        {
            var w = New(1);
            w.DeclareWar(0, 1);
            var a = Of(w, 0);
            w.Move(0, a, 2, null, out _);
            w.Advance(World.Hour * 5);
            Assert.AreEqual(CommandResult.Ok, w.Move(0, a, 1, null, out _));
            Assert.AreEqual(3 * World.Hour, w.TimeLeft(a), 1e-6);
            w.Advance(World.Hour * 3 + 1);
            Assert.IsFalse(a.OnRoad);
            Assert.AreEqual(1, a.From);
        }

        [Test]
        public void NobodyLandsInACountryAtPeace()
        {
            var w = New(1);
            Assert.AreEqual(CommandResult.AtPeace, w.Move(0, Of(w, 0), 2, null, out _));
        }

        [Test]
        public void TransportsMeetHalfwayAndSuffer()
        {
            var w = New(4, 4);
            w.DeclareWar(0, 1);
            w.Move(0, Of(w, 0), 2, null, out _);
            w.Advance(World.Hour);
            w.Move(1, Of(w, 1), 1, null, out _);
            double met = -1;
            w.BattleStarted += _ => met = w.Time;
            w.Advance(World.Hour * 8);
            // İlk gemi 1 saat önde: 2. ve 3. saatte kalkarlar, 450 km'yi birlikte kapatırlar
            Assert.AreEqual(7.5 * World.Hour, met, 1);
            Assert.AreEqual(-1, w.Battles[0].Province);
            // Açık denizde 4 piyade turda 12 yerine 24 hasar verir: 80 candan 56 kalır, 3 piyade
            Assert.AreEqual(56 / 60d, w.HealthOf(Of(w, 0)), 1e-6);
        }
    }
}
