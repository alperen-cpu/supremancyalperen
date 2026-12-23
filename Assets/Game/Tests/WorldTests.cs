using System.Collections.Generic;
using System.Linq;
using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    public class WorldTests
    {
        static World New(params int[] more) => new World(3, System.Array.ConvertAll(new List<int>(new[] { 0, 0, 1, 2 }.Concat(more)).ToArray(), o => new ProvinceSpec { owner = o }));

        [Test]
        public void EveryoneStartsAtPeace()
        {
            var w = New();
            Assert.AreEqual(Relation.Peace, w.RelationOf(0, 1));
            Assert.AreEqual(2, w.CountProvinces(0));
            Assert.IsFalse(w.IsOccupied(0));
        }

        [Test]
        public void RelationsAreMutual()
        {
            var w = New();
            Assert.AreEqual(CommandResult.Ok, w.SetRelation(0, 1, Relation.War));
            Assert.AreEqual(Relation.War, w.RelationOf(1, 0));
            Assert.AreEqual(Relation.Peace, w.RelationOf(1, 2));
        }

        [Test]
        public void AlliesMustBreakTheAllianceBeforeWar()
        {
            var w = New();
            w.SetRelation(0, 1, Relation.Alliance);
            Assert.AreEqual(CommandResult.AllianceInTheWay, w.SetRelation(0, 1, Relation.War));
            w.SetRelation(0, 1, Relation.Peace);
            Assert.AreEqual(CommandResult.Ok, w.SetRelation(0, 1, Relation.War));
            Assert.AreEqual(CommandResult.WarInTheWay, w.SetRelation(0, 1, Relation.Alliance));
        }

        [Test]
        public void InvalidRelationsAreRejected()
        {
            var w = New();
            Assert.AreEqual(CommandResult.SameCountry, w.SetRelation(1, 1, Relation.War));
            Assert.AreEqual(CommandResult.AlreadySo, w.SetRelation(0, 1, Relation.Peace));
            Assert.AreEqual(CommandResult.Invalid, w.SetRelation(0, 9, Relation.War));
        }

        [Test]
        public void CaptureNeedsWar()
        {
            var w = New();
            Assert.AreEqual(CommandResult.NotAtWar, w.Capture(2, 0));
            w.SetRelation(0, 1, Relation.War);
            Assert.AreEqual(CommandResult.Ok, w.Capture(2, 0));
            Assert.AreEqual(0, w.OwnerOf(2));
            Assert.AreEqual(1, w.CoreOf(2));
            Assert.IsTrue(w.IsOccupied(2));
        }

        [Test]
        public void OccupationEndsAfterIntegrationTime()
        {
            var w = New();
            int integrated = -1;
            w.ProvinceIntegrated += p => integrated = p;
            w.SetRelation(0, 1, Relation.War);
            w.Capture(2, 0);
            w.Advance(World.IntegrationTime / 2);
            Assert.AreEqual(.5, w.IntegrationOf(2), 1e-9);
            Assert.AreEqual(-1, integrated);
            w.Advance(World.IntegrationTime / 2);
            Assert.AreEqual(2, integrated);
            Assert.IsFalse(w.IsOccupied(2));
        }

        [Test]
        public void LiberatedProvinceIsNotOccupied()
        {
            var w = New(1); // İkinci eyaleti olmasa ülke elenirdi
            w.SetRelation(0, 1, Relation.War);
            w.Capture(2, 0);
            w.Advance(10);
            w.Capture(2, 1);
            Assert.IsFalse(w.IsOccupied(2));
            int events = 0;
            w.ProvinceIntegrated += _ => events++;
            w.Advance(World.IntegrationTime * 2);
            Assert.AreEqual(0, events);
        }

        [Test]
        public void RecaptureRestartsIntegration()
        {
            var w = New(1); // İkinci eyaleti olmasa ülke elenirdi
            w.SetRelation(0, 1, Relation.War);
            w.Capture(2, 0);
            w.Advance(World.IntegrationTime * .9);
            w.Capture(2, 1);
            w.Capture(2, 0);
            w.Advance(World.IntegrationTime * .5);
            Assert.IsTrue(w.IsOccupied(2));
            Assert.AreEqual(.5, w.IntegrationOf(2), 1e-9);
        }

        [Test]
        public void OneLongStepEqualsManyShortOnes()
        {
            var a = Run(new List<double> { World.Day * 2 });
            var steps = new List<double>();
            for (int i = 0; i < 48; i++) steps.Add(World.Hour);
            Assert.AreEqual(a, Run(steps));
        }

        static string Run(List<double> steps)
        {
            var w = New();
            var log = "";
            w.ProvinceIntegrated += p => log += $"{p}@{w.Time:F0};";
            w.SetRelation(0, 1, Relation.War);
            w.SetRelation(0, 2, Relation.War);
            w.Capture(3, 0);
            w.Advance(World.Hour * 3);
            w.Capture(2, 0);
            foreach (double s in steps) w.Advance(s);
            return log + w.Time.ToString("F0");
        }
    }
}
