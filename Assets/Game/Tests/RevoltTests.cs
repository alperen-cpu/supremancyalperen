using System.Collections.Generic;
using System.Linq;
using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>Conquered cities that rise, and countries that come back.</summary>
    public class RevoltTests
    {
        // Ülke 0: 0..size-1 (başkent 0), ülke 1: sonraki iki şehir, ülke 2: en son şehir. Hepsi bir sırada, 100 km arayla
        static World New(int size)
        {
            var specs = new ProvinceSpec[size + 3];
            for (int i = 0; i < specs.Length; i++)
            {
                var near = new List<int>();
                if (i > 0) near.Add(i - 1);
                if (i < specs.Length - 1) near.Add(i + 1);
                specs[i] = new ProvinceSpec { owner = i < size ? 0 : i < size + 2 ? 1 : 2, money = 100, specialty = Resource.Steel, specialtyAmount = 50, x = i * 100, neighbors = near.ToArray(), capital = i == 0 };
            }
            var w = new World(3, specs).Endowed();
            w.SetRelation(0, 1, Relation.War);
            return w;
        }

        /// <summary>Country 0 takes both cities of country 1, which is out then.</summary>
        static void Conquer(World w, int size)
        {
            Assert.AreEqual(CommandResult.Ok, w.Capture(size, 0));
            Assert.AreEqual(CommandResult.Ok, w.Capture(size + 1, 0));
            w.Advance(1);
            Assert.IsTrue(w.HasFallen(1));
        }

        static void Until(World w, System.Func<bool> done, double hours)
        {
            for (double h = 0; h < hours && !done(); h++) w.Advance(World.Hour);
            Assert.IsTrue(done(), "beklenen olmadı");
        }

        /// <summary>Troops appear in the city at once; on foot they would need days.</summary>
        static void Garrison(World w, int province, int count) =>
            typeof(World).GetMethod("Reinforce", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(w, new object[] { province, Unit.Infantry, count });

        [Test]
        public void SmallCountriesAreLeftInPeace()
        {
            var w = New(Balance.CalmSize - 2);
            Conquer(w, Balance.CalmSize - 2);
            Assert.AreEqual(0, w.PressureOf(Balance.CalmSize - 2));
            w.Advance(8 * World.Day);
            for (int p = 0; p < w.ProvinceCount; p++) Assert.AreEqual(0, w.UnrestOf(p));
            Assert.IsTrue(w.IsSettled(Balance.CalmSize - 2));
        }

        [Test]
        public void AnEmptyCityRisesAndTheCountryIsBack()
        {
            var w = New(33);
            Conquer(w, 33);
            var told = new List<string>();
            w.RevoltStarted += p => told.Add("isyan");
            w.RevoltEnded += (p, won) => told.Add(won ? "koptu" : "bastırıldı");
            w.ProvinceCaptured += (p, from, to) => told.Add($"{from}>{to}");
            w.CountryRose += (c, p) => { told.Add("dirildi " + c); Assert.AreEqual(1, w.OwnerOf(p)); };
            Assert.AreEqual(0, w.PressureOf(5), "kendi halkı ayaklanmaz");
            Assert.Greater(w.PressureOf(33), 0);
            w.Advance(World.Hour);
            double left = w.RevoltLeft(33);
            Assert.Less(left, 48 * World.Hour);
            w.Advance(left - 60);
            Assert.IsFalse(w.InRevolt(33) || w.InRevolt(34));
            w.Advance(120);
            Assert.IsTrue(w.InRevolt(33) || w.InRevolt(34), "söylenen saatte ayaklanır");
            int city = w.InRevolt(33) ? 33 : 34;
            Assert.AreEqual(Balance.Rebels(35), w.RebelsOf(city));
            Assert.AreEqual(Balance.RevoltHours * World.Hour, w.TakeoverLeft(city), 3700);
            w.Advance(w.TakeoverLeft(city) + 60);
            Assert.AreEqual(1, w.OwnerOf(city));
            Assert.AreEqual(1, w.CoreOf(city));
            Assert.IsFalse(w.HasFallen(1));
            Assert.IsTrue(w.WasReborn(1));
            Assert.IsTrue(w.AtWar(0, 1));
            Assert.AreEqual(Relation.Peace, w.RelationOf(1, 2));
            Assert.GreaterOrEqual(w.Armies.Where(a => a.Owner == 1).Sum(a => a.Size), Balance.RebornTroops);
            Assert.IsTrue(w.Rejoices(city));
            CollectionAssert.IsSubsetOf(new[] { "isyan", "koptu", "0>1", "dirildi 1" }, told);
            Assert.Less(told.IndexOf("koptu"), told.IndexOf("0>1"));
        }

        [Test]
        public void TwoUnitsKeepACityCalmUntilItIsSettled()
        {
            var w = New(33);
            Conquer(w, 33);
            w.Advance(10 * World.Hour);
            Assert.Greater(w.UnrestOf(33), 0);
            Garrison(w, 33, Balance.CalmGarrison);
            Garrison(w, 34, Balance.CalmGarrison);
            w.RevoltStarted += _ => Assert.Fail("bakılan şehir ayaklanmaz");
            w.Advance(3 * World.Day);
            // Askerden önce biriken öfke yatışır.
            Until(w, () => w.UnrestOf(33) == 0 && w.UnrestOf(34) == 0, 72);
            Assert.AreEqual(-1, w.RevoltLeft(33));
            Until(w, () => w.IsSettled(33) && w.IsSettled(34), 96);
            // Yerleşen şehir askersiz de sakin kalır.
            foreach (var a in w.Armies.ToArray()) if (a.From >= 33) w.Move(0, a, 0, null, out _);
            w.Advance(4 * World.Day);
            Assert.AreEqual(0, w.UnrestOf(33));
        }

        [Test]
        public void TroopsPutARevoltDown()
        {
            var w = New(33);
            w.Capture(33, 0);
            Until(w, () => w.InRevolt(33), 80);
            int city = 33;
            Garrison(w, city, 8);
            bool? won = null;
            w.RevoltEnded += (p, r) => { if (p == city) won = r; };
            int before = w.RebelsOf(city);
            w.Advance(World.Hour);
            Assert.Less(w.RebelsOf(city), before);
            var guards = w.Armies.First(a => !a.OnRoad && a.From == city);
            Assert.Less(w.HealthOf(guards), 1);
            double hurt = w.HealthOf(guards);
            w.Advance(World.Hour * .5);
            Assert.AreEqual(hurt, w.HealthOf(guards), 1e-9, "çatışırken kimse iyileşmez");
            Until(w, () => won.HasValue, 12);
            Assert.IsFalse(won.Value);
            Assert.AreEqual(0, w.OwnerOf(city));
            Assert.Less(w.UnrestOf(city), Balance.Restless);
            hurt = w.HealthOf(guards);
            w.Advance(World.Hour);
            Assert.Greater(w.HealthOf(guards), hurt);
        }

        [Test]
        public void ALoneGuardLosesAgainstTheRebels()
        {
            var w = New(33);
            Conquer(w, 33);
            Until(w, () => w.InRevolt(33) || w.InRevolt(34), 60);
            int city = w.InRevolt(33) ? 33 : 34;
            Garrison(w, city, 1);
            Until(w, () => w.OwnerOf(city) == 1, 8);
            Assert.IsFalse(w.Armies.Any(a => a.Owner == 0 && a.From == city));
        }

        [Test]
        public void ACityReturnsToACountryThatStillLives()
        {
            var w = New(33);
            w.Capture(33, 0);
            w.SetRelation(0, 1, Relation.Peace);
            w.CountryRose += (_, _) => Assert.Fail("ülke hiç gitmemişti");
            Until(w, () => w.OwnerOf(33) == 1, 80);
            Assert.AreEqual(Relation.Peace, w.RelationOf(0, 1), "barış bozulmaz");
            Assert.IsFalse(w.WasReborn(1));
        }

        [Test]
        public void ACountryComesBackOnlyOnce()
        {
            var w = New(33);
            Conquer(w, 33);
            Until(w, () => w.WasReborn(1), 80);
            for (int p = 33; p <= 34; p++) if (w.OwnerOf(p) == 1) w.Capture(p, 0);
            w.Advance(1);
            Assert.IsTrue(w.HasFallen(1));
            Assert.AreEqual(0, w.PressureOf(33));
            w.Advance(6 * World.Day);
            Assert.IsTrue(w.HasFallen(1));
        }

        [Test]
        public void AlliesDoNotRise()
        {
            var w = New(33);
            w.Capture(33, 0);
            w.SetRelation(0, 1, Relation.Peace);
            w.SetRelation(0, 1, Relation.Alliance);
            w.Advance(4 * World.Day);
            Assert.AreEqual(0, w.OwnerOf(33));
            Assert.AreEqual(0, w.UnrestOf(33));
        }

        [Test]
        public void NotMoreThanTwoCitiesRiseAtOnce()
        {
            var specs = new ProvinceSpec[39];
            for (int i = 0; i < specs.Length; i++) specs[i] = new ProvinceSpec { owner = i < 30 ? 0 : i - 29, money = 100, x = i * 100, neighbors = new[] { (i + 1) % 39, (i + 38) % 39 }, capital = i == 0 };
            var w = new World(10, specs).Endowed();
            for (int c = 1; c < 10; c++)
            {
                w.SetRelation(0, c, Relation.War);
                w.Capture(29 + c, 0);
            }
            int most = 0;
            for (int h = 0; h < 60; h++)
            {
                w.Advance(World.Hour);
                most = System.Math.Max(most, Enumerable.Range(0, 39).Count(w.InRevolt));
            }
            Assert.AreEqual(Balance.MostRevolts, most);
        }

        [Test]
        public void ARevoltGoesOnAfterLoading()
        {
            var w = New(33);
            Conquer(w, 33);
            var playable = new[] { true, true, true };
            var bots = new Bots(w, playable, _ => true, Difficulty.Normal, 1);
            Until(w, () => w.InRevolt(33) || w.InRevolt(34), 60);
            var file = Snapshot.Save(w, bots, 0, Difficulty.Normal);
            var copy = New(33);
            var again = new Bots(copy, playable, _ => true, Difficulty.Normal, 1);
            Snapshot.Load(file, copy, again);
            for (int h = 0; h < 40; h++)
            {
                w.Advance(World.Hour);
                copy.Advance(World.Hour);
            }
            for (int p = 0; p < w.ProvinceCount; p++) Assert.AreEqual((w.OwnerOf(p), w.UnrestOf(p), w.RebelsOf(p), w.InRevolt(p)), (copy.OwnerOf(p), copy.UnrestOf(p), copy.RebelsOf(p), copy.InRevolt(p)));
            Assert.IsTrue(copy.WasReborn(1));
        }

        // ---- Kışkırtma ----

        /// <summary>Country 0 has 33 cities and those of country 1; country 2 is at war with it.</summary>
        static World Occupied()
        {
            var w = New(33);
            Conquer(w, 33);
            w.SetRelation(0, 2, Relation.War);
            for (int p = 33; p < 35; p++) Clear(w, p);
            return w;
        }

        static void Clear(World w, int province)
        {
            var destroy = typeof(World).GetMethod("Destroy", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            foreach (var a in w.Armies.Where(a => !a.OnRoad && a.From == province).ToList()) destroy.Invoke(w, new object[] { a });
        }

        [Test]
        public void AnAgentMakesACityRiseEarlier()
        {
            World quiet = Occupied(), stirred = Occupied();
            double money = stirred.StockOf(2, Resource.Money), left = stirred.RevoltLeft(33, true), after = stirred.UnrestAfter(33, true);
            Assert.AreEqual(quiet.RevoltLeft(33), stirred.RevoltLeft(33));
            Assert.Less(left, stirred.RevoltLeft(33));
            Assert.AreEqual(CommandResult.Ok, stirred.Try(Command.Incite(2, 33)));
            Assert.AreEqual(-1, stirred.InciterOf(33));
            Assert.AreEqual(CommandResult.Ok, stirred.Do(Command.Incite(2, 33)));
            Assert.AreEqual(money - Balance.Agent.Of(Resource.Money), stirred.StockOf(2, Resource.Money), 1e-6);
            Assert.AreEqual((2, 33), (stirred.InciterOf(33), stirred.AgentOf(2)));
            Assert.AreEqual(left, stirred.RevoltLeft(33), 1);
            double before = quiet.UnrestOf(33);
            foreach (var w in new[] { quiet, stirred }) w.Advance(Balance.InciteHours * World.Hour);
            Assert.AreEqual(quiet.UnrestOf(33) + Balance.Incitement, stirred.UnrestOf(33), 1e-6);
            Assert.AreEqual(after, stirred.UnrestOf(33), 1e-6);
            Assert.Greater(quiet.UnrestOf(33), before);
            Assert.AreEqual((-1, -1), (stirred.InciterOf(33), stirred.AgentOf(2)));
            stirred.Advance(left - Balance.InciteHours * World.Hour - 60);
            Assert.IsFalse(stirred.InRevolt(33));
            stirred.Advance(120);
            Assert.IsTrue(stirred.InRevolt(33));
        }

        [Test]
        public void OnlySomeCitiesCanBeStirredUp()
        {
            var w = Occupied();
            Assert.AreEqual(CommandResult.Invalid, w.Do(Command.Incite(2, 5)), "öz şehir");
            Assert.AreEqual(CommandResult.Invalid, w.Do(Command.Incite(2, 999)));
            Assert.AreEqual(CommandResult.AtPeace, w.Do(Command.Incite(0, 33)), "kendi şehri");
            Garrison(w, 33, 2);
            Assert.AreEqual(CommandResult.Guarded, w.Do(Command.Incite(2, 33)));
            Assert.AreEqual(CommandResult.Ok, w.Do(Command.Incite(2, 34)));
            Assert.AreEqual(CommandResult.AlreadySo, w.Do(Command.Incite(2, 34)));
            Clear(w, 33);
            Assert.AreEqual(CommandResult.Busy, w.Do(Command.Incite(2, 33)), "tek ajan");
            Garrison(w, 34, 2);
            w.Advance(World.Hour);
            Clear(w, 34);
            Assert.AreEqual(CommandResult.Resting, w.Do(Command.Incite(2, 34)));
            w.SetRelation(0, 2, Relation.Peace);
            Assert.AreEqual(CommandResult.AtPeace, w.Do(Command.Incite(2, 33)));
        }

        [Test]
        public void SmallCountriesAndThePoorAreOutOfIt()
        {
            int size = Balance.CalmSize - 2;
            var w = New(size);
            Conquer(w, size);
            w.SetRelation(0, 2, Relation.War);
            Clear(w, size);
            Assert.AreEqual(CommandResult.Invalid, w.Do(Command.Incite(2, size)));
            w = Occupied();
            while (w.CanAfford(2, Balance.Agent)) typeof(World).GetMethod("Pay", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(w, new object[] { 2, Balance.Agent });
            Assert.AreEqual(CommandResult.TooExpensive, w.Do(Command.Incite(2, 33)));
        }

        [Test]
        public void OneGuardHalvesItAndTwoDriveTheAgentOut()
        {
            World quiet = Occupied(), w = Occupied();
            foreach (var x in new[] { quiet, w }) Garrison(x, 33, 1);
            int caught = -1;
            w.AgentCaught += (p, by) => caught = by;
            w.Do(Command.Incite(2, 33));
            foreach (var x in new[] { quiet, w }) x.Advance(3 * World.Hour);
            Assert.AreEqual(quiet.UnrestOf(33) + Balance.Incitement / 4, w.UnrestOf(33), 1e-6);
            Garrison(w, 33, 1);
            double before = w.UnrestOf(33);
            w.Advance(World.Hour);
            Assert.AreEqual((2, -1), (caught, w.InciterOf(33)));
            Assert.Less(w.UnrestOf(33), before);
        }

        [Test]
        public void PeaceAndANewOwnerSendTheAgentHome()
        {
            var w = Occupied();
            w.Do(Command.Incite(2, 33));
            w.AgentCaught += (_, _) => Assert.Fail("kimse yakalamadı");
            w.SetRelation(0, 2, Relation.Peace);
            w.Advance(World.Hour);
            Assert.AreEqual(-1, w.InciterOf(33));
            w = Occupied();
            w.Do(Command.Incite(2, 33));
            Assert.AreEqual(CommandResult.Ok, w.Capture(33, 2));
            Assert.AreEqual((-1, -1), (w.InciterOf(33), w.AgentOf(2)));
        }

        [Test]
        public void AnAgentIsSaved()
        {
            var w = Occupied();
            w.Advance(World.Hour / 3);
            w.Do(Command.Incite(2, 33));
            w.Advance(2 * World.Hour);
            using var stream = new System.IO.MemoryStream();
            w.Sync(new Archive(new System.IO.BinaryWriter(stream), Snapshot.Version));
            stream.Position = 0;
            var copy = New(33);
            copy.Sync(new Archive(new System.IO.BinaryReader(stream), Snapshot.Version));
            foreach (var x in new[] { w, copy }) Assert.AreEqual((2, w.InciteLeft(33), w.RevoltLeft(33)), (x.InciterOf(33), x.InciteLeft(33), x.RevoltLeft(33)));
            foreach (var x in new[] { w, copy }) x.Advance(30 * World.Hour);
            for (int p = 0; p < w.ProvinceCount; p++) Assert.AreEqual((w.OwnerOf(p), w.UnrestOf(p), w.RebelsOf(p)), (copy.OwnerOf(p), copy.UnrestOf(p), copy.RebelsOf(p)));
        }
    }
}
