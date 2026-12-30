using System.Collections.Generic;
using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Matches among people: orders as numbers, alliances of three, computers that stand in.</summary>
    public class FriendTests
    {
        static World Map(int seed, bool friends = true)
        {
            var w = BotTests.New(seed);
            w.Friends = friends;
            return w;
        }

        static byte[] State(World w, Bots b) => Snapshot.Save(w, b, 0, Difficulty.Normal);
        static Bots People(World w, int seed) => Bots.Among(w, BotTests.Playable, c => c < 2, Difficulty.Normal, seed);

        // Denenen emir hiçbir şeyi değiştirmemeli, verilen emir de denemenin dediği sonucu vermeli.
        [Test]
        public void TryingAnOrderChangesNothingAndTellsTheTruth([Range(1, 6)] int seed)
        {
            var w = Map(seed);
            var bots = People(w, seed);
            var random = new System.Random(seed);
            int fine = 0;
            for (int i = 0; i < 1500; i++)
            {
                if (i % 5 == 0) bots.Advance(World.Hour);
                if (w.Winner >= 0) break;
                var c = Any(w, random);
                byte[] before = i % 10 == 0 ? State(w, bots) : null;
                var told = w.Try(c);
                if (before != null) CollectionAssert.AreEqual(before, State(w, bots), c.Kind.ToString());
                Assert.AreEqual(told, w.Do(c), c.Kind.ToString());
                if (told == CommandResult.Ok) fine++;
            }
            Assert.Greater(fine, 40);
        }

        static Command Any(World w, System.Random r)
        {
            int me = r.Next(2);
            var own = new List<Army>();
            foreach (var a in w.Armies) if (a.Owner == me) own.Add(a);
            var generals = w.GeneralsOf(me);
            var kinds = w.CandidatesFor(me);
            Army Some() => own.Count == 0 ? null : own[r.Next(own.Count)];
            int province = r.Next(w.ProvinceCount), other = r.Next(w.CountryCount);
            for (int i = 0; i < 20 && w.OwnerOf(province) != me; i++) province = r.Next(w.ProvinceCount);
            var army = Some();
            switch (r.Next(14))
            {
                case 0: return Command.Build(me, province, (Building)r.Next(Balance.BuildingCount));
                case 1: return Command.Train(me, province, (Unit)r.Next(Balance.UnitCount));
                case 2: return Command.Research(me, (Tech)r.Next(16));
                case 3: if (kinds.Count > 0) return Command.Choose(me, kinds[0]); break;
                case 4: if (generals.Count > 0 && army != null) return Command.Assign(me, generals[r.Next(generals.Count)], army); break;
                case 5: return Command.War(me, other);
                case 6: return Command.Propose(me, other, Relation.Alliance);
                case 7: return Command.Propose(me, other, Relation.Peace);
                case 8: return Command.Answer(me, other, r.Next(3) > 0);
                case 9: if (r.Next(6) == 0) return Command.Break(me, other); break;
                case 10: if (w.Armies.Count > 0) return Command.Strike(me, province, w.Armies[r.Next(w.Armies.Count)], 1); break;
                case 12: return Command.Wreck(me, province, other * 7 % w.ProvinceCount, 1);
                case 13: return Command.Incite(me, province * 5 % w.ProvinceCount);
                case 11: if (army != null) return Command.Recall(me, army.Id); break;
            }
            return army == null ? Command.War(me, other) : Command.Move(me, army, r.Next(w.ProvinceCount), null);
        }

        [Test]
        public void NonsenseIsTurnedDown()
        {
            var w = Map(1);
            var bots = People(w, 1);
            var before = State(w, bots);
            var random = new System.Random(5);
            int Odd() => new[] { -1, int.MinValue, int.MaxValue, 99999, -7 }[random.Next(5)];
            for (int i = 0; i < 3000; i++)
            {
                var c = new Command { kind = random.Next(-2, 18), country = random.Next(4) == 0 ? Odd() : 0, a = Odd(), b = Odd(), c = Odd(), units = random.Next(2) == 0 ? null : new[] { Odd(), Odd() } };
                Assert.AreNotEqual(CommandResult.Ok, w.Do(c));
            }
            CollectionAssert.AreEqual(before, State(w, bots));
        }

        static void Ally(World w, int a, int b)
        {
            Assert.AreEqual(CommandResult.Ok, w.Propose(a, b, Relation.Alliance));
            Assert.AreEqual(CommandResult.Ok, w.Answer(b, a, true));
        }

        [Test]
        public void AnAllianceHoldsThreeAndAllOfThemAreAllies()
        {
            var w = Map(1);
            Ally(w, 0, 1);
            Ally(w, 1, 2);
            Assert.AreEqual(Relation.Alliance, w.RelationOf(0, 2));
            Assert.AreEqual(3, w.PactOf(2).Count);
            Assert.AreEqual(CommandResult.AllianceFull, w.Propose(3, 0, Relation.Alliance));
            Assert.AreEqual(CommandResult.AllianceFull, w.Propose(0, 3, Relation.Alliance));
        }

        [Test]
        public void AnAllianceThatFilledUpMeanwhileCannotBeJoined()
        {
            var w = Map(1);
            w.Propose(3, 0, Relation.Alliance);
            Ally(w, 0, 1);
            Ally(w, 1, 2);
            Assert.AreEqual(CommandResult.AllianceFull, w.Answer(0, 3, true));
            Assert.AreEqual(Relation.Peace, w.RelationOf(0, 3));
            Assert.IsFalse(w.HasOffer(3, 0));
        }

        [Test]
        public void NobodyBecomesTheAllyOfAnEnemy()
        {
            var w = Map(1);
            Ally(w, 0, 1);
            w.DeclareWar(0, 2);
            Assert.AreEqual(CommandResult.WarInTheWay, w.Propose(2, 1, Relation.Alliance));
        }

        [Test]
        public void WhoeverBreaksAnAllianceLeavesItAndStartsNoWarForADay()
        {
            var w = Map(1);
            Ally(w, 0, 1);
            Ally(w, 1, 2);
            Assert.AreEqual(CommandResult.Ok, w.BreakAlliance(0, 1));
            Assert.AreEqual((Relation.Peace, Relation.Peace, Relation.Alliance), (w.RelationOf(0, 1), w.RelationOf(0, 2), w.RelationOf(1, 2)));
            Assert.AreEqual(CommandResult.OathInTheWay, w.DeclareWar(0, 1));
            Assert.AreEqual(CommandResult.OathInTheWay, w.DeclareWar(0, 3));
            Assert.AreEqual(CommandResult.Ok, w.DeclareWar(1, 3));
            w.Advance(World.Day + 1);
            Assert.AreEqual(CommandResult.Ok, w.DeclareWar(0, 1));
        }

        [Test]
        public void MatchesAgainstComputersKeepThePlainRules()
        {
            var w = Map(1, false);
            for (int c = 1; c < 4; c++) Ally(w, 0, c);
            Assert.AreEqual(Relation.Peace, w.RelationOf(1, 2));
            w.BreakAlliance(0, 1);
            Assert.AreEqual(CommandResult.Ok, w.DeclareWar(0, 1));
        }

        // Uyuyan bot ülkeye dokunmamalı, nöbetçi bot yaşatmalı ama savaş ya da ittifak başlatmamalı.
        [Test]
        public void AStandInKeepsTheCountryGoingButStartsNothing([Range(1, 6)] int seed)
        {
            var w = Map(seed);
            var bots = People(w, seed);
            bool touched = false, began = false;
            w.ProvinceChanged += p => touched |= w.OwnerOf(p) == 0 && w.ConstructionOf(p).Active;
            for (int i = 0; i < 24 && !w.HasFallen(0); i++) bots.Advance(World.Hour);
            Assert.IsFalse(touched);
            Ally(w, 0, 1);
            int before = w.TroopsOf(0);
            bots.StandIn(0);
            Assert.IsTrue(bots.StandsIn(0));
            w.OfferMade += o => began |= o.from == 0 && o.wants == Relation.Alliance;
            // Savaşı 0 ilan ettiyse ittifakı da bozmuş sayılırdı; ilişki yalnız başkasından gelebilir.
            var foes = new HashSet<int>();
            w.RelationChanged += (a, b, next) => { if (next == Relation.War && a == 0) foes.Add(b); };
            bots.Advance(3 * World.Day);
            Assert.IsEmpty(foes);
            Assert.IsFalse(began);
            Assert.IsTrue(w.HasFallen(0) || w.HasFallen(1) || w.RelationOf(0, 1) == Relation.Alliance);
            Assert.IsTrue(w.HasFallen(0) || touched || w.TroopsOf(0) > before);
            bots.Sleep(0);
            Assert.IsFalse(bots.StandsIn(0));
        }

        // Telefon sonradan bağlanır: kaydı alır, sonraki emirleri aynı sırayla işler, sonuna kadar sunucuyla aynı kalır.
        [Test]
        public void ALateGameWithTheSameOrdersStaysTheSame([Range(1, 6)] int seed)
        {
            World a = Map(seed), b = Map(seed);
            Bots x = People(a, seed), y = People(b, seed + 50);
            var random = new System.Random(seed);
            const double step = 10;
            void Both(Command c, bool two)
            {
                var result = a.Do(c);
                if (two) Assert.AreEqual(result, b.Do(c));
            }
            bool late = false;
            for (int hour = 0; hour < 24 * 8 && a.Winner < 0; hour++)
            {
                if (hour == 30)
                {
                    var save = State(a, x);
                    Snapshot.Load(save, b, y);
                    late = true;
                }
                for (int i = 0; i < 3; i++) Both(Any(a, random), late);
                if (hour == 60) { x.StandIn(1); y.StandIn(1); }
                if (hour == 90) { x.Sleep(1); y.Sleep(1); }
                for (double t = 0; t < World.Hour; t += step)
                {
                    x.Advance(step);
                    if (late) y.Advance(step);
                }
                if (!late) continue;
                Assert.AreEqual(a.Digest(), b.Digest());
            }
            CollectionAssert.AreEqual(State(a, x), State(b, y));
        }
    }
}
