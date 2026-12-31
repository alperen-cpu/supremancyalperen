using System;

namespace Game.Rules
{
    /// <summary>The map as the rules need it, made the same way in the game and on the server.</summary>
    public sealed class MatchMap
    {
        public const double KilometresPerUnit = 100;

        public readonly bool[] playable;
        public readonly ProvinceSpec[] provinces;
        readonly ProvinceSpec[] easy;
        public readonly SeaLane[] lanes;

        readonly double[] share;
        readonly int[] country, resource;
        readonly bool[] capital;
        readonly float[] x, y;
        readonly int[][] neighbors;
        readonly string[] codes, names;
        readonly int?[] fingerprints = new int?[Enum.GetValues(typeof(Scenario)).Length];
        readonly Plan[] plans = new Plan[Enum.GetValues(typeof(Scenario)).Length];

        /// <param name="share">Starting income of every country as a multiple of the usual one.</param>
        /// <param name="easy">The same against easy computers, who mostly play until the clock runs out; null when it makes no difference.</param>
        /// <param name="guard">Extra infantry in every province of a country then: neutral land without rivals around would all fall to one.</param>
        /// <param name="x">Places in map units.</param>
        /// <param name="codes">Codes of the countries and names of the provinces, by which scenarios find theirs.</param>
        public MatchMap(bool[] playable, double[] share, int[] country, int[] resource, bool[] capital, float[] x, float[] y, int[][] neighbors, SeaLane[] lanes, string[] codes, string[] names, double[] easy = null, int[] guard = null)
        {
            (this.playable, this.share, this.country, this.resource, this.capital, this.x, this.y, this.neighbors, this.lanes, this.codes, this.names) =
                (playable, share, country, resource, capital, x, y, neighbors, lanes, codes, names);
            provinces = Provinces(country, playable, share, Balance.StartingArmy);
            this.easy = easy == null ? provinces : Provinces(country, playable, easy, Balance.StartingArmy);
            if (easy != null && guard != null) for (int p = 0; p < country.Length; p++) this.easy[p].infantry += guard[country[p]];
        }

        ProvinceSpec[] Provinces(int[] owner, bool[] active, double[] share, Func<bool, bool, (int infantry, int tanks)> army)
        {
            var all = Balance.Distribute(owner, Array.ConvertAll(resource, r => (Resource)r), active, share);
            for (int i = 0; i < all.Length; i++)
            {
                all[i].x = x[i] * KilometresPerUnit;
                all[i].y = y[i] * KilometresPerUnit;
                all[i].neighbors = neighbors[i];
                // Land that came with a neutral country brings no second capital.
                all[i].capital = capital[i] && owner[i] == country[i];
                (all[i].infantry, all[i].tanks) = army(active[owner[i]], all[i].capital);
            }
            return all;
        }

        public static SeaLane Lane(int a, int b, float[] points) => new SeaLane(a, b, Array.ConvertAll(points, v => v * KilometresPerUnit));

        /// <param name="difficulty">Not saved with the provinces: a match goes on with the one it was begun with.</param>
        public World NewWorld(int seed, Scenario scenario = Scenario.Free, Difficulty difficulty = Difficulty.Normal)
        {
            var plan = PlanOf(scenario);
            return new World(playable.Length, plan?.Provinces ?? (difficulty == Difficulty.Easy ? easy : provinces), lanes, seed, plan);
        }

        /// <summary>Whether a checked save was played on this map.</summary>
        public bool Fits(byte[] save, Scenario scenario = Scenario.Free) => Snapshot.Fits(save, fingerprints[(int)scenario] ??= NewWorld(0, scenario).Fingerprint);

        /// <summary>A match on a server as one player sees it, from the first view the server sent. Throws when that is damaged.</summary>
        public World Mirror(byte[] view, Scenario scenario, Difficulty difficulty = Difficulty.Normal)
        {
            var world = NewWorld(0, scenario, difficulty);
            world.Friends = true;
            world.BecomeMirror();
            world.Show(view);
            return world;
        }

        // ---- Scenarios ----

        /// <summary>Income of a country in a scenario as a multiple of its usual share, so that every seat is worth taking.</summary>
        static double Handicap(Scenario scenario, string code) => (scenario, code) switch
        {
            (Scenario.Blocs, "UKR") => 2.1,
            (Scenario.Blocs, "RUS") => .75,
            (Scenario.Blocs, "DEU" or "FRA" or "GBR" or "ITA") => 1.2,
            (Scenario.Blocs, _) => .97,
            (Scenario.Oil, "TUR") => 1.48,
            (Scenario.Oil, "IRN") => .67,
            (Scenario.Oil, "SAU") => .65,
            (Scenario.Oil, "EGY") => 2.05,
            (Scenario.LastStand, "ITA") => 1.9,
            (Scenario.LastStand, "EGY") => 1.1,
            (Scenario.LastStand, "TUR" or "UKR") => 1.4,
            (Scenario.LastStand, "DEU" or "FRA" or "GBR") => .3,
            (Scenario.LastStand, _) => .45,
            (Scenario.GreatWar, "TUR") => 2.2,
            (Scenario.GreatWar, "UKR") => 1.78,
            (Scenario.GreatWar, "DEU") => 1.75,
            (Scenario.GreatWar, "DZA") => 1.7,
            (Scenario.GreatWar, "IRN") => 1.57,
            (Scenario.GreatWar, "EGY") => 1.53,
            (Scenario.GreatWar, "ITA") => 1.3,
            (Scenario.GreatWar, "GBR") => 1.1,
            (Scenario.GreatWar, "FRA") => .85,
            (Scenario.GreatWar, "SAU") => .73,
            (Scenario.GreatWar, "RUS") => .49,
            _ => 1
        };

        /// <summary>Extra infantry in the capital and in every other province at the start.</summary>
        static (int capital, int province) Guard(Scenario scenario, string code, bool active) => (scenario, code) switch
        {
            (Scenario.Blocs, "UKR") => (10, 3),
            (Scenario.LastStand, "ITA") => (16, 4),
            (Scenario.LastStand, "TUR" or "UKR" or "EGY") => (6, 1),
            (Scenario.GreatWar, "FRA" or "TUR") => (18, 3),
            (Scenario.GreatWar, "ITA") => (14, 3),
            (Scenario.GreatWar, "UKR" or "DEU") => (8, 1),
            (Scenario.Blocs, _) when !active => (3, 3),
            _ => (0, 0)
        };

        /// <summary>Null for a free match.</summary>
        public Plan PlanOf(Scenario scenario)
        {
            if (scenario == Scenario.Free) return null;
            return plans[(int)scenario] ??= Make(scenario);
        }

        Plan Make(Scenario scenario)
        {
            var plan = Plan.On(scenario, playable.Length, provinces.Length);
            int[] All(params string[] some) => Array.ConvertAll(some, code => Array.IndexOf(codes, code) is var i && i >= 0 ? i : throw new ArgumentException(code));
            void Team(int number, params string[] some) { foreach (int c in All(some)) plan.Team[c] = number; }
            var owner = country;
            Func<bool, bool, (int, int)> army = Balance.StartingArmy;
            Array.Copy(playable, plan.Seats, playable.Length);
            switch (scenario)
            {
                case Scenario.Blocs:
                    Team(0, "DEU", "FRA", "GBR", "ITA", "UKR");
                    Team(1, "TUR", "RUS", "IRN", "EGY", "SAU");
                    for (int c = 0; c < playable.Length; c++) plan.Seats[c] = plan.Team[c] >= 0;
                    plan.Goal = Balance.BlocGoal;
                    plan.Length = 2 * Balance.ShortMatch;
                    break;
                case Scenario.Oil:
                    int[] seats = All("TUR", "IRN", "SAU", "EGY"), open = All("SYR", "IRQ", "LBN", "ISR", "PSX", "JOR", "KWT", "QAT", "BHR", "ARE", "OMN", "YEM", "GEO", "ARM", "AZE", "CYP");
                    for (int c = 0; c < playable.Length; c++) plan.Seats[c] = Array.IndexOf(seats, c) >= 0;
                    for (int p = 0; p < provinces.Length; p++) plan.Closed[p] = !plan.Seats[country[p]] && Array.IndexOf(open, country[p]) < 0;
                    plan.Oil = Array.ConvertAll(new[] { "Bakü", "Musul", "Deyrizor", "Basra", "Kuveyt", "Doha", "Abu Dabi" }, name => Array.IndexOf(names, name) is var i && i >= 0 ? i : throw new ArgumentException(name));
                    break;
                case Scenario.LastStand:
                    Team(0, "TUR", "UKR", "ITA", "EGY");
                    Team(1, "RUS", "DEU", "FRA", "GBR", "IRN", "SAU");
                    for (int c = 0; c < playable.Length; c++) plan.Seats[c] = plan.Team[c] == 0;
                    plan.Waves = true;
                    plan.Length = Balance.StandLength;
                    break;
                case Scenario.GreatWar:
                    plan.Total = true;
                    owner = Nearest();
                    army = Balance.GreatWarArmy;
                    break;
            }
            for (int c = 0; c < playable.Length; c++) plan.Active[c] = plan.Seats[c] || plan.Team[c] >= 0;
            var shares = new double[share.Length];
            for (int c = 0; c < shares.Length; c++) shares[c] = share[c] * Handicap(scenario, codes[c]);
            plan.Provinces = Provinces(owner, plan.Active, shares, army);
            for (int p = 0; p < provinces.Length; p++)
            {
                var (inCapital, elsewhere) = Guard(scenario, codes[owner[p]], plan.Active[owner[p]]);
                plan.Provinces[p].infantry += plan.Provinces[p].capital ? inCapital : elsewhere;
            }
            for (int p = 0; p < provinces.Length; p++) if (plan.Closed[p]) plan.Provinces[p].infantry = plan.Provinces[p].tanks = 0;
            return plan;
        }

        /// <summary>Land of neutral countries goes to the playable one with the closest capital.</summary>
        int[] Nearest()
        {
            var owner = (int[])country.Clone();
            for (int p = 0; p < owner.Length; p++)
            {
                if (playable[country[p]]) continue;
                double least = double.MaxValue;
                for (int q = 0; q < owner.Length; q++)
                {
                    if (!capital[q] || !playable[country[q]]) continue;
                    // Spain is closer to Algiers than to Paris, but France could not live without it.
                    if (codes[country[q]] == "DZA" && codes[country[p]] is not ("MAR" or "TUN" or "LBY")) continue;
                    double dx = x[p] - x[q], dy = y[p] - y[q], far = dx * dx + dy * dy;
                    if (far >= least) continue;
                    least = far;
                    owner[p] = country[q];
                }
            }
            return owner;
        }
    }
}
