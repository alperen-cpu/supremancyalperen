using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    public class SaveTests
    {
        static World Map(int seed) => BotTests.New(seed);
        static Bots Brains(World w, int seed) => new Bots(w, BotTests.Playable, c => c == 0, (Difficulty)(seed % 3), seed);

        // Kaydedilip açılan maç, hiç kapatılmamış olanla son bitine kadar aynı ilerlemeli.
        [Test]
        public void ALoadedMatchGoesOnExactlyLikeTheSavedOne([Range(1, 12)] int seed)
        {
            var a = Map(seed);
            var x = Brains(a, seed);
            var level = (Difficulty)(seed % 3);
            x.Advance(World.Hour * (20 + seed * 9.37));
            for (int part = 0; part < 4; part++)
            {
                var save = Snapshot.Save(a, x, 0, level);
                Assert.IsTrue(Snapshot.Check(save, out int player, out var read));
                Assert.AreEqual((0, level), (player, read));
                var b = Map(seed);
                Assert.IsTrue(Snapshot.Fits(save, b));
                // Başka tohumla kurulan botlar bile kayıttakine dönmeli
                var y = new Bots(b, BotTests.Playable, c => c == 0, level, seed + 1000);
                Snapshot.Load(save, b, y);
                CollectionAssert.AreEqual(save, Snapshot.Save(b, y, 0, level));
                x.Advance(World.Hour * 31.3);
                y.Advance(World.Hour * 31.3);
                CollectionAssert.AreEqual(Snapshot.Save(a, x, 0, level), Snapshot.Save(b, y, 0, level));
            }
        }

        // Biten maç da kaydedilir; açılınca kaldığı yerden sürebilmeli.
        [Test]
        public void AFinishedMatchCanBeSavedAndGoOn([Range(1, 3)] int seed)
        {
            var a = Map(seed);
            var x = Brains(a, seed);
            x.Advance(Balance.MatchLength * 2);
            Assert.GreaterOrEqual(a.Winner, 0);
            var level = (Difficulty)(seed % 3);
            for (int part = 0; part < 2; part++)
            {
                var save = Snapshot.Save(a, x, 0, level);
                var b = Map(seed);
                var y = new Bots(b, BotTests.Playable, c => c == 0, level, seed + 1000);
                Snapshot.Load(save, b, y);
                Assert.AreEqual((a.Winner, a.Champion), (b.Winner, b.Champion));
                a.Resume();
                b.Resume();
                Assert.IsTrue(a.Endless);
                double before = a.Time;
                x.Advance(World.Day * 2);
                y.Advance(World.Day * 2);
                Assert.AreEqual(before + World.Day * 2, a.Time, 1e-3);
                CollectionAssert.AreEqual(Snapshot.Save(a, x, 0, level), Snapshot.Save(b, y, 0, level));
            }
        }

        [Test]
        public void DamagedOrForeignSavesAreTurnedDown()
        {
            var w = Map(1);
            var save = Snapshot.Save(w, Brains(w, 1), 0, Difficulty.Easy);
            Assert.IsFalse(Snapshot.Fits(save, Map(2)));
            Assert.IsFalse(Snapshot.Check(null, out _, out _));
            Assert.IsFalse(Snapshot.Check(new byte[10], out _, out _));
            Assert.IsFalse(Snapshot.Check(System.Array.FindAll(save, b => b != save[20]), out _, out _));
            save[save.Length / 2] ^= 1;
            Assert.IsFalse(Snapshot.Check(save, out _, out _));
        }
    }
}
