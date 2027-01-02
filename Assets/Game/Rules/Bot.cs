using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>
    /// One computer country. It gives the same commands a player can give and only looks at armies it can see.
    /// This part holds what it knows and how it deals with other countries.
    /// </summary>
    internal sealed partial class Bot
    {
        /// <summary>What it remembers about another country.</summary>
        struct Memory
        {
            /// <summary>When the war or alliance began, and when land last changed hands between the two.</summary>
            public double since, moved;
            public int gained, lost;
            /// <summary>No attack on it before this time, no new offer to it before that one.</summary>
            public double calmUntil, askAgain;
            /// <summary>Last time both had an enemy in common.</summary>
            public double shared;
        }

        const double Never = double.MaxValue;
        /// <summary>Kilometres by ship within which it thinks of a coast as next door.</summary>
        const double NearSea = 1000;

        readonly World world;
        readonly IReadOnlyList<bool> playable;
        readonly Func<int, bool> human;
        readonly Skill skill;
        readonly Dice random;
        readonly Memory[] memory;
        readonly bool neutral;
        double firstWar, think, answer = Never;
        int target = -1;
        double targetUntil;

        readonly List<int> mine = new List<int>();
        readonly List<int> foes = new List<int>();
        double power, grown;

        public int Country { get; }
        public Character Character { get; private set; }
        public Mind Mind { get; set; }
        public double Next => Mind == Mind.Sleeps ? Never : Math.Min(think, answer);

        public Bot(World world, int country, IReadOnlyList<bool> playable, Func<int, bool> human, Skill skill, int seed)
        {
            this.world = world;
            this.playable = playable;
            this.human = human;
            this.skill = skill;
            Country = country;
            random = new Dice(seed);
            memory = new Memory[world.CountryCount];
            neutral = !playable[country];
            Character = (Character)random.Next(3);
            firstWar = Balance.QuietStart + World.Hour * (Character == Character.Aggressive ? random.Next(0, 8) : Character == Character.Balanced ? random.Next(6, 24) : random.Next(24, 60));
            think = random.NextDouble() * skill.hours * World.Hour;
        }

        /// <summary>What it cannot find out again by looking at the world.</summary>
        public void Sync(Archive s)
        {
            random.Sync(s);
            Character = (Character)s.Int((int)Character);
            firstWar = s.Number(firstWar);
            think = s.Number(think);
            answer = s.Number(answer);
            target = s.Int(target);
            targetUntil = s.Number(targetUntil);
            grown = s.Number(grown);
            for (int c = 0; c < memory.Length; c++)
            {
                ref var m = ref memory[c];
                m.since = s.Number(m.since);
                m.moved = s.Number(m.moved);
                m.gained = s.Int(m.gained);
                m.lost = s.Int(m.lost);
                m.calmUntil = s.Number(m.calmUntil);
                m.askAgain = s.Number(m.askAgain);
                m.shared = s.Number(m.shared);
            }
            var seen = new List<KeyValuePair<int, double>>(flak);
            s.List(seen, x => new KeyValuePair<int, double>(s.Int(x.Key), s.Number(x.Value)));
            if (s.Version >= 7)
            {
                wish = s.Int(wish);
                wishSince = s.Number(wishSince);
            }
            if (s.Version >= 8) Mind = (Mind)s.Int((int)Mind);
            if (!s.Loading) return;
            flak.Clear();
            foreach (var x in seen) flak[x.Key] = x.Value;
        }

        T By<T>(T aggressive, T balanced, T defensive) => Character == Character.Aggressive ? aggressive : Character == Character.Balanced ? balanced : defensive;

        // ---- Memory ----

        /// <summary>Somebody made an offer; it takes a few minutes to answer.</summary>
        public void Hear()
        {
            if (Mind != Mind.Sleeps) answer = Math.Min(answer, world.Time + random.Next(5, 20) * 60);
        }

        /// <summary>Starts looking after the country of a person.</summary>
        public void TakeOver()
        {
            if (Mind != Mind.Sleeps) return;
            Mind = Mind.StandsIn;
            think = world.Time;
            answer = Never;
            target = -1;
            Hear();
        }

        public void Note(int from, int to)
        {
            if (to == Country)
            {
                memory[from].gained++;
                memory[from].moved = grown = world.Time;
            }
            else if (from == Country)
            {
                memory[to].lost++;
                memory[to].moved = world.Time;
            }
        }

        public void Note(int a, int b, Relation next)
        {
            if (a != Country && b != Country) return;
            int other = a == Country ? b : a;
            ref var m = ref memory[other];
            m.gained = m.lost = 0;
            m.since = m.moved = m.shared = m.askAgain = world.Time;
            if (next == Relation.Peace) m.calmUntil = world.Time + 2 * World.Day;
            else if (next == Relation.War) m.askAgain += World.Day / 2;
            if (other == target) target = -1;
        }

        public void Wake()
        {
            Look();
            if (answer <= world.Time + 1e-3)
            {
                answer = Never;
                foreach (var o in new List<Offer>(world.Offers))
                    if (o.to == Country) world.Answer(Country, o.from, o.wants == Relation.Peace ? TakesPeace(o.from) : TakesAlliance(o.from));
            }
            if (think > world.Time + 1e-3) return;
            think += skill.hours * World.Hour;
            Look();
            if (mine.Count == 0) return;
            if (!neutral) Deal();
            else if (foes.Count == 0) return;
            Look();
            Study();
            Incite();
            Trade();
            Spend();
            Appoint();
            Command();
        }

        void Look()
        {
            mine.Clear();
            foes.Clear();
            for (int p = 0; p < world.ProvinceCount; p++) if (world.OwnerOf(p) == Country) mine.Add(p);
            for (int c = 0; c < world.CountryCount; c++) if (world.AtWar(Country, c)) foes.Add(c);
            power = PowerOf(Country);
        }

        // ---- Strength ----

        double Power(Army a) => (a.CountOf(Unit.Infantry) + 2 * a.CountOf(Unit.Tank) + a.CountOf(Unit.Artillery) + .5 * a.CountOf(Unit.AirDefence)) * world.HealthOf(a);

        double PowerOf(int country)
        {
            double sum = 0;
            foreach (var a in world.Armies) if (a.Owner == country && world.Sees(Country, a)) sum += Power(a);
            return sum;
        }

        /// <summary>The same for a country whose armies are out of sight.</summary>
        double ArmiesOf(int country)
        {
            double sum = 0;
            foreach (var a in world.Armies) if (a.Owner == country) sum += Power(a);
            return sum;
        }

        /// <summary>A person is left alone at first, unless they began a war with a great country.</summary>
        bool Spared(int country)
        {
            if (!human(country) || world.Plan != null || world.Time >= Balance.QuietForPeople) return false;
            foreach (var n in world.WarNotes) if (n.by == country && playable[n.on]) return false;
            return true;
        }

        /// <summary>Counted when its armies are in sight, otherwise guessed from its size, the date and the wars it is in.</summary>
        double Strength(int country)
        {
            if (world.Knows(Country, country)) return PowerOf(country);
            int provinces = world.CountProvinces(country);
            if (!playable[country]) return 2 * provinces;
            double byDate = 3 + provinces * (1 + .06 * world.Time / World.Hour), likeMe = power * provinces / Math.Max(1, mine.Count);
            int wars = 0;
            for (int c = 0; c < world.CountryCount; c++) if (world.AtWar(country, c)) wars++;
            double guess = Math.Min(byDate, likeMe) / (1 + .5 * wars);
            // Somebody who stays small and builds is no easy prey: a large army keeps others away.
            return human(country) ? Math.Max(guess, ArmiesOf(country)) : guess;
        }

        double Misjudged(double strength) => strength * (1 + skill.misjudge * (2 * random.NextDouble() - 1));

        // ---- Diplomacy ----

        double Odds(int foe) => power / Math.Max(1, Strength(foe));

        bool WantsPeace(int foe)
        {
            var m = memory[foe];
            double odds = Odds(foe);
            // Peace now would hand over the match.
            if (Launches(foe)) return m.lost - m.gained >= 4 && odds < .4;
            return m.lost - m.gained >= 2 && odds < .8
                || odds < By(.25, .4, .5)
                || foes.Count > 2 && odds < 1.2
                || world.Time - m.moved > By(4, 3, 2) * World.Day;
        }

        bool TakesPeace(int foe) => neutral || Total ? neutral || memory[foe].lost > memory[foe].gained && Odds(foe) < .8 : WantsPeace(foe) || !Launches(foe) && memory[foe].lost >= memory[foe].gained && Odds(foe) < By(.6, 1, 1.3);

        bool SharesEnemy(int other)
        {
            foreach (int c in foes) if (playable[c] && world.AtWar(other, c)) return true;
            return false;
        }

        int Allies()
        {
            int sum = 0;
            for (int c = 0; c < world.CountryCount; c++) if (world.RelationOf(Country, c) == Relation.Alliance) sum++;
            return sum;
        }

        bool TakesAlliance(int other) => !neutral && Mind == Mind.Plays && other != target && Allies() < 2 && SharesEnemy(other);

        void Deal()
        {
            foreach (int foe in foes.ToArray())
                if (!Total && !world.Fixed(Country, foe) && WantsPeace(foe)) Ask(foe, Relation.Peace);
            // Wars and alliances are for the person to begin and to end.
            if (Mind == Mind.StandsIn) return;

            for (int c = 0; c < world.CountryCount; c++)
            {
                if (c == Country || !playable[c] || world.HasFallen(c)) continue;
                var relation = world.RelationOf(Country, c);
                if (relation == Relation.Alliance)
                {
                    if (SharesEnemy(c)) memory[c].shared = world.Time;
                    else if (world.Time - memory[c].shared > 2 * World.Day) world.BreakAlliance(Country, c);
                }
                else if (relation == Relation.Peace && TakesAlliance(c) && random.NextDouble() < .05 * skill.hours) Ask(c, Relation.Alliance);
            }

            // A rocket comes before every other plan.
            if (target >= 0 && !Launches(target) && SomebodyLaunches()) target = -1;
            if (target >= 0)
            {
                if (world.HasFallen(target) || world.RelationOf(Country, target) != Relation.Peace || !Borders(target) || Spared(target)) target = -1;
                else if (world.Time >= targetUntil || Gathered() > (Launches(target) ? .4 : .7) || power > 3 * Strength(target))
                {
                    int on = target;
                    target = -1;
                    if (Misjudged(Strength(on)) * Needed(on) <= power) world.DeclareWar(Country, on);
                }
            }
            else if (world.Time >= firstWar && Chosen() < By(2, 2, 1) + (SomebodyLaunches() ? 1 : 0)) PickTarget();
        }

        void Ask(int country, Relation wants)
        {
            if (world.Time < memory[country].askAgain) return;
            memory[country].askAgain = world.Time + World.Day;
            world.Propose(Country, country, wants);
        }

        /// <summary>How many times stronger it wants to be before it starts a war.</summary>
        double Needed(int country)
        {
            double busy = 0;
            foreach (int foe in foes) busy += Strength(foe) * (world.Fixed(Country, foe) ? .15 : 1);
            // Weeks without new land make it bolder, so that a match does not freeze.
            double idle = Math.Max(0, (world.Time - Math.Max(grown, firstWar)) / World.Day - 1);
            return By(1.1, 1.35, 1.7) * (1 + busy / Math.Max(1, power)) * Math.Max(.6, 1 - .15 * idle) * (Launches(country) ? .5 : 1);
        }

        /// <summary>Everybody fights everybody; peace is only for whoever asks and has earned it.</summary>
        bool Total => world.Plan != null && world.Plan.Total;

        /// <summary>Wars that were somebody's choice, unlike those between teams.</summary>
        int Chosen()
        {
            int count = 0;
            foreach (int foe in foes) if (!world.Fixed(Country, foe)) count++;
            return count;
        }

        bool Borders(int country)
        {
            foreach (int p in mine) if (Beside(p, n => world.OwnerOf(n) == country)) return true;
            return false;
        }

        /// <summary>Whether such land lies next to the province or a short voyage away.</summary>
        bool Beside(int province, Func<int, bool> such)
        {
            foreach (int n in world.NeighborsOf(province)) if (such(n)) return true;
            foreach (var port in world.PortsOf(province))
            {
                if (port.km > NearSea) break;
                if (such(port.province)) return true;
            }
            return false;
        }

        bool SomebodyLaunches()
        {
            for (int c = 0; c < world.CountryCount; c++) if (c != Country && Launches(c)) return true;
            return false;
        }

        void PickTarget()
        {
            double best = 0;
            var seen = new HashSet<int> { Country };
            void Weigh(int province, double ease)
            {
                int c = world.OwnerOf(province);
                if (!seen.Add(c) || Spared(c) || world.RelationOf(Country, c) != Relation.Peace || world.Time < memory[c].calmUntil && !Launches(c)) return;
                double odds = power / Math.Max(1, Misjudged(Strength(c)));
                if (odds < Needed(c)) return;
                ease *= 1 + .8 * world.OilOf(c) + (world.HoldLeft(c) >= 0 ? 3 : 0);
                if (Launches(c)) ease *= 5;
                double score = Math.Min(odds, 4) * (playable[c] ? 1 : 1.5) * (.7 + .6 * random.NextDouble()) * ease;
                // Whoever already fights another great country is left alone, or everyone would jump on the same victim.
                int rivals = 0;
                for (int o = 0; o < world.CountryCount; o++) if (o != Country && playable[o] && world.AtWar(o, c)) rivals++;
                if (!Launches(c)) score /= 1 + rivals;
                // War would cost it the trade.
                if (!Launches(c) && world.TradeOf(Country, c) != null) score *= .4;
                if (score <= best) return;
                best = score;
                target = c;
            }
            foreach (int p in mine) foreach (int n in world.NeighborsOf(p)) Weigh(n, 1);
            foreach (int p in mine)
                foreach (var port in world.PortsOf(p))
                {
                    if (port.km > NearSea) break;
                    Weigh(port.province, .55);
                }
            targetUntil = world.Time + 12 * World.Hour;
        }
    }
}
