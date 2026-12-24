using System;
using System.Threading.Tasks;
using Game.Rules;

namespace Game
{
    /// <summary>A match among computers for the menu to show. It thinks on another thread, so look at the world only while it is not <see cref="Busy"/>.</summary>
    public class MenuBattle
    {
        /// <summary>By then tanks, ships and planes of match 34 are all on the move.</summary>
        const double Opening = 58 * World.Hour;
        static readonly (string, string)[] Wars = { ("RUS", "UKR"), ("DEU", "FRA"), ("TUR", "IRN") };

        readonly GameSession session;
        readonly MapData data;
        Bots bots;
        Task work;
        double owed;

        public World World { get; private set; }
        public bool Busy => work != null && !work.IsCompleted;

        public MenuBattle(GameSession session, MapData data)
        {
            this.session = session;
            this.data = data;
            Restart(34);
        }

        void Restart(int seed)
        {
            var world = World = session.NewWorld();
            var mine = bots = new Bots(world, Array.ConvertAll(data.countries, c => c.playable), _ => false, Difficulty.Hard, seed);
            foreach (var (a, b) in Wars)
            {
                int x = Find(a), y = Find(b);
                if (x >= 0 && y >= 0) world.DeclareWar(x, y);
            }
            owed = 0;
            work = Task.Run(() => mine.Advance(Opening));
        }

        int Find(string code) => Array.FindIndex(data.countries, c => c.code == code);

        /// <summary>Lets the match run on. Call after having looked at the world.</summary>
        public void Advance(double seconds)
        {
            owed += seconds;
            if (Busy) return;
            if (work.IsFaulted)
            {
                UnityEngine.Debug.LogException(work.Exception);
                Restart(UnityEngine.Random.Range(1, 10000));
                return;
            }
            if (World.Winner >= 0)
            {
                Restart(UnityEngine.Random.Range(1, 10000));
                return;
            }
            double step = Math.Min(owed, World.Hour);
            var mine = bots;
            owed = 0;
            work = Task.Run(() => mine.Advance(step));
        }
    }
}
