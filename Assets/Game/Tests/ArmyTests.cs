using System.Linq;
using Game.Rules;
using NUnit.Framework;

namespace Game.Tests
{
    public class ArmyTests
    {
        // 0 -300km- 1 -300km- 2 -300km- 3, bir sırada. Ülke 0: 0,1  ülke 1: 2  ülke 2: 3
        static World New(int infantry = 0, int tanks = 0, int enemies = 0, int enemyTanks = 0, int others = 0)
        {
            var specs = new ProvinceSpec[4];
            for (int i = 0; i < 4; i++)
                specs[i] = new ProvinceSpec
                {
                    owner = i < 2 ? 0 : i - 1,
                    x = i * 300,
                    neighbors = i == 0 ? new[] { 1 } : i == 3 ? new[] { 2 } : new[] { i - 1, i + 1 }
                };
            specs[1].infantry = infantry;
            specs[1].tanks = tanks;
            specs[2].infantry = enemies;
            specs[2].tanks = enemyTanks;
            specs[3].infantry = others;
            return new World(3, specs);
        }

        static Army At(World w, int province) { foreach (var a in w.Armies) if (!a.OnRoad && a.From == province) return a; return null; }
        static CommandResult Go(World w, Army a, int target) => w.Move(a.Owner, a, target, null, out _);

        static (double hours, int infantry, int tanks, int owner) Storm(World w)
        {
            w.SetRelation(0, 1, Relation.War);
            Battle end = null;
            double at = 0;
            w.BattleEnded += (b, _) => { end = b; at = w.Time; };
            Assert.AreEqual(CommandResult.Ok, Go(w, At(w, 1), 2));
            w.Advance(World.Day * 2);
            Assert.IsNotNull(end);
            var left = At(w, 2);
            return ((at - end.Started) / World.Hour, left?.CountOf(Unit.Infantry) ?? 0, left?.CountOf(Unit.Tank) ?? 0, w.OwnerOf(2));
        }

        [Test]
        public void UnitsBeyondTheCrowdFightAtAQuarter()
        {
            Assert.AreEqual(1, Balance.Massed(20));
            Assert.AreEqual(35, Balance.Massed(80) * 80, 1e-9);
            // 80 piyadenin ilk turu 35 piyadelik vurur.
            var w = New(80, 0, 30);
            w.SetRelation(0, 1, Relation.War);
            Go(w, At(w, 1), 2);
            while (w.Battles.Count == 0) w.Advance(World.Hour / 4);
            w.Advance(World.Hour * 1.1);
            double lost = 30 * Balance.HitPoints(Unit.Infantry) - Hp(w.Armies.First(a => a.Owner == 1));
            Assert.AreEqual(0, lost % (35 * Balance.Fire(Unit.Infantry, Unit.Infantry, true)), 1e-6);
            Assert.Greater(lost, 0);
        }

        [Test]
        public void ACrowdIsHitHarder()
        {
            Assert.AreEqual(1, Balance.Pressed(30));
            Assert.AreEqual(2, Balance.Pressed(60));
            // Aynı 10 savunan, 60 kişilik orduya 30 kişiliktekinin iki katı hasar verir.
            double Loss(int size)
            {
                var w = New(size, 0, 10);
                w.SetRelation(0, 1, Relation.War);
                Go(w, At(w, 1), 2);
                while (w.Battles.Count == 0) w.Advance(World.Hour / 4);
                w.Advance(World.Hour * 1.1);
                return size * Balance.HitPoints(Unit.Infantry) - Hp(w.Armies.First(a => a.Owner == 0 && a.Battle != null));
            }
            Assert.Greater(Loss(30), 0);
            Assert.AreEqual(2, Loss(60) / Loss(30), 1e-6);
        }

        static double Hp(Army a) { double sum = 0; foreach (double h in a.hp) sum += h; return sum; }

        [Test]
        public void EqualInfantryFavoursTheDefender() => Assert.AreEqual((7d, 3, 0, 1), Storm(New(5, 0, 5)));

        [Test]
        public void DoubleInfantryWinsInFourHours() => Assert.AreEqual((4d, 8, 0, 0), Storm(New(10, 0, 5)));

        [Test]
        public void TanksBeatInfantry() => Assert.AreEqual((3d, 0, 5, 0), Storm(New(0, 5, 5)));

        [Test]
        public void FortCostsTheAttackerMore()
        {
            var w = New(10, 0, 5).Endowed();
            for (int i = 0; i < 3; i++) { Assert.AreEqual(CommandResult.Ok, w.Build(1, 2, Building.Fort)); w.Advance(World.Day); }
            Assert.AreEqual((9d, 5, 0, 0), Storm(w));
        }

        [Test]
        public void EveryoneDeadLeavesTheProvinceToItsOwner() => Assert.AreEqual((18d, 0, 0, 1), Storm(New(0, 5, 0, 5)));

        [Test]
        public void MarchTakesDistanceOverSpeed()
        {
            var w = New(2, 1);
            var a = At(w, 1);
            Assert.AreEqual(CommandResult.Ok, Go(w, a, 0));
            Assert.AreEqual(5 * World.Hour, w.TimeLeft(a), 1e-6);
            w.Advance(World.Hour * 2.5);
            Assert.AreEqual(.5, w.ProgressOf(a), 1e-9);
            w.Advance(World.Hour * 2.5 + 1);
            Assert.IsFalse(a.OnRoad);
            Assert.AreEqual(0, a.From);
        }

        [Test]
        public void EmptyEnemyLandFallsOnArrivalAndPeaceClosesTheRoad()
        {
            var w = New(1);
            Assert.AreEqual(CommandResult.AtPeace, Go(w, At(w, 1), 2));
            w.SetRelation(0, 1, Relation.War);
            w.SetRelation(0, 2, Relation.War);
            Assert.AreEqual(CommandResult.Ok, Go(w, At(w, 1), 3));
            w.Advance(World.Hour * 5 + 1);
            Assert.AreEqual(0, w.OwnerOf(2));
            Assert.AreEqual(2, w.OwnerOf(3));
            w.Advance(World.Hour * 5);
            Assert.AreEqual(0, w.OwnerOf(3));
        }

        [Test]
        public void NoWayThroughNeutralLand()
        {
            var w = New(1);
            w.SetRelation(0, 2, Relation.War);
            Assert.AreEqual(CommandResult.NoPath, Go(w, At(w, 1), 3));
            w.SetRelation(0, 1, Relation.Alliance);
            Assert.AreEqual(CommandResult.Ok, Go(w, At(w, 1), 3));
            w.Advance(World.Hour * 11);
            Assert.AreEqual(1, w.OwnerOf(2));
            Assert.AreEqual(0, w.OwnerOf(3));
        }

        [Test]
        public void EnemiesMeetHalfwayOnTheRoad()
        {
            var w = New(5, 0, 3);
            w.SetRelation(0, 1, Relation.War);
            Army a = At(w, 1), b = At(w, 2);
            Go(w, a, 2);
            Go(w, b, 1);
            w.Advance(World.Hour * 2.5 + 1);
            Assert.AreEqual(1, w.Battles.Count);
            Assert.AreEqual(-1, w.Battles[0].Province);
            Assert.AreEqual(.5, w.ProgressOf(a), 1e-6);
            w.Advance(World.Day);
            Assert.IsFalse(b.Alive);
            Assert.AreEqual(2, a.From);
            Assert.AreEqual(0, w.OwnerOf(2));
        }

        [Test]
        public void FasterArmyCatchesTheOneAhead()
        {
            var w = New(0, 3, 1);
            w.SetRelation(0, 1, Relation.Alliance);
            var prey = At(w, 2);
            w.Move(1, prey, 0, null, out _);
            w.Advance(World.Hour * 5.5);
            var hunter = At(w, 1);
            Go(w, hunter, 0);
            w.SetRelation(0, 1, Relation.Peace);
            w.SetRelation(0, 1, Relation.War);
            w.Advance(World.Hour * 1.1);
            Assert.AreEqual(1, w.Battles.Count);
        }

        [Test]
        public void SplitAndMergeKeepEveryUnit()
        {
            var w = New(5, 2);
            var a = At(w, 1);
            Assert.AreEqual(CommandResult.Invalid, w.Move(0, a, 0, new[] { 6, 0, 0, 0, 0, 0 }, out _));
            Assert.AreEqual(CommandResult.Ok, w.Move(0, a, 0, new[] { 2, 1, 0, 0, 0, 0 }, out var part));
            Assert.AreNotSame(a, part);
            Assert.AreEqual(4, a.Size);
            Assert.AreEqual(3, part.Size);
            w.Advance(World.Hour * 6);
            Go(w, a, 0);
            w.Advance(World.Hour * 6);
            Assert.AreEqual(1, w.Armies.Count);
            Assert.AreEqual(5, w.UnitsOf(0, Unit.Infantry));
            Assert.AreEqual(2, w.UnitsOf(0, Unit.Tank));
            Assert.AreEqual(1, w.HealthOf(w.Armies[0]), 1e-9);
        }

        [Test]
        public void ArmyTurnsAroundOnTheRoad()
        {
            var w = New(1);
            var a = At(w, 1);
            Go(w, a, 0);
            w.Advance(World.Hour);
            Go(w, a, 1);
            Assert.AreEqual(World.Hour, w.TimeLeft(a), 1e-6);
            w.Advance(World.Hour + 1);
            Assert.IsFalse(a.OnRoad);
            Assert.AreEqual(1, a.From);
        }

        [Test]
        public void RetreatCostsARoundAndHealsAtHome()
        {
            var w = New(5, 0, 3);
            w.SetRelation(0, 1, Relation.War);
            var a = At(w, 1);
            Go(w, a, 2);
            w.Advance(World.Hour * 5.5);
            Assert.AreEqual(1, w.HealthOf(a), 1e-9);
            Assert.AreEqual(CommandResult.Ok, Go(w, a, 1));
            Assert.AreEqual(.88, w.HealthOf(a), 1e-9);
            Assert.AreEqual(0, w.Battles.Count);
            w.Advance(World.Hour * 5 + 1);
            Assert.AreEqual(1, a.From);
            w.Advance(World.Hour * 5);
            Assert.AreEqual(.98, w.HealthOf(a), 1e-3);
            w.Advance(World.Day);
            Assert.AreEqual(1, w.HealthOf(a), 1e-9);
            Assert.AreEqual(1, w.OwnerOf(2));
        }

        [Test]
        public void AttackerCannotSlipPastTheDefender()
        {
            var w = New(5, 0, 5);
            w.SetRelation(0, 1, Relation.War);
            w.SetRelation(0, 2, Relation.War);
            var a = At(w, 1);
            Go(w, a, 2);
            w.Advance(World.Hour * 5.5);
            Assert.AreEqual(CommandResult.NoPath, Go(w, a, 3));
        }

        [Test]
        public void PeaceEndsTheBattleAndSendsTheAttackerHome()
        {
            var w = New(5, 0, 5);
            w.SetRelation(0, 1, Relation.War);
            var a = At(w, 1);
            Go(w, a, 2);
            w.Advance(World.Hour * 5.5);
            w.SetRelation(0, 1, Relation.Peace);
            Assert.AreEqual(0, w.Battles.Count);
            w.Advance(World.Hour * 6);
            Assert.AreEqual(1, a.From);
            Assert.IsFalse(a.OnRoad);
            Assert.AreEqual(1, w.OwnerOf(2));
        }

        [Test]
        public void ReinforcementsJoinTheBattle()
        {
            var w = New(5, 0, 5);
            w.SetRelation(0, 1, Relation.War);
            var a = At(w, 1);
            w.Move(0, a, 2, new[] { 3, 0, 0, 0, 0, 0 }, out _);
            w.Advance(World.Hour * 1.5);
            Go(w, a, 2);
            w.Advance(World.Hour * 5.2);
            Assert.AreEqual(3, w.Battles[0].Armies.Count);
        }

        [Test]
        public void ArmiesStayHiddenUntilWarOrAlliance()
        {
            var w = New(0, 0, 1, 0, 1);
            Assert.IsFalse(w.Sees(0, At(w, 2)));
            Assert.IsFalse(w.Knows(0, 1));
            w.SetRelation(0, 1, Relation.War);
            Assert.IsTrue(w.Sees(0, At(w, 2)));
            Assert.IsFalse(w.Sees(0, At(w, 3)));
            w.SetRelation(0, 1, Relation.Peace);
            Assert.IsFalse(w.Sees(0, At(w, 2)));
            w.SetRelation(0, 2, Relation.Alliance);
            Assert.IsTrue(w.Sees(0, At(w, 3)));
        }

        // Rastgele emirlerle uzun bir maç: hiçbir kural bozulmamalı ve adım boyu sonucu değiştirmemeli.
        [Test]
        public void RandomWarsStayConsistent([Range(1, 40)] int seed)
        {
            Assert.AreEqual(Chaos(seed, 1), Chaos(seed, 37));
        }

        static string Chaos(int seed, int pieces)
        {
            const int side = 5, countries = 4;
            var random = new System.Random(seed);
            var specs = new ProvinceSpec[side * side];
            for (int i = 0; i < specs.Length; i++)
            {
                var near = new System.Collections.Generic.List<int>();
                if (i % side > 0) near.Add(i - 1);
                if (i % side < side - 1) near.Add(i + 1);
                if (i >= side) near.Add(i - side);
                if (i < side * (side - 1)) near.Add(i + side);
                specs[i] = new ProvinceSpec { owner = random.Next(countries), x = i % side * 300 + random.Next(90), y = i / side * 300 + random.Next(90), neighbors = near.ToArray(), infantry = random.Next(5), tanks = random.Next(3) };
            }
            var lanes = new System.Collections.Generic.List<SeaLane>();
            for (int i = 0; i < 12; i++)
            {
                int from = random.Next(specs.Length), to = random.Next(specs.Length);
                if (from != to) lanes.Add(new SeaLane(from, to, new[] { specs[from].x, specs[from].y, random.Next(1200), random.Next(1200), specs[to].x, specs[to].y }));
            }
            var w = new World(countries, specs, lanes);
            for (int p = 0; p < specs.Length; p += 4) { w.Build(w.OwnerOf(p), p, Building.Airbase); }
            w.Advance(World.Hour * 12);
            for (int c = 0; c < countries; c++) for (int d = 0; d < c; d++) w.SetRelation(c, d, random.Next(3) == 0 ? Relation.Peace : Relation.War);
            for (int step = 0; step < 150; step++)
            {
                for (int k = 0; k < 4 && w.Armies.Count > 0; k++)
                {
                    var a = w.Armies[random.Next(w.Armies.Count)];
                    int[] send = null;
                    if (random.Next(3) == 0) { send = new int[Balance.UnitCount]; for (int u = 0; u < send.Length; u++) send[u] = random.Next(a.CountOf((Unit)u) + 1); }
                    w.Move(a.Owner, a, random.Next(specs.Length), send, out _);
                }
                int home = random.Next(specs.Length);
                w.Train(w.OwnerOf(home), home, Unit.Plane);
                for (int p = 0; p < specs.Length; p++)
                    if (w.PlanesReady(p) > 0 && random.Next(4) == 0) w.Transfer(w.OwnerOf(p), p, random.Next(specs.Length), 1);
                    else if (w.PlanesReady(p) > 0 && random.Next(4) == 0) w.Wreck(w.OwnerOf(p), p, random.Next(specs.Length), 1);
                    else if (w.PlanesReady(p) > 0 && w.Armies.Count > 0) w.Strike(w.OwnerOf(p), p, w.Armies[random.Next(w.Armies.Count)], 1 + random.Next(w.PlanesReady(p)));
                if (random.Next(12) == 0) w.SetRelation(random.Next(countries), random.Next(countries), (Relation)random.Next(3));
                double span = random.Next(2, 390) * 37;
                for (int i = 0; i < pieces; i++) w.Advance(span / pieces);
                Check(w);
            }
            var text = "";
            foreach (var a in w.Armies) text += $"{a.Id}:{a.Owner}:{a.From}>{a.To}:{a.Size}:{w.HealthOf(a):F3} ";
            for (int p = 0; p < specs.Length; p++) text += w.OwnerOf(p) + "/" + w.PlanesReady(p) + " ";
            return text;
        }

        static void Check(World w)
        {
            foreach (var b in w.Battles)
            {
                Assert.Greater(b.Armies.Count, 1);
                Assert.Greater(b.NextRound, w.Time - 1e-3);
            }
            foreach (var a in w.Armies)
            {
                Assert.Greater(a.Size, 0);
                Assert.That(w.HealthOf(a), Is.InRange(1e-9, 1 + 1e-9));
                if (a.OnRoad)
                {
                    if (a.Battle == null) Assert.Less(w.ProgressOf(a), 1 + 1e-6);
                    continue;
                }
                if (a.Battle != null) continue;
                Assert.AreEqual(0, a.Path.Count);
                Assert.IsFalse(w.AtWar(a.Owner, w.OwnerOf(a.From)), "savaştaki toprakta boş duran ordu");
                foreach (var b in w.Armies)
                    if (b != a && !b.OnRoad && b.From == a.From && b.Battle == null)
                    {
                        Assert.IsFalse(w.AtWar(a.Owner, b.Owner), "düşman ordular yan yana duruyor");
                        Assert.AreNotEqual(a.Owner, b.Owner, "birleşmemiş ordular");
                    }
            }
        }
    }
}
