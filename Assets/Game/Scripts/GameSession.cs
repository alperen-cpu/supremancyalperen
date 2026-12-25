using Game.Rules;
using UnityEngine;

namespace Game
{
    /// <summary>Runs one match on this device: owns the world and moves its clock.</summary>
    [DefaultExecutionOrder(-10)] // The map must know the match before menus and panels start.
    public class GameSession : MonoBehaviour
    {
        [SerializeField] MapView map;
        [SerializeField, Tooltip("Oyuncunun ülke kodu")] string playerCode = "TUR";
        [SerializeField, Tooltip("Maçın başladığı saat")] int startHour = 8;

        public const double KilometresPerUnit = 100;
        /// <summary>Real seconds between two saves while a match runs.</summary>
        const float SaveEvery = 30;

        int player;
        Bots bots;
        Difficulty level;
        float nextSave;

        public World World { get; private set; }
        public int Player
        {
            get => player;
            set
            {
                player = value;
                map.ShowIconsOf(value);
            }
        }

        /// <summary>Game seconds per real second. Zero pauses.</summary>
        public float Speed { get; set; } = (float)Balance.ClockRate;

        /// <summary>Milliseconds of a picture the match may take before the rest waits, and real seconds the clock may lag behind.</summary>
        const double Budget = 6, MostOwed = .5;
        /// <summary>Game seconds the clock still has to catch up.</summary>
        double owed;

        System.Func<World> makeWorld;

        void Awake()
        {
            // Phones draw only 30 pictures a second unless asked.
            if (Application.isMobilePlatform) Application.targetFrameRate = 60;
            var data = map.Data;
            var specs = Balance.Distribute(
                System.Array.ConvertAll(data.provinces, p => p.country),
                System.Array.ConvertAll(data.provinces, p => (Rules.Resource)p.resource),
                System.Array.ConvertAll(data.countries, c => c.playable),
                System.Array.ConvertAll(data.countries, c => c.Share));
            for (int i = 0; i < specs.Length; i++)
            {
                var p = data.provinces[i];
                specs[i].x = p.x * KilometresPerUnit;
                specs[i].y = p.y * KilometresPerUnit;
                specs[i].neighbors = p.neighbors;
                specs[i].capital = p.capital;
                (specs[i].infantry, specs[i].tanks) = Balance.StartingArmy(data.countries[p.country].playable, p.capital);
            }
            var lanes = System.Array.ConvertAll(map.Lanes, l => new SeaLane(l.a, l.b, System.Array.ConvertAll(l.p, v => v * KilometresPerUnit)));
            makeWorld = () => new World(data.countries.Length, specs, lanes, Random.Range(1, int.MaxValue / 2));
            World = NewWorld();
            player = Mathf.Max(0, System.Array.FindIndex(data.countries, c => c.code == playerCode));
            if (GameMenu.Starting) return;
            var save = SaveFile.Read();
            if (!Snapshot.Check(save, out int country, out var difficulty) || !Snapshot.Fits(save, World)) return;
            try
            {
                var brains = MakeBots(World, country, difficulty);
                Snapshot.Load(save, World, brains);
                bots = brains;
                player = country;
                level = difficulty;
                Playing = true;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Kayıt yüklenemedi: " + e.Message);
                World = NewWorld();
            }
        }

        void Start()
        {
            map.Bind(World);
            map.ShowIconsOf(player);
        }

        /// <summary>Provinces to aim for: those that win, or all of them once the match has been won.</summary>
        public int Goal => World.Endless ? World.ProvinceCount : Balance.VictoryProvinces;

        /// <summary>A fresh match on the same map, apart from the one being played.</summary>
        public World NewWorld() => makeWorld();

        /// <summary>The player takes a country and computers take all the others.</summary>
        public void Begin(int country, Difficulty difficulty)
        {
            Player = country;
            level = difficulty;
            bots = MakeBots(World, country, difficulty);
            Playing = true;
            Save();
        }

        Bots MakeBots(World world, int country, Difficulty difficulty) =>
            new Bots(world, System.Array.ConvertAll(map.Data.countries, c => c.playable), c => c == country, difficulty, Random.Range(1, int.MaxValue));

        /// <summary>Keeps the match for the next time the game is opened. A finished one is kept too: the player may go on with it.</summary>
        public void Save()
        {
            nextSave = Time.unscaledTime + SaveEvery;
            if (Playing) SaveFile.Write(Snapshot.Save(World, bots, player, level));
        }

        /// <summary>Forgets the running match without saving it; another one is about to be loaded.</summary>
        public void Drop() => Playing = false;

        /// <summary>A saved match just to look at.</summary>
        public World Preview(byte[] save, out int country)
        {
            Snapshot.Check(save, out country, out var difficulty);
            var world = NewWorld();
            Snapshot.Load(save, world, MakeBots(world, country, difficulty));
            return world;
        }

        // Phones close a game in the background without a word, so it is saved on the way there.
        void OnApplicationPause(bool paused)
        {
            if (paused) Save();
        }

        void OnApplicationQuit() => Save();

        /// <summary>A country has been chosen and the match is on.</summary>
        public bool Playing { get; private set; }
        /// <summary>The menu is open.</summary>
        public bool Paused { get; set; } = true;

        /// <summary>
        /// Moves the clock in small steps and stops when the picture would have to wait. What is left follows in the next
        /// pictures; when the device cannot keep up at all, the clock runs slower instead of the game freezing.
        /// </summary>
        void Advance()
        {
            owed = System.Math.Min(owed + Time.unscaledDeltaTime * (double)Speed, MostOwed * Speed);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (owed > 0 && World.Winner < 0 && watch.Elapsed.TotalMilliseconds < Budget)
            {
                double step = System.Math.Min(owed, 60);
                bots.Advance(step);
                owed -= step;
            }
        }

        void Update()
        {
            if (Playing) map.SetClock(World.Time / World.Hour + startHour, Speed);
            else map.StopClock();
            if (!Playing || Paused) return;
            Advance();
            if (Time.unscaledTime >= nextSave) Save();
        }

        public string DayText() => DayText(World.Time);
        public string DayText(double time) => $"{DayOf(time)}. gün";
        public int DayOf(double time) => (int)((time + startHour * World.Hour) / World.Day) + 1;

        public string ClockText() => ClockText(World.Time);

        public string ClockText(double time)
        {
            double t = time + startHour * World.Hour;
            int minutes = (int)(t % World.Day / 60);
            return $"{(int)(t / World.Day) + 1}. Gün  {minutes / 60:00}:{minutes % 60:00}";
        }
    }
}
