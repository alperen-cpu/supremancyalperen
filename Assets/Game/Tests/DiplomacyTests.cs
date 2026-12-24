using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    public class DiplomacyTests
    {
        static World New(params int[] owners) => new World(3, System.Array.ConvertAll(owners, o => new ProvinceSpec { owner = o, infantry = 1 }));

        [Test]
        public void PeaceTakesBothSides()
        {
            var w = New(0, 1, 2);
            Assert.AreEqual(CommandResult.Ok, w.DeclareWar(0, 1));
            Assert.AreEqual(CommandResult.Ok, w.Propose(0, 1, Relation.Peace));
            Assert.AreEqual(Relation.War, w.RelationOf(0, 1));
            Assert.AreEqual(CommandResult.AlreadySo, w.Propose(0, 1, Relation.Peace));
            Assert.AreEqual(CommandResult.Invalid, w.Answer(2, 0, true));
            Assert.AreEqual(CommandResult.Ok, w.Answer(1, 0, true));
            Assert.AreEqual(Relation.Peace, w.RelationOf(0, 1));
            Assert.AreEqual(0, w.Offers.Count);
        }

        [Test]
        public void RefusalChangesNothing()
        {
            var w = New(0, 1, 2);
            bool? answer = null;
            w.OfferAnswered += (_, yes) => answer = yes;
            w.Propose(0, 1, Relation.Alliance);
            w.Answer(1, 0, false);
            Assert.AreEqual(false, answer);
            Assert.AreEqual(Relation.Peace, w.RelationOf(0, 1));
            Assert.AreEqual(CommandResult.Ok, w.Propose(0, 1, Relation.Alliance));
        }

        [Test]
        public void AskingEachOtherSettlesIt()
        {
            var w = New(0, 1, 2);
            w.Propose(0, 1, Relation.Alliance);
            Assert.AreEqual(CommandResult.Ok, w.Propose(1, 0, Relation.Alliance));
            Assert.AreEqual(Relation.Alliance, w.RelationOf(0, 1));
            Assert.AreEqual(CommandResult.Ok, w.BreakAlliance(1, 0));
            Assert.AreEqual(Relation.Peace, w.RelationOf(0, 1));
        }

        [Test]
        public void OffersLapseAfterADayAndWithWar()
        {
            var w = New(0, 1, 2);
            w.Propose(0, 1, Relation.Alliance);
            w.Advance(World.OfferTime - 1);
            Assert.AreEqual(1, w.Offers.Count);
            w.Advance(2);
            Assert.AreEqual(0, w.Offers.Count);
            w.Propose(0, 1, Relation.Alliance);
            w.DeclareWar(1, 0);
            Assert.AreEqual(0, w.Offers.Count);
        }

        [Test]
        public void LosingTheLastProvinceEndsACountry()
        {
            var w = New(0, 1, 1, 2);
            int fallen = -1;
            w.CountryFell += c => fallen = c;
            w.DeclareWar(0, 1);
            w.Capture(1, 0);
            w.Advance(1);
            Assert.AreEqual(-1, fallen);
            w.Capture(2, 0);
            w.Advance(1);
            Assert.AreEqual(1, fallen);
            foreach (var a in w.Armies) Assert.AreNotEqual(1, a.Owner);
            Assert.AreEqual(Relation.Peace, w.RelationOf(0, 1));
            Assert.AreEqual(CommandResult.Invalid, w.DeclareWar(2, 1));
        }

        [Test]
        public void TheLargestCountryWinsWhenTimeRunsOut()
        {
            // Eyaletler 2-3-1: ortadaki en büyük
            var w = New(0, 0, 1, 1, 1, 2);
            int won = -1;
            w.MatchWon += c => won = c;
            w.Advance(Balance.MatchLength - 1);
            Assert.AreEqual(-1, w.Winner);
            Assert.AreEqual(1, w.MatchLeft, 1e-6);
            w.Advance(World.Day);
            Assert.AreEqual(1, won);
            Assert.AreEqual(Balance.MatchLength, w.Time);
        }

        [Test]
        public void EqualCountriesAreSplitByIncome()
        {
            var specs = new ProvinceSpec[4];
            for (int i = 0; i < 4; i++) specs[i] = new ProvinceSpec { owner = i / 2, money = i < 2 ? 100 : 120, neighbors = new int[0] };
            var w = new World(2, specs);
            w.Advance(Balance.MatchLength);
            Assert.AreEqual(1, w.Winner);
        }

        [Test]
        public void EnoughProvincesWinAndStopTheMatch()
        {
            var owners = new int[Balance.VictoryProvinces + 5];
            for (int i = Balance.VictoryProvinces - 1; i < owners.Length; i++) owners[i] = 1;
            var w = New(owners);
            int winner = -1;
            w.MatchWon += c => winner = c;
            w.DeclareWar(0, 1);
            w.Advance(10);
            w.Capture(Balance.VictoryProvinces - 1, 0);
            Assert.AreEqual(0, winner);
            Assert.AreEqual(0, w.Winner);
            w.Advance(World.Day);
            Assert.AreEqual(10, w.Time, 1e-9);
            Assert.AreEqual(CommandResult.Invalid, w.Propose(1, 0, Relation.Peace));
        }

        [Test]
        public void AWonMatchCanGoOnWithoutAnEnd()
        {
            var owners = new int[Balance.VictoryProvinces + 5];
            for (int i = Balance.VictoryProvinces - 1; i < owners.Length; i++) owners[i] = 1;
            var w = New(owners);
            int wins = 0;
            w.MatchWon += _ => wins++;
            w.Resume();
            Assert.IsFalse(w.Endless, "kazanan yokken bir şey değişmez");
            w.DeclareWar(0, 1);
            w.Advance(10);
            w.Capture(Balance.VictoryProvinces - 1, 0);
            w.Resume();
            Assert.AreEqual((-1, 0, true), (w.Winner, w.Champion, w.Endless));
            w.Capture(Balance.VictoryProvinces, 0);
            w.Advance(Balance.MatchLength + World.Day);
            Assert.AreEqual(1, wins);
            Assert.AreEqual(-1, w.Winner);
            Assert.AreEqual(10 + Balance.MatchLength + World.Day, w.Time, 1e-6);
            Assert.AreEqual(CommandResult.Ok, w.Propose(1, 0, Relation.Peace));
        }

        [Test]
        public void ACountryWhoseLastProvinceEndedTheMatchFallsWhenItGoesOn()
        {
            var owners = new int[Balance.VictoryProvinces];
            owners[^1] = 1;
            var w = New(owners);
            w.DeclareWar(0, 1);
            w.Capture(owners.Length - 1, 0);
            Assert.IsFalse(w.HasFallen(1));
            w.Resume();
            w.Advance(1);
            Assert.IsTrue(w.HasFallen(1));
        }
    }
}
