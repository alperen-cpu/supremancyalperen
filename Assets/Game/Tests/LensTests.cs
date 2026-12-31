using System;
using System.Collections.Generic;
using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>What a player of a match on the server is sent: everything the screens show, and nothing else.</summary>
    public class LensTests
    {
        static readonly int[] Viewers = { 0, 40, 41 };

        static void Same(double a, double b, string what) => Assert.AreEqual(a, b, Math.Max(1e-6, Math.Abs(a) * 1e-9), what);

        static void Compare(World real, World shown, int me)
        {
            string at = $"ülke {me}, {real.Time / World.Hour:0.0}. saat, ";
            Same(real.Time, shown.Time, at + "saat");
            Assert.AreEqual(real.Winner, shown.Winner);
            var seen = new HashSet<int>();
            foreach (var a in real.Forces)
            {
                var b = shown.ForceOf(a.Id);
                if (!real.Sees(me, a))
                {
                    // Yalnız görünen uçakların hedefi gelebilir; ekran onu da göstermez.
                    if (b != null) Assert.IsFalse(shown.Sees(me, b), at + "karanlıktaki ordu görünüyor");
                    continue;
                }
                Assert.IsNotNull(b, at + "görünen ordu gelmemiş");
                seen.Add(a.Id);
                Assert.IsTrue(shown.Sees(me, b));
                Assert.AreEqual((a.Owner, a.From, a.To, a.Target, a.Size, a.IsFleet, a.UnderWay, a.Battle != null, a.General?.Kind, a.Wins), (b.Owner, b.From, b.To, b.Target, b.Size, b.IsFleet, b.UnderWay, b.Battle != null, b.General?.Kind, b.Wins), at + "ordu");
                Same(real.HealthOf(a), shown.HealthOf(b), at + "sağlık");
                Same(real.ProgressOf(a), shown.ProgressOf(b), at + "yol");
                // Seen only because it fights somebody known: what its country has researched, such as quick boarding, stays secret.
                if (real.Knows(me, a.Owner)) Same(real.TimeLeft(a), shown.TimeLeft(b), at + "varış");
            }
            int visible = 0;
            foreach (var b in shown.Forces) if (shown.Sees(me, b)) visible++;
            Assert.AreEqual(seen.Count, visible, at + "fazladan ordu");
            for (int p = 0; p < real.ProvinceCount; p++)
            {
                bool own = real.OwnerOf(p) == me;
                Assert.AreEqual(real.OwnerOf(p), shown.OwnerOf(p));
                Assert.AreEqual(real.CoreOf(p), shown.CoreOf(p));
                Assert.AreEqual(own ? real.PlanesReady(p) : 0, shown.PlanesReady(p), at + "uçak");
                bool open = real.Knows(me, real.OwnerOf(p));
                Assert.AreEqual(open ? real.DamageOf(p) : 0, shown.DamageOf(p), at + "tesis");
                Assert.AreEqual(open ? real.BlockaderOf(p) : -1, shown.BlockaderOf(p), at + "abluka");
                Assert.AreEqual(open ? real.UnrestOf(p) : 0, shown.UnrestOf(p), at + "huzursuzluk");
                Assert.AreEqual(open ? real.RebelsOf(p) : 0, shown.RebelsOf(p), at + "isyancı");
                Assert.AreEqual(open ? real.InciterOf(p) : -1, shown.InciterOf(p), at + "ajan");
                Assert.AreEqual(own ? real.TrainingOf(p) : default, shown.TrainingOf(p), at + "üretim");
                Assert.AreEqual(own ? real.ConstructionOf(p) : default, shown.ConstructionOf(p), at + "inşaat");
                for (int b = 0; b < Balance.BuildingCount; b++) Assert.AreEqual(own ? real.LevelOf(p, (Building)b) : 0, shown.LevelOf(p, (Building)b), at + "bina");
            }
            for (int c = 0; c < real.CountryCount; c++)
            {
                Assert.AreEqual(real.HasFallen(c), shown.HasFallen(c));
                Assert.AreEqual(real.WasReborn(c), shown.WasReborn(c));
                Same(real.HoldLeft(c), shown.HoldLeft(c), at + "petrol sayımı");
                if (c != me)
                {
                    Assert.AreEqual(0, shown.ResearchOf(c).end, "başkasının araştırması");
                    if (!real.Knows(me, c)) Assert.AreEqual(0, shown.ResearchCount(c));
                }
            }
            for (int c = 0; c < real.CountryCount; c++) if (c != me) Assert.AreEqual(0, shown.StockOf(c, Resource.Money), "başkasının kasası");
            for (int r = 0; r < Balance.ResourceCount; r++)
            {
                Assert.AreEqual(real.StockOf(me, (Resource)r), shown.StockOf(me, (Resource)r), .6, at + "kaynak");
                Same(real.IncomeOf(me, (Resource)r), shown.IncomeOf(me, (Resource)r), at + "gelir");
            }
            CollectionAssert.AreEqual(real.CandidatesFor(me), shown.CandidatesFor(me));
            Assert.AreEqual(real.GeneralsOf(me).ConvertAll(g => (g.Kind, g.Rank, real.StateOf(g))), shown.GeneralsOf(me).ConvertAll(g => (g.Kind, g.Rank, shown.StateOf(g))));
            foreach (var o in shown.Offers) Assert.IsTrue(o.from == me || o.to == me, "başkasının teklifi");
        }

        [Test]
        public void EverybodySeesOnlyTheirOwnPart([Values(Scenario.Free, Scenario.Blocs, Scenario.Oil, Scenario.LastStand, Scenario.GreatWar)] Scenario scenario)
        {
            var match = Match.New(ScenarioTests.Map, _ => false, true, Difficulty.Normal, 7, scenario);
            var real = match.World;
            var witness = new Witness(real);
            var lenses = Array.ConvertAll(Viewers, v => new Lens(real, v));
            var shown = Array.ConvertAll(lenses, l => ScenarioTests.Map.Mirror(l.Look(witness), scenario));
            witness.Clear();
            int fights = 0, ends = 0, taken = 0, won = 0, dark = 0;
            long bytes = 0;
            real.ProvinceCaptured += (_, _, _) => taken++;
            shown[0].ProvinceCaptured += (_, _, _) => taken--;
            foreach (var w in shown)
            {
                w.BattleStarted += b => { fights++; Assert.Greater(b.Armies.Count, 0); };
                w.BattleEnded += (_, _) => ends++;
                w.MatchWon += _ => won++;
            }
            for (int look = 0; real.Winner < 0; look++)
            {
                for (int i = 0; i < 36 && real.Winner < 0; i++) match.Run();
                for (int i = 0; i < Viewers.Length; i++)
                {
                    // Biri arada bağlantıyı yitirir: her şey baştan gösterilir, olaylar kaçar.
                    if (i == 2 && look % 150 == 149) lenses[i] = new Lens(real, Viewers[i]);
                    var view = lenses[i].Look(witness);
                    bytes += view.Length;
                    shown[i].Follow(World.MomentOf(view));
                    shown[i].Show(view);
                    if (look % 20 == 0 || real.Winner >= 0) Compare(real, shown[i], Viewers[i]);
                }
                if (look % 20 == 0) foreach (var a in real.Armies) if (!real.Sees(0, a)) dark++;
                witness.Clear();
                if (look == 0) foreach (var w in shown) Assert.AreEqual(0, w.Chronicle.Takings.Count);
            }
            Assert.AreEqual(0, taken, "her fetih bir kez duyulur");
            Assert.Greater(fights, 5);
            Assert.Greater(ends, 5);
            Assert.AreEqual(Viewers.Length, won);
            if (scenario == Scenario.Free || scenario == Scenario.Oil) Assert.Greater(dark, 100, "karanlıkta ordu yoksa deneme bir şey göstermez");
            // Savaş bitince film için bütün hikâye gelir.
            Assert.AreEqual(real.Chronicle.Tracks.Count, shown[0].Chronicle.Tracks.Count);
            TestContext.WriteLine($"{scenario}: {bytes / Viewers.Length / (real.Time / World.Hour):0} bayt/oyun saati");
        }

        [Test]
        public void SecretsNeverLeaveTheServer()
        {
            var match = Match.New(ScenarioTests.Map, _ => false, true, Difficulty.Normal, 7);
            var real = match.World;
            for (int i = 0; i < 40000 && real.Winner < 0; i++) match.Run();
            var shown = ScenarioTests.Map.Mirror(new Lens(real, 0).Look(), Scenario.Free);
            int hidden = 0;
            foreach (var a in real.Armies)
            {
                if (real.Sees(0, a)) continue;
                bool target = false;
                foreach (var f in real.Flights) target |= f.Target == a;
                if (target) continue;
                hidden++;
                Assert.IsNull(shown.ForceOf(a.Id));
            }
            Assert.Greater(hidden, 10);
            for (int r = 0; r < Balance.ResourceCount; r++) Assert.AreEqual(0, shown.StockOf(1, (Resource)r));
            // Aynadaki bir emir hiçbir şeyi değiştirmeden denenir.
            Assert.AreNotEqual(CommandResult.Invalid, shown.Try(Command.War(0, 1)));
        }

        [Test]
        public void ADamagedViewIsNoticed()
        {
            var view = new Lens(Match.New(ScenarioTests.Map, _ => false, true, Difficulty.Normal, 7).World, 0).Look();
            Assert.Throws<System.IO.EndOfStreamException>(() => ScenarioTests.Map.Mirror(view.AsSpan(0, view.Length / 2).ToArray(), Scenario.Free));
            Assert.Throws<System.IO.InvalidDataException>(() => ScenarioTests.Map.Mirror(view, Scenario.Oil));
        }
    }
}
