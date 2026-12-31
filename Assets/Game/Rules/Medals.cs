using System;

namespace Game.Rules
{
    /// <summary>Kept as places in a list: add new ones at the end.</summary>
    public enum Medal { Industry, Peace, Trade, Space, Fort, Conquest, Sea, Air }
    public enum Grade { None, Bronze, Silver, Gold }

    /// <summary>What a player has done in all matches together. For show only: medals make nobody stronger.</summary>
    public sealed class Medals
    {
        public static readonly int Count = Enum.GetValues(typeof(Medal)).Length;

        // Satır: madalya, sütun: bronz, gümüş, altın
        static readonly int[,] goals =
        {
            { 5, 20, 50 }, // sanayisi son seviyeye çıkan şehir
            { 5, 20, 50 }, // savaşsız geçen gün
            { 10, 25, 50 }, // açılan ticaret yolu
            { 1, 3, 10 }, // fırlatılan uydu
            { 5, 25, 75 }, // kendi şehrinde kazanılan savaş
            { 10, 50, 150 }, // alınan şehir
            { 5, 20, 50 }, // batırılan gemi
            { 10, 40, 100 } // düşürülen uçak
        };

        readonly int[] done = new int[Count];

        public static int GoalOf(Medal m, Grade g) => goals[(int)m, (int)g - 1];
        public int DoneOf(Medal m) => done[(int)m];

        public Grade GradeOf(Medal m)
        {
            int grade = 0;
            while (grade < (int)Grade.Gold && done[(int)m] >= goals[(int)m, grade]) grade++;
            return (Grade)grade;
        }

        /// <summary>What the next grade takes; the last goal once it is gold.</summary>
        public int NextGoal(Medal m) => GoalOf(m, (Grade)Math.Min((int)Grade.Gold, (int)GradeOf(m) + 1));

        /// <returns>True when that earned a new grade.</returns>
        public bool Add(Medal m, int count = 1)
        {
            var before = GradeOf(m);
            done[(int)m] = (int)Math.Min(int.MaxValue, (long)done[(int)m] + Math.Max(0, count));
            return GradeOf(m) > before;
        }

        /// <summary>The better of both in everything, for a player with two devices.</summary>
        public void Join(Medals other)
        {
            for (int i = 0; i < done.Length; i++) done[i] = Math.Max(done[i], other.done[i]);
        }

        public bool IsEmpty => Array.TrueForAll(done, n => n == 0);

        public override string ToString() => string.Join(",", done);

        /// <summary>Reads what <see cref="ToString"/> wrote, by an older game too; anything else counts as nothing.</summary>
        public static Medals Of(string text)
        {
            var medals = new Medals();
            var parts = (text ?? "").Split(',');
            for (int i = 0; i < parts.Length && i < Count; i++) if (int.TryParse(parts[i], out int n) && n > 0) medals.done[i] = n;
            return medals;
        }

        /// <summary>All grades in one number, two bits each, to show to others.</summary>
        public int Badge
        {
            get
            {
                int badge = 0;
                for (int i = 0; i < Count; i++) badge |= (int)GradeOf((Medal)i) << 2 * i;
                return badge;
            }
        }

        public static int CleanBadge(int badge) => badge & ((1 << 2 * Count) - 1);
        public static Grade GradeIn(int badge, Medal m) => (Grade)(badge >> 2 * (int)m & 3);
    }

    /// <summary>Follows one match and counts what its player does.</summary>
    public sealed class MedalWatch
    {
        readonly World world;
        readonly Medals medals;
        readonly Func<int> who;
        long day;

        /// <summary>A count has changed; true when it earned a new grade.</summary>
        public event Action<Medal, bool> Counted;

        public MedalWatch(World world, Medals medals, Func<int> who)
        {
            (this.world, this.medals, this.who) = (world, medals, who);
            day = Today;
            world.BuildingFinished += (p, b) => { if (b == Building.Industry && world.OwnerOf(p) == who() && world.LevelOf(p, b) >= Balance.MaxLevel) Add(Medal.Industry); };
            world.TradeOpened += t => { if (t.A == who() || t.B == who()) Add(Medal.Trade); };
            world.ProjectFinished += (c, what, _) => { if (c == who() && what == Project.Space) Add(Medal.Space); };
            world.BattleEnded += (b, winner) => { if (winner == who() && b.Province >= 0 && world.OwnerOf(b.Province) == winner && (world.IsMirror || b.fallen.Count > 0)) Add(Medal.Fort); };
            // Taking back what was one's own is no conquest.
            world.ProvinceCaptured += (p, _, to) => { if (to == who() && world.CoreOf(p) != to) Add(Medal.Conquest); };
            world.Scored += (c, planes, count) => { if (c == who()) Add(planes ? Medal.Air : Medal.Sea, count); };
        }

        long Today => (long)Math.Floor(world.Time / World.Day);

        /// <summary>Looks whether another day has passed in peace.</summary>
        public void Tick()
        {
            long now = Today;
            if (now <= day) return;
            int days = (int)(now - day);
            day = now;
            int me = who();
            if (world.Winner >= 0 || world.HasFallen(me)) return;
            for (int c = 0; c < world.CountryCount; c++) if (c != me && !world.HasFallen(c) && world.AtWar(me, c)) return;
            Add(Medal.Peace, days);
        }

        void Add(Medal m, int count = 1)
        {
            bool raised = medals.Add(m, count);
            Counted?.Invoke(m, raised);
        }
    }
}
