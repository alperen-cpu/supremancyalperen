using System.Collections.Generic;

namespace Game.Rules
{
    public enum Resource { Money, Steel, Oil, Manpower }
    public enum Building { Industry, Barracks, Factory, Airbase, Fort }
    public enum Unit { Infantry, Tank, Plane }

    public readonly struct Cost
    {
        public readonly double money, steel, oil, manpower, hours;

        public Cost(double money, double steel, double oil, double manpower, double hours)
        {
            this.money = money;
            this.steel = steel;
            this.oil = oil;
            this.manpower = manpower;
            this.hours = hours;
        }

        public double Of(Resource r) => r == Resource.Money ? money : r == Resource.Steel ? steel : r == Resource.Oil ? oil : manpower;
        public Cost Times(double k) => new Cost(money * k, steel * k, oil * k, manpower * k, hours * k);
    }

    /// <summary>What a province yields per game hour before buildings.</summary>
    public struct ProvinceSpec
    {
        public int owner;
        public double money;
        public Resource specialty;
        public double specialtyAmount;
        /// <summary>Centre in kilometres.</summary>
        public double x, y;
        /// <summary>Provinces an army can walk to from here.</summary>
        public int[] neighbors;
        /// <summary>Units standing here when the match starts.</summary>
        public int infantry, tanks;
        public bool capital;
    }

    /// <summary>Every number that decides how the game feels. Change the game's balance here and nowhere else.</summary>
    public static class Balance
    {
        public const int ResourceCount = 4, BuildingCount = 5, UnitCount = 3, MaxLevel = 3;
        /// <summary>Whoever owns this many provinces wins the match.</summary>
        public const int VictoryProvinces = 40;
        /// <summary>Game seconds per real second at normal speed.</summary>
        public const double ClockRate = 3;
        /// <summary>Game time after which the largest country wins: five real days at normal speed.</summary>
        public const double MatchLength = 5 * ClockRate * World.Day;
        /// <summary>Game time in which computer countries keep the peace.</summary>
        public const double QuietStart = World.Day;
        /// <summary>Share of its yield a province gives while occupied.</summary>
        public const double OccupiedYield = .5;
        /// <summary>Extra yield per industry level.</summary>
        public const double IndustryBonus = 1;
        /// <summary>Extra training speed per level above the first.</summary>
        public const double TrainingBonus = .25;

        static readonly double[] start = { 10000, 3000, 2000, 1500 };
        static readonly double[] countryIncome = { 500, 150, 100, 100 };
        static readonly double[] neutralYield = { 40, 40, 30, 30 };
        static readonly double[] levelFactor = { 1, 1.6, 2.4 };

        static readonly Cost[] buildings =
        {
            new Cost(1500, 300, 0, 0, 8),
            new Cost(1000, 200, 0, 0, 4),
            new Cost(2500, 800, 0, 0, 10),
            new Cost(3000, 1000, 0, 0, 12),
            new Cost(800, 400, 0, 0, 6)
        };

        static readonly Cost[] units =
        {
            new Cost(500, 50, 0, 100, 2),
            new Cost(1500, 400, 200, 50, 6),
            new Cost(2000, 300, 300, 20, 8)
        };

        /// <summary>Damage a defender is spared per fort level.</summary>
        public const double FortCover = .15;
        /// <summary>By ship: hours to board, km/h, and how much harder an army at sea is hit.</summary>
        public const double BoardingHours = 2, ShipSpeed = 50, SeaDamage = 2;
        /// <summary>Kilometres a plane may fly to its target, and hours on the ground between two strikes.</summary>
        public const double AirRange = 800, RearmHours = 1;
        /// <summary>Share of full strength an army regains per hour on its own land.</summary>
        public const double HealPerHour = .02;

        // Satır: vuran, sütun: vurulan (piyade, tank, uçak)
        static readonly double[,] attack = { { 3, 1, 0 }, { 9, 5, 0 }, { 6, 8, 8 } };
        static readonly double[,] defence = { { 4, 2, 0 }, { 5, 5, 0 }, { 1, 1, 10 } };
        static readonly double[] hitPoints = { 20, 40, 25 };
        static readonly double[] speed = { 60, 90, 600 };

        public static double HitPoints(Unit u) => hitPoints[(int)u];
        /// <summary>Kilometres per hour.</summary>
        public static double Speed(Unit u) => speed[(int)u];
        /// <summary>Damage one unit deals per round.</summary>
        public static double Fire(Unit from, Unit to, bool attacking) => (attacking ? attack : defence)[(int)from, (int)to];

        public static (int infantry, int tanks) StartingArmy(bool playable, bool capital) => !playable ? (2, 0) : capital ? (3, 1) : (1, 0);

        public static double Start(Resource r) => start[(int)r];

        /// <param name="level">The level being built, from 1.</param>
        public static Cost Of(Building b, int level) => buildings[(int)b].Times(levelFactor[level - 1]);

        /// <param name="level">Level of the building that trains the unit.</param>
        public static Cost Of(Unit u, int level)
        {
            var c = units[(int)u];
            return new Cost(c.money, c.steel, c.oil, c.manpower, c.hours / (1 + TrainingBonus * (level - 1)));
        }

        public static Building TrainedIn(Unit u) => u == Unit.Infantry ? Building.Barracks : u == Unit.Tank ? Building.Factory : Building.Airbase;

        /// <summary>Gives every playable country the same total income however many provinces it has.</summary>
        public static ProvinceSpec[] Distribute(IReadOnlyList<int> owners, IReadOnlyList<Resource> specialties, IReadOnlyList<bool> playable)
        {
            var count = new int[playable.Count, ResourceCount];
            for (int i = 0; i < owners.Count; i++)
            {
                count[owners[i], (int)Resource.Money]++;
                count[owners[i], (int)specialties[i]]++;
            }
            var specs = new ProvinceSpec[owners.Count];
            for (int i = 0; i < specs.Length; i++)
            {
                int c = owners[i], s = (int)specialties[i];
                specs[i] = new ProvinceSpec
                {
                    owner = c,
                    specialty = specialties[i],
                    money = playable[c] ? countryIncome[0] / count[c, 0] : neutralYield[0],
                    specialtyAmount = playable[c] ? countryIncome[s] / count[c, s] : neutralYield[s]
                };
            }
            return specs;
        }
    }
}
