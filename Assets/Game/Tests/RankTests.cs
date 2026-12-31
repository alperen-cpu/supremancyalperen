using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    public class RankTests
    {
        // 0 -300km- 1 -300km- 2 -300km- 3, bir sırada. Ülke 0: 0,1  ülke 1: 2  ülke 2: 3
        static World New(int infantry, int enemies, int others = 0)
        {
            var specs = new ProvinceSpec[4];
            for (int i = 0; i < 4; i++)
                specs[i] = new ProvinceSpec { owner = i < 2 ? 0 : i - 1, x = i * 300, neighbors = i == 0 ? new[] { 1 } : i == 3 ? new[] { 2 } : new[] { i - 1, i + 1 } };
            (specs[1].infantry, specs[2].infantry, specs[3].infantry) = (infantry, enemies, others);
            return new World(3, specs);
        }

        static Army At(World w, int province) { foreach (var a in w.Armies) if (!a.OnRoad && a.From == province) return a; return null; }
        static Army Go(World w, int from, int to, int[] send = null)
        {
            Assert.AreEqual(CommandResult.Ok, w.Move(At(w, from).Owner, At(w, from), to, send, out var moved));
            return moved;
        }

        [Test]
        public void RanksComeWithBattlesWon()
        {
            Assert.AreEqual(0, Balance.ArmyRank(0));
            for (int r = 1; r <= Balance.MostArmyRank; r++)
            {
                Assert.AreEqual(r - 1, Balance.ArmyRank(Balance.WinsFor(r) - 1));
                Assert.AreEqual(r, Balance.ArmyRank(Balance.WinsFor(r)));
                Assert.Greater(Balance.RankForce(r), Balance.RankForce(r - 1));
            }
            Assert.AreEqual(Balance.MostArmyRank, Balance.ArmyRank(99));
        }

        [Test]
        public void TheWinnerOfABattleIsPromotedOnce()
        {
            var w = New(20, 2);
            w.SetRelation(0, 1, Relation.War);
            int told = 0;
            var army = At(w, 1);
            w.ArmyPromoted += a => { Assert.AreSame(army, a); told++; };
            Go(w, 1, 2);
            w.Advance(World.Day * 2);
            Assert.AreEqual((0, 2, 1, 1, 1), (w.OwnerOf(2), army.From, army.Wins, army.Rank, told));
        }

        [Test]
        public void DefendersArePromotedToo()
        {
            var w = New(20, 2);
            w.SetRelation(0, 1, Relation.War);
            Go(w, 2, 1);
            w.Advance(World.Day * 2);
            Assert.AreEqual(1, At(w, 1).Rank);
        }

        [Test]
        public void ASmallGarrisonThatHoldsIsPromoted([Values(1, 2, 3)] int garrison)
        {
            var w = New(1, garrison);
            w.SetRelation(0, 1, Relation.War);
            Go(w, 1, 2);
            w.Advance(World.Day * 2);
            var left = At(w, 2);
            // One against one, both fall together.
            if (garrison > 1) Assert.AreEqual((1, 1), (left.Owner, left.Rank));
            else Assert.IsTrue(left == null || left.Rank == 1);
        }

        [Test]
        public void PeaceWinsNothing()
        {
            var w = New(20, 20);
            w.SetRelation(0, 1, Relation.War);
            Go(w, 1, 2);
            while (w.Battles.Count == 0) w.Advance(World.Hour);
            w.SetRelation(0, 1, Relation.Peace);
            w.Advance(World.Day);
            foreach (var a in w.Armies) Assert.AreEqual(0, a.Wins);
        }

        [Test]
        public void ExperienceIsSharedAndWateredDown()
        {
            var w = New(4, 0);
            var army = At(w, 1);
            army.wins = 4;
            var part = Go(w, 1, 0, new[] { 2, 0, 0, 0, 0, 0 });
            Assert.AreEqual((4, 4), (army.Wins, part.Wins));
            w.Advance(World.Day);
            army.wins = 0;
            Go(w, 1, 0);
            w.Advance(World.Day);
            Assert.AreEqual((4, 2), (At(w, 0).Size, At(w, 0).Wins));
        }

        [Test]
        public void AHigherRankHitsHarder()
        {
            int Left(double wins)
            {
                var w = New(30, 20);
                w.SetRelation(0, 1, Relation.War);
                At(w, 1).wins = wins;
                Go(w, 1, 2);
                Assert.AreEqual(CommandResult.Ok, w.Foresee(0, At(w, 1) ?? w.Armies[0], 2, null, out var f));
                w.Advance(World.Day * 3);
                return At(w, 2) is { Owner: 0 } a ? a.Size : 0;
            }
            Assert.Greater(Left(5), Left(0));
        }

        [Test]
        public void RankIsKeptInASave()
        {
            var w = New(20, 2);
            At(w, 1).wins = 3.4;
            var bots = new Bots(w, new[] { true, true, true }, c => true, Difficulty.Normal, 1);
            var data = Snapshot.Save(w, bots, 0, Difficulty.Normal);
            var next = New(20, 2);
            Snapshot.Load(data, next, new Bots(next, new[] { true, true, true }, c => true, Difficulty.Normal, 1));
            Assert.AreEqual((3, 2), (At(next, 1).Wins, At(next, 1).Rank));
        }

        // ---- Madalyalar ----

        [Test]
        public void MedalsGrowFromBronzeToGold()
        {
            var m = new Medals();
            foreach (Medal kind in System.Enum.GetValues(typeof(Medal)))
            {
                Assert.AreEqual(Grade.None, m.GradeOf(kind));
                int before = 0;
                for (var g = Grade.Bronze; g <= Grade.Gold; g++)
                {
                    int goal = Medals.GoalOf(kind, g);
                    Assert.AreEqual(goal, m.NextGoal(kind));
                    if (goal - before > 1) Assert.IsFalse(m.Add(kind, goal - before - 1));
                    Assert.IsTrue(m.Add(kind));
                    Assert.AreEqual(g, m.GradeOf(kind));
                    before = goal;
                }
                Assert.AreEqual(Grade.Gold, Medals.GradeIn(m.Badge, kind));
            }
            Assert.AreEqual(m.Badge, Medals.CleanBadge(m.Badge | 1 << 30));
        }

        [Test]
        public void MedalsAreReadBackAndJoined()
        {
            var a = new Medals();
            a.Add(Medal.Trade, 12);
            var b = new Medals();
            b.Add(Medal.Trade, 3);
            b.Add(Medal.Air, 7);
            var read = Medals.Of(a.ToString());
            read.Join(b);
            Assert.AreEqual((12, 7, 0), (read.DoneOf(Medal.Trade), read.DoneOf(Medal.Air), read.DoneOf(Medal.Sea)));
            foreach (string bad in new[] { null, "", "x,-4,1e9", "1,2,3,4,5,6,7,8,9,10" }) Assert.IsNotNull(Medals.Of(bad));
            Assert.AreEqual(0, Medals.Of("-4").DoneOf(Medal.Industry));
        }

        [Test]
        public void AMatchIsCounted()
        {
            var w = New(20, 2);
            var medals = new Medals();
            var watch = new MedalWatch(w, medals, () => 0);
            w.Advance(World.Day * 2);
            watch.Tick();
            Assert.AreEqual(2, medals.DoneOf(Medal.Peace));
            // 1 elenir, savaş 2 ile sürer.
            w.SetRelation(0, 2, Relation.War);
            w.SetRelation(0, 1, Relation.War);
            Go(w, 1, 2);
            w.Advance(World.Day * 2);
            watch.Tick();
            Assert.AreEqual((2, 1, 0), (medals.DoneOf(Medal.Peace), medals.DoneOf(Medal.Conquest), medals.DoneOf(Medal.Fort)));

            var home = New(20, 2);
            new MedalWatch(home, medals, () => 0);
            home.SetRelation(0, 1, Relation.War);
            Go(home, 2, 1);
            home.Advance(World.Day * 2);
            Assert.AreEqual(1, medals.DoneOf(Medal.Fort));
        }
    }
}
