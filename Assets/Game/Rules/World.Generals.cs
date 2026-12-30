using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>Saved as numbers: add new ones at the end. What each is good at stands in <see cref="Balance.Talent"/>.</summary>
    public enum GeneralKind { Celik, Kaya, Simsek, Barut, Poyraz, Defne }

    public enum GeneralState { Free, Leading, Travelling, Wounded }

    /// <summary>Leads one army at a time and makes it better at one thing. Never dies, but is wounded when the army falls.</summary>
    public sealed class General
    {
        /// <summary>When the journey ends or the wounds have healed.</summary>
        internal double until;
        internal int stamp, mark;

        internal General(GeneralKind kind, int owner)
        {
            Kind = kind;
            Owner = owner;
        }

        public GeneralKind Kind { get; }
        public int Owner { get; }
        /// <summary>The army this general leads, or null.</summary>
        public Army Army { get; internal set; }
        /// <summary>The army this general travels to, or null.</summary>
        public Army Goal { get; internal set; }
        /// <summary>Enemy units destroyed so far. Armies fighting side by side share them.</summary>
        public double Kills { get; internal set; }
        /// <summary>From 0; one star less than on the shoulder.</summary>
        public int Rank => Balance.RankOf(Kills);
        public double Talent => Balance.Talent(Kind, Rank);

        internal General Copy() => new General(Kind, Owner) { Kills = Kills };
    }

    /// <summary>Generals: every country may choose three of them in the course of a match.</summary>
    public sealed partial class World
    {
        readonly List<General> generals = new List<General>();
        int seed;
        /// <summary>Tells this match from others.</summary>
        internal int Number => seed;

        public event Action<General> GeneralChosen;
        /// <summary>Leads another army now, or none any more.</summary>
        public event Action<General> GeneralMoved;
        public event Action<General> GeneralPromoted;
        public event Action<General> GeneralWounded;

        /// <summary>Of all countries.</summary>
        public IReadOnlyList<General> Generals => generals;
        /// <summary>In the order they were chosen.</summary>
        public List<General> GeneralsOf(int country) => generals.FindAll(g => g.Owner == country);

        /// <summary>Generals a country may have by now.</summary>
        public int GeneralSlots
        {
            get
            {
                int open = 0;
                while (open < Balance.GeneralSlots && Balance.GeneralDay(open) * Day <= Time) open++;
                return open;
            }
        }

        public GeneralState StateOf(General g) =>
            g.Army != null ? GeneralState.Leading : g.Goal != null ? GeneralState.Travelling : g.until > Time ? GeneralState.Wounded : GeneralState.Free;

        /// <summary>Game seconds until the journey or the stay in hospital ends.</summary>
        public double WaitOf(General g) => g.Army != null ? 0 : Math.Max(0, g.until - Time);

        /// <summary>The generals a country can choose from now; none when it has all it may have.</summary>
        public List<GeneralKind> CandidatesFor(int country)
        {
            var result = new List<GeneralKind>();
            if (country < 0 || country >= CountryCount || fallen[country] || Winner >= 0) return result;
            var own = GeneralsOf(country);
            if (own.Count >= GeneralSlots) return result;
            var pool = new List<GeneralKind>();
            foreach (GeneralKind kind in Enum.GetValues(typeof(GeneralKind))) if (!own.Exists(g => g.Kind == kind)) pool.Add(kind);
            // Worked out from the seed each time, so asking changes nothing.
            var dice = new Dice(seed + country * 1000 + own.Count * 100);
            while (result.Count < Balance.GeneralChoices && pool.Count > 0)
            {
                int i = dice.Next(pool.Count);
                result.Add(pool[i]);
                pool.RemoveAt(i);
            }
            return result;
        }

        public CommandResult Choose(int country, GeneralKind kind)
        {
            if (!CandidatesFor(country).Contains(kind)) return CommandResult.Invalid;
            if (rehearsing) return CommandResult.Ok;
            var g = new General(kind, country);
            generals.Add(g);
            GeneralChosen?.Invoke(g);
            return CommandResult.Ok;
        }

        /// <summary>An army takes one general, while it stands on its own land and nobody fights it.</summary>
        public CommandResult CanAssign(int country, General g, Army army)
        {
            if (g == null || army == null || !army.alive || army.IsFleet || Winner >= 0) return CommandResult.Invalid;
            if (g.Owner != country || army.Owner != country) return CommandResult.NotYours;
            if (g.Army == army || g.Goal == army) return CommandResult.AlreadySo;
            if (StateOf(g) == GeneralState.Wounded || g.Army?.Battle != null) return CommandResult.Busy;
            if (army.OnRoad || army.Battle != null || owner[army.From] != country) return CommandResult.Busy;
            return army.General != null || generals.Exists(o => o != g && o.Goal == army) ? CommandResult.Busy : CommandResult.Ok;
        }

        /// <summary>Gives a general to an army: at once when nobody has to be left behind, otherwise after a journey.</summary>
        public CommandResult Assign(int country, General g, Army army)
        {
            var can = CanAssign(country, g, army);
            if (can != CommandResult.Ok) return can;
            if (rehearsing) return CommandResult.Ok;
            bool far = StateOf(g) != GeneralState.Free;
            if (g.Army != null) SetGeneral(g.Army, null);
            g.stamp++;
            if (far)
            {
                g.Goal = army;
                g.until = Time + Balance.TransferHours * Hour;
                Schedule(new Scheduled { at = g.until, job = Job.General, province = generals.IndexOf(g), stamp = g.stamp });
            }
            else SetGeneral(army, g);
            GeneralMoved?.Invoke(g);
            return CommandResult.Ok;
        }

        /// <summary>The journey ends.</summary>
        void Report(General g)
        {
            var army = g.Goal;
            g.Goal = null;
            if (army.General == null) SetGeneral(army, g);
            GeneralMoved?.Invoke(g);
        }

        /// <summary>Changes who leads an army while it goes on with what it does.</summary>
        void SetGeneral(Army a, General g)
        {
            Rest(a);
            double done = ProgressOf(a), pace = PaceOf(a);
            if (a.General != null) a.General.Army = null;
            a.General = g;
            if (g != null) g.Army = a;
            if (!a.OnRoad || a.Battle != null || PaceOf(a) == pace) return;
            a.held = done;
            Resume(a);
        }

        /// <summary>The army is gone: its general is wounded, and one on the way to it turns back.</summary>
        void LoseGeneral(Army a)
        {
            foreach (var g in generals)
                if (g.Goal == a)
                {
                    g.Goal = null;
                    g.until = Time;
                    g.stamp++;
                }
            var hurt = a.General;
            if (hurt == null) return;
            a.General = null;
            hurt.Army = null;
            hurt.until = Time + Balance.WoundHours * Hour;
            GeneralWounded?.Invoke(hurt);
        }

        /// <summary>One army becomes part of another, whose own general stays in command.</summary>
        void MergeGenerals(Army from, Army into)
        {
            foreach (var x in generals) if (x.Goal == from) x.Goal = into;
            var g = from.General;
            if (g == null) return;
            SetGeneral(from, null);
            if (into.General == null) SetGeneral(into, g);
            GeneralMoved?.Invoke(g);
        }

        /// <summary>Whether the general goes with these units: the larger part does.</summary>
        static bool GeneralGoes(Army a, int[] send)
        {
            int sum = 0;
            foreach (int n in send) sum += n;
            return 2 * sum >= a.Size;
        }

        /// <summary>What the general of this army adds if it is of this kind, or 0.</summary>
        internal static double TalentOf(Army a, GeneralKind kind) => a.General != null && a.General.Kind == kind ? a.General.Talent : 0;

        static double Healing(Army a) => Balance.HealPerHour * (1 + TalentOf(a, GeneralKind.Defne));
        double Boarding(Army a) => TalentOf(a, GeneralKind.Poyraz) > 0 || Has(a.Owner, Tech.Landing) ? Balance.QuickBoardingHours : Balance.BoardingHours;

        /// <summary>Counts destroyed enemies for the general of this army.</summary>
        void Credit(Army a, double kills)
        {
            var g = a.General;
            if (g == null || kills <= 0) return;
            Rest(a);
            int before = g.Rank;
            g.Kills += kills;
            // Copies made for a forecast lead no real army.
            if (g.Rank <= before || g.Army != a) return;
            NoteHonour(g);
            GeneralPromoted?.Invoke(g);
        }

        /// <summary>Shares out what a fighter lost among the enemies it faced.</summary>
        void Credit(List<(Army army, int size)> fighters, Army target, int lost)
        {
            if (lost <= 0) return;
            double sum = 0;
            foreach (var (a, size) in fighters) if (AtWar(a.Owner, target.Owner)) sum += size;
            foreach (var (a, size) in fighters) if (AtWar(a.Owner, target.Owner)) Credit(a, lost * (size / sum));
        }

        General Sync(Archive s, General g)
        {
            var kind = (GeneralKind)s.Int((int)(g?.Kind ?? 0));
            int country = s.Int(g?.Owner ?? 0);
            g ??= new General(kind, country);
            g.Kills = s.Number(g.Kills);
            g.until = s.Number(g.until);
            g.stamp = s.Int(g.stamp);
            g.Army = Place(s, armies, g.Army);
            g.Goal = Place(s, armies, g.Goal);
            if (g.Army != null) g.Army.General = g;
            return g;
        }
    }
}
