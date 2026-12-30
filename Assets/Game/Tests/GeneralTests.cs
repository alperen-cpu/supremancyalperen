using System;
using System.Linq;
using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    public class GeneralTests
    {
        // 0 -300km- 1 -300km- 2 -300km- 3, bir sırada; 0 ile 3 arasında deniz yolu var. Ülke 0: 0,1  ülke 1: 2,3
        static World Map(int seed, int infantry = 6, int tanks = 0, int enemies = 6, int enemyTanks = 0, int atHome = 0, bool island = false)
        {
            var specs = new ProvinceSpec[4];
            for (int i = 0; i < 4; i++) specs[i] = new ProvinceSpec { owner = i / 2, money = 9000, x = i * 300, neighbors = i == 0 ? new[] { 1 } : i == 3 ? new[] { 2 } : new[] { i - 1, i + 1 } };
            specs[0].infantry = atHome;
            (specs[1].infantry, specs[1].tanks) = (infantry, tanks);
            (specs[2].infantry, specs[2].tanks) = (enemies, enemyTanks);
            // Karadan yol yoksa ordular gemiye biner.
            if (island) (specs[1].neighbors, specs[2].neighbors) = (new[] { 0 }, new[] { 3 });
            return new World(2, specs, new[] { new SeaLane(0, 3, new double[] { 0, 0, 450, 200, 900, 0 }) }, seed);
        }

        /// <summary>A world in which both countries may start with these generals.</summary>
        static World With(GeneralKind? mine, GeneralKind? foe, Func<int, World> map)
        {
            for (int seed = 0; seed < 200; seed++)
            {
                var w = map(seed);
                if (mine is { } a && !w.CandidatesFor(0).Contains(a) || foe is { } b && !w.CandidatesFor(1).Contains(b)) continue;
                if (mine is { } c) Give(w, 0, c, At(w, 1, 0));
                if (foe is { } d) Give(w, 1, d, At(w, 2, 1));
                return w;
            }
            throw new InvalidOperationException();
        }

        static General Give(World w, int country, GeneralKind kind, Army army)
        {
            Assert.AreEqual(CommandResult.Ok, w.Choose(country, kind));
            var g = w.GeneralsOf(country).Last();
            Assert.AreEqual(CommandResult.Ok, w.Assign(country, g, army));
            Assert.AreEqual((g, army), (army.General, g.Army));
            return g;
        }

        static Army At(World w, int province, int owner) => w.Armies.FirstOrDefault(a => !a.OnRoad && a.From == province && a.Owner == owner);

        [Test]
        public void ThreeGeneralsInTheCourseOfAMatch()
        {
            var w = Map(3);
            for (int i = 0; i < 3; i++)
            {
                var from = w.CandidatesFor(0);
                Assert.AreEqual(3, from.Distinct().Count());
                CollectionAssert.AreEqual(from, w.CandidatesFor(0));
                Assert.IsFalse(w.GeneralsOf(0).Any(g => from.Contains(g.Kind)));
                var other = Enum.GetValues(typeof(GeneralKind)).Cast<GeneralKind>().First(k => !from.Contains(k));
                Assert.AreEqual(CommandResult.Invalid, w.Choose(0, other));
                Assert.AreEqual(CommandResult.Ok, w.Choose(0, from[1]));
                Assert.AreEqual(0, w.CandidatesFor(0).Count);
                Assert.AreEqual(CommandResult.Invalid, w.Choose(0, from[0]));
                double next = i < 2 ? Balance.GeneralDay(i + 1) * World.Day - w.Time : World.Day * 4;
                w.Advance(next - 1);
                Assert.AreEqual(0, w.CandidatesFor(0).Count);
                w.Advance(1);
            }
            Assert.AreEqual(0, w.CandidatesFor(0).Count);
            // Kim geç seçerse hakkı yanmaz.
            for (int i = 0; i < 3; i++) w.Choose(1, w.CandidatesFor(1)[0]);
            Assert.AreEqual((3, 0), (w.GeneralsOf(1).Count, w.CandidatesFor(1).Count));
            Assert.Greater(Enumerable.Range(0, 20).Select(s => string.Join(",", Map(s).CandidatesFor(0).OrderBy(k => k))).Distinct().Count(), 8);
        }

        [Test]
        public void OnlyAnOwnArmyThatStandsAtHomeTakesOne()
        {
            var w = Map(1, 6, 0, 6, 0, 4);
            Army front = At(w, 1, 0), home = At(w, 0, 0);
            w.Choose(0, w.CandidatesFor(0)[0]);
            var g = w.GeneralsOf(0)[0];
            Assert.AreEqual(GeneralState.Free, w.StateOf(g));
            Assert.AreEqual(CommandResult.NotYours, w.Assign(0, g, At(w, 2, 1)));
            Assert.AreEqual(CommandResult.NotYours, w.Assign(1, g, front));
            Assert.AreEqual(CommandResult.Invalid, w.Assign(0, g, null));
            w.Move(0, front, 0, null, out _);
            Assert.AreEqual(CommandResult.Busy, w.Assign(0, g, front));
            Assert.AreEqual(CommandResult.Ok, w.Assign(0, g, home));
            Assert.AreEqual((GeneralState.Leading, home), (w.StateOf(g), g.Army));
            Assert.AreEqual(CommandResult.AlreadySo, w.Assign(0, g, home));
            w.Advance(World.Day * 4);
            // Ordular birleşti: general gelenlerin de başında.
            Assert.AreEqual((10, g), (home.Size, home.General));
            w.Choose(0, w.CandidatesFor(0)[0]);
            Assert.AreEqual(CommandResult.Busy, w.Assign(0, w.GeneralsOf(0)[1], home));
        }

        [Test]
        public void ChangingArmiesTakesSixHours()
        {
            var w = Map(1, 6, 0, 6, 0, 4);
            Army front = At(w, 1, 0), home = At(w, 0, 0);
            w.Choose(0, w.CandidatesFor(0)[0]);
            var g = w.GeneralsOf(0)[0];
            int moves = 0;
            w.GeneralMoved += _ => moves++;
            w.Assign(0, g, home);
            Assert.AreEqual(CommandResult.Ok, w.Assign(0, g, front));
            Assert.AreEqual(GeneralState.Travelling, w.StateOf(g));
            Assert.IsTrue(g.Army == null && home.General == null && front.General == null);
            Assert.AreEqual(6 * World.Hour, w.WaitOf(g), 1e-6);
            w.Advance(6 * World.Hour - 1);
            Assert.IsNull(front.General);
            w.Advance(1);
            Assert.AreEqual((GeneralState.Leading, front, 3), (w.StateOf(g), g.Army, moves));

            // Yola çıkan orduya yolda yetişir; varış saati yeni hıza göre değişir.
            w.Assign(0, g, home);
            w.Advance(4 * World.Hour);
            w.Move(0, home, 1, null, out _);
            double before = w.TimeLeft(home);
            w.Advance(2 * World.Hour);
            Assert.AreEqual(home, g.Army);
            Assert.AreEqual((before - 2 * World.Hour) / (g.Kind == GeneralKind.Simsek ? 1.2 : 1), w.TimeLeft(home), 1e-3);
            w.Advance(World.Day);
            Assert.AreEqual((front, 10), (g.Army, front.Size));
        }

        /// <summary>What both sides have lost after the first round of a battle at province 2, as shares.</summary>
        static (double mine, double foe) FirstRound(GeneralKind? mine, GeneralKind? foe)
        {
            var w = With(mine, foe, s => Map(s, 4, 6, 4, 6));
            w.SetRelation(0, 1, Relation.War);
            Army a = At(w, 1, 0), b = At(w, 2, 1);
            w.Move(0, a, 2, null, out _);
            while (a.Battle == null) w.Advance(World.Hour / 4);
            w.Advance(a.Battle.NextRound - w.Time);
            return (1 - w.HealthOf(a), 1 - w.HealthOf(b));
        }

        [Test]
        public void CelikAndKayaInBattle()
        {
            var plain = FirstRound(null, null);
            double tanks = 6 * (4 * 9 + 6 * 5), infantry = 4 * (4 * 3 + 6 * 1);
            // Vuruş birliklere canlarına göre dağılır: piyadeler 80, tanklar 240 can.
            double Share(double boost) => (6 * boost * (9 * 80 + 5 * 240) + 4 * (3 * 80 + 1 * 240)) / 320 / 320;
            Assert.AreEqual(Share(1), plain.foe, 1e-9);
            Assert.AreEqual(Share(1.2), FirstRound(GeneralKind.Celik, null).foe, 1e-9);
            Assert.AreEqual(plain.mine, FirstRound(GeneralKind.Celik, null).mine, 1e-9);
            Assert.AreEqual(plain.foe * .9, FirstRound(null, GeneralKind.Kaya).foe, 1e-9);
            // Saldıran Kaya'nın faydası yok.
            Assert.AreEqual(plain, FirstRound(GeneralKind.Kaya, null));
            Assert.AreEqual(plain, FirstRound(GeneralKind.Poyraz, GeneralKind.Barut));
        }

        [Test]
        public void SimsekMarchesFaster()
        {
            var w = With(GeneralKind.Simsek, null, s => Map(s));
            w.Move(0, At(w, 1, 0), 0, null, out var a);
            Assert.AreEqual(300 / (Balance.Speed(Unit.Infantry) * 1.2) * World.Hour, w.TimeLeft(a), 1e-6);
            w.Advance(w.TimeLeft(a));
            Assert.AreEqual((0, false), (a.From, a.OnRoad));
        }

        [Test]
        public void DefneHealsTwiceAsFast()
        {
            double After(GeneralKind? kind)
            {
                var w = With(kind, null, s => Map(s, 10, 0, 7));
                w.SetRelation(0, 1, Relation.War);
                w.Move(1, At(w, 2, 1), 1, null, out _);
                w.Advance(World.Hour * 5 + 1);
                while (w.Battles.Count > 0) w.Advance(World.Hour);
                var a = At(w, 1, 0);
                double before = w.HealthOf(a);
                Assert.Less(before, .92);
                w.Advance(World.Hour * 2);
                return w.HealthOf(a) - before;
            }
            Assert.AreEqual(After(null) * 2, After(GeneralKind.Defne), 1e-9);
        }

        [Test]
        public void BarutsGunsHitHarder()
        {
            double After(GeneralKind? kind)
            {
                var w = With(kind, null, s => Map(s, 1));
                w.Build(0, 1, Building.Factory);
                w.Advance(World.Day);
                Assert.AreEqual(CommandResult.Ok, w.Train(0, 1, Unit.Artillery));
                w.Advance(World.Day);
                w.SetRelation(0, 1, Relation.War);
                var foe = At(w, 2, 1);
                // Topçu 250 km atar; düşman bir saat yürüyünce menzile girer.
                w.Move(1, foe, 1, null, out _);
                w.Advance(World.Hour * 1.99);
                return 1 - w.HealthOf(foe);
            }
            double plain = After(null);
            Assert.Greater(plain, 0);
            Assert.AreEqual(plain * 1.25, After(GeneralKind.Barut), 1e-9);
        }

        [Test]
        public void PoyrazBoardsInHalfTheTimeAndIsHitLessAtSea()
        {
            double Time(GeneralKind? kind)
            {
                var w = With(kind, null, s => Map(s, island: true));
                w.SetRelation(0, 1, Relation.War);
                w.Move(0, At(w, 1, 0), 0, null, out var a);
                w.Advance(World.Hour * 6);
                w.Move(0, a, 3, null, out _);
                Assert.IsTrue(w.AtSea(a));
                Assert.AreEqual(w.TimeLeft(a) - w.BoardingLeft(a), w.LaneOf(0, 3).length / Balance.ShipSpeed * World.Hour, 1e-6);
                return w.BoardingLeft(a);
            }
            Assert.AreEqual(2 * World.Hour, Time(null), 1e-6);
            Assert.AreEqual(1 * World.Hour, Time(GeneralKind.Poyraz), 1e-6);

            double Bombed(GeneralKind? kind)
            {
                var w = With(kind, null, s => Map(s, island: true));
                w.Build(1, 3, Building.Airbase);
                w.Advance(World.Day);
                w.Train(1, 3, Unit.Plane);
                w.Advance(World.Day);
                // Petrol az: uçak kendiliğinden kalkmaz
                w.stock[1, (int)Resource.Oil] = 100;
                w.SetRelation(0, 1, Relation.War);
                w.Move(0, At(w, 1, 0), 0, null, out var a);
                w.Advance(World.Hour * 6);
                w.Move(0, a, 3, null, out _);
                w.Advance(World.Hour * 12);
                Assert.IsTrue(w.Afloat(a));
                Assert.AreEqual(CommandResult.Ok, w.Strike(1, 3, a, 1));
                w.Advance(World.Hour);
                return 1 - w.HealthOf(a);
            }
            Assert.AreEqual(Bombed(null) * 1.6 / 2, Bombed(GeneralKind.Poyraz), 1e-9);
        }

        [Test]
        public void StarsForDestroyedUnitsAndHospitalForALostArmy()
        {
            var w = With(GeneralKind.Defne, null, s => Map(s, 30, 10, 30));
            w.SetRelation(0, 1, Relation.War);
            var g = w.GeneralsOf(0)[0];
            var ranks = new System.Collections.Generic.List<int>();
            General hurt = null;
            w.GeneralPromoted += x => ranks.Add(x.Rank);
            w.GeneralWounded += x => hurt = x;
            w.Move(0, g.Army, 2, null, out _);
            w.Advance(World.Hour * 5 + 1);
            while (w.Battles.Count > 0)
            {
                Assert.AreEqual(30 - (At(w, 2, 1)?.Size ?? 0), g.Kills, 1e-6);
                w.Advance(World.Hour);
            }
            Assert.AreEqual(30, g.Kills, 1e-6);
            CollectionAssert.AreEqual(new[] { 1, 2 }, ranks);
            Assert.AreEqual(2, g.Rank);
            Assert.AreEqual(Balance.Talent(GeneralKind.Defne, 2), g.Talent);

            w = With(GeneralKind.Celik, null, s => Map(s, 3, 0, 30, 0, 4));
            g = w.GeneralsOf(0)[0];
            w.GeneralWounded += x => hurt = x;
            w.SetRelation(0, 1, Relation.War);
            w.Move(0, g.Army, 2, null, out _);
            w.Advance(World.Hour * 5 + 1);
            while (g.Army != null) w.Advance(World.Hour / 2);
            Assert.AreEqual((g, GeneralState.Wounded), (hurt, w.StateOf(g)));
            Assert.AreEqual(CommandResult.Busy, w.Assign(0, g, At(w, 0, 0)));
            w.Advance(w.WaitOf(g) - 1);
            Assert.AreEqual(GeneralState.Wounded, w.StateOf(g));
            w.Advance(2);
            Assert.AreEqual((GeneralState.Free, CommandResult.Ok), (w.StateOf(g), w.Assign(0, g, At(w, 0, 0))));
        }

        [Test]
        public void TheLargerPartKeepsTheGeneralAndAMergedOneIsFree()
        {
            var w = With(GeneralKind.Celik, null, s => Map(s, 6, 4, 6, 0, 4));
            var g = w.GeneralsOf(0)[0];
            var a = g.Army;
            Assert.AreEqual(CommandResult.Ok, w.Foresee(0, a, 0, new[] { 4, 0, 0, 0, 0, 0 }, out var small));
            w.Foresee(0, a, 0, new[] { 2, 4, 0, 0, 0, 0 }, out var large);
            Assert.IsTrue(small.General == null && large.General == g);
            w.Move(0, a, 0, new[] { 4, 0, 0, 0, 0, 0 }, out var part);
            Assert.IsTrue(part.General == null && g.Army == a);
            w.Move(0, a, 0, new[] { 0, 4, 0, 0, 0, 0 }, out part);
            Assert.IsTrue(g.Army == part && a.General == null);

            // Evdeki ordunun kendi generali varsa gelen boşa çıkar.
            w.Advance(World.Day * 4);
            var home = At(w, 0, 0);
            Assert.AreEqual((home, 12), (g.Army, home.Size));
            w.Choose(0, w.CandidatesFor(0)[0]);
            var second = w.GeneralsOf(0)[1];
            w.Assign(0, second, a);
            w.Move(0, a, 0, null, out _);
            w.Advance(World.Day);
            Assert.AreEqual((home, GeneralState.Free), (g.Army, w.StateOf(second)));
        }

        [TestCase(GeneralKind.Celik, null)]
        [TestCase(null, GeneralKind.Kaya)]
        [TestCase(GeneralKind.Celik, GeneralKind.Kaya)]
        [TestCase(GeneralKind.Celik, GeneralKind.Celik)]
        [TestCase(GeneralKind.Simsek, GeneralKind.Defne)]
        public void TheForecastCountsBothGenerals(GeneralKind? mine, GeneralKind? foe)
        {
            foreach (var (infantry, tanks, enemies, enemyTanks) in new[] { (5, 4, 6, 3), (14, 8, 16, 6), (30, 10, 30, 4) })
            {
                var w = With(mine, foe, s => Map(s, infantry, tanks, enemies, enemyTanks));
                w.SetRelation(0, 1, Relation.War);
                w.Foresee(0, At(w, 1, 0), 2, null, out var f);
                Assert.AreEqual(mine != null, f.General != null);
                Assert.IsTrue(w.GeneralsOf(0).Concat(w.GeneralsOf(1)).All(g => g.Kills == 0));
                w.Move(0, At(w, 1, 0), 2, null, out var moved);
                Assert.AreEqual(w.TimeLeft(moved), f.Seconds, 1e-6);
                w.Advance(World.Day * 4);
                Assert.AreEqual(0, w.Battles.Count);
                Assert.AreEqual(f.Best, w.Armies.Where(a => a.Owner == 0).Sum(a => a.Size));
            }
        }

        [Test]
        public void ComputersUseThemByTheSameRules()
        {
            // One short match may end without a leader losing his army, so these are counted over all of them.
            int wounded = 0, promoted = 0;
            for (int seed = 1; seed <= 4; seed++)
            {
                var w = BotTests.New(seed);
                var bots = new Bots(w, BotTests.Playable, _ => false, (Difficulty)(seed % 3), seed);
                w.GeneralWounded += _ => wounded++;
                w.GeneralPromoted += _ => promoted++;
                for (int hour = 0; hour < 24 * 10; hour++)
                {
                    bots.Advance(World.Hour);
                    for (int c = 0; c < w.CountryCount; c++)
                    {
                        var own = w.GeneralsOf(c);
                        Assert.LessOrEqual(own.Count, BotTests.Playable[c] ? w.GeneralSlots : 0);
                        foreach (var g in own)
                            if (g.Army != null) Assert.IsTrue(g.Army.Alive && g.Army.Owner == c && g.Army.General == g);
                    }
                    foreach (var a in w.Armies) if (a.General != null) Assert.AreEqual(a, a.General.Army);
                }
            }
            Assert.Greater(wounded, 0);
            Assert.Greater(promoted, 0);
        }
    }
}
