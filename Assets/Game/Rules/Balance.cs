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
        /// <summary>The same in another time.</summary>
        public Cost In(double hours) => new Cost(money, steel, oil, manpower, hours);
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
        /// <summary>The same in a quick match among friends: fifteen game days in two hours.</summary>
        public const double QuickRate = 180;
        /// <summary>Among friends: countries in one alliance, and game hours without a new war for whoever breaks one.</summary>
        public const int PactSize = 3, OathHours = 24;
        /// <summary>Game time after which the largest country wins: five real days at normal speed.</summary>
        public const double MatchLength = 5 * ClockRate * World.Day;
        /// <summary>Raise it whenever a number in here or an income changes: reports of matches are only compared within one edition.</summary>
        public const int Edition = 3;

        // ---- Scenarios ----

        /// <summary>Game time of a scenario in an hour of the quick clock.</summary>
        public const double ShortMatch = 7.5 * World.Day;
        /// <summary>Two blocs: provinces to win.</summary>
        public const int BlocGoal = 90;
        /// <summary>Oil war: cities to hold, for how long, and the money each brings per game hour.</summary>
        public const int OilGoal = 4;
        public const double OilHold = World.Day, OilMoney = 150;
        /// <summary>Last stand: when the first attack comes, the end of the seventh day, and capitals that must stand then.</summary>
        public const double FirstWave = World.Day / 2, StandLength = 7 * World.Day - 8 * World.Hour;
        public const int StrongholdsNeeded = 2;
        public static int WaveInfantry(int wave) => 2 + 2 * wave;
        public static int WaveTanks(int wave) => 1 + 3 * wave / 2;
        /// <summary>Great war: planes in every capital at the start.</summary>
        public const int GreatWarPlanes = 3, GreatWarFort = 3;

        /// <summary>Game time in which computer countries keep the peace.</summary>
        public const double QuietStart = World.Day;
        /// <summary>The same towards people who have not declared war on a great country themselves: time to build something worth defending.</summary>
        public const double QuietForPeople = 5 * World.Day;
        /// <summary>Share of its yield a province gives while occupied.</summary>
        public const double OccupiedYield = .5;
        /// <summary>Extra yield per industry level.</summary>
        public const double IndustryBonus = 1;
        /// <summary>Extra training speed per level above the first.</summary>
        public const double TrainingBonus = .25;

        /// <summary>Money every unit costs its country per game hour. It never takes more than the country earns.</summary>
        public const double Upkeep = 8, WarshipUpkeep = 24;
        /// <summary>Land units a country can keep: so many for everybody, and more for each city and each level of industry. Planes and ships do not count.</summary>
        public const double ArmyBase = 14, ArmyPerCity = .5, ArmyPerIndustry = 1;
        public static int ArmyLimit(int cities, int industry) => (int)(ArmyBase + ArmyPerCity * cities + ArmyPerIndustry * industry);
        public static double UpkeepOf(Unit u) => u == Unit.Warship ? WarshipUpkeep : Upkeep;
        /// <summary>Oil a unit burns per game hour on the move: tanks on the march, planes in the air, warships under way. A country without oil keeps its planes and ships at home.</summary>
        public static double FuelOf(Unit u) => fuel[(int)u];
        static readonly double[] fuel = { 0, 15, 60, 0, 0, 40 };
        /// <summary>Units per side of a battle that fight at full strength, and what the rest add.</summary>
        public const int CrowdFrom = 20;
        public const double CrowdFire = .25;

        /// <summary>Share of its full fire that a side of this many units brings to bear.</summary>
        public static double Massed(double units) => units <= CrowdFrom ? 1 : (CrowdFrom + (units - CrowdFrom) * CrowdFire) / units;

        /// <summary>Units a side of a battle has room for. Beyond them every shot at it hits harder: at twice as many, twice as hard.</summary>
        public const int PressFrom = 30;
        public static double Pressed(double units) => System.Math.Max(1, units / PressFrom);

        static readonly double[] start = { 10000, 3000, 2000, 1500 };
        static readonly double[] countryIncome = { 500, 150, 100, 100 };
        static readonly double[] neutralYield = { 40, 40, 30, 30 };
        static readonly double[] levelFactor = { 1, 1.6, 2.4 };

        static readonly Cost[] buildings =
        {
            new Cost(1500, 600, 0, 0, 8),
            new Cost(1000, 400, 0, 0, 4),
            new Cost(2500, 1600, 0, 0, 10),
            new Cost(3000, 2000, 0, 0, 12),
            new Cost(800, 800, 0, 0, 6),
            new Cost(3000, 2000, 0, 0, 12)
        };

        static readonly Cost[] units =
        {
            new Cost(500, 100, 0, 250, 2),
            new Cost(1500, 900, 500, 100, 6),
            new Cost(2000, 700, 900, 50, 8),
            new Cost(1200, 700, 150, 150, 5),
            new Cost(1000, 600, 100, 120, 4),
            new Cost(4000, 3500, 1200, 250, 14)
        };

        /// <summary>Damage a defender is spared per fort level.</summary>
        public const double FortCover = .15;
        /// <summary>By ship: hours to board, km/h, and how much harder an army at sea is hit.</summary>
        public const double BoardingHours = 2, ShipSpeed = 50, SeaDamage = 2;

        /// <summary>Game days after which a country may choose another general, and from how many: on the first, fourth and eighth day of the match.</summary>
        static readonly double[] generalDays = { 0, 3, 7 };
        public const int GeneralChoices = 3;
        public static int GeneralSlots => generalDays.Length;
        public static double GeneralDay(int slot) => generalDays[slot];
        /// <summary>Hours a general needs from one army to another, and in hospital after losing one.</summary>
        public const double TransferHours = 6, WoundHours = 24;
        /// <summary>Boarding with a general of the marines, or once the country has researched it.</summary>
        public const double QuickBoardingHours = 1;
        /// <summary>Enemy units to destroy for the second and the third star.</summary>
        static readonly int[] stars = { 8, 25 };
        public const int MostRank = 2;
        public static int StarsAt(int rank) => stars[rank - 1];

        /// <summary>Battles an army has to win for its ranks, and how much harder it then hits.</summary>
        static readonly int[] armyWins = { 1, 3, 5 };
        static readonly double[] rankForce = { 0, .05, .1, .15 };
        public const int MostArmyRank = 3, MostWins = 7;
        public static int WinsFor(int rank) => armyWins[rank - 1];
        public static double RankForce(int rank) => rankForce[rank];
        public static int ArmyRank(int wins)
        {
            int rank = 0;
            while (rank < MostArmyRank && wins >= armyWins[rank]) rank++;
            return rank;
        }

        // Satır: general, sütun: yıldız
        static readonly double[,] talents =
        {
            { .2, .3, .4 }, // Çelik: tankların vuruşu
            { .1, .15, .2 }, // Kaya: savunurken alınmayan hasar
            { .2, .3, .4 }, // Şimşek: yürüyüş hızı
            { .25, .4, .55 }, // Barut: topçunun vuruşu
            { .4, .7, 1 }, // Poyraz: denizde alınmayan ek hasar
            { 1, 1.5, 2 } // Defne: kendi toprağında iyileşme
        };

        /// <summary>The share by which a general of this rank makes an army better.</summary>
        public static double Talent(GeneralKind kind, int rank) => talents[(int)kind, rank];

        public static int RankOf(double kills)
        {
            int rank = 0;
            // Shared kills are fractions and may add up to a hair less.
            while (rank < MostRank && kills > stars[rank] - 1e-6) rank++;
            return rank;
        }
        // ---- Research ----

        public const int BranchCount = 4, StepCount = 4;
        public static readonly Tech[] Techs = (Tech[])System.Enum.GetValues(typeof(Tech));
        public static Branch BranchOf(Tech t) => (Branch)((int)t / StepCount);
        public static int StepOf(Tech t) => (int)t % StepCount;
        public static Tech TechOf(Branch b, int step) => (Tech)((int)b * StepCount + step);

        /// <summary>What a step costs, by its place in the branch.</summary>
        static readonly Cost[] research =
        {
            new Cost(2000, 600, 0, 0, 24),
            new Cost(4000, 1200, 0, 0, 36),
            new Cost(7000, 2000, 0, 0, 48),
            new Cost(11000, 3500, 0, 0, 72)
        };

        public static Cost Of(Tech t) => research[StepOf(t)];

        /// <summary>The share by which a step raises or lowers something; 0 for those that bring a new number.</summary>
        static readonly double[] gains =
        {
            .2, .2, 0, .15, // Kara: piyade canı, tank vuruşu, topçu menzili, tüm kara vuruşu
            .3, 0, .25, 0, // Hava: uçak düşürme, uçuş menzili, bomba gücü, hazırlanma
            0, .2, 0, .25, // Deniz: gemiye biniş, gemi canı, gemi menzili, gemi vuruşu
            .1, .25, .25, .25 // Ekonomi: gelir, inşaat süresi, bakım, yetişme süresi
        };
        public static double Gain(Tech t) => gains[(int)t];

        /// <summary>What research turns <see cref="ShellRange"/>, <see cref="AirRange"/>, <see cref="FleetRange"/> and <see cref="RearmHours"/> into.</summary>
        public const double LongShellRange = 350, LongAirRange = 700, LongFleetRange = 300, QuickRearmHours = .5;

        /// <summary>Kilometres a plane may fly to its target, and hours on the ground between two strikes.</summary>
        public const double AirRange = 500, RearmHours = 1;
        /// <summary>
        /// Planes that defend their country by themselves: one of so many stays at its base, a raid may lose one of so many, damaged ones
        /// below this share rest, and below so much oil they only fly for a city that would fall within so many rounds.
        /// </summary>
        public const int GuardReserve = 4, GuardLoss = 3, RescueRounds = 6;
        public const double GuardHealth = .6, GuardOil = 500, RescueHours = 3;
        /// <summary>They leave a base that would fall within so many rounds. When it is taken by surprise one of so many is lost.</summary>
        public const int FleeRounds = 2, SurpriseLoss = 3;
        public const double FleeHours = 1.05;
        /// <summary>Kilometres from the enemy at which a base is as safe as any.</summary>
        public const double SafeDistance = 400;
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

        /// <summary>Share of the works of a city each plane that gets through wrecks, the most that can be wrecked, and what is repaired per hour.</summary>
        public const double WreckPerPlane = .15, MostWreck = .75, RepairPerHour = .025;
        /// <summary>Kilometres from an enemy harbour within which waiting warships close it, and what the city still earns.</summary>
        public const double BlockadeRange = 100, BlockadeYield = .5;

        /// <summary>Trade routes a country may have; the great port allows one more.</summary>
        public const int TradeRoutes = 3;
        /// <summary>Money per game hour: at least, per kilometre up to so many, and the share each level of industry at either end adds.</summary>
        public const double TradeMoney = 20, TradePerKm = .04, TradeFar = 1000, TradeIndustry = .1;
        /// <summary>Kilometres: the longest route, how near it a warship must be to hit a freighter, and how near to that one a warship guards it.</summary>
        public const double TradeReach = 2200, TradeRaid = 120, TradeEscort = 250;
        /// <summary>Game hours a route stays closed after a freighter was hit.</summary>
        public const double TradePause = 12;

        // ---- Great works ----

        public const int ProjectCount = 3;
        /// <summary>Cities whose industry has reached the last level before a country may begin.</summary>
        public const int ProjectCities = 5;
        static readonly Cost[] projects = { new Cost(10000, 5000, 0, 0, 24), new Cost(15000, 8000, 0, 0, 36), new Cost(25000, 12000, 0, 0, 48) };
        public static Cost Of(Project k) => projects[(int)k];
        /// <summary>Extra money for each of the first two, and hours by which every plane that gets through holds one up.</summary>
        /// <summary>What a finished great work counts towards <see cref="VictoryProvinces"/>, as many provinces.</summary>
        public const int ProjectPoints = 5;
        public const double ProjectGain = .2, DelayPerPlane = .5;

        // ---- Revolts ----

        /// <summary>Provinces up to which a country is at peace with those it conquered, and from which their anger is at its height.</summary>
        public const int CalmSize = 15, RestlessSize = 35;
        /// <summary>Game hours in which an angry city without troops rises, a guarded one calms down, and after which people accept their new country.</summary>
        public const double UnrestHours = 32, CalmHours = 24, SettleHours = 96;
        /// <summary>Share of the anger next to the capital, kilometres from which it is all there, and how much worse it gets when the troops eat up all the money.</summary>
        public const double NearUnrest = .6, FarAway = 1500, BrokeUnrest = 1.5;
        /// <summary>An agent among the people: what he costs, how long he works, how much anger he adds in that time, and hours until the city listens to one again.</summary>
        public static readonly Cost Agent = new Cost(3000, 0, 0, 0, InciteHours);
        public const double InciteHours = 6, Incitement = .4, InciteRest = 24;
        /// <summary>From here on people gather in the streets.</summary>
        public const double Restless = .5;
        /// <summary>Units that keep a city calm, and cities of one country that rise at the same time.</summary>
        public const int CalmGarrison = 2, MostRevolts = 2;
        /// <summary>Game hours the rebels need for a city nobody defends.</summary>
        public const double RevoltHours = 4;
        /// <summary>Rebels against a country of this size, counted like infantry.</summary>
        public static int Rebels(int provinces) => provinces < 25 ? 3 : provinces < 35 ? 4 : 5;
        /// <summary>A country that comes back: its infantry, its share of what countries start with, and how angry it makes its other lost cities.</summary>
        public const int RebornTroops = 5;
        public const double RebornShare = .4, RebornUnrest = .35;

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

        public static (int infantry, int tanks) GreatWarArmy(bool playable, bool capital) => capital && playable ? (12, 4) : (1, 0);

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
