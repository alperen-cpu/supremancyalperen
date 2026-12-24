using System.Collections.Generic;

namespace Game.Rules
{
    public enum Resource { Money, Steel, Oil, Manpower }
    /// <summary>Saved as numbers, like units.</summary>
    public enum Building { Industry, Barracks, Factory, Airbase, Fort, Shipyard }
    /// <summary>Saved as numbers: add new ones at the end.</summary>
    public enum Unit { Infantry, Tank, Plane, Artillery, AirDefence, Warship }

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
        public const int ResourceCount = 4, BuildingCount = 6, UnitCount = 6, MaxLevel = 3;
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

        /// <summary>Money every unit costs its country per game hour. It never takes more than the country earns.</summary>
        public const double Upkeep = 8, WarshipUpkeep = 24;
        public static double UpkeepOf(Unit u) => u == Unit.Warship ? WarshipUpkeep : Upkeep;
        /// <summary>Units per side of a battle that fight at full strength, and what the rest add.</summary>
        public const int CrowdFrom = 20;
        public const double CrowdFire = .25;

        /// <summary>Share of its full fire that a side of this many units brings to bear.</summary>
        public static double Massed(double units) => units <= CrowdFrom ? 1 : (CrowdFrom + (units - CrowdFrom) * CrowdFire) / units;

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
            new Cost(800, 400, 0, 0, 6),
            new Cost(3000, 1000, 0, 0, 12)
        };

        static readonly Cost[] units =
        {
            new Cost(500, 50, 0, 100, 2),
            new Cost(1500, 400, 200, 50, 6),
            new Cost(2000, 300, 300, 20, 8),
            new Cost(1200, 300, 50, 80, 5),
            new Cost(1000, 250, 50, 60, 4),
            new Cost(4000, 1500, 400, 100, 14)
        };

        /// <summary>Damage a defender is spared per fort level.</summary>
        public const double FortCover = .15;
        /// <summary>By ship: hours to board, km/h, and how much harder an army at sea is hit.</summary>
        public const double BoardingHours = 2, ShipSpeed = 50, SeaDamage = 2;
        /// <summary>Kilometres a plane may fly to its target, and hours on the ground between two strikes.</summary>
        public const double AirRange = 500, RearmHours = 1;
        /// <summary>Share of full strength an army regains per hour on its own land.</summary>
        public const double HealPerHour = .02;

        /// <summary>Kilometres artillery fires while it stands.</summary>
        public const double ShellRange = 250;
        /// <summary>Damage one air defence unit does to a raid before it drops its bombs.</summary>
        public const double FlakFire = 12;

        /// <summary>Kilometres warships fire at whatever is at sea, and at troops on the coast.</summary>
        public const double FleetRange = 200, CoastRange = 100;
        /// <summary>Damage one warship does per hour to another, and to troops: at sea these suffer <see cref="SeaDamage"/>, on land half of the shells hit.</summary>
        public const double ShipToShip = 15, ShipToTroops = 10, CoastFire = .5;

        // Satır: vuran, sütun: vurulan (piyade, tank, uçak, topçu, hava savunması, savaş gemisi)
        static readonly double[,] attack = { { 3, 1, 0, 3, 3, 0 }, { 9, 5, 0, 9, 9, 0 }, { 6, 8, 8, 8, 4, 10 }, { 1, 1, 0, 1, 1, 0 }, { 1, 1, 0, 1, 1, 0 }, { 0, 0, 0, 0, 0, 0 } };
        static readonly double[,] defence = { { 4, 2, 0, 4, 4, 0 }, { 5, 5, 0, 5, 5, 0 }, { 1, 1, 10, 1, 1, 0 }, { 1, 1, 0, 1, 1, 0 }, { 1, 1, 0, 1, 1, 0 }, { 0, 0, 0, 0, 0, 0 } };
        static readonly double[] shell = { 5, 3, 0, 5, 5, 0 };
        static readonly double[] hitPoints = { 20, 40, 25, 15, 20, 100 };
        static readonly double[] speed = { 60, 90, 600, 50, 70, 60 };

        /// <summary>Damage one artillery unit does per hour from afar.</summary>
        public static double Shell(Unit to) => shell[(int)to];

        public static double HitPoints(Unit u) => hitPoints[(int)u];
        /// <summary>Kilometres per hour.</summary>
        public static double Speed(Unit u) => speed[(int)u];
        /// <summary>Damage one unit deals per round.</summary>
        public static double Fire(Unit from, Unit to, bool attacking) => (attacking ? attack : defence)[(int)from, (int)to];

        public static (int infantry, int tanks) StartingArmy(bool playable, bool capital) => !playable ? (2, 0) : capital ? (3, 1) : (1, 0);

        /// <summary>Income per game hour a playable country with a share of 1 starts with.</summary>
        public static double CountryIncome(Resource r) => countryIncome[(int)r];

        public static double Start(Resource r) => start[(int)r];

        /// <param name="level">The level being built, from 1.</param>
        public static Cost Of(Building b, int level) => buildings[(int)b].Times(levelFactor[level - 1]);

        /// <param name="level">Level of the building that trains the unit.</param>
        public static Cost Of(Unit u, int level)
        {
            var c = units[(int)u];
            return new Cost(c.money, c.steel, c.oil, c.manpower, c.hours / (1 + TrainingBonus * (level - 1)));
        }

        public static Building TrainedIn(Unit u) => u == Unit.Infantry || u == Unit.AirDefence ? Building.Barracks : u == Unit.Plane ? Building.Airbase : u == Unit.Warship ? Building.Shipyard : Building.Factory;

        /// <summary>Gives every playable country the usual income times its share, however many provinces it has. Without shares all are equal.</summary>
        public static ProvinceSpec[] Distribute(IReadOnlyList<int> owners, IReadOnlyList<Resource> specialties, IReadOnlyList<bool> playable, IReadOnlyList<double> shares = null)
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
                double share = shares == null ? 1 : shares[c];
                specs[i] = new ProvinceSpec
                {
                    owner = c,
                    specialty = specialties[i],
                    money = playable[c] ? share * countryIncome[0] / count[c, 0] : neutralYield[0],
                    specialtyAmount = playable[c] ? share * countryIncome[s] / count[c, s] : neutralYield[s]
                };
            }
            return specs;
        }
    }
}
