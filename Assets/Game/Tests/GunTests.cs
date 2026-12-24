using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    public class GunTests
    {
        // Ülke 0: 0,2  ülke 1: 1,3. 0-1 arası 200 km, 3 menzil dışında
        static World New(int infantry = 0)
        {
            var specs = new ProvinceSpec[4];
            for (int i = 0; i < 4; i++) specs[i] = new ProvinceSpec { owner = i % 2, money = 5000, specialty = i < 2 ? Resource.Steel : Resource.Manpower, specialtyAmount = 5000, x = new[] { 0, 200, -100, 900 }[i], neighbors = i == 0 ? new[] { 1, 2 } : i == 1 ? new[] { 0, 3 } : new[] { i - 2 } };
            specs[1].infantry = infantry;
            specs[3].infantry = 1;
            return new World(2, specs);
        }

        static void Train(World w, int province, Unit u, int count)
        {
            var b = Balance.TrainedIn(u);
            if (w.LevelOf(province, b) == 0)
            {
                Assert.AreEqual(CommandResult.Ok, w.Build(w.OwnerOf(province), province, b));
                w.Advance(World.Hour * 12);
            }
            for (int i = 0; i < count; i++)
            {
                Assert.AreEqual(CommandResult.Ok, w.Train(w.OwnerOf(province), province, u));
                w.Advance(World.Hour * 8);
            }
        }

        static Army At(World w, int province) { foreach (var a in w.Armies) if (!a.OnRoad && a.From == province) return a; return null; }

        [Test]
        public void StandingGunsHitTheNearestEnemyEveryHourWithoutAnswer()
        {
            var w = New(5);
            Train(w, 0, Unit.Artillery, 2);
            Assert.IsNull(w.ShellTarget(At(w, 0)));
            w.DeclareWar(0, 1);
            var foe = At(w, 1);
            Assert.AreSame(foe, w.ShellTarget(At(w, 0)));
            int shots = 0;
            w.Shelled += (guns, target) => shots++;
            w.Advance(World.Hour);
            Assert.AreEqual(1, shots);
            Assert.AreEqual(1 - 2 * Balance.Shell(Unit.Infantry) / 100, w.HealthOf(foe), 1e-9);
            Assert.AreEqual(1, w.HealthOf(At(w, 0)));
        }

        [Test]
        public void GunsAreSilentOnTheRoadOutOfRangeAndInBattle()
        {
            var w = New();
            Train(w, 0, Unit.Artillery, 1);
            w.DeclareWar(0, 1);
            Assert.IsNull(w.ShellTarget(At(w, 0)), "Menzil dışı");
            w = New(5);
            Train(w, 0, Unit.Artillery, 1);
            w.DeclareWar(0, 1);
            var guns = At(w, 0);
            w.Move(0, guns, 2, null, out _);
            Assert.IsNull(w.ShellTarget(guns), "Yolda");
            w = New(5);
            Train(w, 0, Unit.Artillery, 3);
            w.DeclareWar(0, 1);
            guns = At(w, 0);
            w.Move(1, At(w, 1), 0, null, out _);
            while (guns.Alive && guns.Battle == null) w.Advance(60);
            Assert.IsNull(w.ShellTarget(guns), "Savaşta");
            w.Advance(World.Day);
            Assert.IsFalse(guns.Alive);
            Assert.AreEqual(1, w.OwnerOf(0));
        }

        [Test]
        public void ShellingCanDestroyAnArmy()
        {
            var w = New(1);
            Train(w, 0, Unit.Artillery, 2);
            w.DeclareWar(0, 1);
            var foe = At(w, 1);
            int lost = 0;
            w.ArmyDestroyed += a => { if (a == foe) lost++; };
            w.Advance(3 * World.Hour);
            Assert.AreEqual(1, lost);
            Assert.IsFalse(foe.Alive);
            Assert.AreEqual(1, w.OwnerOf(1), "Topçu eyalet alamaz");
        }

        [Test]
        public void AirDefenceShootsBeforeTheBombsFall()
        {
            foreach (int flak in new[] { 0, 1, 5 })
            {
                var w = New(5);
                Train(w, 0, Unit.Plane, 2);
                if (flak > 0) Train(w, 1, Unit.AirDefence, flak);
                w.DeclareWar(0, 1);
                var foe = At(w, 1);
                Assert.AreEqual(flak, w.AirDefenceOver(foe, 0));
                int lost = -1;
                w.AirStruck += (f, target, down) => lost = down;
                Assert.AreEqual(CommandResult.Ok, w.Strike(0, 0, foe, 2));
                w.Advance(World.Hour);
                // İki uçağın canı 50: bir savunma 12, beşi 60 hasar verir.
                Assert.AreEqual(flak == 5 ? 2 : 0, lost);
                if (flak == 5) Assert.AreEqual(1, w.HealthOf(foe)); else Assert.Less(w.HealthOf(foe), 1);
            }
        }

        [Test]
        public void GunsAndDefenceSurviveASave()
        {
            var w = New(5);
            Train(w, 0, Unit.Artillery, 2);
            Train(w, 0, Unit.AirDefence, 1);
            w.DeclareWar(0, 1);
            w.Advance(1.5 * World.Hour);
            var none = new[] { false, false };
            var save = Snapshot.Save(w, new Bots(w, none, _ => false, Difficulty.Normal, 1), 0, Difficulty.Normal);
            var next = New(5);
            Snapshot.Load(save, next, new Bots(next, none, _ => false, Difficulty.Normal, 1));
            Assert.AreEqual(2, At(next, 0).CountOf(Unit.Artillery));
            Assert.AreEqual(1, At(next, 0).CountOf(Unit.AirDefence));
            w.Advance(5 * World.Hour);
            next.Advance(5 * World.Hour);
            Assert.AreEqual(w.HealthOf(At(w, 1)), w.HealthOf(At(next, 1)));
        }
    }
}
