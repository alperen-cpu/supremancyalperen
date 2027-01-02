using System;
using System.Collections.Generic;
using System.Linq;
using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    public class BotTests
    {
        const int Side = 10, Countries = 9;
        internal static readonly bool[] Playable = { true, true, true, true, false, false, false, false, false };

        // 10x10 kare harita: köşelerde dört oyuncu ülke, aralarında tarafsızlar
        internal static World New(int seed, int hidden = 0)
        {
            var random = new System.Random(seed);
            var owners = new int[Side * Side];
            var kinds = new Resource[owners.Length];
            for (int i = 0; i < owners.Length; i++)
            {
                int x = i % Side, y = i / Side;
                bool left = x < 3, right = x > 6, low = y < 3, high = y > 6;
                owners[i] = left && low ? 0 : right && low ? 1 : left && high ? 2 : right && high ? 3 : left ? 4 : right ? 5 : low ? 6 : high ? 7 : 8;
                kinds[i] = (Resource)(1 + (x + y) % 3);
            }
            var specs = Balance.Distribute(owners, kinds, Playable);
            for (int i = 0; i < specs.Length; i++)
            {
                int x = i % Side, y = i / Side;
                var near = new List<int>();
                if (x > 0) near.Add(i - 1);
                if (x < Side - 1) near.Add(i + 1);
                if (y > 0) near.Add(i - Side);
                if (y < Side - 1) near.Add(i + Side);
                specs[i].x = x * 250 + random.Next(60);
                specs[i].y = y * 250 + random.Next(60);
                specs[i].neighbors = near.ToArray();
                specs[i].capital = (x == 1 || x == 8) && (y == 1 || y == 8);
                (specs[i].infantry, specs[i].tanks) = Balance.StartingArmy(Playable[owners[i]], specs[i].capital);
                if (owners[i] == 0) specs[i].tanks += hidden;
            }
            return new World(Countries, specs);
        }

        /// <summary>When a computer first declares war on the person in country 0, in days; 99 for never.</summary>
        static double FirstWar(int seed, bool among, int hidden, double days, bool begins = false)
        {
            var w = New(seed, hidden);
            Func<int, bool> human = c => c == 0;
            var bots = among ? Bots.Among(w, Playable, human, Difficulty.Normal, seed) : new Bots(w, Playable, human, Difficulty.Normal, seed);
            double first = 99;
            w.RelationChanged += (a, b, next) => { if (next == Relation.War && (a == 0 || b == 0)) first = Math.Min(first, w.Time / World.Day); };
            if (begins)
            {
                w.DeclareWar(0, 1);
                first = 99;
            }
            bots.Advance(days * World.Day);
            return first;
        }

        static double[] FirstWars(bool among, int hidden, double days, bool begins = false) => Enumerable.Range(1, 12).AsParallel().Select(s => FirstWar(s, among, hidden, days, begins)).ToArray();

        [Test]
        public void PeopleAreLeftAloneAtFirst([Values] bool among)
        {
            var wars = FirstWars(among, 0, 8);
            Assert.GreaterOrEqual(wars.Min(), 5);
            Assert.Less(wars.Min(), 8, "Koruma bitince kimse saldırmıyor");
        }

        [Test]
        public void WhoBeginsAWarIsNotSpared() => Assert.Less(FirstWars(false, 0, 5, true).Min(), 5);

        [Test]
        public void ALargeArmyKeepsOthersAway() => Assert.Less(FirstWars(false, 20, 8).Count(d => d < 99), FirstWars(false, 0, 8).Count(d => d < 99));

        static string State(World w, int without = -1)
        {
            var text = "";
            foreach (var a in w.Armies) if (a.Owner != without) text += $"{a.Id}:{a.Owner}:{a.From}>{a.To}:{a.Size}:{w.HealthOf(a):F3} ";
            for (int p = 0; p < w.ProvinceCount; p++) text += w.OwnerOf(p);
            return text;
        }

        static Bots All(World w, Difficulty d, int seed) => new Bots(w, Playable, _ => false, d, seed);

        [Test]
        public void NobodyStormsWithACrowd([Values(1, 3, 4, 5)] int seed) // 2. haritada büyük saldırı olmuyor
        {
            // 0. ülkenin her eyaletinde 40 fazladan tank var: hepsini bir şehre yığabilirdi.
            var w = New(seed, 40);
            int most = 0;
            w.BattleStarted += b =>
            {
                if (b.Province >= 0) most = Math.Max(most, b.Armies.Where(a => a.Owner == 0 && w.IsAttacking(a)).Sum(a => a.Size));
            };
            All(w, Difficulty.Normal, seed).Advance(5 * World.Day);
            Assert.That(most, Is.InRange(8, 40));
        }

        [Test]
        public void SameSeedSameMatchWhateverTheStep([Range(1, 6)] int seed)
        {
            World a = New(seed), b = New(seed);
            Bots x = All(a, (Difficulty)(seed % 3), seed), y = All(b, (Difficulty)(seed % 3), seed);
            for (int i = 0; i < 6; i++)
            {
                x.Advance(World.Day);
                for (int k = 0; k < 96; k++) y.Advance(World.Day / 96);
                Assert.AreEqual(State(a), State(b));
            }
        }

        [Test]
        public void NobodyAttacksOnTheFirstDayAndNeutralsNever([Range(1, 6)] int seed)
        {
            var w = New(seed);
            var bots = All(w, (Difficulty)(seed % 3), seed);
            int wars = 0;
            w.RelationChanged += (by, on, next) =>
            {
                // Dirilen ülke savaş ilan etmez, onu ezenle zaten savaştadır.
                if (next != Relation.War || w.WasReborn(by)) return;
                wars++;
                Assert.GreaterOrEqual(w.Time, Balance.QuietStart);
                Assert.IsTrue(Playable[by], "tarafsız ülke savaş ilan etti");
            };
            w.ProvinceCaptured += (p, from, to) => Assert.IsTrue(Playable[to] || w.CoreOf(p) == to, "tarafsız ülke toprak aldı");
            bots.Advance(8 * World.Day);
            Assert.Greater(wars, 3);
        }

        [Test]
        public void BotsConquerAndKeepAtMostTwoWarsOfTheirOwn([Values] Difficulty difficulty)
        {
            var w = New(5);
            var bots = All(w, difficulty, 5);
            var started = new HashSet<(int, int)>();
            w.RelationChanged += (by, on, next) =>
            {
                started.Remove((by, on));
                started.Remove((on, by));
                if (next != Relation.War) return;
                started.Add((by, on));
                int own = 0;
                foreach (var (a, b) in started) if (a == by && !w.HasFallen(b)) own++;
                Assert.LessOrEqual(own, 2);
            };
            bots.Advance(8 * World.Day);
            int most = 0;
            for (int c = 0; c < 4; c++) most = System.Math.Max(most, w.CountProvinces(c));
            Assert.Greater(most, 12);
        }

        // Ülke 0'ı insan oynuyor ve gizlice çok tankı var; onu görmeyen botlar bunu bilmemeli.
        [Test]
        public void BotsDoNotKnowHiddenArmies([Values] Difficulty difficulty)
        {
            World a = New(3), b = New(3, 9);
            new Bots(a, Playable, c => c == 0, difficulty, 3).Advance(World.Day);
            new Bots(b, Playable, c => c == 0, difficulty, 3).Advance(World.Day);
            string Orders(World w)
            {
                var text = "";
                for (int p = 0; p < w.ProvinceCount; p++)
                    if (w.OwnerOf(p) != 0) text += $"{w.ConstructionOf(p).what}{w.TrainingOf(p).what}{w.UnitsOf(p, Unit.Infantry)}{w.UnitsOf(p, Unit.Tank)} ";
                return text;
            }
            Assert.AreEqual(Orders(a), Orders(b));
        }

        [Test]
        public void BotsAnswerOffersWithinMinutes()
        {
            var w = New(1);
            var bots = new Bots(w, Playable, c => c == 0, Difficulty.Normal, 1);
            w.DeclareWar(0, 4);
            w.Propose(0, 4, Relation.Peace);
            w.Propose(0, 1, Relation.Alliance);
            bots.Advance(World.Hour / 2);
            Assert.AreEqual(0, w.Offers.Count);
            Assert.AreEqual(Relation.Peace, w.RelationOf(0, 4), "tarafsızlar barışı kabul eder");
            Assert.AreEqual(Relation.Peace, w.RelationOf(0, 1), "ortak düşman yokken ittifak olmaz");
        }
    }
}
