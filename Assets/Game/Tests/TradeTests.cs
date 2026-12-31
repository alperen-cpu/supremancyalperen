using System.Linq;
using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Ticaret yolları: savaşta olmayan iki ülke, bir kara ya da deniz yolu, iki tarafa da para.</summary>
    public class TradeTests
    {
        /// <summary>0'ın 0-1'i, 1'in 2'si, 2'nin 3'ü, 3'ün 4'ü sırayla kara; 0. ve 5. (4. ülke) uzakta deniz komşusu. 6: 5. ülke, limanlı.</summary>
        static World New()
        {
            ProvinceSpec P(int owner, double x, double y, params int[] n) => new ProvinceSpec { owner = owner, money = 200, x = x, y = y, neighbors = n };
            return new World(6, new[]
            {
                P(0, 0, 0, 1), P(0, 200, 0, 0, 2), P(1, 400, 0, 1, 3), P(2, 600, 0, 2, 4), P(3, 800, 0, 3), P(4, 0, 900), P(5, 600, 900)
            }, new[] { new SeaLane(0, 5, new double[] { 0, 0, 0, 50, 0, 850, 0, 900 }), new SeaLane(5, 6, new double[] { 0, 900, 0, 850, 600, 850, 600, 900 }) }).Endowed();
        }

        static TradeRoute Open(World w, int country, int city)
        {
            Assert.AreEqual(CommandResult.Ok, w.Do(Command.Trade(country, city)));
            Assert.AreEqual(CommandResult.Ok, w.Do(Command.AnswerTrade(w.OwnerOf(city), country, true)));
            return w.TradeOf(country, w.OwnerOf(city));
        }

        static void Fleet(World w, int country, double x, double y, int size = 1)
        {
            int home = country == 0 ? 0 : country == 4 ? 5 : 6;
            w.levels[home, (int)Building.Shipyard] = 1;
            for (int i = 0; i < size; i++)
            {
                w.Train(country, home, Unit.Warship);
                w.Advance(w.TrainingOf(home).end - w.Time + 1);
            }
            var f = w.Fleets.First(a => a.Owner == country);
            Assert.AreEqual(CommandResult.Ok, w.Sail(country, f, x, y, 0, out _));
        }

        [Test]
        public void BothEarnFromTheNearestCity()
        {
            var w = New();
            double a = w.IncomeOf(0, Resource.Money), b = w.IncomeOf(2, Resource.Money);
            Assert.AreEqual(CommandResult.Ok, w.PlanTrade(0, 3, out var plan));
            Assert.AreEqual(0, w.Trades.Count);
            var t = Open(w, 0, 3);
            Assert.AreEqual((1, 3, false), (t.From, t.To, t.Sea));
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, t.Path);
            Assert.AreEqual(20 + .04 * 400, t.Gain, 1e-6);
            Assert.AreEqual(plan.Gain, t.Gain, 1e-6);
            Assert.AreEqual(a + t.Gain, w.IncomeOf(0, Resource.Money), 1e-6);
            Assert.AreEqual(b + t.Gain, w.IncomeOf(2, Resource.Money), 1e-6);
            w.levels[1, 0] = 3;
            Assert.AreEqual(CommandResult.AlreadySo, w.Trade(0, 3));
        }

        [Test]
        public void LongerWaysAndBetterCitiesPayMore()
        {
            var w = New();
            w.PlanTrade(0, 2, out var near);
            w.PlanTrade(0, 4, out var far);
            Assert.Greater(far.Gain, near.Gain);
            w.levels[2, (int)Building.Industry] = 3;
            w.PlanTrade(0, 2, out var grown);
            Assert.AreEqual(near.Gain * 1.3, grown.Gain, 1e-6);
        }

        [Test]
        public void ThreeAtMostAndAFourthWithTheGreatPort()
        {
            var w = New();
            for (int city = 2; city <= 4; city++) Open(w, 0, city);
            Assert.AreEqual(CommandResult.TradeFull, w.Trade(0, 5));
            w.sites[0, (int)Project.Port] = 0;
            Assert.AreEqual(CommandResult.Ok, w.Trade(0, 5));
            Assert.AreEqual(4, w.TradeLimitOf(0));
        }

        [Test]
        public void TheOtherSideMaySayNo()
        {
            var w = New();
            bool? said = null;
            w.BidAnswered += (_, yes) => said = yes;
            w.Trade(0, 2);
            Assert.AreEqual(CommandResult.Busy, w.Trade(0, 2));
            Assert.AreEqual(CommandResult.Ok, w.AnswerTrade(1, 0, false));
            Assert.IsFalse(said);
            Assert.AreEqual(0, w.Trades.Count);
            // Cevapsız teklif bir günde düşer
            w.Trade(0, 2);
            w.Advance(World.Day + 1);
            Assert.AreEqual(0, w.Bids.Count);
            Assert.AreEqual(CommandResult.Invalid, w.AnswerTrade(1, 0, true));
            // İkisi de isterse soru kalmaz
            w.Trade(0, 2);
            w.Trade(1, 1);
            Assert.AreEqual(1, w.Trades.Count);
        }

        [Test]
        public void WarEndsItAndAnEnemyOnTheWayClosesIt()
        {
            var w = New();
            var t = Open(w, 0, 4);
            double open = w.IncomeOf(0, Resource.Money);
            int by = -2;
            w.TradeEnded += (_, who) => by = who;
            w.DeclareWar(1, 0);
            Assert.IsTrue(t.Shut);
            Assert.AreEqual(open - t.Gain, w.IncomeOf(0, Resource.Money), 1e-6);
            w.SetRelation(0, 1, Relation.Peace);
            Assert.IsFalse(t.Shut);
            Assert.AreEqual(open, w.IncomeOf(0, Resource.Money), 1e-6);
            w.DeclareWar(3, 0);
            Assert.AreEqual(3, by);
            Assert.AreEqual(0, w.Trades.Count);
            Assert.AreEqual(CommandResult.WarInTheWay, w.Trade(0, 4));
        }

        [Test]
        public void ItIsLostWithItsCityAndEitherSideMayEndIt()
        {
            var w = New();
            Open(w, 0, 3);
            w.SetRelation(0, 5, Relation.War);
            w.Capture(1, 5);
            Assert.AreEqual(0, w.Trades.Count);
            Open(w, 0, 5);
            Assert.AreEqual(CommandResult.Ok, w.Do(Command.EndTrade(4, 0)));
            Assert.AreEqual(0, w.Trades.Count);
            Assert.AreEqual(CommandResult.AlreadySo, w.EndTrade(4, 0));
        }

        [Test]
        public void WarshipsHitFreightersForHalfADay()
        {
            var w = New();
            var t = Open(w, 0, 5);
            Assert.IsTrue(t.Sea);
            int hit = -1;
            w.TradeChanged += (_, by) => hit = System.Math.Max(hit, by);
            Fleet(w, 5, 0, 450);
            w.Advance(2 * World.Day);
            Assert.IsFalse(t.Shut, "Barışta kimse vurmaz");
            w.SetRelation(0, 5, Relation.War);
            w.Advance(World.Hour);
            Assert.AreEqual(5, hit);
            Assert.AreEqual(.5, t.Cut, .26);
            Assert.IsTrue(t.Shut);
            var f = w.Fleets.First();
            w.Sail(5, f, 600, 850, 0, out _);
            w.Advance(11 * World.Hour);
            Assert.IsTrue(t.Shut);
            w.Advance(30 * World.Hour);
            Assert.IsFalse(t.Shut);
        }

        [Test]
        public void AWarshipNearbyGuardsThem()
        {
            var w = New();
            var t = Open(w, 0, 5);
            Fleet(w, 5, 0, 450);
            Fleet(w, 0, 0, 300);
            w.Advance(2 * World.Day);
            w.SetRelation(0, 5, Relation.War);
            w.Advance(World.Hour);
            Assert.AreEqual(0, t.ShutUntil);
        }

        [Test]
        public void SavedAndSeenByBothButNotByStrangers()
        {
            var w = New();
            var t = Open(w, 0, 3);
            w.Trade(0, 5);
            var bots = Bots.Among(w, new[] { true, true, true, true, true, true }, _ => true, Difficulty.Normal, 1);
            var save = Snapshot.Save(w, bots, 0, Difficulty.Normal);
            var again = New();
            Snapshot.Load(save, again, Bots.Among(again, new[] { true, true, true, true, true, true }, _ => true, Difficulty.Normal, 1));
            Assert.AreEqual(1, again.Trades.Count);
            Assert.AreEqual(1, again.Bids.Count);
            CollectionAssert.AreEqual(t.Path, again.Trades[0].Path);
            Assert.AreEqual(w.IncomeOf(0, Resource.Money), again.IncomeOf(0, Resource.Money), 1e-9);

            foreach (var (viewer, sees, asked) in new[] { (0, 1, 1), (2, 1, 0), (1, 0, 0), (4, 0, 1) })
            {
                var mirror = New();
                mirror.BecomeMirror();
                mirror.Show(new Lens(w, viewer).Look());
                Assert.AreEqual((sees, asked), (mirror.Trades.Count, mirror.Bids.Count), "Bakan " + viewer);
                Assert.AreEqual(w.IncomeOf(viewer, Resource.Money), mirror.IncomeOf(viewer, Resource.Money), 1e-6);
            }
        }

        [Test]
        public void NewsTravelsToMirrors()
        {
            var w = New();
            var witness = new Witness(w);
            var lens = new Lens(w, 0);
            var mirror = New();
            mirror.BecomeMirror();
            mirror.Show(lens.Look(witness));
            var heard = new System.Collections.Generic.List<string>();
            mirror.BidAnswered += (b, yes) => heard.Add($"cevap {b.city} {yes}");
            mirror.TradeOpened += x => heard.Add($"açıldı {x.From} {x.To}");
            mirror.TradeEnded += (x, by) => heard.Add($"bitti {x.From} {x.To} {by}");
            Open(w, 0, 3);
            mirror.Show(lens.Look(witness));
            witness.Clear();
            w.EndTrade(2, 0);
            mirror.Show(lens.Look(witness));
            CollectionAssert.AreEqual(new[] { "cevap 3 True", "açıldı 1 3", "bitti 1 3 2" }, heard);
        }
    }
}
