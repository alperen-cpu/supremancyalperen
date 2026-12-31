using System;
using System.IO;
using Game.Rules;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The four scenarios, on the real map.</summary>
    public class ScenarioTests
    {
        [Serializable] class Europe { public Country[] countries; public Province[] provinces; }
        [Serializable] class Country { public string code; public bool playable; public double income, easy; public int guard; }
        [Serializable] class Province { public string name; public int country, resource; public bool capital; public float x, y; public int[] neighbors; }
        [Serializable] class Sea { public Lane[] lanes; }
        [Serializable] class Lane { public int a, b; public float[] p; }

        static Europe europe;
        static MatchMap map;

        internal static MatchMap Map => map ??= Load(MatchMaps.Newest, out europe);

        static MatchMap Load(int number, out Europe europe)
        {
            T Read<T>(string name) => JsonUtility.FromJson<T>(File.ReadAllText(Path.Combine(Application.dataPath, "Game/Map", name)));
            var read = europe = Read<Europe>($"europe{MatchMaps.Ending(number)}.json");
            T[] Of<T>(Converter<Province, T> what) => Array.ConvertAll(read.provinces, what);
            return new MatchMap(Array.ConvertAll(europe.countries, c => c.playable), Array.ConvertAll(europe.countries, c => c.income),
                Of(p => p.country), Of(p => p.resource), Of(p => p.capital), Of(p => p.x), Of(p => p.y), Of(p => p.neighbors),
                Array.ConvertAll(Read<Sea>($"sea{MatchMaps.Ending(number)}.json").lanes, l => MatchMap.Lane(l.a, l.b, l.p)),
                Array.ConvertAll(europe.countries, c => c.code), Of(p => p.name), Array.ConvertAll(europe.countries, c => c.easy > 0 ? c.easy : c.income), Array.ConvertAll(europe.countries, c => c.guard));
        }

        /// <summary>Saves of the matches that run on an old map say this number. A change in its files would end them all.</summary>
        [TestCase(1, 453500961)]
        public void OldMapsStayAsTheyWere(int number, int fingerprint) => Assert.AreEqual(fingerprint, Load(number, out _).NewWorld(1).Fingerprint);

        [Test]
        public void NewMapsOnlyAddAtTheEnd()
        {
            Load(MatchMaps.Newest, out var next);
            for (int number = MatchMaps.Newest - 1; number > 0; number--)
            {
                Load(number, out var old);
                for (int c = 0; c < old.countries.Length; c++) Assert.AreEqual(old.countries[c].code, next.countries[c].code);
                for (int p = 0; p < old.provinces.Length; p++) Assert.AreEqual((old.provinces[p].name, old.provinces[p].country), (next.provinces[p].name, next.provinces[p].country));
            }
        }

        [Test]
        public void TheWorldKeepsTheNumbersOfTheCountries()
        {
            Load(MatchMaps.Newest, out var near);
            var map = Load(MatchMaps.World, out var world);
            for (int c = 0; c < near.countries.Length; c++) Assert.AreEqual(near.countries[c].code, world.countries[c].code);
            Assert.AreEqual(14, Array.FindAll(map.playable, p => p).Length);
            var names = new System.Collections.Generic.HashSet<string>();
            foreach (var p in world.provinces) Assert.IsTrue(names.Add(p.name), p.name);
            for (int c = 0; c < world.countries.Length; c++)
            {
                var own = Array.FindAll(world.provinces, p => p.country == c);
                if (own.Length == 0) { Assert.IsFalse(map.playable[c]); continue; }
                Assert.AreEqual(1, Array.FindAll(own, p => p.capital).Length, world.countries[c].code);
                // Money comes from everywhere; steel, oil and people only from provinces of that kind.
                if (map.playable[c]) for (int r = 1; r < Balance.ResourceCount; r++) Assert.IsTrue(Array.Exists(own, p => p.resource == r), world.countries[c].code + r);
            }
        }

        [Test]
        public void EasyMatchesStartWithTheirOwnIncome()
        {
            var map = Load(MatchMaps.World, out var world);
            var easy = map.NewWorld(1, Scenario.Free, Difficulty.Easy);
            for (int c = 0; c < world.countries.Length; c++)
                if (map.playable[c]) Assert.AreEqual(Balance.CountryIncome(Resource.Money) * world.countries[c].easy, IncomeOf(easy, c), 1e-6);
            // A save says how hard it is, not how much every province yields, and both fit the same map.
            Assert.AreEqual(map.NewWorld(1).Fingerprint, easy.Fingerprint);
            // Europe knows no difference.
            World one = Map.NewWorld(1), other = Map.NewWorld(1, Scenario.Free, Difficulty.Easy);
            for (int c = 0; c < Map.playable.Length; c++) Assert.AreEqual(IncomeOf(one, c), IncomeOf(other, c));
        }

        /// <summary>Two friends on the map of the world, as the server plays it and as one of them sees it.</summary>
        [Test]
        public void FriendsCanPlayOnTheWorld([Values] Difficulty level)
        {
            var map = Load(MatchMaps.World, out var world);
            int one = Array.FindIndex(world.countries, c => c.code == "TUR"), two = Array.FindIndex(world.countries, c => c.code == "JPN");
            var match = Match.New(map, c => c == one || c == two, false, level, 7);
            var shown = map.Mirror(new Lens(match.World, one).Look(), Scenario.Free, level);
            Assert.AreEqual(match.World.IncomeOf(one, Resource.Money), shown.IncomeOf(one, Resource.Money), 1e-6);
            for (int i = 0; i < 2000; i++) match.Run();
            // The server starts anew and goes on where it was, with the same incomes.
            var again = Match.Load(map, match.Save(), false);
            Assert.AreEqual(level, again.Difficulty);
            for (int c = 0; c < world.countries.Length; c++) Assert.AreEqual(match.World.IncomeOf(c, Resource.Money), again.World.IncomeOf(c, Resource.Money), 1e-6);
            for (int i = 0; i < 500; i++) { match.Run(); again.Run(); }
            Assert.AreEqual(match.Save(), again.Save());
        }

        [Test]
        public void SavesFindTheirMap()
        {
            var maps = new MatchMaps(number => Load(number, out _));
            foreach (int number in new[] { MatchMaps.Newest, MatchMaps.World }) Assert.AreEqual(number, maps.Of(Match.New(maps[number], _ => false, true, Difficulty.Normal, 3).Save()));
            foreach (Scenario s in Enum.GetValues(typeof(Scenario)))
            {
                Assert.AreEqual(s == Scenario.Free, MatchMaps.Offers(MatchMaps.World, s));
                Assert.IsTrue(MatchMaps.Offers(MatchMaps.Newest, s));
                if (s != Scenario.Free) Assert.AreEqual(MatchMaps.Newest, maps.Of(Match.New(maps.New, _ => false, true, Difficulty.Normal, 3, s).Save(), s));
            }
            foreach (int number in new[] { -1, 0, 1, 4 }) Assert.IsFalse(MatchMaps.Offers(number, Scenario.Free));
        }

        static double IncomeOf(World w, int country) => w.IncomeOf(country, Resource.Money) + w.UpkeepOf(country);

        [Test]
        public void EveryPartOfTheWorldCanBeReached()
        {
            var map = Load(MatchMaps.World, out _);
            var met = new System.Collections.Generic.HashSet<int> { 0 };
            var next = new System.Collections.Generic.Queue<int>(met);
            while (next.Count > 0)
            {
                int p = next.Dequeue();
                foreach (int n in map.provinces[p].neighbors) if (met.Add(n)) next.Enqueue(n);
                foreach (var lane in map.lanes)
                    if ((lane.a == p || lane.b == p) && met.Add(lane.a == p ? lane.b : lane.a)) next.Enqueue(lane.a == p ? lane.b : lane.a);
            }
            Assert.AreEqual(map.provinces.Length, met.Count);
        }

        [Test]
        public void MatchesGoOnOnTheirOwnMap()
        {
            var maps = new MatchMaps(n => Load(n, out _));
            foreach (var scenario in new[] { Scenario.Free, Scenario.Blocs })
                for (int number = 1; number <= MatchMaps.Count; number++)
                {
                    // The scenarios are only told on the map of Europe.
                    if (number == MatchMaps.World && scenario != Scenario.Free) continue;
                    var match = Match.New(maps[number], _ => false, true, Difficulty.Normal, 3, scenario);
                    Run(match, 30);
                    var save = match.Save();
                    Assert.IsTrue(Snapshot.Check(save, out _, out _));
                    Assert.AreEqual(number, maps.Of(save, scenario));
                    var next = Match.Load(maps[number], save, true, scenario);
                    Run(match, 5);
                    Run(next, 5);
                    CollectionAssert.AreEqual(match.Save(), next.Save());
                }
        }

        [Test]
        public void TheBlocsLeaveTheOthersOut()
        {
            var plan = Map.PlanOf(Scenario.Blocs);
            for (int c = 0; c < plan.Seats.Length; c++) Assert.AreEqual(plan.Team[c] >= 0, plan.Seats[c]);
            Assert.AreEqual(10, Array.FindAll(plan.Seats, s => s).Length);
            Assert.AreEqual(11, Array.FindAll(Map.playable, s => s).Length);
        }

        static int Who(string code) => Array.FindIndex(europe.countries, c => c.code == code);
        static int Capital(int country) => Array.FindIndex(europe.provinces, p => p.capital && p.country == country);
        static Match New(Scenario scenario, int seed = 5) => Match.New(Map, _ => false, true, Difficulty.Normal, seed, scenario);
        static void Run(Match m, double hours) { for (double end = m.World.Time + hours * World.Hour; m.World.Time < end && m.World.Winner < 0;) m.Run(); }

        [Test]
        public void TeamsNeverChange()
        {
            var w = New(Scenario.Blocs).World;
            int home = Who("TUR"), friend = Who("RUS"), foe = Who("DEU"), other = Who("GRC");
            Assert.AreEqual(Relation.Alliance, w.RelationOf(home, friend));
            Assert.AreEqual(Relation.War, w.RelationOf(home, foe));
            Assert.AreEqual(CommandResult.Invalid, w.BreakAlliance(home, friend));
            Assert.AreEqual(CommandResult.Invalid, w.DeclareWar(home, friend));
            Assert.AreEqual(CommandResult.Invalid, w.Propose(home, foe, Relation.Peace));
            Assert.AreEqual(CommandResult.Ok, w.DeclareWar(home, other));
        }

        [Test]
        public void ABlocWinsTogether()
        {
            var w = New(Scenario.Blocs).World;
            int home = Who("TUR"), foe = Who("DEU"), other = Who("RUS");
            Assert.AreEqual(50, w.CountTeam(home));
            // Önce bütün savaşlar: her ilan, yerinde duran orduları harekete geçirir.
            for (int c = 0; c < w.CountryCount; c++) w.DeclareWar(home, c);
            for (int p = 0; p < w.ProvinceCount && w.Winner < 0; p++)
            {
                if (w.SameTeam(w.OwnerOf(p), home)) continue;
                Assert.AreEqual(CommandResult.Ok, w.Capture(p, home));
            }
            Assert.AreEqual(Balance.BlocGoal, w.CountTeam(home));
            Assert.IsTrue(w.HasWon(home) && w.HasWon(other) && !w.HasWon(foe));
        }

        [Test]
        public void OilCitiesWinWhenHeldForADay()
        {
            var w = New(Scenario.Oil).World;
            int home = Who("TUR"), egypt = Who("EGY"), closed = Who("GRC");
            Assert.AreEqual(CommandResult.Invalid, w.DeclareWar(home, closed));
            Assert.IsFalse(w.CanEnter(home, Capital(closed)));
            Assert.AreEqual(7, w.Plan.Oil.Length);
            double before = w.IncomeOf(home, Resource.Money);
            void Take(int country, int p) => Assert.AreEqual(CommandResult.Ok, w.Capture(p, country));
            for (int c = 0; c < w.CountryCount; c++) w.DeclareWar(home, c);
            // Tek eyaletli ülkelerin şehirleri: ülke elenir, içindeki ordu şehri geri almaya kalkmaz.
            var cities = Array.FindAll(w.Plan.Oil, p => Array.FindAll(europe.provinces, q => q.country == europe.provinces[p].country).Length == 1);
            Assert.AreEqual(4, cities.Length);
            foreach (int p in cities)
            {
                Take(home, p);
                w.Advance(1);
            }
            Assert.GreaterOrEqual(w.IncomeOf(home, Resource.Money), before + 4 * Balance.OilMoney);
            Assert.AreEqual(Balance.OilHold, w.HoldLeft(home), 2);
            w.Advance(20 * World.Hour);
            // Biri kaybedilince sayım baştan başlar.
            Take(egypt, cities[0]);
            Assert.AreEqual(-1, w.HoldLeft(home));
            Take(home, cities[0]);
            w.Advance(20 * World.Hour);
            Assert.AreEqual(-1, w.Winner);
            w.Advance(5 * World.Hour);
            Assert.AreEqual(home, w.Winner);
        }

        // Telefonlar yalnız sunucunun söylediği adıma kadar yürür: zaferin olduğu yarım adım da sayılmalı.
        [Test]
        public void TheLastTickCountsToo([Values(0, 3, 9.5)] double late)
        {
            var match = New(Scenario.Oil);
            var w = match.World;
            int home = Who("TUR");
            for (int c = 0; c < w.CountryCount; c++) w.DeclareWar(home, c);
            // Dördüncü şehir üç saniye sonra alınır; zafer bir adımın başından "late" saniye sonraya düşer.
            w.Advance(17 + late);
            foreach (int p in Array.FindAll(w.Plan.Oil, p => Array.FindAll(europe.provinces, q => q.country == europe.provinces[p].country).Length == 1))
            {
                w.Capture(p, home);
                w.Advance(1);
            }
            w.Advance(w.HoldLeft(home) - late);
            w.Advance(0);
            Assert.AreEqual(late == 0 ? home : -1, w.Winner);
            long before = match.Tick;
            match.Run();
            Assert.AreEqual(home, w.Winner);
            Assert.AreEqual(before + 1, match.Tick);
            match.Run();
            Assert.AreEqual(before + 1, match.Tick);
        }

        [Test]
        public void WhoeverLosesTheCapitalIsOut()
        {
            var w = New(Scenario.GreatWar).World;
            int home = Who("TUR"), foe = Who("DEU"), warsaw = Capital(Who("POL"));
            int polish = w.OwnerOf(warsaw), own = w.CountProvinces(home), theirs = w.CountProvinces(foe);
            Assert.AreEqual(Relation.War, w.RelationOf(home, foe));
            Assert.AreEqual(3, w.UnitsOf(Capital(home), Unit.Plane));
            w.Capture(warsaw, home);
            w.Advance(1);
            Assert.IsFalse(w.HasFallen(polish), "eski tarafsız başkent kimseyi elemez");
            if (polish == foe) theirs--;
            w.Capture(Capital(foe), home);
            w.Advance(1);
            Assert.IsTrue(w.HasFallen(foe));
            Assert.AreEqual(own + 1 + theirs, w.CountProvinces(home));
            foreach (var a in w.Armies) Assert.AreNotEqual(foe, a.Owner);
            for (int c = 0; c < w.CountryCount; c++) if (c != home && !w.HasFallen(c)) { w.Capture(Capital(c), home); w.Advance(1); }
            Assert.AreEqual(home, w.Winner);
        }

        [Test]
        public void TheLastStandIsWonByHoldingTwoCapitals([Values(1, 2)] int standing)
        {
            var w = New(Scenario.LastStand).World;
            int[] home = Array.ConvertAll(new[] { "TUR", "UKR", "ITA", "EGY" }, Who);
            int foe = Who("RUS"), waves = 0;
            w.WaveCame += _ => waves++;
            for (int i = standing; i < 4; i++) w.Capture(Capital(home[i]), foe);
            Assert.AreEqual(standing, w.CapitalsLeft);
            w.Advance(Balance.FirstWave - 1);
            int Troops() => w.TroopsOf(foe) + w.TroopsOf(Who("SAU")) + w.TroopsOf(Who("IRN")) + w.TroopsOf(Who("DEU")) + w.TroopsOf(Who("FRA")) + w.TroopsOf(Who("GBR"));
            int before = Troops();
            w.Advance(2);
            Assert.AreEqual(1, waves);
            Assert.Greater(Troops(), before);
            w.Advance(7 * World.Day);
            Assert.AreEqual(7, waves);
            Assert.AreEqual(standing >= 2, w.HasWon(home[3]));
            Assert.AreEqual(standing < 2, w.HasWon(foe));
        }

        [Test]
        public void ASavedScenarioGoesOnTheSame([Values(Scenario.Blocs, Scenario.Oil, Scenario.LastStand, Scenario.GreatWar)] Scenario scenario)
        {
            var a = New(scenario);
            Run(a, 40);
            var data = a.Save();
            Assert.IsNull(Match.Load(Map, data, true), "senaryosuz açılmamalı");
            var b = Match.Load(Map, data, true, scenario);
            CollectionAssert.AreEqual(data, b.Save());
            Run(a, 20);
            Run(b, 20);
            Assert.AreEqual(a.Digest(), b.Digest());
            CollectionAssert.AreEqual(a.Save(), b.Save());
        }
    }
}
