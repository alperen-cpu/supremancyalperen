using System.Linq;
using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    public class ForecastTests
    {
        // 0 -300km- 1 -300km- 2 -300km- 3, bir sırada. Ülke 0: 0,1  ülke 1: 2,3
        static World New(int infantry, int tanks, int enemies, int enemyTanks, int behind = 0, int atHome = 0)
        {
            var specs = new ProvinceSpec[4];
            for (int i = 0; i < 4; i++) specs[i] = new ProvinceSpec { owner = i / 2, money = 9000, x = i * 300, neighbors = i == 0 ? new[] { 1 } : i == 3 ? new[] { 2 } : new[] { i - 1, i + 1 } };
            specs[0].infantry = atHome;
            specs[1].infantry = infantry;
            specs[1].tanks = tanks;
            specs[2].infantry = enemies;
            specs[2].tanks = enemyTanks;
            specs[3].infantry = behind;
            var w = new World(2, specs).Endowed();
            w.SetRelation(0, 1, Relation.War);
            return w;
        }

        static Army At(World w, int province, int owner) => w.Armies.FirstOrDefault(a => !a.OnRoad && a.From == province && a.Owner == owner);
        static int Units(World w, int owner) => w.Armies.Where(a => a.Owner == owner).Sum(a => a.Size);

        [TestCase(8, 0, 4, 0, 0)]
        [TestCase(5, 3, 6, 2, 0)]
        [TestCase(5, 3, 8, 4, 0)]
        [TestCase(30, 5, 10, 2, 4)]
        [TestCase(3, 1, 1, 0, 2)]
        public void SaysWhatTheBattlesBring(int infantry, int tanks, int enemies, int enemyTanks, int behind)
        {
            var w = New(infantry, tanks, enemies, enemyTanks, behind);
            int target = behind > 0 ? 3 : 2;
            Assert.AreEqual(CommandResult.Ok, w.Foresee(0, At(w, 1, 0), target, null, out var f));
            Assert.AreEqual(infantry + tanks, f.Sent);
            Assert.AreEqual(1, f.Enemy);
            Assert.AreEqual(behind > 0 ? new[] { enemies + enemyTanks, behind } : new[] { enemies + enemyTanks }, f.Foes);
            Assert.LessOrEqual(f.Worst, f.Best);
            w.Move(0, At(w, 1, 0), target, null, out var moved);
            Assert.AreEqual(w.TimeLeft(moved), f.Seconds, 1e-6);
            w.Advance(World.Day * 4);
            Assert.AreEqual(0, w.Battles.Count);
            Assert.AreEqual(f.Best, Units(w, 0));
            Assert.AreEqual(f.Outlook == Outlook.Lose ? 1 : 0, w.OwnerOf(target));
        }

        // Hedef 2; yardımcılar 3'te, 300 km ötede: hedefe piyadeyle 5 saat, bizim ordu da 5 saat.
        [Test]
        public void WarnsOfEnemiesWhoCanBeThereFirst()
        {
            var w = New(0, 0, 1, 0, 12, 6);
            w.Foresee(0, At(w, 0, 0), 2, null, out var plain);
            Assert.AreEqual(0, plain.Late);
            Assert.AreEqual(plain.Outlook, plain.LateOutlook);
            Assert.AreEqual(CommandResult.Ok, w.Foresee(0, At(w, 0, 0), 2, null, out var f, true));
            Assert.AreEqual(Outlook.Win, f.Outlook);
            Assert.AreEqual(12, f.Late);
            Assert.AreEqual(Outlook.Lose, f.LateOutlook);
            Assert.AreEqual((plain.Best, plain.Worst, plain.Seconds), (f.Best, f.Worst, f.Seconds));
            // They do come, and it ends as foretold.
            w.Move(0, At(w, 0, 0), 2, null, out _);
            w.Move(1, At(w, 3, 1), 2, null, out _);
            w.Advance(World.Day * 4);
            Assert.AreEqual(0, Units(w, 0));
        }

        [Test]
        public void SomeEnemiesAreNoDanger()
        {
            // Just as far away as the army itself: too late.
            var w = New(6, 0, 1, 0, 12);
            w.Foresee(0, At(w, 1, 0), 2, null, out var far, true);
            Assert.AreEqual(0, far.Late);
            // On the way to a province behind: already reckoned with.
            w = New(0, 0, 12, 0, 1, 6);
            w.Foresee(0, At(w, 0, 0), 3, null, out var behind, true);
            Assert.AreEqual(0, behind.Late);
            // Going home, nobody warns.
            w = New(6, 0, 12, 0);
            w.Foresee(0, At(w, 1, 0), 0, null, out var home, true);
            Assert.AreEqual(0, home.Late);
            // Few enough to be beaten.
            w = New(0, 0, 1, 0, 1, 12);
            w.Foresee(0, At(w, 0, 0), 2, null, out var few, true);
            Assert.AreEqual((1, Outlook.Win), (few.Late, few.LateOutlook));
        }

        [Test]
        public void TheWorstCaseReckonsWithTheStrongestFort()
        {
            var w = New(5, 3, 6, 2);
            for (int i = 0; i < Balance.MaxLevel; i++)
            {
                Assert.AreEqual(CommandResult.Ok, w.Build(1, 2, Building.Fort));
                w.Advance(World.Day * 3);
            }
            Assert.AreEqual(Balance.MaxLevel, w.LevelOf(2, Building.Fort));
            w.Foresee(0, At(w, 1, 0), 2, null, out var f);
            Assert.Less(f.Worst, f.Best);
            w.Move(0, At(w, 1, 0), 2, null, out _);
            w.Advance(World.Day * 4);
            Assert.AreEqual(f.Worst, Units(w, 0));
        }

        /// <summary>The forecast must not give away how strong an enemy fort is.</summary>
        [Test]
        public void EnemyFortsStaySecret()
        {
            Forecast Look(bool fort)
            {
                var w = New(5, 3, 6, 2);
                if (fort) w.Build(1, 2, Building.Fort);
                w.Advance(World.Day * 3);
                Assert.AreEqual(fort ? 1 : 0, w.LevelOf(2, Building.Fort));
                w.Foresee(0, At(w, 1, 0), 2, null, out var f);
                return f;
            }
            Forecast without = Look(false), with = Look(true);
            Assert.AreEqual((without.Best, without.Worst, without.Outlook), (with.Best, with.Worst, with.Outlook));
        }

        [Test]
        public void PartsJoinAndNothingChanges()
        {
            var w = New(6, 2, 3, 0, 0, 4);
            var a = At(w, 1, 0);
            string Before() => string.Join(";", w.Armies.Select(x => $"{x.Id} {x.Owner} {x.From} {x.To} {x.Size} {w.HealthOf(x)}")) + w.Battles.Count;
            string before = Before();
            Assert.AreEqual(CommandResult.Ok, w.Foresee(0, a, 0, new[] { 2, 0, 0, 0, 0, 0 }, out var home));
            Assert.AreEqual((Outlook.Go, 2, 2, 2), (home.Outlook, home.Sent, home.Best, home.Worst));
            Assert.AreEqual(At(w, 0, 0), home.Joins);
            Assert.AreEqual(300 / Balance.Speed(Unit.Infantry) * World.Hour, home.Seconds, 1e-6);
            w.Foresee(0, a, 2, null, out _);
            w.Foresee(0, a, 2, new[] { 0, 2, 0, 0, 0, 0 }, out var tanks);
            Assert.AreEqual(300 / Balance.Speed(Unit.Tank) * World.Hour, tanks.Seconds, 1e-6);
            Assert.AreEqual(before, Before());
            Assert.AreEqual(CommandResult.AlreadySo, w.Foresee(0, a, 1, null, out _));
            Assert.AreEqual(CommandResult.NotYours, w.Foresee(1, a, 0, null, out _));
            Assert.AreEqual(CommandResult.Invalid, w.Foresee(0, a, 0, new int[6], out _));
            w.SetRelation(0, 1, Relation.Peace);
            Assert.AreEqual(CommandResult.AtPeace, w.Foresee(0, a, 2, null, out _));
        }

        [Test]
        public void ArmiesOnTheRoadAndInBattle()
        {
            var w = New(8, 2, 5, 1);
            var a = At(w, 1, 0);
            w.Move(0, a, 2, null, out _);
            w.Advance(World.Hour);
            w.Foresee(0, a, 0, null, out var back);
            w.Foresee(0, a, 2, null, out var on);
            Assert.AreEqual(w.TimeLeft(a), on.Seconds, 1e-6);
            while (a.Battle == null) w.Advance(World.Hour / 2);
            w.Advance(World.Hour * 1.2);
            w.Foresee(0, a, 1, null, out var leave);
            w.Move(0, a, 1, null, out _);
            Assert.AreEqual(leave.Best, a.Size);
            Assert.AreEqual(w.TimeLeft(a), leave.Seconds, 1e-6);
            Assert.AreEqual(Outlook.Go, back.Outlook);
        }

        [Test]
        public void RaidsAreForeseenWithTheKnownAirDefence()
        {
            foreach (bool flak in new[] { false, true })
            {
                var w = New(1, 0, 6, 1);
                w.Build(0, 1, Building.Airbase);
                w.Build(1, 2, Building.Barracks);
                w.Advance(World.Day);
                for (int i = 0; i < 4; i++) { w.Train(0, 1, Unit.Plane); w.Advance(World.Hour * 9); }
                for (int i = 0; flak && i < 3; i++) { Assert.AreEqual(CommandResult.Ok, w.Train(1, 2, Unit.AirDefence)); w.Advance(World.Day); }
                int planes = w.PlanesReady(1);
                Assert.AreEqual(4, planes);
                var target = At(w, 2, 1);
                Assert.AreEqual(CommandResult.Ok, w.ForeseeRaid(0, 1, target, planes, out var f));
                Assert.AreEqual(flak, f.Left < planes);
                Assert.LessOrEqual(f.Best, f.Worst);
                Assert.AreEqual(CommandResult.Busy, w.ForeseeRaid(0, 1, target, 9, out _));
                w.Strike(0, 1, target, planes);
                w.Advance(f.Seconds + 1);
                Assert.AreEqual(f.Best, target.Size);
                Assert.AreEqual(f.Left, w.Flights[0].Count);
            }
        }
    }
}
