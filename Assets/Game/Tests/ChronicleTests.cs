using System.Linq;
using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    public class ChronicleTests
    {
        static World Play(int seed, double seconds)
        {
            var w = BotTests.New(seed);
            new Bots(w, BotTests.Playable, _ => false, (Difficulty)(seed % 3), seed).Advance(seconds);
            return w;
        }

        [Test]
        public void ItLeadsFromTheFirstOwnersToTheLast([Range(1, 6)] int seed)
        {
            var w = Play(seed, Balance.MatchLength * 2);
            Assert.GreaterOrEqual(w.Winner, 0);
            var owners = Enumerable.Range(0, w.ProvinceCount).Select(w.FirstOwnerOf).ToArray();
            double last = 0;
            foreach (var t in w.Chronicle.Takings)
            {
                Assert.GreaterOrEqual(t.Time, last);
                Assert.AreEqual(t.From, owners[t.Province]);
                owners[t.Province] = t.To;
                last = t.Time;
            }
            for (int p = 0; p < owners.Length; p++) Assert.AreEqual(w.OwnerOf(p), owners[p]);
            foreach (var c in w.Chronicle.Clashes)
            {
                Assert.GreaterOrEqual(c.Parties.Count, 2);
                Assert.IsTrue(c.Parties.Any(p => p.Side == 1));
                foreach (var p in c.Parties) Assert.LessOrEqual(p.Left, p.Brought);
            }
        }

        // Kazanıldıktan sonra sürdürülen maç filme yazılmaz.
        [Test]
        public void ItEndsWithTheVictory()
        {
            var w = BotTests.New(3);
            var bots = new Bots(w, BotTests.Playable, _ => false, Difficulty.Normal, 3);
            bots.Advance(Balance.MatchLength * 2);
            int takings = w.Chronicle.Takings.Count, tracks = w.Chronicle.Tracks.Count, clashes = w.Chronicle.Clashes.Count;
            w.Resume();
            bots.Advance(World.Day * 3);
            Assert.AreEqual((takings, tracks, clashes), (w.Chronicle.Takings.Count, w.Chronicle.Tracks.Count, w.Chronicle.Clashes.Count));
        }

        [Test]
        public void TheFilmRunsThroughTheWholeMatch([Range(1, 6)] int seed)
        {
            var w = Play(seed, Balance.MatchLength * 2);
            if (!Film.Possible(w)) return;
            for (int player = 0; player < w.CountryCount; player++)
            {
                if (!BotTests.Playable[player]) continue;
                var film = new Film(w, player, c => BotTests.Playable[c]);
                Assert.LessOrEqual(film.Scenes.Count, 4);
                double last = -1;
                int shown = 0;
                Scene now = null;
                for (double t = 0; t <= film.Length; t += .05)
                {
                    double s = film.WarAt(t, out var scene, out double inside);
                    Assert.GreaterOrEqual(s, last - 1e-9);
                    Assert.LessOrEqual(inside, Film.SceneLength);
                    if (scene != null && scene != now) shown++;
                    now = scene;
                    last = s;
                }
                Assert.AreEqual(film.Scenes.Count, shown);
                Assert.AreEqual(film.WarLength, last, 1e-9);
                var owners = film.OwnersAt(film.WarLength);
                for (int p = 0; p < owners.Length; p++) Assert.AreEqual(w.OwnerOf(p), owners[p]);
                foreach (var s in film.Scenes)
                {
                    Assert.AreNotEqual(player, s.Foe);
                    Assert.Greater(s.Mine.Sum(), 0);
                    Assert.Greater(s.Theirs.Sum(), 0);
                    if (s.Ending == Ending.Conquered) Assert.IsTrue(film.Takes.Any(k => k.Staged && k.Province == s.Province && k.To == player));
                }
            }
        }

        // Eski kayıt açılır ama filmi olmaz: geçmişi yazılmamıştır.
        [Test]
        public void TheChronicleIsSaved()
        {
            var w = BotTests.New(5);
            var bots = new Bots(w, BotTests.Playable, _ => false, Difficulty.Normal, 5);
            bots.Advance(World.Day * 4);
            var copy = BotTests.New(5);
            Snapshot.Load(Snapshot.Save(w, bots, 0, Difficulty.Normal), copy, new Bots(copy, BotTests.Playable, _ => false, Difficulty.Normal, 9));
            Assert.IsTrue(copy.Chronicle.Complete);
            CollectionAssert.AreEqual(w.Chronicle.Takings, copy.Chronicle.Takings);
            CollectionAssert.AreEqual(w.Chronicle.Tracks, copy.Chronicle.Tracks);
            Assert.AreEqual(w.Chronicle.Clashes.Count, copy.Chronicle.Clashes.Count);
        }
    }
}
