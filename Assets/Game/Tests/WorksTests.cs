using System.Collections.Generic;
using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Bombing refineries and steelworks, and closing harbours.</summary>
    public class WorksTests
    {
        // Üs 0'da; ülke 0: 0, ülke 1: 1 (petrol), 2 (insan gücü), 3 (menzil dışı petrol). Limanlar 0 ile 1 arasında, 50. ve 350. km'de
        static World New(int planes, int guards = 0, int enemies = 0)
        {
            var specs = new ProvinceSpec[4];
            for (int i = 0; i < 4; i++) specs[i] = new ProvinceSpec
            {
                owner = i == 0 ? 0 : 1, money = 200, specialty = i == 2 ? Resource.Manpower : Resource.Oil, specialtyAmount = 100,
                x = new[] { 0, 400, 300, 900 }[i], y = i == 2 ? 200 : 0, neighbors = new[] { new int[0], new[] { 2, 3 }, new[] { 1 }, new[] { 1 } }[i]
            };
            specs[1].infantry = enemies;
            var w = new World(2, specs, new[] { new SeaLane(0, 1, new double[] { 0, 0, 50, 0, 200, 0, 350, 0, 400, 0 }) }).Endowed();
            Train(w, 0, Building.Airbase, Unit.Plane, planes);
            Train(w, 1, Building.Barracks, Unit.AirDefence, guards);
            w.SetRelation(0, 1, Relation.War);
            return w;
        }

        static void Train(World w, int province, Building b, Unit u, int count)
        {
            if (count == 0) return;
            int me = w.OwnerOf(province);
            if (w.LevelOf(province, b) == 0) Assert.AreEqual(CommandResult.Ok, w.Build(me, province, b));
            w.Advance(12 * World.Hour);
            for (int i = 0; i < count; i++)
            {
                Assert.AreEqual(CommandResult.Ok, w.Train(me, province, u));
                w.Advance(14 * World.Hour);
            }
        }

        static double Oil(World w) => w.YieldOf(1, Resource.Oil);

        [Test]
        public void EveryPlaneWrecksAPartAndItIsRepaired()
        {
            var w = New(4);
            double income = w.IncomeOf(1, Resource.Oil);
            Assert.AreEqual(100, Oil(w), 1e-9);
            Assert.AreEqual(CommandResult.Ok, w.ForeseeWreck(0, 0, 1, 4, out var f));
            Assert.AreEqual((100d, 40d, 4), (f.Before, System.Math.Round(f.After, 6), f.Left));
            Assert.AreEqual(100, Oil(w), 1e-9, "bakmak bir şey değiştirmez");
            Assert.AreEqual(CommandResult.Ok, w.Wreck(0, 0, 1, 4));
            Assert.IsFalse(w.Flights[0].Moves);
            int struck = -1;
            w.WorksStruck += (_, p, lost) => { struck = p; Assert.AreEqual(0, lost); };
            w.Advance(f.Seconds + 1);
            Assert.AreEqual(1, struck);
            Assert.AreEqual(.6, w.DamageOf(1), 1e-9);
            Assert.AreEqual(40, Oil(w), 1e-9);
            Assert.AreEqual(200, w.YieldOf(1, Resource.Money), 1e-9, "para sürer");
            Assert.AreEqual(income - 60, w.IncomeOf(1, Resource.Oil), 1e-9);
            Assert.Greater(w.RepairLeft(1), 22.9 * World.Hour);
            Assert.LessOrEqual(w.RepairLeft(1), 24 * World.Hour);
            double left = w.RepairLeft(1);
            w.Advance(left - 60);
            Assert.Greater(w.DamageOf(1), 0);
            w.Advance(120);
            Assert.AreEqual(0, w.DamageOf(1));
            Assert.AreEqual(100, Oil(w), 1e-9);
            Assert.AreEqual(4, w.UnitsOf(0, Unit.Plane), "uçaklar döndü");
        }

        [Test]
        public void ThereIsAlwaysAQuarterLeft()
        {
            var w = New(7);
            w.Wreck(0, 0, 1, 7);
            w.Advance(World.Hour);
            Assert.AreEqual(Balance.MostWreck, w.DamageOf(1), Balance.RepairPerHour + 1e-9);
            Assert.GreaterOrEqual(Oil(w), 25 - 1e-9);
        }

        [Test]
        public void OnlyWorksOfEnemiesInReachAreStruck()
        {
            var w = New(2);
            Assert.AreEqual(CommandResult.Invalid, w.Wreck(0, 0, 2, 1), "orada tesis yok");
            Assert.AreEqual(CommandResult.TooFar, w.Wreck(0, 0, 3, 1));
            Assert.AreEqual(CommandResult.Busy, w.Wreck(0, 0, 1, 3));
            Assert.AreEqual(CommandResult.NotYours, w.Wreck(1, 0, 1, 1));
            Assert.AreEqual(CommandResult.Invalid, w.Wreck(0, 0, 99, 1));
            Assert.AreEqual(CommandResult.Ok, w.Wreck(0, 0, 1, 1));
            w.SetRelation(0, 1, Relation.Peace);
            Assert.AreEqual(CommandResult.AtPeace, w.Wreck(0, 0, 1, 1));
            w.Advance(World.Hour);
            Assert.AreEqual(0, w.DamageOf(1), "barıştan sonra bomba düşmez");
        }

        [Test]
        public void AirDefenceAndPlanesGuardTheWorks()
        {
            var w = New(4, 3);
            Assert.AreEqual(3, w.AirDefenceAt(1, 0));
            w.ForeseeWreck(0, 0, 1, 4, out var f);
            Assert.AreEqual(3, f.Left, "36 hasar bir uçak düşürür");
            int lost = 0;
            w.WorksStruck += (_, _, n) => lost = n;
            w.Wreck(0, 0, 1, 4);
            w.Advance(f.Seconds + 1);
            Assert.AreEqual(1, lost);
            Assert.AreEqual(.45, w.DamageOf(1), 1e-9);
            Assert.AreEqual(f.Damage, w.DamageOf(1), 1e-9);

            w = New(1);
            Train(w, 1, Building.Airbase, Unit.Plane, 3);
            w.WorksStruck += (g, _, n) => { lost = n; Assert.AreEqual(3, g.Met); };
            w.Wreck(0, 0, 1, 1);
            w.Advance(World.Hour);
            Assert.AreEqual(1, lost, "üç avcı tek uçağı düşürür");
            Assert.AreEqual(0, w.DamageOf(1));
        }

        [Test]
        public void PlanesOnTheirWayToWorksCanBeCalledBack()
        {
            var w = New(2);
            w.Wreck(0, 0, 1, 2);
            w.Advance(World.Hour / 3);
            Assert.AreEqual(CommandResult.Ok, w.Do(w.RecallOf(w.Flights[0])));
            w.Advance(World.Hour);
            Assert.AreEqual(0, w.DamageOf(1));
            Assert.AreEqual(2, w.UnitsOf(0, Unit.Plane));
        }

        [Test]
        public void WarshipsCloseAHarbourWhileTheyLieThere()
        {
            var w = New(0);
            Train(w, 0, Building.Shipyard, Unit.Warship, 1);
            var fleet = w.Fleets[0];
            var told = new List<(int, int)>();
            w.BlockadeChanged += (p, by) => told.Add((p, by));
            Assert.AreEqual(-1, w.BlockaderOf(1));
            w.Sail(0, fleet, 260, 0, 0, out _);
            w.Advance(3 * World.Hour);
            Assert.AreEqual(-1, w.BlockaderOf(1), "yoldaki gemi kapatmaz");
            w.Advance(2 * World.Hour);
            Assert.AreEqual(0, w.BlockaderOf(1));
            Assert.AreEqual(-1, w.BlockaderOf(0));
            Assert.IsTrue(w.Blockades(fleet));
            Assert.AreEqual(100, w.YieldOf(1, Resource.Money), 1e-9);
            Assert.AreEqual(50, Oil(w), 1e-9);
            Assert.AreEqual(500, w.IncomeOf(1, Resource.Money), 1e-9);
            w.SetRelation(0, 1, Relation.Peace);
            Assert.AreEqual(-1, w.BlockaderOf(1));
            Assert.AreEqual(100, Oil(w), 1e-9);
            w.SetRelation(0, 1, Relation.War);
            Assert.AreEqual(0, w.BlockaderOf(1));
            w.Sail(0, fleet, 50, 0, 0, out _);
            Assert.AreEqual(-1, w.BlockaderOf(1));
            CollectionAssert.AreEqual(new[] { (1, 0), (1, -1), (1, 0), (1, -1) }, told);
        }

        [Test]
        public void ASunkFleetOpensTheHarbourAndACapturedOneIsOpen()
        {
            var w = New(0);
            Train(w, 0, Building.Shipyard, Unit.Warship, 1);
            w.Sail(0, w.Fleets[0], 300, 0, 0, out _);
            w.Advance(5 * World.Hour);
            Assert.AreEqual(0, w.BlockaderOf(1));
            var before = w.IncomeOf(1, Resource.Money);
            Train(w, 1, Building.Airbase, Unit.Plane, 4);
            for (int i = 0; i < 30 && w.Fleets.Count > 0; i++)
            {
                if (w.PlanesReady(1) > 0) w.Strike(1, 1, w.Fleets[0], w.PlanesReady(1));
                w.Advance(World.Hour);
            }
            Assert.AreEqual(0, w.Fleets.Count);
            Assert.AreEqual(-1, w.BlockaderOf(1));

            w = New(0);
            Train(w, 0, Building.Shipyard, Unit.Warship, 1);
            w.Sail(0, w.Fleets[0], 300, 0, 0, out _);
            w.Advance(5 * World.Hour);
            Assert.AreEqual(CommandResult.Ok, w.Capture(1, 0));
            Assert.AreEqual(-1, w.BlockaderOf(1));
        }

        [Test]
        public void SavesKeepDamageRaidsAndBlockades()
        {
            World Fresh() => new World(2, Specs());
            ProvinceSpec[] Specs() => new[]
            {
                new ProvinceSpec { owner = 0, money = 200, neighbors = new int[0] },
                new ProvinceSpec { owner = 1, money = 200, specialty = Resource.Oil, specialtyAmount = 100, x = 400, neighbors = new int[0] }
            };
            var w = Fresh().Endowed();
            Train(w, 0, Building.Airbase, Unit.Plane, 4);
            w.SetRelation(0, 1, Relation.War);
            w.Wreck(0, 0, 1, 2);
            w.Advance(World.Hour);
            w.Wreck(0, 0, 1, 2);
            Bots Nobody(World x) => new Bots(x, new[] { true, true }, _ => true, Difficulty.Normal, 1);
            var data = Snapshot.Save(w, Nobody(w), 0, Difficulty.Normal);
            var again = Fresh();
            Snapshot.Load(data, again, Nobody(again));
            Assert.AreEqual(w.DamageOf(1), again.DamageOf(1));
            Assert.AreEqual(w.IncomeOf(1, Resource.Oil), again.IncomeOf(1, Resource.Oil));
            foreach (var x in new[] { w, again }) x.Advance(5 * World.Hour);
            Assert.Greater(w.DamageOf(1), .4);
            Assert.AreEqual(w.DamageOf(1), again.DamageOf(1));
            CollectionAssert.AreEqual(Snapshot.Save(w, Nobody(w), 0, Difficulty.Normal), Snapshot.Save(again, Nobody(again), 0, Difficulty.Normal));
        }

        [Test]
        public void BotsBombWorksCloseHarboursAndStayConsistent()
        {
            int raids = 0, closed = 0, guarded = 0;
            // Nobody blockades anybody in about one match of four.
            for (int seed = 11; seed < 17 && (raids == 0 || closed == 0); seed++) Watch(seed, ref raids, ref closed, ref guarded);
            TestContext.WriteLine($"{raids} tesis baskını, {closed} abluka, {guarded} saat korunan yaralı tesis");
            Assert.Greater(raids, 0);
            Assert.Greater(closed, 0);
        }

        static void Watch(int seed, ref int allRaids, ref int allClosed, ref int guarded)
        {
            var match = Match.New(ScenarioTests.Map, _ => false, false, Difficulty.Normal, seed);
            var w = match.World;
            int raids = 0, closed = 0;
            w.WorksStruck += (_, _, _) => raids++;
            w.BlockadeChanged += (_, by) => { if (by >= 0) closed++; };
            for (int i = 0; i < 24 * 9 && w.Winner < 0; i++)
            {
                match.Bots.Advance(World.Hour);
                for (int p = 0; p < w.ProvinceCount; p++)
                {
                    Assert.That(w.DamageOf(p), Is.InRange(0, Balance.MostWreck));
                    if (w.DamageOf(p) > 0 && w.UnitsOf(p, Unit.AirDefence) > 0) guarded++;
                    int by = -1, first = int.MaxValue;
                    if (w.HasHarbour(p))
                        foreach (var f in w.Fleets)
                        {
                            if (f.UnderWay || !w.AtWar(f.Owner, w.OwnerOf(p)) || f.Id > first) continue;
                            var (x, y) = w.PointOf(f);
                            var (u, v) = w.HarbourOf(p);
                            if (System.Math.Sqrt((x - u) * (x - u) + (y - v) * (y - v)) <= Balance.BlockadeRange) (first, by) = (f.Id, f.Owner);
                        }
                    Assert.AreEqual(by, w.BlockaderOf(p), "abluka gemilerin yerinden çıkar");
                }
            }
            allRaids += raids;
            allClosed += closed;
        }
    }
}
