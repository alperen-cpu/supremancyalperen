using System.Collections.Generic;
using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    public class RecallTests
    {
        // Bir sırada 0 -300km- 1 -300km- 2 -300km- 3 -300km- 4; ülke 0: 0-2, ülke 1: 3-4. Üs 2'de
        static World Row(int infantry, int enemies = 0, int planes = 0)
        {
            var specs = new ProvinceSpec[5];
            for (int i = 0; i < 5; i++)
                specs[i] = new ProvinceSpec { owner = i < 3 ? 0 : 1, money = 900, specialty = i % 2 == 0 ? Resource.Steel : Resource.Oil, specialtyAmount = 900, x = i * 300, neighbors = i == 0 ? new[] { 1 } : i == 4 ? new[] { 3 } : new[] { i - 1, i + 1 } };
            specs[0].infantry = infantry;
            specs[3].infantry = enemies;
            var w = new World(2, specs);
            if (planes > 0)
            {
                Assert.AreEqual(CommandResult.Ok, w.Build(0, 2, Building.Airbase));
                w.Advance(World.Hour * 12);
                for (int i = 0; i < planes; i++)
                {
                    Assert.AreEqual(CommandResult.Ok, w.Train(0, 2, Unit.Plane));
                    w.Advance(World.Hour * 8);
                }
            }
            w.DeclareWar(0, 1);
            return w;
        }

        static Bots Nobody(World w) => new Bots(w, new bool[2], _ => false, Difficulty.Normal, 1);
        static Army Own(World w) { foreach (var a in w.Forces) if (a.Owner == 0) return a; return null; }
        static Army Foe(World w) { foreach (var a in w.Forces) if (a.Owner == 1) return a; return null; }

        [Test]
        public void ArmiesGoAllTheWayBack()
        {
            var w = Row(3);
            var a = Own(w);
            Assert.IsFalse(w.MayRecall(a));
            Assert.AreEqual(CommandResult.AlreadySo, w.Do(Command.Recall(0, a.Id)));
            w.Move(0, a, 2, null, out _);
            while (a.From == 0) w.Advance(World.Hour);
            w.Advance(World.Hour);
            double left = w.TimeLeft(a);
            Assert.IsTrue(w.MayRecall(a));
            Assert.AreEqual(CommandResult.NotYours, w.Do(Command.Recall(1, a.Id)));
            Assert.AreEqual(CommandResult.Ok, w.Try(Command.Recall(0, a.Id)));
            Assert.AreEqual(left, w.TimeLeft(a));
            Assert.AreEqual(CommandResult.Ok, w.Do(Command.Recall(0, a.Id)));
            Assert.AreEqual(0, a.Target);
            Assert.IsFalse(w.MayRecall(a));
            Assert.AreEqual(CommandResult.AlreadySo, w.Do(Command.Recall(0, a.Id)));
            w.Advance(World.Day * 5);
            Assert.AreEqual(0, a.From);
            Assert.IsFalse(a.OnRoad);
        }

        [Test]
        public void NewOrdersOnTheRoadDoNotChangeWhereItSetOut()
        {
            var w = Row(3);
            var a = Own(w);
            w.Move(0, a, 1, null, out _);
            w.Advance(World.Hour);
            w.Move(0, a, 2, null, out _);
            w.Advance(World.Hour);
            w.Do(Command.Recall(0, a.Id));
            Assert.AreEqual(0, a.Target);
        }

        [Test]
        public void StormersFallBackUnderFire()
        {
            var w = Row(6, 6);
            var a = Own(w);
            w.Move(0, a, 3, null, out _);
            while (w.Battles.Count == 0) w.Advance(World.Hour / 2);
            Assert.IsTrue(w.MayRecall(a));
            Assert.IsFalse(w.MayRecall(Foe(w)));
            double before = w.HealthOf(a) * a.Size;
            Assert.AreEqual(CommandResult.Ok, w.Do(Command.Recall(0, a.Id)));
            Assert.Less(w.HealthOf(a) * a.Size, before);
            Assert.IsNull(a.Battle);
            Assert.AreEqual(0, a.Target);
        }

        [Test]
        public void LostHomeMeansTheNearestFriend()
        {
            var w = Row(3);
            var a = Own(w);
            w.Move(0, a, 3, null, out _);
            while (a.From != 2) w.Advance(World.Hour);
            a.left = 4;
            Assert.AreEqual(CommandResult.Ok, w.Do(Command.Recall(0, a.Id)));
            Assert.AreEqual(2, a.Target);
        }

        [Test]
        public void PlanesTurnRoundWithoutStriking()
        {
            var w = Row(0, 4, 2);
            var foe = Foe(w);
            int strikes = 0;
            w.AirStruck += (_, _, _) => strikes++;
            w.Advance(World.Hour * 6);
            Assert.AreEqual(CommandResult.Ok, w.Strike(0, 2, foe, 2));
            var f = w.Flights[0];
            var recall = w.RecallOf(f);
            w.Advance(World.Hour * .2);
            Assert.AreEqual(CommandResult.NotYours, w.Do(new Command { kind = recall.kind, country = 1, b = recall.b }));
            Assert.AreEqual(CommandResult.Ok, w.Do(recall));
            Assert.AreEqual(FlightPhase.Back, f.Phase);
            Assert.AreEqual(600 + 120, f.X, 1e-6);
            Assert.AreEqual(CommandResult.AlreadySo, w.Do(recall));
            w.Advance(World.Hour * .19);
            Assert.AreEqual(FlightPhase.Back, f.Phase);
            w.Advance(World.Hour * .02);
            Assert.AreEqual(FlightPhase.Rearming, f.Phase);
            // The moment they would have struck passes without anything happening.
            w.Advance(World.Hour * .5);
            Assert.AreEqual(FlightPhase.Rearming, f.Phase);
            w.Advance(World.Hour * 3);
            Assert.AreEqual(2, w.PlanesReady(2));
            Assert.AreEqual(1, w.HealthOf(foe));
            Assert.AreEqual(0, strikes);
        }

        [Test]
        public void HalfwayBackTakesAsLongAsTheRestOfTheWay()
        {
            var w = Row(0, 4, 1);
            w.Strike(0, 2, Foe(w), 1);
            var f = w.Flights[0];
            w.Advance(World.Hour * .25);
            Assert.AreEqual(CommandResult.Ok, w.Do(w.RecallOf(f)));
            w.Advance(World.Hour * .26);
            Assert.AreEqual(FlightPhase.Rearming, f.Phase);
            Assert.AreEqual(0, w.PlanesReady(2));
        }

        [Test]
        public void FleetsSailBackToTheirHarbour()
        {
            var specs = new ProvinceSpec[2];
            for (int i = 0; i < 2; i++) specs[i] = new ProvinceSpec { owner = i, money = 9000, specialty = i == 0 ? Resource.Steel : Resource.Oil, specialtyAmount = 9000, x = i * 600, neighbors = new int[0] };
            World Sea() => new World(2, specs, new[] { new SeaLane(0, 1, new double[] { 0, 0, 50, 0, 300, 0, 550, 0, 600, 0 }) });
            var w = Sea();
            w.Build(0, 0, Building.Shipyard);
            w.Advance(12 * World.Hour);
            Assert.AreEqual(CommandResult.Ok, w.Train(0, 0, Unit.Warship));
            w.Advance(14 * World.Hour);
            var fleet = w.Fleets[0];
            Assert.IsFalse(w.MayRecall(fleet));
            w.Sail(0, fleet, 500, 0, 0, out _);
            w.Advance(World.Hour);
            w.Sail(0, fleet, 400, 0, 0, out _);
            w.Advance(World.Hour);
            Assert.AreEqual(CommandResult.Ok, w.Do(Command.Recall(0, fleet.Id)));
            Assert.IsFalse(w.MayRecall(fleet));
            w.Advance(World.Day);
            Assert.AreEqual((50d, 0d), w.PointOf(fleet));
        }

        [Test]
        public void SavedMatchesRememberTheWayBack()
        {
            var w = Row(3, 4, 1);
            var a = Own(w);
            w.Move(0, a, 2, null, out _);
            while (a.From == 0) w.Advance(World.Hour);
            w.Strike(0, 2, Foe(w), 1);
            w.Advance(World.Hour * .1);
            w.Do(w.RecallOf(w.Flights[0]));
            var save = Snapshot.Save(w, Nobody(w), 0, Difficulty.Normal);
            var next = Row(3, 4);
            Assert.IsTrue(Snapshot.Fits(save, next));
            Snapshot.Load(save, next, Nobody(next));
            foreach (var x in new List<World> { w, next })
            {
                Assert.AreEqual(CommandResult.Ok, x.Do(Command.Recall(0, a.Id)));
                x.Advance(World.Day * 5);
                Assert.AreEqual(0, Own(x).From);
                Assert.AreEqual(1, x.PlanesReady(2));
                Assert.AreEqual(1, x.HealthOf(Foe(x)));
            }
            Assert.AreEqual(w.Digest(), next.Digest());
        }
    }
}
