using System.Linq;
using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Uçaklar emir beklemeden savunur, düşecek üsten kaçar.</summary>
    public class GuardTests
    {
        // Ülke 0: 0 ve 2 (üsler), 4. Ülke 1: 1, 3. Yol: 3-1-0-2-4. 0-1 arası 300 km, 0-2 arası 200 km
        static World New(int home = 0, int foe = 10, int tanks = 0, int flak = 0, int guns = 0, bool second = true)
        {
            var specs = new ProvinceSpec[5];
            int[] x = { 0, 300, -200, 700, -350 };
            int[][] next = { new[] { 1, 2 }, new[] { 0, 3 }, new[] { 0, 4 }, new[] { 1 }, new[] { 2 } };
            for (int i = 0; i < 5; i++) specs[i] = new ProvinceSpec { owner = i % 2, money = 200, x = x[i], neighbors = next[i] };
            specs[0].infantry = home;
            specs[1].infantry = foe;
            specs[1].tanks = tanks;
            var w = new World(2, specs).Endowed();
            void Build(int p, Building b) { Assert.AreEqual(CommandResult.Ok, w.Build(p % 2, p, b)); w.Advance(World.Hour * 12); }
            // Put there rather than trained: countries this small may not keep as many.
            void Station(int p, Unit u, int n) { w.Reinforce(p, u, n); w.Advance(World.Hour * 8 * n); }
            Build(0, Building.Airbase);
            if (second) Build(2, Building.Airbase);
            if (flak > 0) { Build(1, Building.Barracks); Station(1, Unit.AirDefence, flak); }
            if (guns > 0) { Build(0, Building.Factory); Station(0, Unit.Artillery, guns); }
            return w;
        }

        static void Fill(World w, int province, int count)
        {
            for (int i = 0; i < count; i++) { Assert.AreEqual(CommandResult.Ok, w.Train(0, province, Unit.Plane)); w.Advance(World.Hour * 8); }
        }

        static Army Foe(World w) => w.Armies.Where(a => a.Owner == 1).OrderByDescending(a => a.Size).First();

        static Army March(World w)
        {
            w.SetRelation(0, 1, Relation.War);
            var a = Foe(w);
            Assert.AreEqual(CommandResult.Ok, w.Move(1, a, 0, null, out var moved));
            return moved;
        }

        [Test]
        public void LeavesAStandingEnemyAlone()
        {
            var w = New();
            Fill(w, 0, 4);
            w.SetRelation(0, 1, Relation.War);
            w.Advance(World.Hour * 5);
            Assert.AreEqual(0, w.Flights.Count);
            Assert.AreEqual(1, w.HealthOf(Foe(w)));
        }

        [Test]
        public void RisesAgainstWhoeverComesAndKeepsAReserve()
        {
            var w = New(home: 12, foe: 10);
            Fill(w, 0, 8);
            Flight risen = null;
            w.FlightStarted += f => risen ??= f;
            var a = March(w);
            w.Advance(World.Hour * 1.1);
            Assert.IsNotNull(risen);
            Assert.IsTrue(risen.Guards);
            Assert.AreEqual(a, risen.Target);
            Assert.AreEqual(6, risen.Count);
            Assert.AreEqual(2, w.PlanesReady(0));
            w.Advance(World.Hour);
            Assert.Less(w.HealthOf(a), 1);
        }

        [Test]
        public void SendsOnlyAsManyAsItTakes()
        {
            var w = New(home: 5, foe: 1);
            Fill(w, 0, 8);
            int sent = 0;
            w.FlightStarted += f => sent += f.Count;
            March(w);
            w.Advance(World.Hour * 2.1);
            // 20 can, uçak başına 6
            Assert.AreEqual(4, sent);
        }

        [Test]
        public void StaysOnTheGroundUnderHeavyAirDefence()
        {
            var w = New(home: 30, foe: 10, flak: 6);
            Fill(w, 0, 4);
            w.SetRelation(0, 1, Relation.War);
            int before = w.UnitsOf(0, Unit.Plane);
            March(w);
            w.Advance(World.Hour * 4);
            Assert.AreEqual(before, w.UnitsOf(0, Unit.Plane));
            Assert.AreEqual(0, w.Flights.Count);
        }

        [Test]
        public void WaitsWhileTheGunsWearDownTheAirDefence()
        {
            var w = New(home: 20, foe: 4, flak: 1, guns: 3);
            Fill(w, 0, 12);
            int sent = 0;
            w.FlightStarted += f => sent += f.Count;
            var a = March(w);
            w.Advance(World.Hour * 3);
            Assert.Greater(a.CountOf(Unit.AirDefence), 0);
            Assert.AreEqual(0, sent);
            for (int i = 0; i < 10 && a.CountOf(Unit.AirDefence) > 0; i++) w.Advance(World.Hour);
            Assert.AreEqual(0, a.CountOf(Unit.AirDefence));
        }

        [Test]
        public void ACalledBackRaidIsNotSentAgain()
        {
            var w = New(home: 12, foe: 10);
            Fill(w, 0, 8);
            int raids = 0;
            w.FlightStarted += _ => raids++;
            March(w);
            w.Advance(World.Hour * 1.1);
            Assert.AreEqual(1, raids);
            Assert.AreEqual(CommandResult.Ok, w.Do(w.RecallOf(w.Flights[0])));
            w.Advance(World.Hour * 3);
            Assert.AreEqual(1, raids);
        }

        [Test]
        public void LeavesABaseThatIsAboutToFall()
        {
            // Hava savunması ağır: vuramazlar, boş şehir düşecek
            var w = New(foe: 10, flak: 9);
            Fill(w, 0, 6);
            (int from, int to, int away, int lost) fled = default;
            w.PlanesFled += (_, from, to, away, lost) => fled = (from, to, away, lost);
            March(w);
            w.Advance(World.Hour * 8);
            Assert.AreEqual(1, w.OwnerOf(0));
            Assert.AreEqual((0, 2, 6, 0), fled);
            Assert.AreEqual(6, w.UnitsOf(2, Unit.Plane) + w.Flights.Where(f => f.Phase != FlightPhase.Rearming).Sum(f => f.Count));
        }

        [Test]
        public void ASurprisedBaseLosesAThird()
        {
            var w = New();
            Fill(w, 0, 6);
            w.SetRelation(0, 1, Relation.War);
            (int to, int away, int lost) fled = default;
            w.PlanesFled += (_, _, to, away, lost) => fled = (to, away, lost);
            w.Capture(0, 1);
            Assert.AreEqual((2, 4, 2), fled);
        }

        [Test]
        public void WithoutAnotherBaseAllAreLost()
        {
            var w = New(second: false);
            Fill(w, 0, 3);
            w.SetRelation(0, 1, Relation.War);
            (int to, int away, int lost) fled = default;
            w.PlanesFled += (_, _, to, away, lost) => fled = (to, away, lost);
            w.Capture(0, 1);
            Assert.AreEqual((-1, 0, 3), fled);
            Assert.AreEqual(0, w.TroopsOf(0));
        }

        [Test]
        public void LittleOilStaysForTheWorst()
        {
            var w = New(home: 20, foe: 5);
            Fill(w, 0, 4);
            w.stock[0, (int)Resource.Oil] = 300;
            March(w);
            w.Advance(World.Hour * 2.5);
            Assert.AreEqual(0, w.Flights.Count);
        }

        [Test]
        public void LostPlanesComeBackOnlyWhenAskedFor()
        {
            var w = New();
            Fill(w, 0, 6);
            w.SetRelation(0, 1, Relation.War);
            w.Capture(0, 1);
            Assert.AreEqual(2, w.PlanesLost(0));
            w.Advance(World.Hour * 10);
            Assert.AreEqual(4, w.UnitsOf(2, Unit.Plane));
            Assert.AreEqual(CommandResult.Ok, w.Do(Command.Renew(0)));
            Assert.AreEqual((0, 1), (w.PlanesLost(0), w.PlanesAwaited(0)));
            w.Advance(World.Hour * 17);
            Assert.AreEqual(6, w.UnitsOf(2, Unit.Plane));
            Assert.AreEqual(CommandResult.AlreadySo, w.Do(Command.Renew(0)));
        }
    }
}
